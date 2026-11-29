using EduCore.Infrastructure.BackgroundJobs;
using Microsoft.Extensions.DependencyInjection;

namespace EduCore.Infrastructure.CronJobs;

public static class CronJobRegistration
{
    public static IServiceCollection AddCronJobs(this IServiceCollection services)
    {
        services.AddScoped<ICronJob, PaymentReconciliationCronJob>();
        services.AddScoped<ICronJob, InvoicePaidAmountRepairCronJob>();
        services.AddScoped<ICronJob, OperationalCleanupCronJob>();
        return services;
    }
}

public sealed class PaymentReconciliationCronJob(PaymentReconciliationScheduler scheduler) : ICronJob
{
    public string Name => "payments.reconcile";
    public TimeSpan Interval => TimeSpan.FromMinutes(15);
    public Task<int> RunAsync(CancellationToken cancellationToken) =>
        scheduler.SchedulePendingAsync(cancellationToken);
}

public sealed class InvoicePaidAmountRepairCronJob(InvoicePaidAmountRepairScheduler scheduler) : ICronJob
{
    public string Name => "finance.invoice_paid_amount_repair";
    public TimeSpan Interval => TimeSpan.FromHours(1);
    public Task<int> RunAsync(CancellationToken cancellationToken) =>
        scheduler.ScheduleAsync(cancellationToken);
}

public sealed class OperationalCleanupCronJob(OperationalCleanupScheduler scheduler) : ICronJob
{
    public string Name => "platform.operational_cleanup";
    public TimeSpan Interval => TimeSpan.FromHours(1);

    public async Task<int> RunAsync(CancellationToken cancellationToken) =>
        await scheduler.ScheduleDailyAsync(cancellationToken) ? 1 : 0;
}
