using System.Text.Json;
using EduCore.Application.Abstractions;
using EduCore.Application.Abstractions.Providers;
using EduCore.Application.Abstractions.Services;
using EduCore.Application.Common;
using EduCore.Contracts.Common;
using EduCore.Contracts.Finance;
using EduCore.Contracts.Subscriptions;
using EduCore.Contracts.Tenancy;
using EduCore.Domain.Common;
using EduCore.Infrastructure.Authentication;
using EduCore.Infrastructure.BackgroundJobs;
using EduCore.Infrastructure.Options;
using EduCore.Infrastructure.Persistence;
using EduCore.Infrastructure.Services;
using EduCore.Api.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace EduCore.Infrastructure.Tests;

[Collection(PostgresCollection.Name)]
public sealed class Phase1RemediationTests(PostgresFixture postgres) : IAsyncLifetime
{
    public Task InitializeAsync() => postgres.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Concurrent_print_rotations_serialize_to_one_valid_token_batch()
    {
        var fixture = await postgres.SeedPrintableExamAsync();
        var first = await OpenTenantAsync(fixture.TenantId, fixture.UserId,
            [PermissionNames.ExamsRead, PermissionNames.ExamsWrite]);
        await using var firstDb = first.Db;
        var second = await OpenTenantAsync(fixture.TenantId, fixture.UserId,
            [PermissionNames.ExamsRead, PermissionNames.ExamsWrite]);
        await using var secondDb = second.Db;
        var firstService = CreateExamService(firstDb, first.Context);
        var secondService = CreateExamService(secondDb, second.Context);

        var tasks = new[]
        {
            firstService.CreatePrintAssignmentsAsync(fixture.ExamId, CancellationToken.None),
            secondService.CreatePrintAssignmentsAsync(fixture.ExamId, CancellationToken.None)
        };
        var results = await Task.WhenAll(tasks);

        var firstToken = Assert.Single(results[0].Assignments).QrToken;
        var secondToken = Assert.Single(results[1].Assignments).QrToken;
        Assert.NotEqual(firstToken, secondToken);

        var winners = 0;
        foreach (var token in new[] { firstToken, secondToken })
        {
            try
            {
                var resolved = await firstService.ResolvePrintAsync(token, CancellationToken.None);
                Assert.Equal("Printable Exam", resolved.ExamTitle);
                winners++;
            }
            catch (DomainException ex) when (ex.Code == "PRINT_TOKEN_INVALID")
            {
                // Expected for the superseded batch.
            }
        }

        Assert.Equal(1, winners);
        Assert.Equal(1L, await postgres.ReadAsync<long>("""
            SELECT count(DISTINCT print_batch_id)
            FROM exams.exam_print_assignments
            WHERE tenant_id=@tenant AND exam_id=@exam
            """, new { tenant = fixture.TenantId, exam = fixture.ExamId }));
    }

