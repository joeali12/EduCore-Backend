using System.Data;
using Dapper;
using EduCore.Application.Abstractions.Providers;
using EduCore.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;

namespace EduCore.Infrastructure.BackgroundJobs;

public sealed partial class OutboxPublisher(
    EduCoreDbContext db,
    IOutboxTransport transport,
    ILogger<OutboxPublisher> logger)
{
    private const int BatchSize = 50;
    private const int MaxAttempts = 5;

    public async Task<int> PublishPendingAsync(CancellationToken cancellationToken)
    {
        var connection = db.Database.GetDbConnection();
        if (connection.State != ConnectionState.Open)
        {
            await connection.OpenAsync(cancellationToken);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(
            "SELECT set_config('app.worker', 'true', true)",
            transaction: transaction.GetDbTransaction(),
            cancellationToken: cancellationToken));

        await connection.ExecuteAsync(new CommandDefinition(
            """
            UPDATE platform.outbox_events
            SET status = 'DeadLettered'
            WHERE status = 'Failed' AND attempts >= @MaxAttempts
            """,
            new { MaxAttempts },
            transaction: transaction.GetDbTransaction(),
            cancellationToken: cancellationToken));

        var events = (await connection.QueryAsync<OutboxMessage>(new CommandDefinition(
            """
            SELECT id,
                   tenant_id AS TenantId,
                   event_type AS EventType,
                   aggregate_type AS AggregateType,
                   aggregate_id AS AggregateId,
                   payload_json AS PayloadJson,
                   attempts AS Attempts
            FROM platform.outbox_events
            WHERE status IN ('Pending', 'Failed')
              AND attempts < @MaxAttempts
            ORDER BY occurred_at
            FOR UPDATE SKIP LOCKED
            LIMIT @BatchSize
            """,
            new { BatchSize, MaxAttempts },
            transaction: transaction.GetDbTransaction(),
            cancellationToken: cancellationToken))).AsList();

        var published = 0;
        foreach (var message in events)
        {
            try
            {
                await transport.PublishAsync(message, cancellationToken);
                await connection.ExecuteAsync(new CommandDefinition(
                    """
                    UPDATE platform.outbox_events
                    SET status = 'Published',
                        published_at = now(),
                        attempts = attempts + 1,
                        last_error = NULL
                    WHERE id = @Id
                    """,
                    new { message.Id },
                    transaction: transaction.GetDbTransaction(),
                    cancellationToken: cancellationToken));
                published++;
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                await connection.ExecuteAsync(new CommandDefinition(
                    """
                    UPDATE platform.outbox_events
                    SET status = 'Failed',
                        attempts = attempts + 1,
                        last_error = @Error
                    WHERE id = @Id
                    """,
                    new { message.Id, Error = Truncate(exception.Message, 4000) },
                    transaction: transaction.GetDbTransaction(),
                    cancellationToken: cancellationToken));
                logger.LogError(exception, "Outbox event {EventId} of type {EventType} could not be published.",
                    message.Id, message.EventType);
            }
        }

        await transaction.CommitAsync(cancellationToken);
        return published;
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];
}
