using Dapper;
using EduCore.Application.Abstractions;
using EduCore.Application.Abstractions.Providers;
using EduCore.Contracts.Finance;
using EduCore.Domain.Common;
using EduCore.Domain.Finance;
using EduCore.Infrastructure.Authentication;
using EduCore.Infrastructure.Persistence;
using EduCore.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Testcontainers.PostgreSql;
using Xunit;

namespace EduCore.Infrastructure.Tests;

public sealed class PostgresFixture : IAsyncLifetime
{
    /// <summary>Stable key so concurrent fixture boots serialize on one database.</summary>
    private const long BootstrapAdvisoryLockKey = 872_014_001;

    private PostgreSqlContainer? _postgres;
    private string _adminConnectionString = string.Empty;
    private readonly string? _externalAdminConnection =
        Environment.GetEnvironmentVariable("EDUCORE_TEST_PG_ADMIN");

    public string AdminConnectionString =>
        _postgres?.GetConnectionString() ?? _adminConnectionString;
    public string AppConnectionString { get; private set; } = string.Empty;
    public SystemClock Clock { get; } = new();

    public async Task InitializeAsync()
    {
        // Prefer disposable Testcontainers. When Docker is unavailable, tests may
        // point at an isolated PostgreSQL 17 instance through EDUCORE_TEST_PG_ADMIN.
        // That connection must be disposable/local-only; never a shared production DB.
        // Build the container only here so collection constructors do not require Docker.
        if (!string.IsNullOrWhiteSpace(_externalAdminConnection))
        {
            _adminConnectionString = _externalAdminConnection;
        }
        else
        {
            _postgres = new PostgreSqlBuilder("postgres:17-alpine")
                .WithDatabase("educore")
                .WithUsername("postgres")
                .WithPassword("educore_test_only")
                .Build();
            await _postgres.StartAsync();
        }

        AppConnectionString = new NpgsqlConnectionStringBuilder(AdminConnectionString)
        {
            Username = "educore_app",
            Password = "educore_app_test_only"
        }.ConnectionString;

        // Hold a session advisory lock for the whole bootstrap. CI points every
        // worker at one PostgreSQL service; without this lock, concurrent role
        // creation / MigrateAsync / roles+rls scripts collide (42P07, deadlocks,
        // duplicate pg_authid rows) even when a collection fixture is in place.
        await using var lockConnection = new NpgsqlConnection(AdminConnectionString);
        await lockConnection.OpenAsync();
        await using (var lockCommand = new NpgsqlCommand(
            $"SELECT pg_advisory_lock({BootstrapAdvisoryLockKey})", lockConnection))
        {
            await lockCommand.ExecuteNonQueryAsync();
        }

        try
        {
            await BootstrapSchemaAsync();
        }
        finally
        {
            await using var unlockCommand = new NpgsqlCommand(
                $"SELECT pg_advisory_unlock({BootstrapAdvisoryLockKey})", lockConnection);
            await unlockCommand.ExecuteNonQueryAsync();
        }
    }

    private async Task BootstrapSchemaAsync()
    {
        var databaseName = new NpgsqlConnectionStringBuilder(AdminConnectionString).Database
            ?? throw new InvalidOperationException("The PostgreSQL admin connection string must include a database name.");
        await ExecuteAsync(AdminConnectionString, $"""
            DO $$
            BEGIN
                IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'educore_migrator') THEN
                    CREATE ROLE educore_migrator LOGIN PASSWORD 'educore_migrator_test_only'
                        NOSUPERUSER NOBYPASSRLS NOCREATEDB NOCREATEROLE NOREPLICATION;
                END IF;
                IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'educore_app') THEN
                    CREATE ROLE educore_app LOGIN PASSWORD 'educore_app_test_only'
                        NOSUPERUSER NOBYPASSRLS NOCREATEDB NOCREATEROLE NOREPLICATION;
                END IF;
            END $$;
            ALTER DATABASE "{databaseName.Replace("\"", "\"\"", StringComparison.Ordinal)}" OWNER TO educore_migrator;
            """);

        var migratorConnection = new NpgsqlConnectionStringBuilder(AdminConnectionString)
        {
            Username = "educore_migrator",
            Password = "educore_migrator_test_only"
        }.ConnectionString;

        var options = new DbContextOptionsBuilder<EduCoreDbContext>()
            .UseNpgsql(migratorConnection, npgsql =>
                npgsql.MigrationsHistoryTable("__ef_migrations_history", "platform"))
            .Options;
        await using (var db = new EduCoreDbContext(options, new TenantContext(), Clock))
        {
            await db.Database.MigrateAsync();
        }

        await ExecuteScriptAsync("db/roles.sql");
        await ExecuteScriptAsync("db/rls.sql");
    }

