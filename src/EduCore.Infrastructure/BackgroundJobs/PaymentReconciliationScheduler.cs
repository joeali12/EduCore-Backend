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
    /// <summary>Pending attempts older than this are cancelled and no longer scheduled.</summary>
    public static readonly TimeSpan MaxPendingAge = TimeSpan.FromDays(7);

    /// <summary>Placeholder checkout attempts older than this are abandoned.</summary>
    public static readonly TimeSpan PlaceholderAbandonAge = TimeSpan.FromHours(24);

    /// <summary>Minimum gap after a reconcile touch before the attempt is eligible again.</summary>
    public static readonly TimeSpan ReconcileBackoff = TimeSpan.FromMinutes(15);

    /// <summary>Dead-lettered reconcile jobs for one attempt before terminal abandon.</summary>
    public const int MaxDeadLetterReconcileJobs = 5;

    private sealed record Candidate(Guid TenantId, Guid AttemptId);

    public async Task<int> SchedulePendingAsync(CancellationToken cancellationToken)
    {
        if (!paymentProvider.IsConfigured)
        {
            return 0;
        }

        var now = clock.UtcNow;
        var slotMinute = now.Minute / 15 * 15;
        var slot = new DateTimeOffset(now.Year, now.Month, now.Day,
            now.Hour, slotMinute, 0, TimeSpan.Zero).ToString("yyyyMMddHHmm");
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

        // Terminal abandonment: old placeholders and aged pending attempts must
        // not keep occupying the LIMIT 1000 window forever. SELECT uses the
        // webhook_lookup policy; UPDATEs are applied per tenant so tenant RLS
        // WITH CHECK succeeds without a cross-tenant write policy.
        var abandonCandidates = (await connection.QueryAsync<Candidate>(new CommandDefinition("""
            SELECT a.tenant_id AS "TenantId", a.id AS "AttemptId"
            FROM finance.payment_attempts a
            WHERE a.provider = @Provider
              AND a.status IN ('Created', 'Pending')
              AND (
                    a.created_at < @MaxAgeCutoff
                 OR (a.provider_order_id LIKE 'pending:%' AND a.created_at < @PlaceholderCutoff)
                 OR (
                      SELECT count(*)::int
                      FROM platform.background_jobs j
                      WHERE j.tenant_id = a.tenant_id
                        AND j.job_type = 'payment.attempt.reconcile'
                        AND j.status = 'DeadLettered'
                        AND j.payload_json ->> 'attemptId' = a.id::text
                    ) >= @MaxDeadLetters
              )
            """,
            new
            {
                Provider = paymentProvider.Name,
                MaxAgeCutoff = now - MaxPendingAge,
                PlaceholderCutoff = now - PlaceholderAbandonAge,
                MaxDeadLetters = MaxDeadLetterReconcileJobs
            },
            transaction.GetDbTransaction(), cancellationToken: cancellationToken))).ToList();

        foreach (var group in abandonCandidates.GroupBy(x => x.TenantId))
        {
            await connection.ExecuteAsync(new CommandDefinition(
                "SELECT set_config('app.current_tenant_id', @TenantId, true)",
                new { TenantId = group.Key.ToString() },
                transaction.GetDbTransaction(), cancellationToken: cancellationToken));
            await connection.ExecuteAsync(new CommandDefinition("""
                UPDATE finance.payment_attempts
                SET status = 'Cancelled', updated_at = @Now
                WHERE tenant_id = @TenantId
                  AND id = ANY(@Ids)
                """,
                new { TenantId = group.Key, Ids = group.Select(x => x.AttemptId).ToArray(), Now = now },
                transaction.GetDbTransaction(), cancellationToken: cancellationToken));
        }

        await connection.ExecuteAsync(new CommandDefinition(
            "SELECT set_config('app.current_tenant_id', '', true)",
            transaction: transaction.GetDbTransaction(), cancellationToken: cancellationToken));

        var candidates = await connection.QueryAsync<Candidate>(new CommandDefinition("""
            SELECT a.tenant_id AS "TenantId", a.id AS "AttemptId"
            FROM finance.payment_attempts a
            WHERE a.provider = @Provider
              AND a.status IN ('Created', 'Pending')
              AND a.created_at >= @MaxAgeCutoff
              AND NOT (a.provider_order_id LIKE 'pending:%' AND a.created_at < @PlaceholderCutoff)
              AND (
                    SELECT count(*)::int
                    FROM platform.background_jobs j
                    WHERE j.tenant_id = a.tenant_id
                      AND j.job_type = 'payment.attempt.reconcile'
                      AND j.status = 'DeadLettered'
                      AND j.payload_json ->> 'attemptId' = a.id::text
                  ) < @MaxDeadLetters
              AND NOT EXISTS (
                  SELECT 1
                  FROM platform.background_jobs recent
                  WHERE recent.tenant_id = a.tenant_id
                    AND recent.job_type = 'payment.attempt.reconcile'
                    AND recent.payload_json ->> 'attemptId' = a.id::text
                    AND recent.status IN ('Succeeded', 'Failed', 'DeadLettered')
                    AND recent.created_at > @BackoffCutoff
              )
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
            ORDER BY
              CASE WHEN a.provider_order_id LIKE 'pending:%' THEN 1 ELSE 0 END,
              a.updated_at,
              a.created_at,
              a.id
            LIMIT 1000;
            """, new
            {
                Provider = paymentProvider.Name,
                Slot = slot,
                MaxAgeCutoff = now - MaxPendingAge,
                PlaceholderCutoff = now - PlaceholderAbandonAge,
                BackoffCutoff = now - ReconcileBackoff,
                MaxDeadLetters = MaxDeadLetterReconcileJobs
            },
            transaction.GetDbTransaction(), cancellationToken: cancellationToken));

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
