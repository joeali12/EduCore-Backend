using System.Text.Json;
using Dapper;
using EduCore.Application.Abstractions.Providers;
using EduCore.Application.Abstractions.Services;
using EduCore.Contracts.Learning;
using EduCore.Contracts.Platform;
using EduCore.Contracts.Subscriptions;
using EduCore.Domain.Common;
using EduCore.Infrastructure;
using EduCore.Infrastructure.Authentication;
using EduCore.Infrastructure.BackgroundJobs;
using EduCore.Infrastructure.Options;
using EduCore.Infrastructure.Persistence;
using EduCore.Infrastructure.Providers;
using EduCore.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Npgsql;
using Xunit;

namespace EduCore.Infrastructure.Tests;

[Collection(PostgresCollection.Name)]
public sealed class FinanceAndTenantIsolationTests(PostgresFixture postgres) : IAsyncLifetime
{
    public Task InitializeAsync() => postgres.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public void Sandbox_provider_uses_only_an_explicit_local_S3_compatible_endpoint()
    {
        static ServiceProvider BuildProvider(bool localStorage) => new ServiceCollection()
            .AddEduCoreInfrastructure(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Platform:ConnectionString"] = "Host=localhost;Database=educore;Username=educore_app;Password=local-test",
                ["Providers:Mode"] = "Sandbox",
                ["Providers:S3:Bucket"] = localStorage ? "educore-private" : null,
                ["Providers:S3:ServiceUrl"] = localStorage ? "http://localhost:9000" : null,
                ["Providers:S3:ForcePathStyle"] = localStorage ? "true" : null
            }).Build()).BuildServiceProvider(new ServiceProviderOptions
            {
                ValidateOnBuild = true,
                ValidateScopes = true
            });

        using (var localServices = BuildProvider(localStorage: true))
        {
            var storage = localServices.GetRequiredService<IObjectStorage>();
            Assert.IsType<S3ObjectStorage>(storage);
            Assert.True(storage.IsConfigured);
        }

        using (var noEndpointServices = BuildProvider(localStorage: false))
        {
            Assert.IsType<DisabledObjectStorage>(noEndpointServices.GetRequiredService<IObjectStorage>());
        }
    }

    [Fact]
    public async Task Payment_report_export_is_tenant_scoped_and_audited()
    {
        var fixture = await postgres.SeedPaymentAsync(10m, 10m);
        var context = new TenantContext();
        context.SetUser(Guid.NewGuid(), false);
        context.SetTenant(fixture.TenantId, 0, []);
        await using var db = postgres.CreateAppContext(context);
        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.current_tenant_id', {0}, true)", fixture.TenantId.ToString());
        var service = new ReportingService(db, context, new AuditWriter(db, postgres.Clock), postgres.Clock);

        var export = await service.ExportPaymentsAsync(postgres.Clock.TodayUtc, postgres.Clock.TodayUtc, CancellationToken.None);

        Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", export.ContentType);
        Assert.NotEmpty(export.Content);
        Assert.Equal(1, await db.AuditLogs.CountAsync(x =>
            x.TenantId == fixture.TenantId && x.Action == "report.payments.exported"));
        await transaction.CommitAsync();
    }

    [Fact]
    public async Task Export_polling_is_bound_to_the_expected_family_and_audits_the_correct_entity_type()
    {
        var fixture = await postgres.SeedPaymentAsync(10m, 10m);
        var context = new TenantContext();
        var userId = Guid.NewGuid();
        context.SetUser(userId, false);
        context.SetTenant(fixture.TenantId, 0, []);
        await using var db = postgres.CreateAppContext(context);
        await db.Database.OpenConnectionAsync();
        await db.Database.ExecuteSqlRawAsync(
            "SELECT set_config('app.current_tenant_id', {0}, false)", fixture.TenantId.ToString());
        var storage = new NoopObjectStorage(configured: true);
        var service = new ReportingService(db, context, new AuditWriter(db, postgres.Clock), postgres.Clock,
            storage);
        var jobId = Guid.NewGuid();
        var payload = JsonSerializer.Serialize(new
        {
            from = postgres.Clock.TodayUtc,
            to = postgres.Clock.TodayUtc,
            objectKey = $"tenants/{fixture.TenantId:N}/exports/{jobId:N}/students.xlsx",
            fileName = "students.xlsx",
            expiresAt = postgres.Clock.UtcNow.AddHours(1)
        });
        await db.Database.ExecuteSqlRawAsync("""
            INSERT INTO platform.background_jobs
                (id,tenant_id,job_type,payload_json,status,attempts,max_attempts,scheduled_at,next_attempt_at,created_at)
            VALUES ({0},{1},'academic.students.export',CAST({2} AS jsonb),'Succeeded',0,5,now(),now(),now())
            """, jobId, fixture.TenantId, payload);

        var wrongFamily = await Assert.ThrowsAsync<DomainException>(() =>
            service.GetExportAsync(jobId, CancellationToken.None, "report.payments.export"));
        Assert.Equal("EXPORT_NOT_FOUND", wrongFamily.Code);

        var ready = await service.GetExportAsync(jobId, CancellationToken.None, "academic.students.export");
        Assert.Equal("Succeeded", ready.Status);
        Assert.False(string.IsNullOrWhiteSpace(ready.DownloadUrl));
        Assert.Equal("StudentExport", await postgres.ReadAsync<string>(
            """
            SELECT entity_type FROM platform.audit_logs
            WHERE tenant_id=@tenant AND entity_id=@id AND action='report.export.download_ticket.created'
            """, new { tenant = fixture.TenantId, id = jobId }));
        await db.Database.CloseConnectionAsync();
    }

    [Fact]
    public async Task Outbox_publisher_dead_letters_events_that_exhausted_their_attempts()
    {
        var fixture = await postgres.SeedPaymentAsync(10m, 10m);
        var eventId = Guid.NewGuid();
        await postgres.ExecuteAsync("""
            INSERT INTO platform.outbox_events
                (id,tenant_id,event_type,aggregate_type,aggregate_id,payload_json,occurred_at,attempts,status,last_error)
            VALUES (@id,@tenant,'PaymentCompleted','Payment',@aggregate,'{}'::jsonb,now(),5,'Failed','provider unavailable')
            """, new { id = eventId, tenant = fixture.TenantId, aggregate = fixture.PaymentId });

        var context = new TenantContext();
        await using var db = postgres.CreateAppContext(context);
        var publisher = new OutboxPublisher(db, new FailingOutboxTransport(),
            NullLogger<OutboxPublisher>.Instance);
        await publisher.PublishPendingAsync(CancellationToken.None);

        Assert.Equal("DeadLettered", await postgres.ReadAsync<string>(
            "SELECT status FROM platform.outbox_events WHERE id=@id", new { id = eventId }));
    }

    [Fact]
    public async Task Payment_report_export_is_queued_with_tenant_scope_and_expiry_cleanup()
    {
        var fixture = await postgres.SeedPaymentAsync(10m, 10m);
        var context = new TenantContext();
        var userId = Guid.NewGuid();
        context.SetUser(userId, false);
        context.SetTenant(fixture.TenantId, 0, []);
        await using var db = postgres.CreateAppContext(context);
        await db.Database.OpenConnectionAsync();
        await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.current_tenant_id', {0}, false)", fixture.TenantId.ToString());
        var storage = new NoopObjectStorage(configured: true);
        var audit = new AuditWriter(db, postgres.Clock);
        var service = new ReportingService(db, context, audit, postgres.Clock, storage);
        var students = new StudentService(db, context, audit, new EfUnitOfWork(db), new AllowedSubscriptionService(),
            new NumberSequence(db, context), storage, postgres.Clock);

        var export = await service.QueuePaymentExportAsync(postgres.Clock.TodayUtc, postgres.Clock.TodayUtc, CancellationToken.None);

        Assert.Equal("Queued", export.Status);
        Assert.Null(export.DownloadUrl);
        Assert.True(export.ExpiresAt > postgres.Clock.UtcNow);
        Assert.Equal(1, await db.BackgroundJobs.CountAsync(x => x.Id == export.Id && x.TenantId == fixture.TenantId && x.JobType == "report.payments.export"));
        Assert.Equal(1, await db.BackgroundJobs.CountAsync(x => x.TenantId == fixture.TenantId && x.JobType == "report.export.delete"));
        Assert.Equal(1, await db.AuditLogs.CountAsync(x => x.TenantId == fixture.TenantId && x.ActorUserId == userId && x.Action == "report.payments.export_queued"));
        var studentExport = await students.QueueExportAsync(CancellationToken.None);
        Assert.Equal("Queued", studentExport.Status);
        Assert.Equal(1, await db.BackgroundJobs.CountAsync(x => x.Id == studentExport.Id && x.TenantId == fixture.TenantId && x.JobType == "academic.students.export"));
        await db.Database.ExecuteSqlRawAsync("""
            UPDATE platform.background_jobs
            SET scheduled_at = now() - interval '1 day', next_attempt_at = now() - interval '1 day'
            WHERE tenant_id = {0} AND job_type = 'report.export.delete'
              AND payload_json ->> 'exportJobId' = {1}
            """, fixture.TenantId, studentExport.Id.ToString());

        var processor = new BackgroundJobProcessor(db, context, new NoopAiProvider(), new NoopEmailProvider(),
            new NoopSmsProvider(), new NoopWhatsAppProvider(), storage, new AllowedSubscriptionService(), audit,
            postgres.Clock, NullLogger<BackgroundJobProcessor>.Instance, reporting: service, students: students);
        Assert.True(await processor.ProcessNextAsync("test-export-worker", CancellationToken.None));
        Assert.Empty(storage.StoredObjects);
        Assert.Equal("Queued", await postgres.ReadAsync<string>("""
            SELECT status FROM platform.background_jobs
            WHERE tenant_id=@tenant AND job_type='report.export.delete'
              AND payload_json ->> 'exportJobId'=@exportId
            """, new { tenant = fixture.TenantId, exportId = studentExport.Id.ToString() }));
        Assert.True(await processor.ProcessNextAsync("test-export-worker", CancellationToken.None));
        Assert.Equal("Succeeded", await postgres.ReadAsync<string>("SELECT status FROM platform.background_jobs WHERE id=@id", new { id = export.Id }));
        Assert.True(await processor.ProcessNextAsync("test-export-worker", CancellationToken.None));
        Assert.Equal("Succeeded", await postgres.ReadAsync<string>("SELECT status FROM platform.background_jobs WHERE id=@id", new { id = studentExport.Id }));
        Assert.Equal(2, storage.StoredObjects.Count);

        context.SetUser(userId, false);
        context.SetTenant(fixture.TenantId, 0, []);
        var ready = await service.GetExportAsync(export.Id, CancellationToken.None);
        Assert.Equal("Succeeded", ready.Status);
        Assert.NotNull(ready.DownloadUrl);
        var studentReady = await service.GetExportAsync(studentExport.Id, CancellationToken.None);
        Assert.Equal("Succeeded", studentReady.Status);
        Assert.NotNull(studentReady.DownloadUrl);
        Assert.Equal(2, await db.AuditLogs.CountAsync(x => x.TenantId == fixture.TenantId && x.Action == "report.export.download_ticket.created"));
        await db.Database.CloseConnectionAsync();
    }

    [Fact]
    public async Task Payment_reconciliation_scheduler_enqueues_each_pending_attempt_once_per_quarter_hour()
    {
        var fixture = await postgres.SeedPaymentAsync(10m, 10m);
        await using var db = postgres.CreateAppContext();
        var scheduler = new PaymentReconciliationScheduler(db, new TestPaymentProvider(), postgres.Clock);

        var first = await scheduler.SchedulePendingAsync(CancellationToken.None);
        var second = await scheduler.SchedulePendingAsync(CancellationToken.None);

        Assert.Equal(1, first);
        Assert.Equal(0, second);
        Assert.Equal(1, await postgres.ReadAsync<long>("SELECT count(*) FROM platform.background_jobs WHERE tenant_id=@tenant AND job_type='payment.attempt.reconcile'", new { tenant = fixture.TenantId }));
        Assert.Equal(fixture.TenantId, await postgres.ReadAsync<Guid>("SELECT tenant_id FROM platform.background_jobs WHERE tenant_id=@tenant AND job_type='payment.attempt.reconcile'", new { tenant = fixture.TenantId }));

        var provider = new TestPaymentProvider();
        provider.SetStatus(fixture.OrderId, "pending", 10m);
        var context = new TenantContext();
        await using var workerDb = postgres.CreateAppContext(context);
        var audit = new AuditWriter(workerDb, postgres.Clock);
        var finance = new FinanceService(workerDb, context, audit, new OutboxWriter(workerDb, postgres.Clock),
            new EfUnitOfWork(workerDb), provider, new NumberSequence(workerDb, context), postgres.Clock);
        var processor = new BackgroundJobProcessor(workerDb, context, new NoopAiProvider(), new NoopEmailProvider(),
            new NoopSmsProvider(), new NoopWhatsAppProvider(), new NoopObjectStorage(), new AllowedSubscriptionService(),
            audit, postgres.Clock, NullLogger<BackgroundJobProcessor>.Instance, finance: finance);
        Assert.True(await processor.ProcessNextAsync("test-reconcile-worker", CancellationToken.None));
        Assert.Equal("Succeeded", await postgres.ReadAsync<string>("SELECT status FROM platform.background_jobs WHERE tenant_id=@tenant AND job_type='payment.attempt.reconcile'", new { tenant = fixture.TenantId }));
        Assert.Equal("Pending", await postgres.ReadAsync<string>("SELECT status FROM finance.payments WHERE id=@id", new { id = fixture.PaymentId }));
        Assert.Equal(1L, await postgres.ReadAsync<long>("SELECT count(*) FROM finance.reconciliation_records WHERE tenant_id=@tenant AND payment_attempt_id=@attempt AND status='Pending'", new { tenant = fixture.TenantId, attempt = fixture.AttemptId }));
    }

    [Fact]
    public async Task Operational_cleanup_removes_only_records_past_the_approved_30_day_window()
    {
        var tenant = await postgres.SeedPaymentAsync(10m, 10m);
        var userId = Guid.NewGuid();
        var oldSessionId = Guid.NewGuid();
        var currentSessionId = Guid.NewGuid();
        var oldOutboxId = Guid.NewGuid();
        var currentOutboxId = Guid.NewGuid();
        var oldJobId = Guid.NewGuid();
        var oldIdempotencyId = Guid.NewGuid();
        var currentIdempotencyId = Guid.NewGuid();
        await postgres.ExecuteAsync("""
            INSERT INTO identity.users
                (id,email,normalized_email,full_name,status,email_confirmed,failed_login_count,created_at,updated_at)
            VALUES (@user,'cleanup@example.invalid','CLEANUP@EXAMPLE.INVALID','Cleanup Test','Active',true,0,now(),now());
            INSERT INTO identity.sessions
                (id,user_id,token_hash,permissions_version,last_seen_at,expires_at,idle_expires_at,created_at,updated_at)
            VALUES (@oldSession,@user,'old-cleanup-hash',0,now()-interval '40 days',now()-interval '40 days',now()-interval '40 days',now()-interval '40 days',now()-interval '40 days'),
                   (@currentSession,@user,'current-cleanup-hash',0,now(),now()+interval '10 days',now()+interval '10 days',now(),now());
            INSERT INTO platform.outbox_events
                (id,event_type,aggregate_type,aggregate_id,payload_json,occurred_at,published_at,attempts,status)
            VALUES (@oldOutbox,'Old','Test',@oldOutbox,'{}',now()-interval '40 days',now()-interval '40 days',1,'Published'),
                   (@currentOutbox,'Current','Test',@currentOutbox,'{}',now(),now(),1,'Published');
            INSERT INTO platform.background_jobs
                (id,job_type,payload_json,status,attempts,max_attempts,scheduled_at,created_at,completed_at)
            VALUES (@oldJob,'test.completed','{}','Succeeded',1,5,now()-interval '40 days',now()-interval '40 days',now()-interval '40 days');

            INSERT INTO platform.idempotency_records
                (id,tenant_id,key,endpoint,request_hash,status,created_at,expires_at)
            VALUES (@oldIdempotency,@tenant,'old-cleanup-key','test','hash','Completed',now()-interval '8 days',now()-interval '1 day'),
                   (@currentIdempotency,@tenant,'current-cleanup-key','test','hash','Completed',now(),now()+interval '6 days');
            """, new
        {
            user = userId,
            oldSession = oldSessionId,
            currentSession = currentSessionId,
            oldOutbox = oldOutboxId,
            currentOutbox = currentOutboxId,
            oldJob = oldJobId,
            oldIdempotency = oldIdempotencyId,
            currentIdempotency = currentIdempotencyId,
            tenant = tenant.TenantId
        });

        await using var db = postgres.CreateAppContext();
        var scheduler = new OperationalCleanupScheduler(db, postgres.Clock);
        Assert.True(await scheduler.ScheduleDailyAsync(CancellationToken.None));
        Assert.False(await scheduler.ScheduleDailyAsync(CancellationToken.None));
        var cleanupJobId = await postgres.ReadAsync<Guid>("SELECT id FROM platform.background_jobs WHERE idempotency_key LIKE 'platform-retention:%' ORDER BY created_at DESC LIMIT 1");

        var processor = new BackgroundJobProcessor(db, new TenantContext(), new NoopAiProvider(), new NoopEmailProvider(),
            new NoopSmsProvider(), new NoopWhatsAppProvider(), new NoopObjectStorage(), new AllowedSubscriptionService(),
            new AuditWriter(db, postgres.Clock), postgres.Clock, NullLogger<BackgroundJobProcessor>.Instance);

        Assert.True(await processor.ProcessNextAsync("test-cleanup-worker", CancellationToken.None));
        var cleanupStatus = await postgres.ReadAsync<string>("SELECT status FROM platform.background_jobs WHERE id=@id", new { id = cleanupJobId });
        Assert.Equal("Succeeded", cleanupStatus);

        Assert.Equal(0L, await postgres.ReadAsync<long>("SELECT count(*) FROM identity.sessions WHERE id=@id", new { id = oldSessionId }));
        Assert.Equal(1L, await postgres.ReadAsync<long>("SELECT count(*) FROM identity.sessions WHERE id=@id", new { id = currentSessionId }));
        Assert.Equal(0L, await postgres.ReadAsync<long>("SELECT count(*) FROM platform.outbox_events WHERE id=@id", new { id = oldOutboxId }));
        Assert.Equal(1L, await postgres.ReadAsync<long>("SELECT count(*) FROM platform.outbox_events WHERE id=@id", new { id = currentOutboxId }));
        Assert.Equal(0L, await postgres.ReadAsync<long>("SELECT count(*) FROM platform.background_jobs WHERE id=@id", new { id = oldJobId }));
        Assert.Equal(0L, await postgres.ReadAsync<long>("SELECT count(*) FROM platform.idempotency_records WHERE id=@id", new { id = oldIdempotencyId }));
        Assert.Equal(1L, await postgres.ReadAsync<long>("SELECT count(*) FROM platform.idempotency_records WHERE id=@id", new { id = currentIdempotencyId }));
    }

    [Fact]
    public async Task Student_notifications_require_recorded_consent_and_worker_rechecks_before_delivery()
    {
        var fixture = await postgres.SeedPaymentAsync(10m, 10m);
        const string guardianPhone = "+201000000123";
        await postgres.ExecuteAsync("UPDATE academic.students SET guardian_phone=@phone WHERE id=@id",
            new { phone = guardianPhone, id = fixture.StudentId });

        var context = new TenantContext();
        var userId = Guid.NewGuid();
        context.SetUser(userId, false);
        context.SetTenant(fixture.TenantId, 0, []);
        await using var db = postgres.CreateAppContext(context);
        await db.Database.OpenConnectionAsync();
        await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.current_tenant_id', {0}, false)", fixture.TenantId.ToString());
        var audit = new AuditWriter(db, postgres.Clock);
        var subscriptions = new AllowedSubscriptionService();
        var notifications = new NotificationService(db, context, audit, new BackgroundJobQueue(db, postgres.Clock),
            new EfUnitOfWork(db), subscriptions, postgres.Clock);

        await Assert.ThrowsAsync<DomainException>(() => notifications.QueueAsync(
            new QueueNotificationRequest("Sms", guardianPhone, "absence", "Absence", "Your student was absent", fixture.StudentId),
            CancellationToken.None));

        await notifications.SetPreferenceAsync(fixture.StudentId,
            new SetCommunicationPreferenceRequest("Sms", true), CancellationToken.None);
        var notificationId = await notifications.QueueAsync(
            new QueueNotificationRequest("Sms", guardianPhone, "absence", "Absence", "Your student was absent", fixture.StudentId),
            CancellationToken.None);
        await notifications.SetPreferenceAsync(fixture.StudentId,
            new SetCommunicationPreferenceRequest("Sms", false), CancellationToken.None);

        var processor = new BackgroundJobProcessor(db, context, new NoopAiProvider(), new NoopEmailProvider(),
            new NoopSmsProvider(), new NoopWhatsAppProvider(), new NoopObjectStorage(), subscriptions, audit,
            postgres.Clock, NullLogger<BackgroundJobProcessor>.Instance);
        Assert.True(await processor.ProcessNextAsync("test-worker", CancellationToken.None));

        Assert.Equal("Failed", await postgres.ReadAsync<string>("SELECT status FROM notifications.notifications WHERE id=@id", new { id = notificationId }));
        Assert.Contains("consent", await postgres.ReadAsync<string>("SELECT error FROM notifications.notifications WHERE id=@id", new { id = notificationId }),
            StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0L, await postgres.ReadAsync<long>("SELECT count(*) FROM notifications.notifications WHERE id=@id AND provider_message_id IS NOT NULL", new { id = notificationId }));
    }

    [Fact]
    public void Academic_year_retention_expires_after_the_configured_calendar_months()
    {
        Assert.False(RetentionSchedule.IsEligible(
            new DateOnly(2026, 8, 31), new DateOnly(2026, 10, 31), 9, 1, 2));
        Assert.True(RetentionSchedule.IsEligible(
            new DateOnly(2026, 8, 31), new DateOnly(2026, 11, 1), 9, 1, 2));
    }

    [Fact]
    public void Academic_year_retention_uses_the_year_of_last_activity_and_supports_leap_start_dates()
    {
        Assert.True(RetentionSchedule.IsEligible(
            new DateOnly(2025, 8, 31), new DateOnly(2026, 10, 28), 9, 1, 2));
        Assert.False(RetentionSchedule.IsEligible(
            new DateOnly(2026, 9, 1), new DateOnly(2026, 10, 28), 9, 1, 2));
        Assert.False(RetentionSchedule.IsEligible(
            new DateOnly(2023, 2, 28), new DateOnly(2023, 3, 1), 2, 29, 2));
    }

    [Fact]
    public async Task Student_retention_dry_run_uses_each_tenants_academic_year_boundary()
    {
        var expired = await postgres.SeedPaymentAsync(10m, 10m);
        var current = await postgres.SeedPaymentAsync(10m, 10m);
        var tenantToday = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(
            postgres.Clock.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("Africa/Cairo")).DateTime);
        var currentAcademicStart = new DateOnly(tenantToday.Year, 9, 1);
        if (tenantToday < currentAcademicStart)
        {
            currentAcademicStart = currentAcademicStart.AddYears(-1);
        }
        var expiredActivityDate = currentAcademicStart.AddYears(-1).AddDays(-1);
        var currentActivityDate = currentAcademicStart;
        await postgres.ExecuteAsync("UPDATE academic.students SET status='Archived', updated_at=@at WHERE id=@id",
            new { at = new DateTimeOffset(expiredActivityDate.ToDateTime(new TimeOnly(12, 0)), TimeSpan.Zero), id = expired.StudentId });
        await postgres.ExecuteAsync("UPDATE academic.students SET status='Archived', updated_at=@at WHERE id=@id",
            new { at = new DateTimeOffset(currentActivityDate.ToDateTime(new TimeOnly(12, 0)), TimeSpan.Zero), id = current.StudentId });

        var context = new TenantContext();
        context.SetUser(Guid.NewGuid(), true);
        await using var db = postgres.CreateAppContext(context);
        var service = new RetentionService(db, context, new AuditWriter(db, postgres.Clock), new BackgroundJobQueue(db, postgres.Clock), new EfUnitOfWork(db), new NoopObjectStorage(),
            Microsoft.Extensions.Options.Options.Create(new RetentionOptions()), postgres.Clock);

        var run = await service.RunAsync(new RetentionRunRequest(expired.TenantId, "students", true), CancellationToken.None);

        Assert.Equal("Completed", run.Status);
        Assert.Equal(1, run.AffectedCount);
        Assert.Equal(0L, await ReadAsync<long>(
            "SELECT count(*) FROM academic.students WHERE id=@id AND anonymized_at IS NOT NULL", expired.StudentId));
        Assert.Equal(0L, await ReadAsync<long>(
            "SELECT count(*) FROM academic.students WHERE id=@id AND anonymized_at IS NOT NULL", current.StudentId));
    }

    [Fact]
    public async Task Ordinary_retention_deletes_only_unheld_attendance_and_preserves_its_referenced_parents()
    {
        var fixture = await postgres.SeedPaymentAsync(10m, 10m);
        var secondStudentId = Guid.NewGuid();
        var groupId = Guid.NewGuid();
        var sessionId = Guid.NewGuid();
        var heldAttendanceId = Guid.NewGuid();
        var deletableAttendanceId = Guid.NewGuid();
        var holdId = Guid.NewGuid();
        var old = postgres.Clock.UtcNow.AddYears(-3);
        await postgres.ExecuteAsync("""
            INSERT INTO academic.students
                (id,student_code,full_name,status,enrolled_at,tenant_id,created_at,updated_at)
            VALUES (@student,'retention-second-student','Second Student','Active',CURRENT_DATE,@tenant,@old,@old);
            INSERT INTO academic.groups
                (id,name,monthly_fee,status,academic_year,tenant_id,created_at,updated_at)
            VALUES (@group,'Old Group',0,'Archived','2022-2023',@tenant,@old,@old);
            INSERT INTO academic.class_sessions
                (id,group_id,title,starts_at,ends_at,status,tenant_id,created_at,updated_at)
            VALUES (@session,@group,'Old Class',@old,@old,'Completed',@tenant,@old,@old);
            INSERT INTO attendance.attendance_records
                (id,class_session_id,student_id,status,recorded_at,recorded_by_user_id,tenant_id,created_at,updated_at)
            VALUES (@held,@session,@firstStudent,'Absent',@old,@actor,@tenant,@old,@old),
                   (@deletable,@session,@secondStudent,'Present',@old,@actor,@tenant,@old,@old);
            INSERT INTO platform.legal_holds
                (id,tenant_id,entity_type,entity_id,reason,applied_by_user_id,applied_at)
            VALUES (@hold,@tenant,'AttendanceRecord',@held,'preserve this attendance',@actor,now());
            """, new
        {
            student = secondStudentId,
            group = groupId,
            session = sessionId,
            held = heldAttendanceId,
            deletable = deletableAttendanceId,
            hold = holdId,
            firstStudent = fixture.StudentId,
            secondStudent = secondStudentId,
            tenant = fixture.TenantId,
            old,
            actor = Guid.NewGuid()
        });

        var context = new TenantContext();
        context.SetUser(Guid.NewGuid(), false);
        context.SetTenant(fixture.TenantId, 0, []);
        await using var db = postgres.CreateAppContext(context);
        var service = new RetentionService(db, context, new AuditWriter(db, postgres.Clock), new BackgroundJobQueue(db, postgres.Clock), new EfUnitOfWork(db), new NoopObjectStorage(),
            Microsoft.Extensions.Options.Options.Create(new RetentionOptions()), postgres.Clock);

        var run = await service.RunAsync(new RetentionRunRequest(fixture.TenantId, "ordinary", false), CancellationToken.None);

        Assert.Equal(1, run.AffectedCount);
        Assert.Equal(1L, await postgres.ReadAsync<long>("SELECT count(*) FROM attendance.attendance_records WHERE id=@id", new { id = heldAttendanceId }));
        Assert.Equal(0L, await postgres.ReadAsync<long>("SELECT count(*) FROM attendance.attendance_records WHERE id=@id", new { id = deletableAttendanceId }));
        Assert.Equal(1L, await postgres.ReadAsync<long>("SELECT count(*) FROM academic.class_sessions WHERE id=@id", new { id = sessionId }));
        Assert.Equal(1L, await postgres.ReadAsync<long>("SELECT count(*) FROM academic.groups WHERE id=@id", new { id = groupId }));
    }

    [Fact]
    public async Task Ordinary_retention_queues_storage_deletion_and_blocks_download_immediately()
    {
        var fixture = await postgres.SeedPaymentAsync(10m, 10m);
        var fileId = Guid.NewGuid();
        var old = postgres.Clock.UtcNow.AddYears(-3);
        await postgres.ExecuteAsync("""
            INSERT INTO platform.file_objects
                (id,bucket,object_key,file_name,content_type,size_bytes,status,created_by_user_id,tenant_id,created_at,updated_at)
            VALUES (@id,'educore-private','tenants/old/file.pdf','file.pdf','application/pdf',100,'Uploaded',@user,@tenant,@old,@old);
            """, new { id = fileId, user = Guid.NewGuid(), tenant = fixture.TenantId, old });

        var context = new TenantContext();
        context.SetUser(Guid.NewGuid(), false);
        context.SetTenant(fixture.TenantId, 0, []);
        await using var db = postgres.CreateAppContext(context);
        var service = new RetentionService(db, context, new AuditWriter(db, postgres.Clock), new BackgroundJobQueue(db, postgres.Clock),
            new EfUnitOfWork(db), new NoopObjectStorage(configured: true),
            Microsoft.Extensions.Options.Options.Create(new RetentionOptions()), postgres.Clock);

        var run = await service.RunAsync(new RetentionRunRequest(fixture.TenantId, "ordinary", false), CancellationToken.None);

        Assert.Equal(1, run.AffectedCount);
        Assert.Equal("Deleted", await postgres.ReadAsync<string>("SELECT status FROM platform.file_objects WHERE id=@id", new { id = fileId }));
        Assert.Equal(1L, await postgres.ReadAsync<long>("SELECT count(*) FROM platform.background_jobs WHERE tenant_id=@tenant AND job_type='file.retention.delete' AND status='Queued'",
            new { tenant = fixture.TenantId }));
    }

    [Fact]
    public async Task Notification_retention_preserves_active_legal_holds_and_deletes_unheld_rows()
    {
        var fixture = await postgres.SeedPaymentAsync(10m, 10m);
        var heldId = Guid.NewGuid();
        var unheldId = Guid.NewGuid();
        var old = postgres.Clock.UtcNow.AddMonths(-18);
        await postgres.ExecuteAsync("""
            INSERT INTO notifications.notifications
                (id,channel,recipient,template,body,status,tenant_id,created_at,updated_at)
            VALUES (@held,'Sms','+201000000000','test','held','Sent',@tenant,@old,@old),
                   (@unheld,'Sms','+201000000001','test','unheld','Sent',@tenant,@old,@old);
            INSERT INTO platform.legal_holds
                (id,tenant_id,entity_type,entity_id,reason,applied_by_user_id,applied_at)
            VALUES (@hold,@tenant,'Notification',@held,'integration test',@user,now());
            """, new
        {
            held = heldId,
            unheld = unheldId,
            tenant = fixture.TenantId,
            old,
            hold = Guid.NewGuid(),
            user = Guid.NewGuid()
        });

        var context = new TenantContext();
        context.SetUser(Guid.NewGuid(), false);
        context.SetTenant(fixture.TenantId, 0, []);
        await using var db = postgres.CreateAppContext(context);
        var service = new RetentionService(db, context, new AuditWriter(db, postgres.Clock), new BackgroundJobQueue(db, postgres.Clock), new EfUnitOfWork(db), new NoopObjectStorage(),
            Microsoft.Extensions.Options.Options.Create(new RetentionOptions()), postgres.Clock);

        var run = await service.RunAsync(new RetentionRunRequest(fixture.TenantId, "notifications", false), CancellationToken.None);

        Assert.Equal(1, run.AffectedCount);
        Assert.Equal(1L, await postgres.ReadAsync<long>("SELECT count(*) FROM notifications.notifications WHERE id=@id", new { id = heldId }));
        Assert.Equal(0L, await postgres.ReadAsync<long>("SELECT count(*) FROM notifications.notifications WHERE id=@id", new { id = unheldId }));
    }

    [Fact]
    public async Task Worker_retries_a_job_and_scopes_worker_flag_to_each_transaction()
    {
        var fixture = await postgres.SeedPaymentAsync(10m, 10m);
        var jobId = Guid.NewGuid();
        await postgres.ExecuteAsync("""
            INSERT INTO platform.background_jobs
                (id,tenant_id,job_type,payload_json,status,attempts,max_attempts,scheduled_at,next_attempt_at,created_at)
            VALUES (@id,@tenant,'unsupported.test','{}','Queued',0,5,now(),now(),now());
            """, new { id = jobId, tenant = fixture.TenantId });

        var context = new TenantContext();
        await using var db = postgres.CreateAppContext(context);
        var processor = new BackgroundJobProcessor(db, context, new NoopAiProvider(), new NoopEmailProvider(),
            new NoopSmsProvider(), new NoopWhatsAppProvider(), new NoopObjectStorage(), null!, new AuditWriter(db, postgres.Clock),
            postgres.Clock, NullLogger<BackgroundJobProcessor>.Instance);

        Assert.True(await processor.ProcessNextAsync("test-worker", CancellationToken.None));

        Assert.Equal("Queued", await postgres.ReadAsync<string>("SELECT status FROM platform.background_jobs WHERE id=@id", new { id = jobId }));
        Assert.Equal(1, await postgres.ReadAsync<int>("SELECT attempts FROM platform.background_jobs WHERE id=@id", new { id = jobId }));
        Assert.Equal(0L, await db.Database.SqlQueryRaw<long>(
            "SELECT CASE WHEN app_private.is_worker() THEN 1 ELSE 0 END AS \"Value\"").SingleAsync());
    }

    [Fact]
    public async Task Worker_reclaims_expired_running_lease_and_dead_letters_exhausted_lease()
    {
        var fixture = await postgres.SeedPaymentAsync(10m, 10m);
        var retryId = Guid.NewGuid();
        var exhaustedId = Guid.NewGuid();
        await postgres.ExecuteAsync("""
            INSERT INTO platform.background_jobs
                (id,tenant_id,job_type,payload_json,status,attempts,max_attempts,scheduled_at,next_attempt_at,locked_until,lease_owner,created_at)
            VALUES (@retry,@tenant,'unsupported.test','{}','Running',1,5,now(),now(),now()-interval '1 minute','crashed-worker',now()),
                   (@exhausted,@tenant,'unsupported.test','{}','Running',5,5,now(),now(),now()-interval '1 minute','crashed-worker',now());
            """, new { retry = retryId, exhausted = exhaustedId, tenant = fixture.TenantId });

        var context = new TenantContext();
        await using var db = postgres.CreateAppContext(context);
        var processor = new BackgroundJobProcessor(db, context, new NoopAiProvider(), new NoopEmailProvider(),
            new NoopSmsProvider(), new NoopWhatsAppProvider(), new NoopObjectStorage(), null!, new AuditWriter(db, postgres.Clock),
            postgres.Clock, NullLogger<BackgroundJobProcessor>.Instance);

        Assert.True(await processor.ProcessNextAsync("replacement-worker", CancellationToken.None));

        Assert.Equal("Queued", await postgres.ReadAsync<string>("SELECT status FROM platform.background_jobs WHERE id=@id", new { id = retryId }));
        Assert.Equal(2, await postgres.ReadAsync<int>("SELECT attempts FROM platform.background_jobs WHERE id=@id", new { id = retryId }));
        Assert.Equal("DeadLettered", await postgres.ReadAsync<string>("SELECT status FROM platform.background_jobs WHERE id=@id", new { id = exhaustedId }));
    }

    [Fact]
    public async Task Worker_lease_renewal_uses_the_worker_policy_and_fences_a_stale_owner()
    {
        var fixture = await postgres.SeedPaymentAsync(10m, 10m);
        var jobId = Guid.NewGuid();
        await postgres.ExecuteAsync("""
            INSERT INTO platform.background_jobs
                (id,tenant_id,job_type,payload_json,status,attempts,max_attempts,scheduled_at,next_attempt_at,locked_until,lease_owner,created_at)
            VALUES (@id,@tenant,'unsupported.test','{}','Running',1,5,now(),now(),now()+interval '1 minute','renewing-worker',now());
            """, new { id = jobId, tenant = fixture.TenantId });

        var context = new TenantContext();
        await using var db = postgres.CreateAppContext(context);
        var processor = new BackgroundJobProcessor(db, context, new NoopAiProvider(), new NoopEmailProvider(),
            new NoopSmsProvider(), new NoopWhatsAppProvider(), new NoopObjectStorage(), null!, new AuditWriter(db, postgres.Clock),
            postgres.Clock, NullLogger<BackgroundJobProcessor>.Instance);
        var job = new LeasedJob(jobId, fixture.TenantId, "unsupported.test", "{}", 1, 5, "renewing-worker");

        Assert.True(await processor.TryRenewLeaseAsync(job, CancellationToken.None));
        Assert.True(await postgres.ReadAsync<bool>(
            "SELECT locked_until > now() + interval '4 minutes' FROM platform.background_jobs WHERE id=@id",
            new { id = jobId }));

        await postgres.ExecuteAsync(
            "UPDATE platform.background_jobs SET lease_owner='replacement-worker' WHERE id=@id", new { id = jobId });
        Assert.False(await processor.TryRenewLeaseAsync(job, CancellationToken.None));
    }

    [Fact]
    public async Task Dead_lettered_ai_job_is_also_marked_failed()
    {
        var fixture = await postgres.SeedPaymentAsync(10m, 10m);
        var aiJobId = Guid.NewGuid();
        var queueJobId = Guid.NewGuid();
        await postgres.ExecuteAsync("""
            INSERT INTO learning.ai_jobs
                (id,job_type,status,input_json,prompt_tokens,completion_tokens,cost_usd,requested_by_user_id,retention_delete_after,tenant_id,created_at,updated_at)
            VALUES (@aiId,'ExamGeneration','Queued','{"subject":"Math","topic":"Fractions","questionCount":2,"totalMarks":10}',0,0,0,@user,now()+interval '30 days',@tenant,now(),now());
            INSERT INTO platform.background_jobs
                (id,tenant_id,job_type,payload_json,status,attempts,max_attempts,scheduled_at,next_attempt_at,created_at)
            VALUES (@queueId,@tenant,'ai.exam.generate',CAST(@payload AS jsonb),'Queued',0,1,now(),now(),now());
            """, new
        {
            aiId = aiJobId,
            user = Guid.NewGuid(),
            tenant = fixture.TenantId,
            queueId = queueJobId,
            payload = System.Text.Json.JsonSerializer.Serialize(new { aiJobId })
        });

        var context = new TenantContext();
        await using var db = postgres.CreateAppContext(context);
        var processor = new BackgroundJobProcessor(db, context, new NoopAiProvider(), new NoopEmailProvider(),
            new NoopSmsProvider(), new NoopWhatsAppProvider(), new NoopObjectStorage(), null!, new AuditWriter(db, postgres.Clock),
            postgres.Clock, NullLogger<BackgroundJobProcessor>.Instance);

        Assert.True(await processor.ProcessNextAsync("test-worker", CancellationToken.None));

        Assert.Equal("DeadLettered", await postgres.ReadAsync<string>("SELECT status FROM platform.background_jobs WHERE id=@id", new { id = queueJobId }));
        Assert.Equal("Failed", await postgres.ReadAsync<string>("SELECT status FROM learning.ai_jobs WHERE id=@id", new { id = aiJobId }));
    }

    [Fact]
    public async Task Dead_lettered_notification_is_marked_failed()
    {
        var fixture = await postgres.SeedPaymentAsync(10m, 10m);
        var notificationId = Guid.NewGuid();
        var queueJobId = Guid.NewGuid();
        await postgres.ExecuteAsync("""
            INSERT INTO notifications.notifications
                (id,channel,recipient,template,body,status,tenant_id,created_at,updated_at)
            VALUES (@notificationId,'Email','teacher@example.test','test','hello','Queued',@tenant,now(),now());
            INSERT INTO platform.background_jobs
                (id,tenant_id,job_type,payload_json,status,attempts,max_attempts,scheduled_at,next_attempt_at,created_at)
            VALUES (@queueId,@tenant,'notification.send',CAST(@payload AS jsonb),'Queued',0,1,now(),now(),now());
            """, new
        {
            notificationId,
            tenant = fixture.TenantId,
            queueId = queueJobId,
            payload = System.Text.Json.JsonSerializer.Serialize(new { notificationId })
        });

        var context = new TenantContext();
        await using var db = postgres.CreateAppContext(context);
        var processor = new BackgroundJobProcessor(db, context, new NoopAiProvider(), new NoopEmailProvider(),
            new NoopSmsProvider(), new NoopWhatsAppProvider(), new NoopObjectStorage(), null!, new AuditWriter(db, postgres.Clock),
            postgres.Clock, NullLogger<BackgroundJobProcessor>.Instance);

        Assert.True(await processor.ProcessNextAsync("test-worker", CancellationToken.None));

        Assert.Equal("DeadLettered", await postgres.ReadAsync<string>("SELECT status FROM platform.background_jobs WHERE id=@id", new { id = queueJobId }));
        Assert.Equal("Failed", await postgres.ReadAsync<string>("SELECT status FROM notifications.notifications WHERE id=@id", new { id = notificationId }));
    }

    [Fact]
    public async Task File_retention_worker_deletes_object_outside_database_and_removes_metadata()
    {
        var fixture = await postgres.SeedPaymentAsync(10m, 10m);
        var fileId = Guid.NewGuid();
        var queueId = Guid.NewGuid();
        const string objectKey = "tenants/test/files/retention.pdf";
        await postgres.ExecuteAsync("""
            INSERT INTO platform.file_objects
                (id,bucket,object_key,file_name,content_type,size_bytes,status,created_by_user_id,deleted_at,tenant_id,created_at,updated_at)
            VALUES (@file,'educore-private',@key,'retention.pdf','application/pdf',100,'Deleted',@user,now(),@tenant,now(),now());
            INSERT INTO platform.background_jobs
                (id,tenant_id,job_type,payload_json,status,attempts,max_attempts,scheduled_at,next_attempt_at,created_at)
            VALUES (@job,@tenant,'file.retention.delete',CAST(@payload AS jsonb),'Queued',0,5,now(),now(),now());
            """, new
        {
            file = fileId,
            key = objectKey,
            user = Guid.NewGuid(),
            tenant = fixture.TenantId,
            job = queueId,
            payload = System.Text.Json.JsonSerializer.Serialize(new { fileObjectId = fileId })
        });

        var storage = new NoopObjectStorage(configured: true);
        var context = new TenantContext();
        await using var db = postgres.CreateAppContext(context);
        var processor = new BackgroundJobProcessor(db, context, new NoopAiProvider(), new NoopEmailProvider(),
            new NoopSmsProvider(), new NoopWhatsAppProvider(), storage, null!, new AuditWriter(db, postgres.Clock),
            postgres.Clock, NullLogger<BackgroundJobProcessor>.Instance);

        Assert.True(await processor.ProcessNextAsync("test-worker", CancellationToken.None));

        Assert.Equal(new[] { objectKey }, storage.DeletedKeys);
        Assert.Equal(0L, await postgres.ReadAsync<long>("SELECT count(*) FROM platform.file_objects WHERE id=@id", new { id = fileId }));
        Assert.Equal("Succeeded", await postgres.ReadAsync<string>("SELECT status FROM platform.background_jobs WHERE id=@id", new { id = queueId }));
    }

    [Fact]
    public async Task File_retention_worker_preserves_and_restores_a_file_protected_by_a_legal_hold()
    {
        var fixture = await postgres.SeedPaymentAsync(10m, 10m);
        var fileId = Guid.NewGuid();
        var queueId = Guid.NewGuid();
        await postgres.ExecuteAsync("""
            INSERT INTO platform.file_objects
                (id,bucket,object_key,file_name,content_type,size_bytes,status,created_by_user_id,deleted_at,tenant_id,created_at,updated_at)
            VALUES (@file,'educore-private','tenants/test/files/held.pdf','held.pdf','application/pdf',100,'Deleted',@user,now(),@tenant,now(),now());
            INSERT INTO platform.legal_holds
                (id,tenant_id,entity_type,entity_id,reason,applied_by_user_id,applied_at)
            VALUES (@hold,@tenant,'FileObject',@file,'Preserve for legal review',@user,now());
            INSERT INTO platform.background_jobs
                (id,tenant_id,job_type,payload_json,status,attempts,max_attempts,scheduled_at,next_attempt_at,created_at)
            VALUES (@job,@tenant,'file.retention.delete',CAST(@payload AS jsonb),'Queued',0,5,now(),now(),now());
            """, new
        {
            file = fileId,
            user = Guid.NewGuid(),
            tenant = fixture.TenantId,
            hold = Guid.NewGuid(),
            job = queueId,
            payload = System.Text.Json.JsonSerializer.Serialize(new { fileObjectId = fileId, priorFileStatus = (int)EduCore.Domain.Common.FileStatus.Uploaded })
        });

        var storage = new NoopObjectStorage(configured: true);
        var context = new TenantContext();
        await using var db = postgres.CreateAppContext(context);
        var processor = new BackgroundJobProcessor(db, context, new NoopAiProvider(), new NoopEmailProvider(),
            new NoopSmsProvider(), new NoopWhatsAppProvider(), storage, null!, new AuditWriter(db, postgres.Clock),
            postgres.Clock, NullLogger<BackgroundJobProcessor>.Instance);

        Assert.True(await processor.ProcessNextAsync("test-worker", CancellationToken.None));

        Assert.Empty(storage.DeletedKeys);
        Assert.Equal("Uploaded", await postgres.ReadAsync<string>("SELECT status FROM platform.file_objects WHERE id=@id", new { id = fileId }));
        Assert.Equal(0L, await postgres.ReadAsync<long>("SELECT count(*) FROM platform.file_objects WHERE id=@id AND deleted_at IS NOT NULL", new { id = fileId }));
        Assert.Equal("Succeeded", await postgres.ReadAsync<string>("SELECT status FROM platform.background_jobs WHERE id=@id", new { id = queueId }));
    }

    [Fact]
    public async Task Platform_legal_hold_lifecycle_is_tenant_scoped_and_audited()
    {
        var fixture = await postgres.SeedPaymentAsync(10m, 10m);
        var otherTenant = await postgres.SeedPaymentAsync(10m, 10m);
        var fileId = Guid.NewGuid();
        var operatorId = Guid.NewGuid();
        await postgres.ExecuteAsync("""
            INSERT INTO platform.file_objects
                (id,bucket,object_key,file_name,content_type,size_bytes,status,created_by_user_id,tenant_id,created_at,updated_at)
            VALUES (@id,'educore-private','tenants/test/files/lifecycle.pdf','lifecycle.pdf','application/pdf',100,'Uploaded',@user,@tenant,now(),now());
            """, new { id = fileId, user = Guid.NewGuid(), tenant = fixture.TenantId });

        var context = new TenantContext();
        context.SetUser(operatorId, true);
        await using var db = postgres.CreateAppContext(context);
        await db.Database.OpenConnectionAsync();
        await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.is_platform_operator', 'true', false)");
        var service = new RetentionService(db, context, new AuditWriter(db, postgres.Clock), new BackgroundJobQueue(db, postgres.Clock),
            new EfUnitOfWork(db), new NoopObjectStorage(configured: true),
            Microsoft.Extensions.Options.Options.Create(new RetentionOptions()), postgres.Clock);

        var applied = await service.CreateLegalHoldAsync(
            new CreateLegalHoldRequest(fixture.TenantId, "FileObject", fileId, "Preserve for a legal review"), CancellationToken.None);
        var listed = await service.ListLegalHoldsAsync(fixture.TenantId, CancellationToken.None);
        var released = await service.ReleaseLegalHoldAsync(applied.Id, CancellationToken.None);

        Assert.Single(listed);
        Assert.Null(listed[0].ReleasedAt);
        Assert.Equal(operatorId, applied.AppliedByUserId);
        Assert.Equal(operatorId, released.ReleasedByUserId);
        Assert.NotNull(released.ReleasedAt);
        Assert.Equal(2L, await postgres.ReadAsync<long>("SELECT count(*) FROM platform.audit_logs WHERE tenant_id=@tenant AND action IN ('retention.legal_hold.applied','retention.legal_hold.released')",
            new { tenant = fixture.TenantId }));

        var otherContext = new TenantContext();
        otherContext.SetUser(Guid.NewGuid(), false);
        otherContext.SetTenant(otherTenant.TenantId, 0, []);
        await using var otherDb = postgres.CreateAppContext(otherContext);
        await otherDb.Database.OpenConnectionAsync();
        await otherDb.Database.ExecuteSqlRawAsync(
            "SELECT set_config('app.current_tenant_id', {0}, false)", otherTenant.TenantId.ToString());
        Assert.Empty(await otherDb.LegalHolds.IgnoreQueryFilters().ToListAsync());
    }

    [Fact]
    public async Task Successful_webhook_credits_allocated_invoice_once_and_duplicate_is_idempotent()
    {
        var fixture = await postgres.SeedPaymentAsync(100m, 100m);
        var provider = new TestPaymentProvider();
        provider.AddSuccess("event-success", fixture.OrderId, 100m);

        var first = await postgres.RunWebhookAsync(fixture, provider, "event-success");
        var duplicate = await postgres.RunWebhookAsync(fixture, provider, "event-success");

        Assert.Equal("Completed", first.Status);
        Assert.Equal("Duplicate", duplicate.Status);
        Assert.Equal(100m, await ReadAsync<decimal>("SELECT paid_amount FROM finance.invoices WHERE id=@id", fixture.InvoiceId));
        Assert.Equal("Completed", await ReadAsync<string>("SELECT status FROM finance.payments WHERE id=@id", fixture.PaymentId));
        Assert.Equal(1L, await ReadAsync<long>("SELECT count(*) FROM platform.outbox_events WHERE aggregate_id=@id AND event_type='PaymentCompleted'", fixture.PaymentId));
    }

    [Fact]
    public async Task Provider_status_reconciliation_leaves_pending_unchanged_then_applies_verified_success_once()
    {
        var fixture = await postgres.SeedPaymentAsync(10m, 10m);
        var provider = new TestPaymentProvider();
        provider.SetStatus(fixture.OrderId, "pending", 0m);
        var context = new TenantContext();
        context.SetUser(Guid.NewGuid(), false);
        context.SetTenant(fixture.TenantId, 0, []);
        await using var db = postgres.CreateAppContext(context);
        await db.Database.OpenConnectionAsync();
        await db.Database.ExecuteSqlRawAsync(
            "SELECT set_config('app.current_tenant_id', {0}, false)", fixture.TenantId.ToString());
        var service = new FinanceService(db, context, new AuditWriter(db, postgres.Clock),
            new OutboxWriter(db, postgres.Clock), new EfUnitOfWork(db), provider,
            new NumberSequence(db, context), postgres.Clock);

        var pending = await service.ReconcilePaymentAttemptAsync(fixture.AttemptId, CancellationToken.None);

        Assert.Equal("Pending", pending.Status);
        Assert.Equal("Pending", await postgres.ReadAsync<string>("SELECT status FROM finance.payments WHERE id=@id", new { id = fixture.PaymentId }));
        Assert.Equal("Pending", await postgres.ReadAsync<string>("SELECT status FROM finance.reconciliation_records WHERE tenant_id=@tenant AND payment_attempt_id=@attempt",
            new { tenant = fixture.TenantId, attempt = fixture.AttemptId }));

        provider.SetStatus(fixture.OrderId, "paid", 10m);
        var reconciled = await service.ReconcilePaymentAttemptAsync(fixture.AttemptId, CancellationToken.None);
        var duplicate = await service.ReconcilePaymentAttemptAsync(fixture.AttemptId, CancellationToken.None);

        Assert.Equal("Completed", reconciled.Status);
        Assert.Equal("Duplicate", duplicate.Status);
        Assert.Equal(10m, await postgres.ReadAsync<decimal>("SELECT paid_amount FROM finance.invoices WHERE id=@id", new { id = fixture.InvoiceId }));
        Assert.Equal("Completed", await postgres.ReadAsync<string>("SELECT status FROM finance.payments WHERE id=@id", new { id = fixture.PaymentId }));
    }

    [Fact]
    public async Task Webhook_with_no_allocations_fails_closed_and_does_not_complete_payment()
    {
        var fixture = await postgres.SeedPaymentAsync(100m, 100m, withAllocation: false);
        var provider = new TestPaymentProvider();
        provider.AddSuccess("event-empty", fixture.OrderId, 100m);

        var result = await postgres.RunWebhookAsync(fixture, provider, "event-empty");

        Assert.Equal("AllocationIntegrityError", result.Status);
        Assert.Equal("Pending", await ReadAsync<string>("SELECT status FROM finance.payments WHERE id=@id", fixture.PaymentId));
        Assert.Equal(0m, await ReadAsync<decimal>("SELECT paid_amount FROM finance.invoices WHERE id=@id", fixture.InvoiceId));
        Assert.Equal(0L, await ReadAsync<long>("SELECT count(*) FROM platform.outbox_events WHERE aggregate_id=@id AND event_type='PaymentCompleted'", fixture.PaymentId));
    }

    [Fact]
    public async Task Overpayment_fails_closed_without_mutating_invoice_or_payment()
    {
        var fixture = await postgres.SeedPaymentAsync(70m, 100m);
        var provider = new TestPaymentProvider();
        provider.AddSuccess("event-overpay", fixture.OrderId, 100m);

        var result = await postgres.RunWebhookAsync(fixture, provider, "event-overpay");

        Assert.Equal("Overpayment", result.Status);
        Assert.Equal("Pending", await ReadAsync<string>("SELECT status FROM finance.payments WHERE id=@id", fixture.PaymentId));
        Assert.Equal(0m, await ReadAsync<decimal>("SELECT paid_amount FROM finance.invoices WHERE id=@id", fixture.InvoiceId));
    }

    [Fact]
    public async Task Late_success_after_reversal_is_reconciliation_only()
    {
        var fixture = await postgres.SeedPaymentAsync(100m, 100m, PaymentStatus.Reversed);
        var provider = new TestPaymentProvider();
        provider.AddSuccess("event-late", fixture.OrderId, 100m);

        var result = await postgres.RunWebhookAsync(fixture, provider, "event-late");

        Assert.Equal("ReversedLateSuccess", result.Status);
        Assert.Equal("Reversed", await ReadAsync<string>("SELECT status FROM finance.payments WHERE id=@id", fixture.PaymentId));
        Assert.Equal(0m, await ReadAsync<decimal>("SELECT paid_amount FROM finance.invoices WHERE id=@id", fixture.InvoiceId));
        Assert.Equal(100m, await ReadAsync<decimal>("SELECT reversed_amount FROM finance.payment_allocations WHERE payment_id=@id", fixture.PaymentId));
        Assert.Equal("Mismatched", await ReadAsync<string>("SELECT status FROM finance.reconciliation_records WHERE payment_id=@id", fixture.PaymentId));
    }

    [Fact]
    public async Task Late_success_after_a_real_full_reversal_is_reconciliation_only()
    {
        var fixture = await postgres.SeedPaymentAsync(100m, 100m);
        var provider = new TestPaymentProvider();
        provider.AddSuccess("event-complete", fixture.OrderId, 100m);
        Assert.Equal("Completed", (await postgres.RunWebhookAsync(fixture, provider, "event-complete")).Status);

        await postgres.ReversePaymentAsync(fixture);

        provider.AddSuccess("event-late-real", fixture.OrderId, 100m);
        var result = await postgres.RunWebhookAsync(fixture, provider, "event-late-real");

        Assert.Equal("ReversedLateSuccess", result.Status);
        Assert.Equal("Completed", await ReadAsync<string>(
            "SELECT status FROM finance.payments WHERE id=@id", fixture.PaymentId));
        Assert.Equal("Mismatched", await postgres.ReadAsync<string>(
            "SELECT status FROM finance.reconciliation_records WHERE provider_event_id=@eventId",
            new { eventId = "event-late-real" }));
        Assert.Equal(0m, await ReadAsync<decimal>(
            "SELECT paid_amount FROM finance.invoices WHERE id=@id", fixture.InvoiceId));
    }

    [Fact]
    public async Task Concurrent_distinct_success_events_credit_and_emit_completion_once()
    {
        var fixture = await postgres.SeedPaymentAsync(100m, 100m);
        var provider = new TestPaymentProvider();
        provider.AddSuccess("event-a", fixture.OrderId, 100m);
        provider.AddSuccess("event-b", fixture.OrderId, 100m);

        var results = await Task.WhenAll(
            postgres.RunWebhookAsync(fixture, provider, "event-a"),
            postgres.RunWebhookAsync(fixture, provider, "event-b"));

        Assert.Single(results, result => result.Status == "Completed");
        Assert.Equal(100m, await ReadAsync<decimal>("SELECT paid_amount FROM finance.invoices WHERE id=@id", fixture.InvoiceId));
        Assert.Equal(1L, await ReadAsync<long>("SELECT count(*) FROM platform.outbox_events WHERE aggregate_id=@id AND event_type='PaymentCompleted'", fixture.PaymentId));
    }

    [Fact]
    public async Task Pending_webhook_does_not_suppress_the_later_success_for_the_same_transaction()
    {
        var fixture = await postgres.SeedPaymentAsync(100m, 100m);
        var provider = new TestPaymentProvider();
        provider.AddPending("shared-event", fixture.OrderId, 100m);

        var pending = await postgres.RunWebhookAsync(fixture, provider, "shared-event");
        provider.AddSuccess("shared-event", fixture.OrderId, 100m);
        var completed = await postgres.RunWebhookAsync(fixture, provider, "shared-event");

        Assert.True(pending.Processed);
        Assert.Equal("Pending", pending.Status);
        Assert.Equal("Completed", completed.Status);
        Assert.Equal(100m, await ReadAsync<decimal>(
            "SELECT paid_amount FROM finance.invoices WHERE id=@id", fixture.InvoiceId));
        Assert.Equal(1L, await ReadAsync<long>("""
            SELECT count(*) FROM finance.reconciliation_records
            WHERE payment_id=@id AND provider_event_id='pending:shared-event' AND status='Pending'
            """, fixture.PaymentId));
    }

    [Fact]
    public async Task Refund_webhook_is_recorded_for_review_without_crediting_the_invoice()
    {
        var fixture = await postgres.SeedPaymentAsync(100m, 100m);
        var provider = new TestPaymentProvider();
        provider.AddSuccess("charge-event", fixture.OrderId, 100m);
        Assert.Equal("Completed", (await postgres.RunWebhookAsync(fixture, provider, "charge-event")).Status);
        provider.AddRefund("refund-event", fixture.OrderId, 100m, 40m);

        var refund = await postgres.RunWebhookAsync(fixture, provider, "refund-event");

        Assert.True(refund.Processed);
        Assert.Equal("RefundRecorded", refund.Status);
        Assert.Equal(100m, await ReadAsync<decimal>(
            "SELECT paid_amount FROM finance.invoices WHERE id=@id", fixture.InvoiceId));
        Assert.Equal("Refunded", await ReadAsync<string>(
            "SELECT status FROM finance.payment_attempts WHERE id=@id", fixture.AttemptId));
        Assert.Equal("Mismatched", await ReadAsync<string>("""
            SELECT status FROM finance.reconciliation_records
            WHERE payment_id=@id AND details_json->>'reason'='provider_refund'
            """, fixture.PaymentId));
    }

    [Fact]
    public async Task Void_webhook_marks_the_attempt_cancelled_without_crediting_the_invoice()
    {
        var fixture = await postgres.SeedPaymentAsync(100m, 100m);
        var provider = new TestPaymentProvider();
        provider.AddSuccess("charge-before-void", fixture.OrderId, 100m);
        Assert.Equal("Completed",
            (await postgres.RunWebhookAsync(fixture, provider, "charge-before-void")).Status);
        provider.AddRefund("void-event", fixture.OrderId, 100m, 0m, voided: true);

        var voided = await postgres.RunWebhookAsync(fixture, provider, "void-event");

        Assert.Equal("VoidRecorded", voided.Status);
        Assert.Equal(100m, await ReadAsync<decimal>(
            "SELECT paid_amount FROM finance.invoices WHERE id=@id", fixture.InvoiceId));
        Assert.Equal("Cancelled", await ReadAsync<string>(
            "SELECT status FROM finance.payment_attempts WHERE id=@id", fixture.AttemptId));
        Assert.Equal("Mismatched", await ReadAsync<string>("""
            SELECT status FROM finance.reconciliation_records
            WHERE payment_id=@id AND details_json->>'reason'='provider_void'
            """, fixture.PaymentId));
    }

    [Fact]
    public async Task A_distinct_successful_transaction_for_a_completed_order_is_flagged_as_a_duplicate_charge()
    {
        var fixture = await postgres.SeedPaymentAsync(100m, 100m);
        var provider = new TestPaymentProvider();
        provider.AddSuccess("first-charge", fixture.OrderId, 100m);
        Assert.Equal("Completed", (await postgres.RunWebhookAsync(fixture, provider, "first-charge")).Status);
        provider.AddSuccess("second-charge", fixture.OrderId, 100m);

        var duplicate = await postgres.RunWebhookAsync(fixture, provider, "second-charge");

        Assert.False(duplicate.Processed);
        Assert.Equal("DuplicateCharge", duplicate.Status);
        Assert.Equal(100m, await ReadAsync<decimal>(
            "SELECT paid_amount FROM finance.invoices WHERE id=@id", fixture.InvoiceId));
        Assert.Equal(1L, await ReadAsync<long>("""
            SELECT count(*) FROM finance.reconciliation_records
            WHERE payment_id=@id AND status='Mismatched' AND details_json->>'reason'='duplicate_charge'
            """, fixture.PaymentId));
    }

    [Fact]
    public async Task Unknown_order_and_amount_mismatch_webhooks_fail_closed()
    {
        var fixture = await postgres.SeedPaymentAsync(100m, 100m);
        var provider = new TestPaymentProvider();
        provider.AddSuccess("unknown-order-event", Guid.NewGuid().ToString("N"), 100m);
        var unknown = await postgres.RunWebhookAsync(fixture, provider, "unknown-order-event");
        Assert.False(unknown.Processed);
        Assert.Equal("UnknownOrder", unknown.Status);

        provider.AddSuccess("mismatch-event", fixture.OrderId, 99m);
        var mismatch = await postgres.RunWebhookAsync(fixture, provider, "mismatch-event");
        Assert.False(mismatch.Processed);
        Assert.Equal("AmountMismatch", mismatch.Status);
        Assert.Equal("Pending", await ReadAsync<string>(
            "SELECT status FROM finance.payments WHERE id=@id", fixture.PaymentId));
        Assert.Equal(0m, await ReadAsync<decimal>(
            "SELECT paid_amount FROM finance.invoices WHERE id=@id", fixture.InvoiceId));
        Assert.Equal(1L, await ReadAsync<long>("""
            SELECT count(*) FROM finance.reconciliation_records
            WHERE payment_id=@id AND provider_event_id='mismatch-event' AND status='Mismatched'
            """, fixture.PaymentId));
    }

    [Fact]
    public async Task Reversal_and_late_webhook_race_preserves_reversal_and_invoice_balance()
    {
        var fixture = await postgres.SeedPaymentAsync(100m, 100m);
        var provider = new TestPaymentProvider();
        provider.AddSuccess("event-before-reverse", fixture.OrderId, 100m);
        Assert.Equal("Completed", (await postgres.RunWebhookAsync(fixture, provider, "event-before-reverse")).Status);

        provider.AddSuccess("event-racing", fixture.OrderId, 100m);
        using var barrier = new Barrier(2);
        var reversalTask = Task.Run(async () =>
        {
            barrier.SignalAndWait();
            return await postgres.ReversePaymentAsync(fixture);
        });
        var webhookTask = Task.Run(async () =>
        {
            barrier.SignalAndWait();
            return await postgres.RunWebhookAsync(fixture, provider, "event-racing");
        });
        await Task.WhenAll(reversalTask, webhookTask);

        var reversal = await reversalTask;
        var webhook = await webhookTask;
        Assert.Equal("Reversed", reversal.Status);
        // Depending on lock ordering the late event is either recorded as a
        // late success after reversal or, if the payment was still Completed,
        // as a possible duplicate charge requiring review. It must never be
        // silently credited a second time.
        Assert.Contains(webhook.Status, new[] { "DuplicateCharge", "ReversedLateSuccess" });
        if (webhook.Status == "DuplicateCharge")
        {
            Assert.Equal(1L, await ReadAsync<long>(
                "SELECT count(*) FROM finance.reconciliation_records WHERE payment_id=@id AND status='Mismatched' AND details_json->>'reason'='duplicate_charge'",
                fixture.PaymentId));
        }
        // The original payment row is append-only and keeps its captured
        // status and amount. "Reversed" is a derived effective state.
        Assert.Equal("Completed", await ReadAsync<string>("SELECT status FROM finance.payments WHERE id=@id", fixture.PaymentId));
        Assert.Equal(100m, await ReadAsync<decimal>("SELECT amount FROM finance.payments WHERE id=@id", fixture.PaymentId));
        Assert.Equal(100m, await ReadAsync<decimal>(
            "SELECT coalesce(sum(amount), 0) FROM finance.reversals WHERE payment_id=@id", fixture.PaymentId));
        Assert.Equal(0m, await ReadAsync<decimal>("SELECT paid_amount FROM finance.invoices WHERE id=@id", fixture.InvoiceId));
        Assert.Equal(1L, await ReadAsync<long>("SELECT count(*) FROM platform.outbox_events WHERE aggregate_id=@id AND event_type='PaymentCompleted'", fixture.PaymentId));
    }

    [Fact]
    public async Task Forced_rls_hides_other_tenants_even_without_application_query_filters()
    {
        var tenantA = await postgres.SeedPaymentAsync(10m, 10m);
        var tenantB = await postgres.SeedPaymentAsync(10m, 10m);
        await using var connection = new NpgsqlConnection(postgres.AppConnectionString);
        await connection.OpenAsync();

        Assert.Equal(0L, await connection.ExecuteScalarAsync<long>(
            "SELECT count(*) FROM academic.students WHERE id = @id", new { id = tenantA.StudentId }));

        await using var transaction = await connection.BeginTransactionAsync();
        await connection.ExecuteAsync("SELECT set_config('app.current_tenant_id', @tenant, true)",
            new { tenant = tenantA.TenantId.ToString() }, transaction);
        Assert.Equal(1L, await connection.ExecuteScalarAsync<long>(
            "SELECT count(*) FROM academic.students WHERE id = @id", new { id = tenantA.StudentId }, transaction));
        Assert.Equal(0L, await connection.ExecuteScalarAsync<long>(
            "SELECT count(*) FROM academic.students WHERE id = @id", new { id = tenantB.StudentId }, transaction));

        var crossTenantWrite = await Assert.ThrowsAsync<PostgresException>(() => connection.ExecuteAsync("""
            INSERT INTO academic.students
                (id,student_code,full_name,status,enrolled_at,tenant_id,created_at,updated_at)
            VALUES (@id,@code,'Cross Tenant Attempt','Active',CURRENT_DATE,@tenant,now(),now())
            """, new { id = Guid.NewGuid(), code = Guid.NewGuid().ToString("N"), tenant = tenantB.TenantId }, transaction));
        Assert.Equal("42501", crossTenantWrite.SqlState);
        await transaction.RollbackAsync();
    }

    [Fact]
    public async Task Every_tenant_owned_table_has_forced_rls_and_an_application_policy()
    {
        const string sql = """
            SELECT n.nspname || '.' || c.relname
            FROM pg_class c
            JOIN pg_namespace n ON n.oid = c.relnamespace
            JOIN pg_attribute a ON a.attrelid = c.oid AND a.attname = 'tenant_id' AND NOT a.attisdropped
            WHERE c.relkind = 'r'
              AND n.nspname IN ('identity','tenancy','academic','attendance','exams','finance',
                                'subscriptions','notifications','learning','platform')
              AND (
                    NOT c.relrowsecurity
                    OR NOT c.relforcerowsecurity
                    OR NOT EXISTS (
                        SELECT 1
                        FROM pg_policy p
                        CROSS JOIN LATERAL unnest(p.polroles) AS policy_role(role_oid)
                        JOIN pg_roles r ON r.oid = policy_role.role_oid
                        WHERE p.polrelid = c.oid
                          AND r.rolname = 'educore_app'
                    )
              )
            ORDER BY 1
            """;
        await using var connection = new NpgsqlConnection(postgres.AdminConnectionString);
        var unprotected = (await connection.QueryAsync<string>(sql)).ToArray();
        Assert.Empty(unprotected);

        Assert.False(await connection.ExecuteScalarAsync<bool>(
            "SELECT rolsuper OR rolbypassrls FROM pg_roles WHERE rolname='educore_app'"));
    }

    private sealed class NoopAiProvider : IAiProvider
    {
        public string Name => "test";
        public bool IsConfigured => false;
        public Task<AiExamResult> GenerateExamAsync(AiExamRequest request, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<AiAskResult> AskAsync(AiAskRequest request, CancellationToken cancellationToken) => throw new NotImplementedException();
    }

    private sealed class NoopEmailProvider : IEmailProvider
    {
        public string Name => "test";
        public bool IsConfigured => false;
        public Task<ProviderSendResult> SendAsync(string to, string subject, string htmlBody, string? textBody, CancellationToken cancellationToken) => throw new NotImplementedException();
    }

    private sealed class NoopSmsProvider : ISmsProvider
    {
        public string Name => "test";
        public bool IsConfigured => false;
        public Task<ProviderSendResult> SendAsync(string to, string message, CancellationToken cancellationToken) => throw new NotImplementedException();
    }

    private sealed class NoopWhatsAppProvider : IWhatsAppProvider
    {
        public string Name => "test";
        public bool IsConfigured => false;
        public Task<ProviderSendResult> SendAsync(string to, string template, IReadOnlyDictionary<string, string> parameters, CancellationToken cancellationToken) => throw new NotImplementedException();
    }

    private sealed class FailingOutboxTransport : IOutboxTransport
    {
        public Task PublishAsync(OutboxMessage message, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("Simulated transport outage.");
    }

    private sealed class NoopObjectStorage(bool configured = false) : IObjectStorage
    {
        public List<string> DeletedKeys { get; } = [];
        public Dictionary<string, byte[]> StoredObjects { get; } = new(StringComparer.Ordinal);
        public string Name => "test";
        public bool IsConfigured => configured;
        public Task<ObjectUploadTicket> CreateUploadUrlAsync(string objectKey, string contentType, TimeSpan lifetime, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<string> CreateDownloadUrlAsync(string objectKey, TimeSpan lifetime, CancellationToken cancellationToken) =>
            Task.FromResult($"https://storage.test/{Uri.EscapeDataString(objectKey)}?expires={lifetime.TotalMinutes}");
        public Task<ObjectMetadata?> GetMetadataAsync(string objectKey, CancellationToken cancellationToken) => throw new NotImplementedException();
        public async Task<ObjectMetadata> PutObjectAsync(string objectKey, string contentType, Stream content, CancellationToken cancellationToken)
        {
            using var output = new MemoryStream();
            await content.CopyToAsync(output, cancellationToken);
            StoredObjects[objectKey] = output.ToArray();
            return new ObjectMetadata(output.Length, contentType, "test-etag");
        }
        public Task DeleteAsync(string objectKey, CancellationToken cancellationToken)
        {
            DeletedKeys.Add(objectKey);
            StoredObjects.Remove(objectKey);
            return Task.CompletedTask;
        }
    }

    private sealed class AllowedSubscriptionService : ISubscriptionService
    {
        public Task EnsureNewPaidOperationAllowedAsync(CancellationToken cancellationToken) => Task.CompletedTask;
        public Task EnsureStudentCapacityAsync(int additionalStudents, CancellationToken cancellationToken) => Task.CompletedTask;
        public Task EnsureStaffCapacityAsync(CancellationToken cancellationToken) => Task.CompletedTask;
        public Task<IReadOnlyList<PlanResponse>> ListPlansAsync(CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<SubscriptionResponse?> GetAsync(CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<SubscriptionResponse> ChangeForTenantAsync(Guid tenantId, ChangeSubscriptionRequest request, Guid actorUserId, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<SubscriptionResponse> EvaluateCurrentTenantAsync(CancellationToken cancellationToken) => throw new NotImplementedException();
    }

    private Task<T> ReadAsync<T>(string sql, Guid id) => postgres.ReadAsync<T>(sql, new { id });
}