    public async Task DisposeAsync()
    {
        if (_postgres is not null)
        {
            await _postgres.DisposeAsync();
        }
    }

    public async Task ResetAsync()
    {
        await ExecuteAsync(AdminConnectionString, """
            DO $$
            DECLARE table_list text;
            BEGIN
                SELECT string_agg(format('%I.%I', schemaname, tablename), ', ')
                INTO table_list
                FROM pg_tables
                WHERE schemaname NOT IN ('pg_catalog', 'information_schema')
                  AND tablename <> '__ef_migrations_history';

                IF table_list IS NOT NULL THEN
                    EXECUTE 'TRUNCATE TABLE ' || table_list || ' RESTART IDENTITY CASCADE';
                END IF;
            END $$;
            """);
        // Keep RLS/grants aligned with the repo scripts when the shared
        // collection fixture outlives a script edit during local iteration.
        await ExecuteScriptAsync("db/roles.sql");
        await ExecuteScriptAsync("db/rls.sql");
    }

    public async Task<PaymentFixture> SeedPaymentAsync(
        decimal invoiceTotal,
        decimal paymentAmount,
        PaymentStatus paymentStatus = PaymentStatus.Pending,
        bool withAllocation = true)
    {
        var tenantId = Guid.NewGuid();
        var studentId = Guid.NewGuid();
        var invoiceId = Guid.NewGuid();
        var paymentId = Guid.NewGuid();
        var attemptId = Guid.NewGuid();
        var orderId = Guid.NewGuid().ToString("N");
        var now = DateTimeOffset.UtcNow;

        await using var connection = new NpgsqlConnection(AdminConnectionString);
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();

        await ExecuteAsync(connection, transaction, """
            INSERT INTO tenancy.tenants
                (id,name,slug,type,status,time_zone_id,academic_year_start_month,academic_year_start_day,created_at,updated_at)
            VALUES (@id,'Integration Test',@slug,'PrivateTeacher','Active','Africa/Cairo',9,1,@now,@now)
            """, new { id = tenantId, slug = $"t{tenantId:N}"[..9], now });
        await ExecuteAsync(connection, transaction, """
            INSERT INTO academic.students
                (id,student_code,full_name,status,enrolled_at,tenant_id,created_at,updated_at)
            VALUES (@id,@code,'Integration Student','Active',CURRENT_DATE,@tenant,@now,@now)
            """, new { id = studentId, code = Guid.NewGuid().ToString("N"), tenant = tenantId, now });
        await ExecuteAsync(connection, transaction, """
            INSERT INTO finance.invoices
                (id,number,student_id,issue_date,due_date,currency,subtotal,total_amount,paid_amount,status,created_by_user_id,tenant_id,created_at,updated_at)
            VALUES (@id,@number,@student,CURRENT_DATE,CURRENT_DATE,'EGP',@total,@total,0,'Issued',@user,@tenant,@now,@now)
            """, new
        {
            id = invoiceId,
            number = Guid.NewGuid().ToString("N"),
            student = studentId,
            total = invoiceTotal,
            user = Guid.NewGuid(),
            tenant = tenantId,
            now
        });
        await ExecuteAsync(connection, transaction, """
            INSERT INTO finance.payments
                (id,number,student_id,amount,currency,method,source,status,recorded_by_user_id,tenant_id,created_at,updated_at)
            VALUES (@id,@number,@student,@amount,'EGP','Online','Provider',@status,@user,@tenant,@now,@now)
            """, new
        {
            id = paymentId,
            number = Guid.NewGuid().ToString("N"),
            student = studentId,
            amount = paymentAmount,
            status = paymentStatus.ToString(),
            user = Guid.NewGuid(),
            tenant = tenantId,
            now
        });
        await ExecuteAsync(connection, transaction, """
            INSERT INTO finance.payment_attempts
                (id,payment_id,provider,provider_order_id,amount,currency,status,tenant_id,created_at,updated_at)
            VALUES (@id,@payment,'TestProvider',@order,@amount,'EGP','Pending',@tenant,@now,@now)
            """, new { id = attemptId, payment = paymentId, order = orderId, amount = paymentAmount, tenant = tenantId, now });

        if (withAllocation)
        {
            await ExecuteAsync(connection, transaction, """
                INSERT INTO finance.payment_allocations
                    (id,payment_id,invoice_id,amount,reversed_amount,tenant_id,created_at,updated_at)
                VALUES (@id,@payment,@invoice,@amount,@reversed,@tenant,@now,@now)
                """, new
            {
                id = Guid.NewGuid(),
                payment = paymentId,
                invoice = invoiceId,
                amount = paymentAmount,
                reversed = paymentStatus == PaymentStatus.Reversed ? paymentAmount : 0m,
                tenant = tenantId,
                now
            });
        }

        await transaction.CommitAsync();
        return new PaymentFixture(tenantId, studentId, invoiceId, paymentId, attemptId, orderId);
    }

