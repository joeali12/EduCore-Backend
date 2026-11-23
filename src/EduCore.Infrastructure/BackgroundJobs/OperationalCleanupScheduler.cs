using System.Data;
using Dapper;
using EduCore.Application.Abstractions;
using EduCore.Domain.Common;
using EduCore.Domain.Platform;
using EduCore.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace EduCore.Infrastructure.BackgroundJobs;

/// <summary>Enqueues one platform cleanup job per UTC day.</summary>
public sealed class OperationalCleanupScheduler(EduCoreDbContext db, IClock clock)
{
    public async Task<bool> ScheduleDailyAsync(CancellationToken cancellationToken)
    {
        var slot = clock.UtcNow.UtcDateTime.ToString("yyyyMMdd");
        var connection = db.Database.GetDbConnection();
        if (connection.State != ConnectionState.Open)
        {
            await connection.OpenAsync(cancellationToken);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.worker', 'true', true)", cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(
            "SELECT pg_advisory_xact_lock(hashtextextended(@LockKey, 0))",
            new { LockKey = $"operational-cleanup:{slot}" },
            transaction.GetDbTransaction(), cancellationToken: cancellationToken));

        var exists = await connection.ExecuteScalarAsync<bool>(new CommandDefinition("""
            SELECT EXISTS (
                SELECT 1 FROM platform.background_jobs
                WHERE tenant_id IS NULL AND job_type = 'platform.retention.cleanup'
                  AND idempotency_key = @IdempotencyKey
            );
            """, new { IdempotencyKey = $"platform-retention:{slot}" },
            transaction.GetDbTransaction(), cancellationToken: cancellationToken));
        if (exists)
        {
            await transaction.CommitAsync(cancellationToken);
            return false;
        }

        var now = clock.UtcNow;
        db.BackgroundJobs.Add(new BackgroundJob
        {
            JobType = "platform.retention.cleanup",
            PayloadJson = "{}",
            Status = BackgroundJobStatus.Queued,
            ScheduledAt = now,
            NextAttemptAt = now,
            IdempotencyKey = $"platform-retention:{slot}",
            CreatedAt = now
        });
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }
}
