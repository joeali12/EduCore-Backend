using System.Text.Json;
using EduCore.Application.Abstractions;
using EduCore.Domain.Common;
using EduCore.Domain.Platform;
using EduCore.Infrastructure.Persistence;

namespace EduCore.Infrastructure.Services;

public sealed class AuditWriter(EduCoreDbContext db, IClock clock) : IAuditWriter
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public Task WriteAsync(
        Guid? tenantId,
        Guid? actorUserId,
        AuditActorType actorType,
        string action,
        string entityType,
        Guid? entityId,
        object? oldValues,
        object? newValues,
        string? ipHash,
        string? traceId,
        CancellationToken cancellationToken)
    {
        var log = new AuditLog
        {
            TenantId = tenantId,
            ActorUserId = actorUserId,
            ActorType = actorType,
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            OldValuesJson = oldValues is null ? null : Redact(JsonSerializer.Serialize(oldValues, JsonOptions)),
            NewValuesJson = newValues is null ? null : Redact(JsonSerializer.Serialize(newValues, JsonOptions)),
            IpHash = ipHash,
            TraceId = traceId,
            CreatedAt = clock.UtcNow
        };

        db.AuditLogs.Add(log);
        return Task.CompletedTask;
    }

    private static string Redact(string json)
    {
        var lowered = json.ToLowerInvariant();
        foreach (var sensitive in new[] { "password", "token", "secret", "authorization", "card", "cvv" })
        {
            if (lowered.Contains($"\"{sensitive}", StringComparison.Ordinal))
            {
                return "{\"redacted\":true}";
            }
        }

        return json;
    }
}

public sealed class OutboxWriter(EduCoreDbContext db, IClock clock) : IOutboxWriter
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public Task EnqueueAsync(
        Guid? tenantId,
        string eventType,
        string aggregateType,
        Guid aggregateId,
        object payload,
        CancellationToken cancellationToken)
    {
        db.OutboxEvents.Add(new OutboxEvent
        {
            TenantId = tenantId,
            EventType = eventType,
            AggregateType = aggregateType,
            AggregateId = aggregateId,
            PayloadJson = JsonSerializer.Serialize(payload, JsonOptions),
            OccurredAt = clock.UtcNow,
            Status = OutboxEventStatus.Pending
        });
        return Task.CompletedTask;
    }
}

public sealed class BackgroundJobQueue(EduCoreDbContext db, IClock clock) : IBackgroundJobQueue
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public Task<Guid> EnqueueAsync(
        Guid? tenantId,
        string jobType,
        object payload,
        DateTimeOffset? scheduledAt,
        string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var job = new BackgroundJob
        {
            TenantId = tenantId,
            JobType = jobType,
            PayloadJson = JsonSerializer.Serialize(payload, JsonOptions),
            Status = BackgroundJobStatus.Queued,
            ScheduledAt = scheduledAt ?? now,
            NextAttemptAt = scheduledAt ?? now,
            IdempotencyKey = idempotencyKey,
            CreatedAt = now
        };
        db.BackgroundJobs.Add(job);
        return Task.FromResult(job.Id);
    }
}