    public async Task<InvoiceFixture> SeedInvoiceAsync(decimal invoiceTotal)
    {
        var tenantId = Guid.NewGuid();
        var studentId = Guid.NewGuid();
        var invoiceId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;

        await using var connection = new NpgsqlConnection(AdminConnectionString);
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();

        await ExecuteAsync(connection, transaction, """
            INSERT INTO tenancy.tenants
                (id,name,slug,type,status,time_zone_id,academic_year_start_month,academic_year_start_day,created_at,updated_at)
            VALUES (@id,'Invoice Test',@slug,'PrivateTeacher','Active','Africa/Cairo',9,1,@now,@now)
            """, new { id = tenantId, slug = $"i{tenantId:N}"[..9], now });
        await ExecuteAsync(connection, transaction, """
            INSERT INTO academic.students
                (id,student_code,full_name,status,enrolled_at,tenant_id,created_at,updated_at)
            VALUES (@id,@code,'Invoice Student','Active',CURRENT_DATE,@tenant,@now,@now)
            """, new { id = studentId, code = Guid.NewGuid().ToString("N"), tenant = tenantId, now });
        await ExecuteAsync(connection, transaction, """
            INSERT INTO finance.invoices
                (id,number,student_id,issue_date,due_date,currency,subtotal,total_amount,paid_amount,status,created_by_user_id,tenant_id,created_at,updated_at)
            VALUES (@id,@number,@student,CURRENT_DATE,CURRENT_DATE,'EGP',@total,@total,0,'Issued',@user,@tenant,@now,@now)
            """, new
        {
            id = invoiceId,
            number = Guid.NewGuid().ToString("N"),
            student = studentId,
            total = invoiceTotal,
            user = Guid.NewGuid(),
            tenant = tenantId,
            now
        });

        await transaction.CommitAsync();
        return new InvoiceFixture(tenantId, studentId, invoiceId);
    }

    public async Task<ExamFixture> SeedDraftExamAsync()
    {
        var tenantId = Guid.NewGuid();
        var groupId = Guid.NewGuid();
        var examId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;

        await using var connection = new NpgsqlConnection(AdminConnectionString);
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();

        await ExecuteAsync(connection, transaction, """
            INSERT INTO tenancy.tenants
                (id,name,slug,type,status,time_zone_id,academic_year_start_month,academic_year_start_day,created_at,updated_at)
            VALUES (@id,'Exam Test',@slug,'PrivateTeacher','Active','Africa/Cairo',9,1,@now,@now)
            """, new { id = tenantId, slug = $"e{tenantId:N}"[..9], now });
        await ExecuteAsync(connection, transaction, """
            INSERT INTO academic.groups
                (id,name,monthly_fee,status,academic_year,created_by_user_id,tenant_id,created_at,updated_at)
            VALUES (@id,'Exam Group',0,'Active','2026-2027',@user,@tenant,@now,@now)
            """, new { id = groupId, user = userId, tenant = tenantId, now });
        await ExecuteAsync(connection, transaction, """
            INSERT INTO exams.exams
                (id,group_id,title,instructions,total_marks,status,source,created_by_user_id,tenant_id,created_at,updated_at)
            VALUES (@id,@group,'Draft Exam','Answer all questions',0,'Draft','Manual',@user,@tenant,@now,@now)
            """, new { id = examId, group = groupId, user = userId, tenant = tenantId, now });
        await ExecuteAsync(connection, transaction, """
            INSERT INTO exams.exam_questions
                (id,exam_id,sort_order,text,marks,answer_key,tenant_id,created_at,updated_at)
            VALUES (@first,@exam,1,'What is 1 + 1?',5,'2',@tenant,@now,@now),
                   (@second,@exam,2,'What is 2 + 2?',5,'4',@tenant,@now,@now)
            """, new
        {
            first = Guid.NewGuid(),
            second = Guid.NewGuid(),
            exam = examId,
            tenant = tenantId,
            now
        });

        await transaction.CommitAsync();
        return new ExamFixture(tenantId, groupId, examId, userId);
    }