    [Fact]
    public async Task Concurrent_tenant_provisioning_with_the_same_slug_returns_one_success_and_one_conflict()
    {
        await SeedStarterPlanAsync();
        var platformUserId = await SeedPlatformUserAsync();
        var slug = $"slug{Guid.NewGuid():N}"[..12];

        var firstContext = new TenantContext();
        firstContext.SetUser(platformUserId, true);
        await using var firstDb = postgres.CreateAppContext(firstContext);
        await firstDb.Database.OpenConnectionAsync();
        await firstDb.Database.ExecuteSqlRawAsync("SELECT set_config('app.current_user_id', {0}, false)",
            platformUserId.ToString());

        var secondContext = new TenantContext();
        secondContext.SetUser(platformUserId, true);
        await using var secondDb = postgres.CreateAppContext(secondContext);
        await secondDb.Database.OpenConnectionAsync();
        await secondDb.Database.ExecuteSqlRawAsync("SELECT set_config('app.current_user_id', {0}, false)",
            platformUserId.ToString());

        var first = CreateProvisioningService(firstDb, firstContext);
        var second = CreateProvisioningService(secondDb, secondContext);
        var request = new CreateTenantRequest("Concurrent Tenant", slug, "PrivateTeacher",
            $"owner-{slug}@educore.test", "Owner Name");

        async Task<object> Attempt(ITenantProvisioningService service)
        {
            try
            {
                return await service.ProvisionAsync(request, platformUserId, exposeDevelopmentToken: true,
                    CancellationToken.None);
            }
            catch (DomainException ex)
            {
                return ex;
            }
        }

        var outcomes = await Task.WhenAll(Attempt(first), Attempt(second));
        Assert.Contains(outcomes, x => x is ProvisionTenantResponse);
        var conflict = Assert.Single(outcomes.OfType<DomainException>());
        Assert.Equal("TENANT_SLUG_EXISTS", conflict.Code);
        Assert.Equal(1L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM tenancy.tenants WHERE slug=@slug", new { slug }));
    }

    [Fact]
    public async Task Orphan_in_progress_idempotency_without_payment_expires_after_stale_window()
    {
        var invoice = await postgres.SeedInvoiceAsync(50m);
        var request = new CreatePaymentRequest(invoice.StudentId, 50m, "Cash",
            [new AllocationRequest(invoice.InvoiceId, 50m)], null);
        var requestHash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
                System.Text.Encoding.UTF8.GetBytes(JsonSerializer.Serialize(request,
                    new JsonSerializerOptions(JsonSerializerDefaults.Web)))))
            .ToLowerInvariant();
        const string key = "orphan-in-progress-key";
        var staleCreated = DateTimeOffset.UtcNow.AddMinutes(-5);
        await postgres.ExecuteAsync("""
            INSERT INTO platform.idempotency_records
                (id,key,endpoint,request_hash,status,created_at,expires_at,tenant_id)
            VALUES (@id,@key,'finance.payments.create',@hash,'InProgress',@created,@exp,@tenant)
            """, new
        {
            id = Guid.NewGuid(),
            key,
            hash = requestHash,
            created = staleCreated,
            exp = DateTimeOffset.UtcNow.AddDays(7),
            tenant = invoice.TenantId
        });

        var opened = await OpenTenantAsync(invoice.TenantId, Guid.NewGuid(), []);
        await using var db = opened.Db;
        var service = CreateFinanceService(db, opened.Context, new TestPaymentProvider());

        var expired = await Assert.ThrowsAsync<DomainException>(() =>
            service.CreatePaymentAsync(request, key, CancellationToken.None));
        Assert.Equal("IDEMPOTENCY_KEY_EXPIRED", expired.Code);

