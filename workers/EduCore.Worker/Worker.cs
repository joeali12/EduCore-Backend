using EduCore.Infrastructure.BackgroundJobs;
using EduCore.Infrastructure.CronJobs;

namespace EduCore.Worker;

public sealed class Worker(
    IServiceScopeFactory scopeFactory,
    IConfiguration configuration,
    ILogger<Worker> logger) : BackgroundService
{
    private readonly string _workerId = $"{Environment.MachineName}:{Environment.ProcessId}";
    private readonly TimeSpan _idleDelay = TimeSpan.FromSeconds(
        Math.Clamp(configuration.GetValue("Worker:IdleSeconds", 5), 1, 60));
    private readonly Dictionary<string, DateTimeOffset> _nextCronRun = new(StringComparer.Ordinal);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("EduCore worker {WorkerId} started (DEMO 1 cron + background jobs).", _workerId);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await RunDueCronJobsAsync(stoppingToken);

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

    private async Task RunDueCronJobsAsync(CancellationToken stoppingToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var cronJobs = scope.ServiceProvider.GetServices<ICronJob>().ToList();
        var now = DateTimeOffset.UtcNow;

        foreach (var cron in cronJobs)
        {
            if (_nextCronRun.TryGetValue(cron.Name, out var next) && now < next)
            {
                continue;
            }

            try
            {
                var scheduled = await cron.RunAsync(stoppingToken);
                logger.LogInformation("Cron {CronName} scheduled {Count} unit(s).", cron.Name, scheduled);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Cron {CronName} failed.", cron.Name);
            }

            _nextCronRun[cron.Name] = now.Add(cron.Interval);
        }
    }
}