    public async Task<PrintableExamFixture> SeedPrintableExamAsync()
    {
        var tenantId = Guid.NewGuid();
        var groupId = Guid.NewGuid();
        var examId = Guid.NewGuid();
        var studentId = Guid.NewGuid();
        var enrollmentId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;

        await using var connection = new NpgsqlConnection(AdminConnectionString);
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();

        await ExecuteAsync(connection, transaction, """
            INSERT INTO tenancy.tenants
                (id,name,slug,type,status,time_zone_id,academic_year_start_month,academic_year_start_day,created_at,updated_at)
            VALUES (@id,'Print Test',@slug,'PrivateTeacher','Active','Africa/Cairo',9,1,@now,@now)
            """, new { id = tenantId, slug = $"p{tenantId:N}"[..9], now });
        await ExecuteAsync(connection, transaction, """
            INSERT INTO academic.groups
                (id,name,monthly_fee,status,academic_year,created_by_user_id,tenant_id,created_at,updated_at)
            VALUES (@id,'Print Group',0,'Active','2026-2027',@user,@tenant,@now,@now)
            """, new { id = groupId, user = userId, tenant = tenantId, now });
        await ExecuteAsync(connection, transaction, """
            INSERT INTO academic.students
                (id,student_code,full_name,status,enrolled_at,tenant_id,created_at,updated_at)
            VALUES (@id,@code,'Printable Student','Active',CURRENT_DATE,@tenant,@now,@now)
            """, new { id = studentId, code = $"STU-{Guid.NewGuid():N}"[..12], tenant = tenantId, now });
        await ExecuteAsync(connection, transaction, """
            INSERT INTO academic.enrollments
                (id,student_id,group_id,enrolled_at,status,tenant_id,created_at,updated_at)
            VALUES (@id,@student,@group,CURRENT_DATE,'Active',@tenant,@now,@now)
            """, new { id = enrollmentId, student = studentId, group = groupId, tenant = tenantId, now });
        await ExecuteAsync(connection, transaction, """
            INSERT INTO exams.exams
                (id,group_id,title,instructions,total_marks,status,source,approved_at,
                 approved_by_user_id,created_by_user_id,tenant_id,created_at,updated_at)
            VALUES (@id,@group,'Printable Exam','Answer all questions',10,'Approved','Manual',@now,
                    @user,@user,@tenant,@now,@now)
            """, new { id = examId, group = groupId, user = userId, tenant = tenantId, now });
        await ExecuteAsync(connection, transaction, """
            INSERT INTO exams.exam_questions
                (id,exam_id,sort_order,text,marks,answer_key,tenant_id,created_at,updated_at)
            VALUES (@first,@exam,1,'What is 1 + 1?',5,'2',@tenant,@now,@now),
                   (@second,@exam,2,'What is 2 + 2?',5,'4',@tenant,@now,@now)
            """, new
        {
            first = Guid.NewGuid(),
            second = Guid.NewGuid(),
            exam = examId,
            tenant = tenantId,
            now
        });

        await transaction.CommitAsync();
        return new PrintableExamFixture(tenantId, groupId, examId, studentId, userId);
    }

    public async Task<T> ReadAsync<T>(string sql, object? parameters = null)
    {
        await using var connection = new NpgsqlConnection(AdminConnectionString);
        return await connection.ExecuteScalarAsync<T>(sql, parameters)
            ?? throw new InvalidOperationException("The query returned NULL.");
    }

    public async Task ExecuteAsync(string sql, object? parameters = null)
    {
        await using var connection = new NpgsqlConnection(AdminConnectionString);
        await connection.ExecuteAsync(sql, parameters);
    }

    public async Task<IReadOnlyList<T>> QueryAsync<T>(string sql, object? parameters = null)
    {
        await using var connection = new NpgsqlConnection(AdminConnectionString);
        var rows = await connection.QueryAsync<T>(sql, parameters);
        return rows.ToList();
    }

    public EduCoreDbContext CreateAppContext(TenantContext? tenantContext = null)
    {
        var options = new DbContextOptionsBuilder<EduCoreDbContext>()
            .UseNpgsql(AppConnectionString)
            .Options;
        return new EduCoreDbContext(options, tenantContext ?? new TenantContext(), Clock);
    }

