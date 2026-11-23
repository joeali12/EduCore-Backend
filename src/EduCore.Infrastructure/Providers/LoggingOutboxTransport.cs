using EduCore.Application.Abstractions.Providers;
using Microsoft.Extensions.Logging;

namespace EduCore.Infrastructure.Providers;

/// <summary>
/// Default in-process outbox transport. It records the durable domain event in
/// structured logs so a deployment can ship logs to its observability stack.
/// Replace this registration with a broker/message-bus adapter when one is
/// approved; the PostgreSQL outbox and lease semantics remain unchanged.
/// </summary>
public sealed class LoggingOutboxTransport(ILogger<LoggingOutboxTransport> logger) : IOutboxTransport
{
    public Task PublishAsync(OutboxMessage message, CancellationToken cancellationToken)
    {
        logger.LogInformation(
            "Outbox event published {EventId} {EventType} tenant={TenantId} aggregate={AggregateType}/{AggregateId}.",
            message.Id,
            message.EventType,
            message.TenantId,
            message.AggregateType,
            message.AggregateId);
        return Task.CompletedTask;
    }
}
