namespace EduCore.Infrastructure.CronJobs;

/// <summary>DEMO 1: named periodic scheduler distinct from on-demand background job processing.</summary>
public interface ICronJob
{
    string Name { get; }
    TimeSpan Interval { get; }
    Task<int> RunAsync(CancellationToken cancellationToken);
}