    public async Task<WebhookProcessingResponse> RunWebhookAsync(
        PaymentFixture fixture, TestPaymentProvider provider, string eventId)
    {
        var context = new TenantContext();
        await using var db = CreateAppContext(context);
        var service = new FinanceService(db, context, new AuditWriter(db, Clock), new OutboxWriter(db, Clock),
            new EfUnitOfWork(db), provider, new NumberSequence(db, context), Clock);
        return await service.ProcessWebhookAsync("TestProvider", eventId, eventId, CancellationToken.None);
    }

    public async Task<PaymentResponse> ReversePaymentAsync(PaymentFixture fixture)
    {
        var context = new TenantContext();
        context.SetUser(Guid.NewGuid(), false);
        context.SetTenant(fixture.TenantId, 0, []);
        await using var db = CreateAppContext(context);
        await db.Database.OpenConnectionAsync();
        await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.current_tenant_id', {0}, false)", fixture.TenantId.ToString());
        var service = new FinanceService(db, context, new AuditWriter(db, Clock), new OutboxWriter(db, Clock),
            new EfUnitOfWork(db), new TestPaymentProvider(), new NumberSequence(db, context), Clock);
        var amount = await ReadAsync<decimal>("SELECT amount FROM finance.payments WHERE id=@id", new { id = fixture.PaymentId });
        return await service.ReversePaymentAsync(fixture.PaymentId,
            new ReversePaymentRequest("Refund", amount, "integration test reversal", null),
            $"test-reversal-{Guid.NewGuid():N}", CancellationToken.None);
    }

    private async Task ExecuteScriptAsync(string relativePath)
    {
        var path = Path.Combine(AppContext.BaseDirectory, relativePath.Replace('/', Path.DirectorySeparatorChar));
        var script = await File.ReadAllTextAsync(path);
        script = string.Join(Environment.NewLine, script.Split('\n').Where(line => !line.TrimStart().StartsWith("\\", StringComparison.Ordinal)));
        await ExecuteAsync(AdminConnectionString, script);
    }

    private static async Task ExecuteAsync(string connectionString, string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    private static async Task ExecuteAsync<T>(NpgsqlConnection connection, NpgsqlTransaction transaction, string sql, T parameters)
    {
        await connection.ExecuteAsync(sql, parameters, transaction);
    }
}

public sealed record PaymentFixture(Guid TenantId, Guid StudentId, Guid InvoiceId, Guid PaymentId, Guid AttemptId, string OrderId);
public sealed record InvoiceFixture(Guid TenantId, Guid StudentId, Guid InvoiceId);
public sealed record ExamFixture(Guid TenantId, Guid GroupId, Guid ExamId, Guid UserId);
public sealed record PrintableExamFixture(Guid TenantId, Guid GroupId, Guid ExamId, Guid StudentId, Guid UserId);

public sealed class TestPaymentProvider : IPaymentProvider
{
    private readonly Dictionary<string, PaymentWebhookResult> _events = new(StringComparer.Ordinal);
    private readonly Dictionary<string, ProviderPaymentStatus> _statuses = new(StringComparer.Ordinal);

    public string Name => "TestProvider";
    public bool IsConfigured => true;

    public void AddSuccess(string eventId, string orderId, decimal amount) =>
        _events[eventId] = new(true, Name, eventId, orderId, amount, "EGP", true, eventId);

    public void AddResult(string key, PaymentWebhookResult result) => _events[key] = result;

    public void AddPending(string eventId, string orderId, decimal amount) =>
        _events[eventId] = new(true, Name, eventId, orderId, amount, "EGP", false, eventId, Pending: true);

    public void AddRefund(string eventId, string orderId, decimal amount, decimal refundedAmount, bool voided = false) =>
        _events[eventId] = new(true, Name, eventId, orderId, amount, "EGP", false, eventId, false,
            voided ? PaymentEventKind.Void : PaymentEventKind.Refund, refundedAmount, voided);

    public void SetStatus(string orderId, string status, decimal amount) =>
        _statuses[orderId] = new(Name, orderId, status, amount, "EGP");

    public Task<PaymentWebhookResult> VerifyWebhookAsync(string rawBody, string? signature, CancellationToken cancellationToken) =>
        Task.FromResult(_events[rawBody]);

    public Task<PaymentCheckoutResult> CreateCheckoutAsync(PaymentCheckoutRequest request, CancellationToken cancellationToken) =>
        throw new NotSupportedException("Checkout is not exercised by these integration tests.");

    public Task<ProviderPaymentStatus> GetStatusAsync(string providerOrderId, CancellationToken cancellationToken) =>
        Task.FromResult(_statuses[providerOrderId]);
}
