using System.Data;
using System.Globalization;
using System.Text.Json;
using Dapper;
using EduCore.Application.Abstractions;
using EduCore.Application.Abstractions.Providers;
using EduCore.Application.Abstractions.Services;
using EduCore.Application.Common;
using EduCore.Domain.Common;
using EduCore.Domain.Learning;
using EduCore.Domain.Notifications;
using EduCore.Domain.Platform;
using EduCore.Infrastructure.Persistence;
using EduCore.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace EduCore.Infrastructure.BackgroundJobs;

public sealed record LeasedJob(Guid Id, Guid? TenantId, string JobType, string PayloadJson, int Attempts, int MaxAttempts, string LeaseOwner);

public sealed class BackgroundJobProcessor(
    EduCoreDbContext db,
    ITenantContextAccessor tenantContext,
    IAiProvider aiProvider,
    IEmailProvider emailProvider,
    ISmsProvider smsProvider,
    IWhatsAppProvider whatsAppProvider,
    IObjectStorage objectStorage,
    ISubscriptionService subscriptions,
    IAuditWriter audit,
    IClock clock,
    ILogger<BackgroundJobProcessor> logger,
    IFinanceService? finance = null,
    IReportingService? reporting = null,
    IStudentService? students = null)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly TimeSpan LeaseRenewalInterval = TimeSpan.FromSeconds(90);

    public async Task<bool> ProcessNextAsync(string workerId, CancellationToken cancellationToken)
    {
        var job = await LeaseAsync(workerId, cancellationToken);
        if (job is null)
        {
            return false;
        }

        using var leaseCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var leaseHeartbeat = RenewLeaseAsync(job, leaseCts);

        if (job.TenantId is { } tenantId)
        {
            tenantContext.SetTenant(tenantId, 0, []);
        }

        try
        {
            if (job.JobType == "file.retention.delete")
            {
                await DeleteRetainedFileAsync(job, leaseCts.Token);
            }
            else if (job.JobType == "report.export.delete")
            {
                await DeleteExportAsync(job, leaseCts.Token);
            }
            else if (job.JobType is "report.payments.export" or "academic.students.export")
            {
                await GenerateExportAsync(job, leaseCts.Token);
            }
            else if (job.JobType == "payment.attempt.reconcile")
            {
                await ReconcilePaymentAttemptAsync(job, leaseCts.Token);
            }
            else if (job.JobType == InvoicePaidAmountRepairScheduler.JobType)
            {
                await RepairInvoicePaidAmountAsync(job, leaseCts.Token);
            }
            else
            {
                await using var transaction = await db.Database.BeginTransactionAsync(leaseCts.Token);
                try
                {
                    await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.worker', 'true', true)", leaseCts.Token);
                    if (job.TenantId is { } tenant)
                    {
                        await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.current_tenant_id', {0}, true)",
                            [tenant.ToString()], leaseCts.Token);
                    }

                    await ExecuteAsync(job, leaseCts.Token);
                    await MarkSucceededAsync(job, leaseCts.Token);
                    await db.SaveChangesAsync(leaseCts.Token);
                    await transaction.CommitAsync(leaseCts.Token);
                }
                catch
                {
                    await transaction.RollbackAsync(CancellationToken.None);
                    throw;
                }
            }

            logger.LogInformation("Completed background job {JobId} of type {JobType}.", job.Id, job.JobType);
            return true;
        }
        catch (OperationCanceledException) when (leaseCts.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            // The lease heartbeat could not renew ownership; another worker is
            // now allowed to process this job. Do not run completion/failure
            // writes against a lease we no longer own.
            logger.LogWarning("Background job {JobId} stopped after losing its lease.", job.Id);
            return true;
        }
        catch (Exception ex)
        {
            logger.LogError("Background job {JobId} of type {JobType} failed on attempt {Attempt} ({ErrorType}).",
                job.Id, job.JobType, job.Attempts, ex.GetType().Name);
            await MarkFailedAsync(job, ex, cancellationToken);
            return true;
        }
        finally
        {
            await leaseCts.CancelAsync();
            try
            {
                await leaseHeartbeat;
            }
            catch (OperationCanceledException)
            {
                // Expected when the job completed or the lease was lost.
            }

            tenantContext.Clear();
        }
    }

    private async Task GenerateExportAsync(LeasedJob job, CancellationToken cancellationToken)
    {
        var tenantId = job.TenantId ?? throw new DomainException("TENANT_REQUIRED", "An export job must be tenant-scoped.");
        using var payload = JsonDocument.Parse(job.PayloadJson);
        var root = payload.RootElement;
        var expiresAt = root.GetProperty("expiresAt").GetDateTimeOffset();
        var objectKey = root.GetProperty("objectKey").GetString()
            ?? throw new DomainException("INVALID_EXPORT_JOB", "The export job payload is incomplete.");
        if (expiresAt <= clock.UtcNow)
        {
            throw new DomainException("EXPORT_EXPIRED", "The payment export expired before it could be generated.");
        }

        byte[] content;
        await using (var readTransaction = await db.Database.BeginTransactionAsync(cancellationToken))
        {
            await BindTenantForJobAsync(tenantId, cancellationToken);
            content = job.JobType switch
            {
                "report.payments.export" => await (reporting ?? throw new InvalidOperationException("Reporting service is unavailable to the worker."))
                    .BuildPaymentExportAsync(
                        DateOnly.Parse(root.GetProperty("from").GetString()!, CultureInfo.InvariantCulture),
                        DateOnly.Parse(root.GetProperty("to").GetString()!, CultureInfo.InvariantCulture), cancellationToken),
                "academic.students.export" => await (students ?? throw new InvalidOperationException("Student service is unavailable to the worker."))
                    .BuildExportAsync(cancellationToken),
                _ => throw new DomainException("UNKNOWN_EXPORT_JOB", "The export job type is not supported.")
            };
            await readTransaction.CommitAsync(cancellationToken);
        }

        if (!objectStorage.IsConfigured)
        {
            throw new ProviderNotConfiguredException(objectStorage.Name);
        }
        if (expiresAt <= clock.UtcNow)
        {
            throw new DomainException("EXPORT_EXPIRED", "The payment export expired before it could be stored.");
        }

        await using (var stream = new MemoryStream(content, writable: false))
        {
            await objectStorage.PutObjectAsync(objectKey,
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", stream, cancellationToken);
        }
        await MarkStandaloneJobSucceededAsync(job, cancellationToken);
    }

    private async Task DeleteExportAsync(LeasedJob job, CancellationToken cancellationToken)
    {
        using var payload = JsonDocument.Parse(job.PayloadJson);
        var objectKey = payload.RootElement.GetProperty("objectKey").GetString()
            ?? throw new DomainException("INVALID_EXPORT_JOB", "The export cleanup payload is incomplete.");
        var exportJobId = payload.RootElement.GetProperty("exportJobId").GetGuid();
        var tenantId = job.TenantId ?? throw new DomainException("TENANT_REQUIRED", "An export cleanup job must be tenant-scoped.");
        await using (var transaction = await db.Database.BeginTransactionAsync(cancellationToken))
        {
            await BindTenantForJobAsync(tenantId, cancellationToken);
            var export = await db.BackgroundJobs.AsNoTracking()
                .SingleOrDefaultAsync(x => x.Id == exportJobId
                    && (x.JobType == "report.payments.export" || x.JobType == "academic.students.export"), cancellationToken);
            if (export is { Status: BackgroundJobStatus.Queued or BackgroundJobStatus.Running })
            {
                var delay = clock.UtcNow.AddMinutes(30);
                await db.Database.ExecuteSqlRawAsync("""
                    UPDATE platform.background_jobs
                    SET status = 'Queued', attempts = 0, scheduled_at = {0}, next_attempt_at = {0},
                        locked_until = NULL, lease_owner = NULL, completed_at = NULL
                    WHERE id = {1}
                    """, [delay, job.Id], cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return;
            }
            await transaction.CommitAsync(cancellationToken);
        }

        if (!objectStorage.IsConfigured)
        {
            throw new ProviderNotConfiguredException(objectStorage.Name);
        }
        // S3 DELETE is idempotent and is deliberately outside a database transaction.
        await objectStorage.DeleteAsync(objectKey, cancellationToken);
        await MarkStandaloneJobSucceededAsync(job, cancellationToken);
    }

    private async Task ReconcilePaymentAttemptAsync(LeasedJob job, CancellationToken cancellationToken)
    {
        var tenantId = job.TenantId ?? throw new DomainException("TENANT_REQUIRED", "A payment reconciliation job must be tenant-scoped.");
        var service = finance ?? throw new InvalidOperationException("Finance service is unavailable to the worker.");
        using var payload = JsonDocument.Parse(job.PayloadJson);
        var attemptId = payload.RootElement.GetProperty("attemptId").GetGuid();
        await db.Database.OpenConnectionAsync(cancellationToken);
        try
        {
            await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.current_tenant_id', {0}, false)",
                [tenantId.ToString()], cancellationToken);
            await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.worker', 'true', false)", cancellationToken);
            await service.ReconcilePaymentAttemptAsync(attemptId, cancellationToken);
        }
        finally
        {
            await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.current_tenant_id', '', false), set_config('app.worker', 'false', false)",
                CancellationToken.None);
            await db.Database.CloseConnectionAsync();
        }
        await MarkStandaloneJobSucceededAsync(job, cancellationToken);
    }

    private async Task RepairInvoicePaidAmountAsync(LeasedJob job, CancellationToken cancellationToken)
    {
        var tenantId = job.TenantId ?? throw new DomainException("TENANT_REQUIRED", "A paid_amount repair job must be tenant-scoped.");
        var service = finance ?? throw new InvalidOperationException("Finance service is unavailable to the worker.");
        using var payload = JsonDocument.Parse(job.PayloadJson);
        var invoiceId = payload.RootElement.GetProperty("invoiceId").GetGuid();
        await db.Database.OpenConnectionAsync(cancellationToken);
        try
        {
            await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.current_tenant_id', {0}, false)",
                [tenantId.ToString()], cancellationToken);
            await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.worker', 'true', false)", cancellationToken);
            await service.RepairInvoicePaidAmountAsync(invoiceId, cancellationToken);
        }
        finally
        {
            await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.current_tenant_id', '', false), set_config('app.worker', 'false', false)",
                CancellationToken.None);
            await db.Database.CloseConnectionAsync();
        }
        await MarkStandaloneJobSucceededAsync(job, cancellationToken);
    }

    private async Task BindTenantForJobAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.current_tenant_id', {0}, true)",
            [tenantId.ToString()], cancellationToken);
        await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.worker', 'true', true)", cancellationToken);
    }

    private async Task MarkStandaloneJobSucceededAsync(LeasedJob job, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.worker', 'true', true)", cancellationToken);
        if (job.TenantId is { } tenantId)
        {
            await BindTenantForJobAsync(tenantId, cancellationToken);
        }
        await MarkSucceededAsync(job, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private async Task DeleteRetainedFileAsync(LeasedJob job, CancellationToken cancellationToken)
    {
        var tenantId = job.TenantId
            ?? throw new DomainException("TENANT_REQUIRED", "A file-retention job must be tenant-scoped.");
        using var payload = JsonDocument.Parse(job.PayloadJson);
        var fileId = payload.RootElement.GetProperty("fileObjectId").GetGuid();
        var lockKey = $"retention-file:{tenantId:N}:{fileId:N}";
        var connection = db.Database.GetDbConnection();
        var connectionWasOpen = connection.State == ConnectionState.Open;
        await db.Database.OpenConnectionAsync(cancellationToken);
        try
        {
            await connection.ExecuteAsync(new CommandDefinition(
                "SELECT pg_advisory_lock(hashtextextended(@lockKey, 0))", new { lockKey }, cancellationToken: cancellationToken));

            string? objectKey;
            bool preserveForLegalHold;
            await using (var lookupTransaction = await db.Database.BeginTransactionAsync(cancellationToken))
            {
                await db.Database.ExecuteSqlRawAsync(
                    "SELECT set_config('app.current_tenant_id', {0}, true)", [tenantId.ToString()], cancellationToken);
                await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.worker', 'true', true)", cancellationToken);
                var file = await db.FileObjects.AsNoTracking().SingleOrDefaultAsync(x => x.Id == fileId, cancellationToken);
                if (file is not null && file.Status != FileStatus.Deleted)
                {
                    throw new DomainException("FILE_NOT_MARKED_FOR_RETENTION", "A file must be marked deleted by retention before storage cleanup.");
                }

                preserveForLegalHold = await db.LegalHolds.AsNoTracking().AnyAsync(x => x.TenantId == tenantId &&
                    x.ReleasedAt == null && ((x.EntityType == "FileObject" && x.EntityId == fileId) ||
                        (x.EntityType == "VideoAsset" && db.VideoAssets.Any(video => video.Id == x.EntityId && video.FileObjectId == fileId))),
                    cancellationToken);
                objectKey = preserveForLegalHold ? null : file?.ObjectKey;
                await lookupTransaction.CommitAsync(cancellationToken);
            }

            if (preserveForLegalHold)
            {
                await using var heldTransaction = await db.Database.BeginTransactionAsync(cancellationToken);
                await db.Database.ExecuteSqlRawAsync(
                    "SELECT set_config('app.current_tenant_id', {0}, true)", [tenantId.ToString()], cancellationToken);
                await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.worker', 'true', true)", cancellationToken);
                var heldFile = await db.FileObjects.SingleOrDefaultAsync(x => x.Id == fileId, cancellationToken);
                if (heldFile is not null)
                {
                    var priorStatus = payload.RootElement.TryGetProperty("priorFileStatus", out var fileStatus)
                        ? (FileStatus)fileStatus.GetInt32()
                        : FileStatus.Uploaded;
                    heldFile.Status = priorStatus;
                    heldFile.DeletedAt = null;
                    var heldVideo = await db.VideoAssets.SingleOrDefaultAsync(x => x.FileObjectId == fileId, cancellationToken);
                    if (heldVideo is not null && payload.RootElement.TryGetProperty("priorVideoStatus", out var videoStatus) &&
                        videoStatus.ValueKind == JsonValueKind.Number)
                    {
                        heldVideo.Status = (VideoStatus)videoStatus.GetInt32();
                    }
                    await audit.WriteAsync(tenantId, null, AuditActorType.System,
                        "file.retention.deletion_cancelled_legal_hold", "FileObject", fileId,
                        null, new { legalHold = true }, null, null, cancellationToken);
                }
                await MarkSucceededAsync(job, cancellationToken);
                await db.SaveChangesAsync(cancellationToken);
                await heldTransaction.CommitAsync(cancellationToken);
                return;
            }

            if (objectKey is not null)
            {
                if (!objectStorage.IsConfigured)
                {
                    throw new ProviderNotConfiguredException(objectStorage.Name);
                }

                // Object storage calls stay outside the database transaction. The
                // idempotent delete can be retried after a worker crash.
                await objectStorage.DeleteAsync(objectKey, cancellationToken);
            }

            await using var finalizeTransaction = await db.Database.BeginTransactionAsync(cancellationToken);
            await db.Database.ExecuteSqlRawAsync(
                "SELECT set_config('app.current_tenant_id', {0}, true)", [tenantId.ToString()], cancellationToken);
            await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.worker', 'true', true)", cancellationToken);
            var trackedFile = await db.FileObjects.SingleOrDefaultAsync(x => x.Id == fileId, cancellationToken);
            if (trackedFile is not null)
            {
                var videos = await db.VideoAssets.Where(x => x.FileObjectId == fileId).ToListAsync(cancellationToken);
                db.VideoAssets.RemoveRange(videos);
                db.FileObjects.Remove(trackedFile);
                await audit.WriteAsync(tenantId, null, AuditActorType.System, "file.retention.deleted",
                    "FileObject", fileId, null, new { trackedFile.ContentType, trackedFile.SizeBytes }, null, null, cancellationToken);
                await db.SaveChangesAsync(cancellationToken);
            }

            await MarkSucceededAsync(job, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            await finalizeTransaction.CommitAsync(cancellationToken);
        }
        finally
        {
            await connection.ExecuteAsync(new CommandDefinition(
                "SELECT pg_advisory_unlock(hashtextextended(@lockKey, 0))", new { lockKey }, cancellationToken: CancellationToken.None));
            if (!connectionWasOpen)
            {
                await db.Database.CloseConnectionAsync();
            }
        }
    }

    private async Task RenewLeaseAsync(LeasedJob job, CancellationTokenSource leaseCts)
    {
        var cancellationToken = leaseCts.Token;
        try
        {
            using var timer = new PeriodicTimer(LeaseRenewalInterval);
            while (await timer.WaitForNextTickAsync(cancellationToken))
            {
                if (!await TryRenewLeaseAsync(job, cancellationToken))
                {
                    logger.LogWarning("Background job {JobId} lease is no longer owned by {LeaseOwner}; cancellation requested.",
                        job.Id, job.LeaseOwner);
                    leaseCts.Cancel();
                    return;
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Normal completion path.
        }
        catch (Exception exception)
        {
            // A heartbeat failure is treated as lease loss. Continuing could
            // let two workers mutate the same job.
            logger.LogError(exception, "Background job {JobId} lease renewal failed.", job.Id);
            leaseCts.Cancel();
        }
    }

    internal async Task<bool> TryRenewLeaseAsync(LeasedJob job, CancellationToken cancellationToken)
    {
        // A dedicated connection avoids using the scoped DbContext while job
        // code is also using it. The lease is five minutes; renew well before
        // expiry.
        await using var connection = new NpgsqlConnection(db.Database.GetConnectionString());
        await connection.OpenAsync(cancellationToken);
        // The claim transaction's app.worker setting is local to that
        // transaction, so this fresh connection must establish it before the
        // RLS worker policy will allow the renewal update.
        await connection.ExecuteAsync(new CommandDefinition(
            "SELECT set_config('app.worker', 'true', false)", cancellationToken: cancellationToken));
        var rows = await connection.ExecuteAsync(new CommandDefinition(
            """
            UPDATE platform.background_jobs
            SET locked_until = now() + interval '5 minutes'
            WHERE id = @Id AND status = 'Running' AND lease_owner = @LeaseOwner
            """,
            new { job.Id, job.LeaseOwner }, cancellationToken: cancellationToken));
        return rows == 1;
    }

    private async Task<LeasedJob?> LeaseAsync(string workerId, CancellationToken cancellationToken)
    {
        var connection = db.Database.GetDbConnection();
        if (connection.State != ConnectionState.Open)
        {
            await connection.OpenAsync(cancellationToken);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Database.ExecuteSqlRawAsync(
            "SELECT set_config('app.worker', 'true', true)", cancellationToken);

        // A crashed worker leaves a Running row behind. Reclaim expired leases,
        // and dead-letter them once their configured attempt budget is exhausted.
        await connection.ExecuteAsync(new CommandDefinition("""
            UPDATE platform.background_jobs
            SET status = 'DeadLettered', completed_at = now(), locked_until = NULL,
                lease_owner = NULL, next_attempt_at = NULL,
                last_error = COALESCE(last_error, 'Worker lease expired after the maximum attempts.')
            WHERE attempts >= max_attempts
              AND ((status = 'Queued' AND scheduled_at <= now()
                    AND (next_attempt_at IS NULL OR next_attempt_at <= now()))
                   OR (status = 'Running' AND locked_until < now()));
            """, cancellationToken: cancellationToken));

        const string sql = """
            WITH picked AS (
                SELECT id
                FROM platform.background_jobs
                WHERE attempts < max_attempts
                  AND ((status = 'Queued' AND scheduled_at <= now()
                        AND (next_attempt_at IS NULL OR next_attempt_at <= now()))
                       OR (status = 'Running' AND locked_until < now()))
                ORDER BY scheduled_at, created_at
                FOR UPDATE SKIP LOCKED
                LIMIT 1
            )
            UPDATE platform.background_jobs j
            SET status = 'Running',
                attempts = j.attempts + 1,
                locked_until = now() + interval '5 minutes',
                lease_owner = @WorkerId
            FROM picked
            WHERE j.id = picked.id
            RETURNING j.id AS "Id", j.tenant_id AS "TenantId", j.job_type AS "JobType",
                      j.payload_json AS "PayloadJson", j.attempts AS "Attempts", j.max_attempts AS "MaxAttempts",
                      j.lease_owner AS "LeaseOwner";
            """;

        var job = await connection.QuerySingleOrDefaultAsync<LeasedJob>(new CommandDefinition(
            sql, new { WorkerId = workerId }, transaction.GetDbTransaction(), cancellationToken: cancellationToken));
        await transaction.CommitAsync(cancellationToken);
        return job;
    }

    private async Task ExecuteAsync(LeasedJob job, CancellationToken cancellationToken)
    {
        switch (job.JobType)
        {
            case "ai.exam.generate":
                await GenerateExamAsync(job.PayloadJson, cancellationToken);
                break;
            case "notification.send":
                await SendNotificationAsync(job.PayloadJson, cancellationToken);
                break;
            case "subscription.evaluate":
                await subscriptions.EvaluateCurrentTenantAsync(cancellationToken);
                break;
            case "platform.retention.cleanup":
                await CleanupOperationalDataAsync(job, cancellationToken);
                break;
            default:
                throw new DomainException("UNKNOWN_JOB_TYPE", $"No handler is registered for job type '{job.JobType}'.");
        }
    }

    private async Task CleanupOperationalDataAsync(LeasedJob job, CancellationToken cancellationToken)
    {
        if (job.TenantId is not null)
        {
            throw new DomainException("PLATFORM_JOB_TENANT_INVALID", "Operational cleanup must be a platform-scoped job.");
        }

        var connection = db.Database.GetDbConnection();
        var transaction = db.Database.CurrentTransaction?.GetDbTransaction()
            ?? throw new InvalidOperationException("Operational cleanup requires the worker transaction.");
        // Direct DELETE on identity.sessions is revoked from educore_app (H-01).
        // Retention goes through the migrator-owned SECURITY DEFINER helper.
        var sessionsDeleted = await connection.ExecuteScalarAsync<int>(new CommandDefinition("""
            SELECT identity.purge_expired_sessions(1000);
            """, transaction: transaction, cancellationToken: cancellationToken));
        var outboxDeleted = await connection.ExecuteAsync(new CommandDefinition("""
            WITH expired AS (
                SELECT id FROM platform.outbox_events
                WHERE status IN ('Published', 'Failed', 'DeadLettered')
                  AND COALESCE(published_at, occurred_at) < now() - interval '30 days'
                ORDER BY COALESCE(published_at, occurred_at), id
                LIMIT 1000
                FOR UPDATE SKIP LOCKED
            )
            DELETE FROM platform.outbox_events o USING expired e WHERE o.id = e.id;
            """, transaction: transaction, cancellationToken: cancellationToken));
        var jobsDeleted = await connection.ExecuteAsync(new CommandDefinition("""
            WITH expired AS (
                SELECT id FROM platform.background_jobs
                WHERE status IN ('Succeeded', 'Failed', 'DeadLettered', 'Cancelled')
                  AND COALESCE(completed_at, created_at) < now() - interval '30 days'
                ORDER BY COALESCE(completed_at, created_at), id
                LIMIT 1000
                FOR UPDATE SKIP LOCKED
            )
            DELETE FROM platform.background_jobs j USING expired e WHERE j.id = e.id;
            """, transaction: transaction, cancellationToken: cancellationToken));
        var idempotencyDeleted = await connection.ExecuteAsync(new CommandDefinition("""
            WITH expired AS (
                SELECT id FROM platform.idempotency_records
                WHERE expires_at < now()
                ORDER BY expires_at, id
                LIMIT 1000
            )
            DELETE FROM platform.idempotency_records i USING expired e WHERE i.id = e.id;
            """, transaction: transaction, cancellationToken: cancellationToken));

        logger.LogInformation(
            "Operational retention cleanup {JobId} removed {SessionCount} sessions, {OutboxCount} outbox rows, {JobCount} completed jobs, and {IdempotencyCount} expired idempotency rows.",
            job.Id, sessionsDeleted, outboxDeleted, jobsDeleted, idempotencyDeleted);
        if (sessionsDeleted == 1000 || outboxDeleted == 1000 || jobsDeleted == 1000 || idempotencyDeleted == 1000)
        {
            var now = clock.UtcNow;
            db.BackgroundJobs.Add(new BackgroundJob
            {
                JobType = "platform.retention.cleanup",
                PayloadJson = "{}",
                Status = BackgroundJobStatus.Queued,
                ScheduledAt = now,
                NextAttemptAt = now,
                IdempotencyKey = $"platform-retention-continuation:{Guid.NewGuid():N}",
                CreatedAt = now
            });
        }
    }

    private async Task GenerateExamAsync(string payloadJson, CancellationToken cancellationToken)
    {
        var payload = JsonDocument.Parse(payloadJson).RootElement;
        var aiJobId = payload.GetProperty("aiJobId").GetGuid();
        var job = await db.AiJobs.SingleOrDefaultAsync(x => x.Id == aiJobId, cancellationToken)
            ?? throw new DomainException("AI_JOB_NOT_FOUND", "AI job not found.");

        var input = JsonDocument.Parse(job.InputJson).RootElement;
        var sourceMaterial = input.TryGetProperty("sourceMaterial", out var sourceElement) &&
                             sourceElement.ValueKind == JsonValueKind.String
            ? sourceElement.GetString()
            : null;
        int? easyCount = input.TryGetProperty("easyCount", out var ec) && ec.ValueKind == JsonValueKind.Number ? ec.GetInt32() : null;
        int? mediumCount = input.TryGetProperty("mediumCount", out var mc) && mc.ValueKind == JsonValueKind.Number ? mc.GetInt32() : null;
        int? hardCount = input.TryGetProperty("hardCount", out var hc) && hc.ValueKind == JsonValueKind.Number ? hc.GetInt32() : null;
        IReadOnlyList<string>? questionTypes = input.TryGetProperty("questionTypes", out var qt) && qt.ValueKind == JsonValueKind.Array
            ? qt.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()!).ToList()
            : null;
        var allowGeneralKnowledge = !input.TryGetProperty("allowGeneralKnowledge", out var agk) || agk.ValueKind != JsonValueKind.False;

        var request = new AiExamRequest(
            input.GetProperty("subject").GetString() ?? "General",
            input.GetProperty("topic").GetString() ?? "General",
            input.GetProperty("questionCount").GetInt32(),
            input.GetProperty("totalMarks").GetDecimal(),
            input.TryGetProperty("instructions", out var instructions) ? instructions.GetString() : null,
            sourceMaterial,
            easyCount,
            mediumCount,
            hardCount,
            questionTypes,
            allowGeneralKnowledge);

        job.Status = AiJobStatus.Running;
        await db.SaveChangesAsync(cancellationToken);
        try
        {
            // Defense in depth for jobs queued before the input guard existed
            // or inserted by a future code path: re-check immediately before
            // provider dispatch. The failure message never contains the input.
            AiInputPrivacy.EnsureAllowed(
                request.Subject, request.Topic, request.Instructions, request.SourceMaterial);

            var result = await aiProvider.GenerateExamAsync(request, cancellationToken);
            var generated = AiExamOutputParser.Parse(result.Json);
            job.OutputJson = result.Json;
            job.Model = result.Model;
            job.PromptTokens = result.PromptTokens;
            job.CompletionTokens = result.CompletionTokens;
            job.CostUsd = result.CostUsd;
            job.Status = AiJobStatus.Completed;
            job.Error = null;
            job.RetentionDeleteAfter = clock.UtcNow.AddDays(30);

            if (input.TryGetProperty("examId", out var examElement) && examElement.TryGetGuid(out var examId))
            {
                var exam = await db.Exams.SingleOrDefaultAsync(x => x.Id == examId, cancellationToken);
                if (exam is not null && exam.Status == Domain.Common.ExamStatus.Draft)
                {
                    var existing = await db.ExamQuestions.Where(x => x.ExamId == examId).ToListAsync(cancellationToken);
                    db.ExamQuestions.RemoveRange(existing);
                    var order = 1;
                    foreach (var question in generated.Questions)
                    {
                        db.ExamQuestions.Add(new Domain.Exams.ExamQuestion
                        {
                            TenantId = exam.TenantId,
                            ExamId = exam.Id,
                            SortOrder = order++,
                            Text = question.Text,
                            Marks = Money.Round(question.Marks),
                            QuestionType = question.QuestionType,
                            Difficulty = question.Difficulty,
                            Options = question.Options?.ToList() ?? [],
                            AnswerKey = question.AnswerKey,
                            CreatedAt = clock.UtcNow,
                            UpdatedAt = clock.UtcNow
                        });
                    }
                    exam.TotalMarks = Money.Round(generated.Questions.Sum(x => x.Marks));
                    exam.Title = string.IsNullOrWhiteSpace(exam.Title) ? generated.Title : exam.Title;
                }
            }

            await audit.WriteAsync(job.TenantId, null, AuditActorType.System, "ai.exam.generated", "AiJob", job.Id,
                null, new { job.Model, job.PromptTokens, job.CompletionTokens, job.CostUsd }, null, null, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            job.Status = AiJobStatus.Failed;
            job.Error = ex.Message.Length > 4000 ? ex.Message[..4000] : ex.Message;
            await db.SaveChangesAsync(CancellationToken.None);
            throw;
        }
    }

    private async Task SendNotificationAsync(string payloadJson, CancellationToken cancellationToken)
    {
        var payload = JsonDocument.Parse(payloadJson).RootElement;
        var notificationId = payload.GetProperty("notificationId").GetGuid();
        var notification = await db.Notifications.SingleOrDefaultAsync(x => x.Id == notificationId, cancellationToken)
            ?? throw new DomainException("NOTIFICATION_NOT_FOUND", "Notification not found.");
        if (notification.Status is NotificationStatus.Sent or NotificationStatus.Simulated)
        {
            return;
        }

        if (notification.Channel is NotificationChannel.Sms or NotificationChannel.WhatsApp && notification.StudentId is null)
        {
            notification.Status = NotificationStatus.Failed;
            notification.Error = "Student or guardian messages require a student record with recorded channel consent.";
            await db.SaveChangesAsync(cancellationToken);
            return;
        }
        if (notification.StudentId is { } studentId)
        {
            var student = await db.Students.AsNoTracking().SingleOrDefaultAsync(x => x.Id == studentId, cancellationToken);
            var optedIn = await db.CommunicationPreferences.AsNoTracking().AnyAsync(x =>
                x.StudentId == studentId && x.Channel == notification.Channel && x.OptIn, cancellationToken);
            var currentRecipient = notification.Channel switch
            {
                NotificationChannel.Email => student?.GuardianEmail,
                NotificationChannel.Sms or NotificationChannel.WhatsApp => student?.GuardianPhone,
                _ => null
            };
            var recipientStillMatches = notification.Channel == NotificationChannel.Email
                ? string.Equals(currentRecipient?.Trim(), notification.Recipient.Trim(), StringComparison.OrdinalIgnoreCase)
                : string.Equals(currentRecipient?.Trim(), notification.Recipient.Trim(), StringComparison.Ordinal);
            if (!optedIn || !recipientStillMatches)
            {
                notification.Status = NotificationStatus.Failed;
                notification.Error = "Communication consent is absent, withdrawn, or the stored guardian contact has changed.";
                await db.SaveChangesAsync(cancellationToken);
                return;
            }
        }

        ProviderSendResult result;
        switch (notification.Channel)
        {
            case NotificationChannel.Email:
                result = await emailProvider.SendAsync(notification.Recipient, notification.Subject ?? "EduCore notification",
                    $"<p>{System.Net.WebUtility.HtmlEncode(notification.Body)}</p>", notification.Body, cancellationToken);
                break;
            case NotificationChannel.Sms:
                result = await smsProvider.SendAsync(notification.Recipient, notification.Body, cancellationToken);
                break;
            case NotificationChannel.WhatsApp:
                result = await whatsAppProvider.SendAsync(notification.Recipient, notification.Template,
                    new Dictionary<string, string> { ["body"] = notification.Body }, cancellationToken);
                break;
            default:
                throw new DomainException("UNKNOWN_NOTIFICATION_CHANNEL", "Unsupported notification channel.");
        }

        if (!result.Sent)
        {
            notification.Status = NotificationStatus.Failed;
            notification.Error = result.Error ?? "Provider delivery failed.";
            await db.SaveChangesAsync(cancellationToken);
            throw new DomainException("NOTIFICATION_DELIVERY_FAILED", notification.Error);
        }

        notification.Status = result.Simulated ? NotificationStatus.Simulated : NotificationStatus.Sent;
        notification.ProviderMessageId = result.ProviderMessageId;
        notification.SentAt = clock.UtcNow;
        notification.Error = null;
    }

    private async Task MarkSucceededAsync(LeasedJob job, CancellationToken cancellationToken)
    {
        await db.Database.ExecuteSqlRawAsync(
            "SELECT set_config('app.worker', 'true', true)", cancellationToken);
        var rows = await db.Database.ExecuteSqlRawAsync(
            "UPDATE platform.background_jobs SET status = 'Succeeded', completed_at = now(), locked_until = NULL, lease_owner = NULL, last_error = NULL WHERE id = {0} AND status = 'Running' AND lease_owner = {1}",
            [job.Id, job.LeaseOwner], cancellationToken);
        if (rows == 0)
        {
            logger.LogWarning("Background job {JobId} was not marked succeeded because lease {LeaseOwner} no longer owns it.",
                job.Id, job.LeaseOwner);
        }
    }

    private async Task MarkFailedAsync(LeasedJob job, Exception exception, CancellationToken cancellationToken)
    {
        var message = exception is DomainException domainException
            ? $"The job failed with domain error {domainException.Code}."
            : "The job failed. Inspect provider and worker telemetry using the job ID.";
        var backoffSeconds = Math.Min(3600, (int)Math.Pow(2, Math.Min(job.Attempts, 10)) * 10);
        var delaySeconds = Math.Max(1, (int)(backoffSeconds * (0.75 + Random.Shared.NextDouble() * 0.5)));
        var deadLetter = job.Attempts >= job.MaxAttempts;

        var connection = db.Database.GetDbConnection();
        if (connection.State != ConnectionState.Open)
        {
            await connection.OpenAsync(cancellationToken);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Database.ExecuteSqlRawAsync(
            "SELECT set_config('app.worker', 'true', true)", cancellationToken);
        if (job.TenantId is { } tenantId)
        {
            await db.Database.ExecuteSqlRawAsync(
                "SELECT set_config('app.current_tenant_id', {0}, true)", [tenantId.ToString()], cancellationToken);
        }

        var updated = await connection.ExecuteAsync(new CommandDefinition("""
            UPDATE platform.background_jobs
            SET status = @Status,
                next_attempt_at = CASE WHEN @DeadLetter THEN NULL ELSE now() + make_interval(secs => @DelaySeconds) END,
                completed_at = CASE WHEN @DeadLetter THEN now() ELSE NULL END,
                locked_until = NULL,
                lease_owner = NULL,
                last_error = @LastError
            WHERE id = @Id AND status = 'Running' AND lease_owner = @LeaseOwner;
            """,
            new
            {
                Id = job.Id,
                Status = deadLetter ? "DeadLettered" : "Queued",
                DeadLetter = deadLetter,
                DelaySeconds = delaySeconds,
                LastError = message,
                job.LeaseOwner
            },
            transaction: transaction.GetDbTransaction(), cancellationToken: cancellationToken));

        if (updated == 0)
        {
            await transaction.RollbackAsync(CancellationToken.None);
            logger.LogWarning("Background job {JobId} failure was not recorded because lease {LeaseOwner} no longer owns it.",
                job.Id, job.LeaseOwner);
            return;
        }

        if (deadLetter && job.TenantId is { } scopedTenant)
        {
            try
            {
                using var payload = JsonDocument.Parse(job.PayloadJson);
                var root = payload.RootElement;
                if (job.JobType == "ai.exam.generate" && root.TryGetProperty("aiJobId", out var aiId) && aiId.TryGetGuid(out var aiJobId))
                {
                    await connection.ExecuteAsync(new CommandDefinition("""
                        UPDATE learning.ai_jobs
                        SET status = 'Failed', error = @LastError, updated_at = now()
                        WHERE tenant_id = @TenantId AND id = @Id
                          AND status NOT IN ('Completed','Approved','Rejected','Cancelled');
                        """, new { TenantId = scopedTenant, Id = aiJobId, LastError = message },
                        transaction.GetDbTransaction(), cancellationToken: cancellationToken));
                }
                else if (job.JobType == "notification.send" && root.TryGetProperty("notificationId", out var notificationIdElement) &&
                         notificationIdElement.TryGetGuid(out var notificationId))
                {
                    await connection.ExecuteAsync(new CommandDefinition("""
                        UPDATE notifications.notifications
                        SET status = 'Failed', error = @LastError, updated_at = now()
                        WHERE tenant_id = @TenantId AND id = @Id AND status NOT IN ('Sent','Simulated');
                        """, new { TenantId = scopedTenant, Id = notificationId, LastError = message },
                        transaction.GetDbTransaction(), cancellationToken: cancellationToken));
                }
            }
            catch (JsonException)
            {
                // Preserve the queue failure state even if a malformed payload
                // prevents updating its associated feature record.
            }
        }

        await transaction.CommitAsync(cancellationToken);
    }
}
