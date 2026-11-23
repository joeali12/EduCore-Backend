using System.Text.Json;
using EduCore.Application.Common;
using EduCore.Contracts.Academic;
using EduCore.Contracts.Attendance;
using EduCore.Contracts.Exams;
using EduCore.Contracts.Finance;
using EduCore.Domain.Common;
using EduCore.Infrastructure.Authentication;
using EduCore.Infrastructure.Options;
using EduCore.Infrastructure.Persistence;
using EduCore.Infrastructure.Providers;
using EduCore.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace EduCore.Infrastructure.Tests;

/// <summary>
/// Synthetic teacher journey covering the main frontend workflows against
/// disposable PostgreSQL. Uses reserved .test emails and no live providers.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class FrontendTeacherWorkflowTests(PostgresFixture postgres) : IAsyncLifetime
{
    public Task InitializeAsync() => postgres.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Teacher_can_run_group_student_attendance_exam_print_report_and_cash_payment()
    {
        var tenantId = Guid.NewGuid();
        var ownerId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        await postgres.ExecuteAsync("""
            INSERT INTO tenancy.tenants
                (id,name,slug,type,status,time_zone_id,academic_year_start_month,academic_year_start_day,created_at,updated_at)
            VALUES (@id,'Frontend Teacher',@slug,'PrivateTeacher','Active','Africa/Cairo',9,1,@now,@now)
            """, new { id = tenantId, slug = $"f{tenantId:N}"[..9], now });
        await postgres.ExecuteAsync("""
            INSERT INTO identity.users
                (id,email,normalized_email,full_name,password_hash,status,email_confirmed,failed_login_count,created_at,updated_at)
            VALUES (@id,'teacher@educore.test','teacher@educore.test','Synthetic Teacher',@hash,'Active',true,0,@now,@now)
            """, new { id = ownerId, hash = new PasswordService().Hash("Frontend-Test-12"), now });
        await postgres.ExecuteAsync("""
            INSERT INTO tenancy.memberships
                (id,user_id,role,status,permissions_version,permissions,accepted_at,tenant_id,created_at,updated_at)
            VALUES (@id,@user,'Owner','Active',1,CAST(@permissions AS jsonb),@now,@tenant,@now,@now)
            """, new
        {
            id = Guid.NewGuid(),
            user = ownerId,
            permissions = JsonSerializer.Serialize(PermissionCatalog.ForRole(MembershipRole.Owner)),
            tenant = tenantId,
            now
        });
        var planId = Guid.Parse("10000000-0000-0000-0000-000000000001");
        await postgres.ExecuteAsync("""
            INSERT INTO subscriptions.plans
                (id,code,name,monthly_price,currency,ai_monthly_quota,max_students,max_staff,is_active,created_at,updated_at)
            VALUES (@id,'starter','Starter',0,'EGP',50,200,5,true,@now,@now)
            ON CONFLICT (id) DO NOTHING
            """, new { id = planId, now });
        await postgres.ExecuteAsync("""
            INSERT INTO subscriptions.tenant_subscriptions
                (id,plan_id,status,current_period_start,current_period_end,next_billing_date,tenant_id,created_at,updated_at)
            VALUES (@id,@plan,'Active',CURRENT_DATE,CURRENT_DATE + 30,CURRENT_DATE + 30,@tenant,@now,@now)
            """, new { id = Guid.NewGuid(), plan = planId, tenant = tenantId, now });

        var context = new TenantContext();
        context.SetUser(ownerId, false);
        context.SetTenant(tenantId, 1, PermissionCatalog.ForRole(MembershipRole.Owner));
        await using var db = postgres.CreateAppContext(context);
        await db.Database.OpenConnectionAsync();
        await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.current_tenant_id', {0}, false)", tenantId.ToString());
        await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.current_user_id', {0}, false)", ownerId.ToString());

        var audit = new AuditWriter(db, postgres.Clock);
        var outbox = new OutboxWriter(db, postgres.Clock);
        var unitOfWork = new EfUnitOfWork(db);
        var subscriptions = new SubscriptionService(db, context, audit, postgres.Clock);
        var sequences = new NumberSequence(db, context);

        var students = new StudentService(db, context, audit, unitOfWork, subscriptions, sequences, clock: postgres.Clock);
        var groups = new GroupService(db, context, audit, unitOfWork);
        var attendance = new AttendanceService(db, context, audit, unitOfWork);
        var exams = new ExamService(db, context, audit, outbox, new BackgroundJobQueue(db, postgres.Clock),
            unitOfWork, new AiQuotaService(db, subscriptions, context, postgres.Clock), new OpaqueTokenService(),
            Microsoft.Extensions.Options.Options.Create(new PlatformOptions { PublicApiBaseUrl = "http://localhost:5152" }), postgres.Clock);
        var finance = new FinanceService(db, context, audit, outbox, unitOfWork,
            new FakePaymentProvider(NullLogger<FakePaymentProvider>.Instance), sequences, postgres.Clock);
        var reports = new ReportingService(db, context, audit, postgres.Clock);

        var group = await groups.CreateAsync(
            new CreateGroupRequest("Synthetic Group", null, "Math", 200m, null, "2026-2027"),
            CancellationToken.None);
        var student = await students.CreateAsync(
            new CreateStudentRequest("Synthetic Student", null, "Guardian", "+201000000000",
                "guardian@educore.test", null, null, null),
            CancellationToken.None);
        await groups.EnrollAsync(group.Id, student.Id, CancellationToken.None);
        var session = await groups.CreateSessionAsync(group.Id,
            new CreateClassSessionRequest("Lesson 1", now, now.AddHours(1), null), CancellationToken.None);
        await attendance.UpsertAsync(new UpsertAttendanceRequest(session.Id,
            [new AttendanceEntry(student.Id, "Present", null)]), CancellationToken.None);

        var exam = await exams.CreateAsync(new CreateExamRequest(group.Id, "Synthetic Exam", "Answer all",
            [new ExamQuestionRequest("What is 2+2?", 5, "4")]), CancellationToken.None);
        await exams.ApproveAsync(exam.Id, CancellationToken.None);
        await exams.GradeAsync(exam.Id, new GradeExamRequest([new GradeEntry(student.Id, 5, null)]),
            CancellationToken.None);
        var print = await exams.CreatePrintAssignmentsAsync(exam.Id, CancellationToken.None);
        Assert.Single(print.Assignments);
        var resolved = await exams.ResolvePrintAsync(print.Assignments[0].QrToken, CancellationToken.None);
        Assert.Equal(student.FullName, resolved.StudentName);
        Assert.Equal("Synthetic Exam", resolved.ExamTitle);

        var invoice = await finance.CreateInvoiceAsync(new CreateInvoiceRequest(
            student.Id, group.Id, DateOnly.FromDateTime(now.UtcDateTime),
            DateOnly.FromDateTime(now.UtcDateTime.AddDays(7)),
            [new InvoiceLineRequest("Monthly dues", 1, 200m)], null), CancellationToken.None);
        var cash = await finance.CreatePaymentAsync(new CreatePaymentRequest(
            student.Id, 200m, "Cash", [new AllocationRequest(invoice.Id, 200m)], null),
            "frontend-cash-key", CancellationToken.None);
        Assert.Equal("Completed", cash.Status);

        var dashboard = await reports.GetDashboardAsync(CancellationToken.None);
        Assert.True(dashboard.ActiveStudents >= 1);
        Assert.True(dashboard.ActiveGroups >= 1);
        Assert.True(dashboard.CollectedThisMonth >= 200m);
    }
}
