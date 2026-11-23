using System.Data;
using Dapper;
using EduCore.Application.Abstractions;
using EduCore.Domain.Common;
using EduCore.Domain.Platform;
using EduCore.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace EduCore.Infrastructure.BackgroundJobs;

/// <summary>
/// Schedules a bounded repair pass that recomputes invoice paid_amount from
/// allocations for completed/reversed payment lineage (ADR-007 cache repair).
/// </summary>
public sealed class InvoicePaidAmountRepairScheduler(EduCoreDbContext db, IClock clock)
{
    public const string JobType = "finance.invoice.paid_amount.repair";
    public const int BatchSize = 500;

    private sealed record DriftRow(Guid TenantId, Guid InvoiceId, decimal CachedPaid, decimal DerivedPaid);

    public async Task<int> ScheduleAsync(CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var day = now.UtcDateTime.ToString("yyyyMMdd");
        var connection = db.Database.GetDbConnection();
        if (connection.State != ConnectionState.Open)
        {
            await connection.OpenAsync(cancellationToken);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.worker', 'true', true)", cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(
            "SELECT pg_advisory_xact_lock(hashtextextended(@LockKey, 0))",
            new { LockKey = $"invoice-paid-amount-repair:{day}" },
            transaction.GetDbTransaction(), cancellationToken: cancellationToken));

        if (await connection.ExecuteScalarAsync<long>(new CommandDefinition("""
            SELECT count(*) FROM platform.background_jobs
            WHERE job_type = @JobType
              AND status IN ('Queued', 'Running')
              AND idempotency_key LIKE @Prefix
            """,
            new { JobType, Prefix = $"paid-amount-repair:{day}:%" },
            transaction.GetDbTransaction(), cancellationToken: cancellationToken)) > 0)
        {
            await transaction.CommitAsync(cancellationToken);
            return 0;
        }

        var drifted = (await connection.QueryAsync<DriftRow>(new CommandDefinition("""
            SELECT i.tenant_id AS "TenantId",
                   i.id AS "InvoiceId",
                   i.paid_amount AS "CachedPaid",
                   derived.paid AS "DerivedPaid"
            FROM finance.invoices i
            CROSS JOIN LATERAL (
                SELECT COALESCE(round(sum(a.amount - a.reversed_amount)::numeric, 2), 0) AS paid
                FROM finance.payment_allocations a
                INNER JOIN finance.payments p
                    ON p.id = a.payment_id AND p.tenant_id = a.tenant_id
                WHERE a.invoice_id = i.id
                  AND a.tenant_id = i.tenant_id
                  AND p.status IN ('Completed', 'Reversed')
            ) derived
            WHERE i.status NOT IN ('Draft', 'Void')
              AND (
                    i.paid_amount <> derived.paid
                 OR (derived.paid <= 0 AND i.status <> 'Issued')
                 OR (derived.paid > 0 AND derived.paid < i.total_amount AND i.status <> 'PartiallyPaid')
                 OR (derived.paid >= i.total_amount AND i.status <> 'Paid')
              )
            ORDER BY i.tenant_id, i.id
            LIMIT @Limit
            """,
            new { Limit = BatchSize },
            transaction.GetDbTransaction(), cancellationToken: cancellationToken))).ToList();

        if (drifted.Count == 0)
        {
            await transaction.CommitAsync(cancellationToken);
            return 0;
        }

        db.BackgroundJobs.AddRange(drifted.Select((row, index) => new BackgroundJob
        {
            TenantId = row.TenantId,
            JobType = JobType,
            PayloadJson = System.Text.Json.JsonSerializer.Serialize(new
            {
                invoiceId = row.InvoiceId,
                cachedPaid = row.CachedPaid,
                derivedPaid = row.DerivedPaid
            }),
            Status = BackgroundJobStatus.Queued,
            ScheduledAt = now,
            NextAttemptAt = now,
            IdempotencyKey = $"paid-amount-repair:{day}:{row.InvoiceId:D}",
            CreatedAt = now
        }));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return drifted.Count;
    }
}
