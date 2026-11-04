using System.Data;
using Dapper;
using EduCore.Application.Abstractions;
using EduCore.Application.Abstractions.Providers;
using EduCore.Domain.Common;
using EduCore.Domain.Platform;
using EduCore.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace EduCore.Infrastructure.BackgroundJobs;

/// <summary>Queues a bounded, tenant-scoped reconciliation pass every fifteen minutes.</summary>
public sealed class PaymentReconciliationScheduler(
    EduCoreDbContext db,
    IPaymentProvider paymentProvider,
    IClock clock)
{
    private sealed record Candidate(Guid TenantId, Guid AttemptId);

    public async Task<int> SchedulePendingAsync(CancellationToken cancellationToken)
    {
        if (!paymentProvider.IsConfigured)
        {
            return 0;
        }

        var slotMinute = clock.UtcNow.Minute / 15 * 15;
        var slot = new DateTimeOffset(clock.UtcNow.Year, clock.UtcNow.Month, clock.UtcNow.Day,
            clock.UtcNow.Hour, slotMinute, 0, TimeSpan.Zero).ToString("yyyyMMddHHmm");
        var connection = db.Database.GetDbConnection();
        if (connection.State != ConnectionState.Open)
        {
            await connection.OpenAsync(cancellationToken);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.worker', 'true', true)", cancellationToken);
        await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.webhook_lookup', 'true', true)", cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(
            "SELECT pg_advisory_xact_lock(hashtextextended(@LockKey, 0))",
            new { LockKey = $"payment-reconciliation-scheduler:{slot}" },
            transaction.GetDbTransaction(), cancellationToken: cancellationToken));

        var candidates = await connection.QueryAsync<Candidate>(new CommandDefinition("""
            SELECT a.tenant_id AS "TenantId", a.id AS "AttemptId"
            FROM finance.payment_attempts a
            WHERE a.provider = @Provider
              AND a.status IN ('Created', 'Pending')
              AND NOT EXISTS (
                  SELECT 1
                  FROM platform.background_jobs j
                  WHERE j.tenant_id = a.tenant_id
                    AND j.idempotency_key = 'payment-reconcile:' || a.id::text || ':' || @Slot
              )
              AND NOT EXISTS (
                  SELECT 1
                  FROM platform.background_jobs active_job
                  WHERE active_job.tenant_id = a.tenant_id
                    AND active_job.job_type = 'payment.attempt.reconcile'
                    AND active_job.status IN ('Queued', 'Running')
                    AND active_job.payload_json ->> 'attemptId' = a.id::text
              )
            ORDER BY a.updated_at, a.created_at, a.id
            LIMIT 1000;
            """, new { Provider = paymentProvider.Name, Slot = slot },
            transaction.GetDbTransaction(), cancellationToken: cancellationToken));

        var now = clock.UtcNow;
        db.BackgroundJobs.AddRange(candidates.Select(candidate => new BackgroundJob
        {
            TenantId = candidate.TenantId,
            JobType = "payment.attempt.reconcile",
            PayloadJson = System.Text.Json.JsonSerializer.Serialize(new { attemptId = candidate.AttemptId }),
            Status = BackgroundJobStatus.Queued,
            ScheduledAt = now,
            NextAttemptAt = now,
            IdempotencyKey = $"payment-reconcile:{candidate.AttemptId:D}:{slot}",
            CreatedAt = now
        }));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return candidates.Count();
    }
}