        var created = await service.CreatePaymentAsync(request, $"{key}-retry", CancellationToken.None);
        Assert.Equal("Completed", created.Status);
    }

    [Fact]
    public async Task Reconciliation_scheduler_abandons_old_placeholder_attempts_and_respects_backoff()
    {
        var fixture = await postgres.SeedPaymentAsync(10m, 10m);
        var staleAttemptId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        await postgres.ExecuteAsync("""
            INSERT INTO finance.payment_attempts
                (id,payment_id,provider,provider_order_id,amount,currency,status,tenant_id,created_at,updated_at)
            VALUES (@id,@payment,'TestProvider',@order,10,'EGP','Pending',@tenant,@created,@created)
            """, new
        {
            id = staleAttemptId,
            payment = fixture.PaymentId,
            order = $"pending:{Guid.NewGuid():N}",
            tenant = fixture.TenantId,
            created = now.AddHours(-30)
        });

        await using var db = postgres.CreateAppContext();
        var scheduler = new PaymentReconciliationScheduler(db, new TestPaymentProvider(), postgres.Clock);

        var first = await scheduler.SchedulePendingAsync(CancellationToken.None);
        Assert.Equal(1, first);
        Assert.Equal("Cancelled", await postgres.ReadAsync<string>(
            "SELECT status FROM finance.payment_attempts WHERE id=@id", new { id = staleAttemptId }));
        Assert.Equal(1L, await postgres.ReadAsync<long>("""
            SELECT count(*) FROM platform.background_jobs
            WHERE tenant_id=@tenant AND job_type='payment.attempt.reconcile'
            """, new { tenant = fixture.TenantId }));

        // Same quarter-hour slot: no second enqueue.
        Assert.Equal(0, await scheduler.SchedulePendingAsync(CancellationToken.None));

        await postgres.ExecuteAsync("""
            UPDATE platform.background_jobs
            SET status='Succeeded', completed_at=now(), created_at=now()
            WHERE tenant_id=@tenant AND job_type='payment.attempt.reconcile'
            """, new { tenant = fixture.TenantId });
        // Clear the slot idempotency key so only the backoff window should block.
        await postgres.ExecuteAsync("""
            UPDATE platform.background_jobs
            SET idempotency_key = idempotency_key || ':done'
            WHERE tenant_id=@tenant AND job_type='payment.attempt.reconcile'
            """, new { tenant = fixture.TenantId });

        // Backoff: a just-succeeded reconcile must not immediately re-queue.
        Assert.Equal(0, await scheduler.SchedulePendingAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Paid_amount_repair_restores_full_partial_and_post_reversal_status()
    {
        // Full payment drifted to zero / Issued → Paid + 100.
        var full = await postgres.SeedPaymentAsync(100m, 100m, PaymentStatus.Completed);
        await postgres.ExecuteAsync("""
            UPDATE finance.invoices SET paid_amount=0, status='Issued' WHERE id=@id
            """, new { id = full.InvoiceId });

        // Partial payment: 40 of 100.
        var partial = await postgres.SeedPaymentAsync(100m, 40m, PaymentStatus.Completed);
        await postgres.ExecuteAsync("""
            UPDATE finance.invoices SET paid_amount=0, status='Paid' WHERE id=@id
            """, new { id = partial.InvoiceId });

        // Full payment then reversal → net 0 / Issued.
        var reversed = await postgres.SeedPaymentAsync(100m, 100m, PaymentStatus.Completed);
        var openedForReversal = await OpenTenantAsync(reversed.TenantId, Guid.NewGuid(), []);
        await using (var reverseDb = openedForReversal.Db)
        {
            var finance = CreateFinanceService(reverseDb, openedForReversal.Context, new TestPaymentProvider());
            await finance.ReversePaymentAsync(reversed.PaymentId,
                new ReversePaymentRequest("Refund", 100m, "repair status reversal", null),
                $"repair-reversal-{Guid.NewGuid():N}", CancellationToken.None);
        }
        await postgres.ExecuteAsync("""
            UPDATE finance.invoices SET paid_amount=100, status='Paid' WHERE id=@id
            """, new { id = reversed.InvoiceId });

        await using var db = postgres.CreateAppContext();
        var scheduler = new InvoicePaidAmountRepairScheduler(db, postgres.Clock);
        Assert.True(await scheduler.ScheduleAsync(CancellationToken.None) >= 3);

        var context = new TenantContext();
        await using var workerDb = postgres.CreateAppContext(context);
        var workerFinance = new FinanceService(workerDb, context, new AuditWriter(workerDb, postgres.Clock),
            new OutboxWriter(workerDb, postgres.Clock), new EfUnitOfWork(workerDb), new TestPaymentProvider(),
            new NumberSequence(workerDb, context), postgres.Clock);
        var processor = new BackgroundJobProcessor(workerDb, context, new NoopAiProvider(), new NoopEmailProvider(),
            new NoopSmsProvider(), new NoopWhatsAppProvider(), new NoopObjectStorage(), new AllowedSubscriptionService(),
            new AuditWriter(workerDb, postgres.Clock), postgres.Clock, NullLogger<BackgroundJobProcessor>.Instance,
            finance: workerFinance);

        for (var i = 0; i < 3; i++)
        {
            Assert.True(await processor.ProcessNextAsync($"paid-amount-repair-worker-{i}", CancellationToken.None));
        }

        Assert.Equal(100m, await postgres.ReadAsync<decimal>(
            "SELECT paid_amount FROM finance.invoices WHERE id=@id", new { id = full.InvoiceId }));
        Assert.Equal("Paid", await postgres.ReadAsync<string>(
            "SELECT status FROM finance.invoices WHERE id=@id", new { id = full.InvoiceId }));

        Assert.Equal(40m, await postgres.ReadAsync<decimal>(
            "SELECT paid_amount FROM finance.invoices WHERE id=@id", new { id = partial.InvoiceId }));
        Assert.Equal("PartiallyPaid", await postgres.ReadAsync<string>(
            "SELECT status FROM finance.invoices WHERE id=@id", new { id = partial.InvoiceId }));

        Assert.Equal(0m, await postgres.ReadAsync<decimal>(
            "SELECT paid_amount FROM finance.invoices WHERE id=@id", new { id = reversed.InvoiceId }));
        Assert.Equal("Issued", await postgres.ReadAsync<string>(
            "SELECT status FROM finance.invoices WHERE id=@id", new { id = reversed.InvoiceId }));
    }

    [Fact]
    public async Task Database_readiness_requires_migration_ids_and_forced_rls_on_all_tenant_tables()
    {
        await using var db = postgres.CreateAppContext();
        var check = new DatabaseHealthCheck(db);
        var healthy = await check.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);
        Assert.True(healthy.Status == HealthStatus.Healthy, healthy.Description + " " + healthy.Exception);
        Assert.Contains("forced RLS on all tenant_id tables", healthy.Description, StringComparison.OrdinalIgnoreCase);

        var expected = db.Database.GetMigrations().OrderBy(x => x, StringComparer.Ordinal).ToArray();
        var applied = await postgres.QueryAsync<string>("""
            SELECT "MigrationId" FROM platform.__ef_migrations_history ORDER BY "MigrationId"
            """);
        Assert.Equal(expected, applied);

        await postgres.ExecuteAsync("ALTER TABLE finance.payments NO FORCE ROW LEVEL SECURITY");
        try
        {
            var unhealthyPayments = await check.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);
            Assert.Equal(HealthStatus.Unhealthy, unhealthyPayments.Status);
            Assert.Contains("finance.payments", unhealthyPayments.Description, StringComparison.Ordinal);
        }
        finally
        {
            await postgres.ExecuteAsync("ALTER TABLE finance.payments FORCE ROW LEVEL SECURITY");
        }

        // Prove the check is not payments-only: a different tenant_id table
        // without FORCE RLS must also fail readiness (Codex P2 regression).
        await postgres.ExecuteAsync("ALTER TABLE finance.invoices NO FORCE ROW LEVEL SECURITY");
        try
        {
            var unhealthyInvoices = await check.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);
            Assert.Equal(HealthStatus.Unhealthy, unhealthyInvoices.Status);
            Assert.Contains("finance.invoices", unhealthyInvoices.Description, StringComparison.Ordinal);
            Assert.DoesNotContain("finance.payments", unhealthyInvoices.Description, StringComparison.Ordinal);
        }
        finally
        {
            await postgres.ExecuteAsync("ALTER TABLE finance.invoices FORCE ROW LEVEL SECURITY");
        }
    }

    private async Task SeedStarterPlanAsync()
    {
        var planId = Guid.Parse("10000000-0000-0000-0000-000000000001");
        await postgres.ExecuteAsync("""
            INSERT INTO subscriptions.plans
                (id,code,name,monthly_price,currency,ai_monthly_quota,max_students,max_staff,is_active,created_at,updated_at)
            VALUES (@id,'starter','Starter',0,'EGP',50,200,5,true,now(),now())
            ON CONFLICT (id) DO NOTHING
            """, new { id = planId });
    }

    private async Task<Guid> SeedPlatformUserAsync()
    {
        var userId = Guid.NewGuid();
        await postgres.ExecuteAsync("""
            INSERT INTO identity.users
                (id,email,normalized_email,full_name,status,email_confirmed,failed_login_count,created_at,updated_at)
            VALUES (@id,@email,@email,'Platform Operator','Active',true,0,now(),now())
            """, new { id = userId, email = $"platform-{userId:N}@educore.test" });
        return userId;
    }

    private async Task<(EduCoreDbContext Db, TenantContext Context)> OpenTenantAsync(
        Guid tenantId, Guid userId, IReadOnlyCollection<string> permissions)
    {
        var context = new TenantContext();
        context.SetUser(userId, false);
        context.SetTenant(tenantId, 1, permissions);
        var db = postgres.CreateAppContext(context);
        await db.Database.OpenConnectionAsync();
        await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.current_tenant_id', {0}, false)",
            tenantId.ToString());
        await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.current_user_id', {0}, false)",
            userId.ToString());
        return (db, context);
    }

    private ExamService CreateExamService(EduCoreDbContext db, TenantContext context) =>
        new(db, context, new AuditWriter(db, postgres.Clock), new OutboxWriter(db, postgres.Clock),
            new BackgroundJobQueue(db, postgres.Clock), new EfUnitOfWork(db),
            new AiQuotaService(db, new AllowedSubscriptionService(), context, postgres.Clock),
            new OpaqueTokenService(),
            Microsoft.Extensions.Options.Options.Create(new PlatformOptions { PublicApiBaseUrl = "https://api.test" }),
            postgres.Clock);

    private FinanceService CreateFinanceService(EduCoreDbContext db, TenantContext context, IPaymentProvider provider) =>
        new(db, context, new AuditWriter(db, postgres.Clock), new OutboxWriter(db, postgres.Clock),
            new EfUnitOfWork(db), provider, new NumberSequence(db, context), postgres.Clock);

    private TenantProvisioningService CreateProvisioningService(EduCoreDbContext db, TenantContext context) =>
        new(db, postgres.Clock, new OpaqueTokenService(), new NoopEmailProvider(),
            new AuditWriter(db, postgres.Clock), context,
            Microsoft.Extensions.Options.Options.Create(new AuthOptions()),
            Microsoft.Extensions.Options.Options.Create(new PlatformOptions { ExposeInvitationTokens = true }),
            NullLogger<TenantProvisioningService>.Instance);

    private sealed class NoopEmailProvider : IEmailProvider
    {
        public string Name => "noop-email";
        public bool IsConfigured => true;
        public Task<ProviderSendResult> SendAsync(string to, string subject, string htmlBody, string? textBody,
            CancellationToken cancellationToken) =>
            Task.FromResult(new ProviderSendResult(true, true, "noop", null));
    }

    private sealed class NoopAiProvider : IAiProvider
    {
        public string Name => "noop-ai";
        public bool IsConfigured => false;
        public Task<AiExamResult> GenerateExamAsync(AiExamRequest request, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
        public Task<AiAskResult> AskAsync(AiAskRequest request, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    private sealed class NoopSmsProvider : ISmsProvider
    {
        public string Name => "noop-sms";
        public bool IsConfigured => false;
        public Task<ProviderSendResult> SendAsync(string to, string body, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    private sealed class NoopWhatsAppProvider : IWhatsAppProvider
    {
        public string Name => "noop-whatsapp";
        public bool IsConfigured => false;
        public Task<ProviderSendResult> SendAsync(string to, string template,
            IReadOnlyDictionary<string, string> parameters, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    private sealed class NoopObjectStorage : IObjectStorage
    {
        public string Name => "noop-storage";
        public bool IsConfigured => false;
        public Task<ObjectUploadTicket> CreateUploadUrlAsync(string objectKey, string contentType, TimeSpan lifetime,
            CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<string> CreateDownloadUrlAsync(string objectKey, TimeSpan lifetime,
            CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<ObjectMetadata?> GetMetadataAsync(string objectKey, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
        public Task<ObjectMetadata> PutObjectAsync(string objectKey, string contentType, Stream content,
            CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task DeleteAsync(string objectKey, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    private sealed class AllowedSubscriptionService : ISubscriptionService
    {
        public Task EnsureNewPaidOperationAllowedAsync(CancellationToken cancellationToken) => Task.CompletedTask;
        public Task EnsureStudentCapacityAsync(int additionalStudents, CancellationToken cancellationToken) => Task.CompletedTask;
        public Task EnsureStaffCapacityAsync(CancellationToken cancellationToken) => Task.CompletedTask;
        public Task<IReadOnlyList<PlanResponse>> ListPlansAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<PlanResponse>>([]);
        public Task<SubscriptionResponse?> GetAsync(CancellationToken cancellationToken) =>
            Task.FromResult<SubscriptionResponse?>(null);
        public Task<SubscriptionResponse> ChangeForTenantAsync(Guid tenantId, ChangeSubscriptionRequest request,
            Guid actorUserId, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<SubscriptionResponse> EvaluateCurrentTenantAsync(CancellationToken cancellationToken) =>
            throw new NotImplementedException();
    }
}
