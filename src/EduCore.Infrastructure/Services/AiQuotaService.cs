using EduCore.Application.Abstractions;
using EduCore.Application.Abstractions.Services;
using EduCore.Domain.Common;
using EduCore.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EduCore.Infrastructure.Services;

public sealed class AiQuotaService(
    EduCoreDbContext db,
    ISubscriptionService subscriptions,
    ITenantContextAccessor tenantContext,
    IClock clock)
{
    public async Task EnsureAvailableAsync(CancellationToken cancellationToken)
    {
        await subscriptions.EnsureNewPaidOperationAllowedAsync(cancellationToken);

        var tenantId = TenantScope.RequireTenant(tenantContext);
        var now = clock.UtcNow;

        // Serialize the quota check with the AI job insert in the caller's
        // transaction. The lock is scoped to one tenant and billing month, so
        // concurrent requests cannot both take the last quota unit.
        await db.AcquireAdvisoryXactLockAsync(
            $"ai-quota:{tenantId:N}:{now.Year:D4}-{now.Month:D2}", cancellationToken);

        var subscription = await db.TenantSubscriptions.AsNoTracking()
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new DomainException("SUBSCRIPTION_MISSING", "The workspace has no subscription record.");

        var plan = await db.SubscriptionPlans.AsNoTracking()
            .SingleAsync(x => x.Id == subscription.PlanId, cancellationToken);

        var monthStart = new DateTimeOffset(now.Year, now.Month, 1, 0, 0, 0, TimeSpan.Zero);
        var used = await db.AiJobs.AsNoTracking().CountAsync(x => x.CreatedAt >= monthStart, cancellationToken);
        if (used >= plan.AiMonthlyQuota)
        {
            throw new DomainException("AI_QUOTA_EXCEEDED", $"The monthly AI quota of {plan.AiMonthlyQuota} jobs has been reached.");
        }
    }
}
