using EduCore.Infrastructure.BackgroundJobs;

namespace EduCore.Worker;

public sealed class Worker(
    IServiceScopeFactory scopeFactory,
    IConfiguration configuration,
    ILogger<Worker> logger) : BackgroundService
{
    private readonly string _workerId = $"{Environment.MachineName}:{Environment.ProcessId}";
    private readonly TimeSpan _idleDelay = TimeSpan.FromSeconds(
        Math.Clamp(configuration.GetValue("Worker:IdleSeconds", 5), 1, 60));
    private DateTimeOffset _nextPaymentSweepAt;
    private DateTimeOffset _nextPaidAmountRepairAt;
    private DateTimeOffset _nextCleanupScheduleAt;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("EduCore worker {WorkerId} started.", _workerId);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (DateTimeOffset.UtcNow >= _nextPaymentSweepAt)
                {
                    await using var schedulerScope = scopeFactory.CreateAsyncScope();
                    var scheduler = schedulerScope.ServiceProvider.GetRequiredService<PaymentReconciliationScheduler>();
                    var scheduled = await scheduler.SchedulePendingAsync(stoppingToken);
                    logger.LogInformation("Scheduled {Count} pending payment reconciliation checks.", scheduled);
                    _nextPaymentSweepAt = DateTimeOffset.UtcNow.AddMinutes(15);
                }

                if (DateTimeOffset.UtcNow >= _nextPaidAmountRepairAt)
                {
                    await using var repairScope = scopeFactory.CreateAsyncScope();
                    var repair = repairScope.ServiceProvider.GetRequiredService<InvoicePaidAmountRepairScheduler>();
                    var scheduled = await repair.ScheduleAsync(stoppingToken);
                    logger.LogInformation("Scheduled {Count} invoice paid_amount repair jobs.", scheduled);
                    _nextPaidAmountRepairAt = DateTimeOffset.UtcNow.AddHours(1);
                }

                if (DateTimeOffset.UtcNow >= _nextCleanupScheduleAt)
                {
                    await using var cleanupScope = scopeFactory.CreateAsyncScope();
                    var scheduler = cleanupScope.ServiceProvider.GetRequiredService<OperationalCleanupScheduler>();
                    var scheduled = await scheduler.ScheduleDailyAsync(stoppingToken);
                    logger.LogInformation("Operational retention cleanup job scheduled: {Scheduled}.", scheduled);
                    _nextCleanupScheduleAt = DateTimeOffset.UtcNow.AddHours(1);
                }

                var processedAny = false;

                // Each job gets a fresh scope. A failed job rolls back its
                // transaction but EF's change tracker must not leak into the
                // next job.
                while (!stoppingToken.IsCancellationRequested)
                {
                    await using var scope = scopeFactory.CreateAsyncScope();
                    var processor = scope.ServiceProvider.GetRequiredService<BackgroundJobProcessor>();
                    if (!await processor.ProcessNextAsync(_workerId, stoppingToken))
                    {
                        break;
                    }

                    processedAny = true;
                }

                await using (var scope = scopeFactory.CreateAsyncScope())
                {
                    var outbox = scope.ServiceProvider.GetRequiredService<OutboxPublisher>();
                    var published = await outbox.PublishPendingAsync(stoppingToken);
                    processedAny |= published > 0;
                }

                if (!processedAny)
                {
                    await Task.Delay(_idleDelay, stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "The worker loop failed. It will retry after a short delay.");
                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }

        logger.LogInformation("EduCore worker {WorkerId} stopped.", _workerId);
    }
}
