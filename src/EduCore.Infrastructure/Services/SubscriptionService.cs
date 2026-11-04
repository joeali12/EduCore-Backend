using EduCore.Application.Abstractions;
using EduCore.Application.Abstractions.Services;
using EduCore.Contracts.Subscriptions;
using EduCore.Domain.Common;
using EduCore.Domain.Platform;
using EduCore.Domain.Subscriptions;
using EduCore.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EduCore.Infrastructure.Services;

public sealed class SubscriptionService(
    Persistence.EduCoreDbContext db,
    ITenantContextAccessor tenantContext,
    IAuditWriter audit,
    IClock clock) : ISubscriptionService
{
    private const int GraceDays = 5;

    public async Task<IReadOnlyList<PlanResponse>> ListPlansAsync(CancellationToken cancellationToken)
    {
        var plans = await db.SubscriptionPlans.AsNoTracking()
            .Where(x => x.IsActive)
            .OrderBy(x => x.MonthlyPrice)
            .ToListAsync(cancellationToken);
        return plans.Select(x => new PlanResponse(x.Id, x.Code, x.Name, x.MonthlyPrice, x.Currency,
            x.AiMonthlyQuota, x.MaxStudents, x.MaxStaff)).ToList();
    }

    public async Task<SubscriptionResponse?> GetAsync(CancellationToken cancellationToken)
    {
        var subscription = await db.TenantSubscriptions.SingleOrDefaultAsync(cancellationToken);
        if (subscription is null)
        {
            return null;
        }

        ApplyLifecycle(subscription, clock.TodayUtc);
        if (db.ChangeTracker.HasChanges())
        {
            await db.SaveChangesAsync(cancellationToken);
        }

        var plan = await db.SubscriptionPlans.AsNoTracking().SingleAsync(x => x.Id == subscription.PlanId, cancellationToken);
        return ToResponse(subscription, plan);
    }

    /// <summary>
    /// Platform-only plan assignment. A tenant owner cannot raise their own
    /// entitlements without an approved subscription collection flow.
    /// </summary>
    public async Task<SubscriptionResponse> ChangeForTenantAsync(
        Guid tenantId,
        ChangeSubscriptionRequest request,
        Guid actorUserId,
        CancellationToken cancellationToken)
    {
        if (!tenantContext.IsPlatformOperator)
        {
            throw new DomainException("PLATFORM_OPERATOR_REQUIRED", "Only a platform operator may assign a subscription plan.");
        }

        if (tenantId == Guid.Empty)
        {
            throw new DomainException("TENANT_REQUIRED", "A tenant is required.");
        }

        if (string.IsNullOrWhiteSpace(request.PlanCode))
        {
            throw new DomainException("PLAN_REQUIRED", "A plan code is required.");
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var tenantExists = await db.Tenants.IgnoreQueryFilters()
                .AnyAsync(x => x.Id == tenantId, cancellationToken);
            if (!tenantExists)
            {
                throw new DomainException("TENANT_NOT_FOUND", "Tenant not found.");
            }

            await db.Database.ExecuteSqlRawAsync(
                "SELECT set_config('app.current_tenant_id', {0}, true)",
                [tenantId.ToString()], cancellationToken);
            await db.Database.ExecuteSqlRawAsync(
                "SELECT set_config('app.current_user_id', {0}, true)",
                [actorUserId.ToString()], cancellationToken);

            var plan = await db.SubscriptionPlans.IgnoreQueryFilters()
                .SingleOrDefaultAsync(x => x.Code == request.PlanCode.Trim().ToLowerInvariant() && x.IsActive, cancellationToken)
                ?? throw new DomainException("PLAN_NOT_FOUND", "Subscription plan not found.");

            var subscription = await db.TenantSubscriptions.IgnoreQueryFilters()
                .SingleOrDefaultAsync(x => x.TenantId == tenantId, cancellationToken)
                ?? throw new DomainException("SUBSCRIPTION_MISSING", "The workspace has no subscription record.");

            var today = clock.TodayUtc;
            subscription.PlanId = plan.Id;
            subscription.Status = SubscriptionStatus.Active;
            subscription.CurrentPeriodStart = today;
            subscription.CurrentPeriodEnd = today.AddMonths(1);
            subscription.GraceEndsAt = null;
            subscription.NextBillingDate = today.AddMonths(1);

            await db.SaveChangesAsync(cancellationToken);
            await audit.WriteAsync(tenantId, actorUserId, AuditActorType.PlatformOperator,
                "subscription.changed", "TenantSubscription", subscription.Id, null,
                new { PlanCode = plan.Code, subscription.CurrentPeriodStart, subscription.CurrentPeriodEnd },
                null, null, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return ToResponse(subscription, plan);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task EnsureNewPaidOperationAllowedAsync(CancellationToken cancellationToken)
    {
        var subscription = await db.TenantSubscriptions.SingleOrDefaultAsync(cancellationToken)
            ?? throw new DomainException("SUBSCRIPTION_MISSING", "The workspace has no subscription record.");

        ApplyLifecycle(subscription, clock.TodayUtc);
        if (db.ChangeTracker.HasChanges())
        {
            await db.SaveChangesAsync(cancellationToken);
        }

        if (!IsAllowed(subscription, clock.TodayUtc))
        {
            throw new DomainException("SUBSCRIPTION_SUSPENDED",
                "New paid operations are suspended. Sign-in, read access, exports, financial records, and payment remain available.");
        }
    }

    public async Task EnsureStudentCapacityAsync(int additionalStudents, CancellationToken cancellationToken)
    {
        if (additionalStudents <= 0)
        {
            return;
        }

        var tenantId = TenantScope.RequireTenant(tenantContext);
        await db.AcquireAdvisoryXactLockAsync($"student-capacity:{tenantId:N}", cancellationToken);
        var subscription = await db.TenantSubscriptions.AsNoTracking()
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new DomainException("SUBSCRIPTION_MISSING", "The workspace has no subscription record.");
        var plan = await db.SubscriptionPlans.AsNoTracking()
            .SingleAsync(x => x.Id == subscription.PlanId, cancellationToken);

        if (plan.MaxStudents <= 0)
        {
            return;
        }

        var current = await db.Students.CountAsync(x => x.TenantId == tenantId && x.Status != StudentStatus.Archived, cancellationToken);
        if (current + additionalStudents > plan.MaxStudents)
        {
            throw new DomainException("PLAN_STUDENT_LIMIT_REACHED",
                $"The {plan.Name} plan allows {plan.MaxStudents} active students. Archive or remove students, or ask the platform team to assign a larger plan.");
        }
    }

    public async Task EnsureStaffCapacityAsync(CancellationToken cancellationToken)
    {
        var tenantId = TenantScope.RequireTenant(tenantContext);
        await db.AcquireAdvisoryXactLockAsync($"staff-capacity:{tenantId:N}", cancellationToken);
        var subscription = await db.TenantSubscriptions.AsNoTracking()
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new DomainException("SUBSCRIPTION_MISSING", "The workspace has no subscription record.");
        var plan = await db.SubscriptionPlans.AsNoTracking()
            .SingleAsync(x => x.Id == subscription.PlanId, cancellationToken);

        if (plan.MaxStaff <= 0)
        {
            return;
        }

        var activeOrInvitedUserIds = await db.Memberships.IgnoreQueryFilters()
            .Where(x => x.TenantId == tenantId &&
                        (x.Status == MembershipStatus.Active || x.Status == MembershipStatus.Invited))
            .Select(x => x.UserId)
            .Distinct()
            .ToListAsync(cancellationToken);

        var currentStaff = activeOrInvitedUserIds.Count;
        if (currentStaff >= plan.MaxStaff)
        {
            throw new DomainException("PLAN_STAFF_LIMIT_REACHED",
                $"The {plan.Name} plan allows {plan.MaxStaff} staff accounts. Ask the platform team to assign a larger plan.");
        }

        // Pending invitations for accounts that do not already hold a membership
        // consume a staff slot. The owner invitation created during tenant
        // provisioning is attached to an Invited membership and is not counted
        // twice.
        var memberEmails = await db.Users.IgnoreQueryFilters()
            .Where(x => activeOrInvitedUserIds.Contains(x.Id))
            .Select(x => x.NormalizedEmail)
            .Distinct()
            .ToListAsync(cancellationToken);
        var pendingEmails = await db.Invitations.IgnoreQueryFilters()
            .Where(x => x.TenantId == tenantId &&
                        x.Status == InvitationStatus.Pending &&
                        x.ExpiresAt > clock.UtcNow)
            .Select(x => x.NormalizedEmail)
            .Distinct()
            .ToListAsync(cancellationToken);
        var pendingWithoutMembership = pendingEmails
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Count(x => !memberEmails.Contains(x, StringComparer.OrdinalIgnoreCase));

        if (currentStaff + pendingWithoutMembership >= plan.MaxStaff)
        {
            throw new DomainException("PLAN_STAFF_LIMIT_REACHED",
                $"The {plan.Name} plan allows {plan.MaxStaff} staff accounts. Ask the platform team to assign a larger plan.");
        }
    }

    public async Task<SubscriptionResponse> EvaluateCurrentTenantAsync(CancellationToken cancellationToken)
    {
        var subscription = await db.TenantSubscriptions.SingleOrDefaultAsync(cancellationToken)
            ?? throw new DomainException("SUBSCRIPTION_MISSING", "The workspace has no subscription record.");

        ApplyLifecycle(subscription, clock.TodayUtc);
        await db.SaveChangesAsync(cancellationToken);
        var plan = await db.SubscriptionPlans.AsNoTracking().SingleAsync(x => x.Id == subscription.PlanId, cancellationToken);
        return ToResponse(subscription, plan);
    }

    private static void ApplyLifecycle(TenantSubscription subscription, DateOnly today)
    {
        if (subscription.Status == SubscriptionStatus.Active && subscription.CurrentPeriodEnd < today)
        {
            var graceEnd = subscription.CurrentPeriodEnd.AddDays(GraceDays);
            subscription.Status = today <= graceEnd ? SubscriptionStatus.Grace : SubscriptionStatus.Suspended;
            subscription.GraceEndsAt = today <= graceEnd ? graceEnd : null;
        }
        else if (subscription.Status == SubscriptionStatus.Grace &&
                 (subscription.GraceEndsAt is null || today > subscription.GraceEndsAt))
        {
            subscription.Status = SubscriptionStatus.Suspended;
            subscription.GraceEndsAt = null;
        }

        subscription.NextBillingDate = subscription.CurrentPeriodEnd;
    }

    private static bool IsAllowed(TenantSubscription subscription, DateOnly today) =>
        subscription.Status switch
        {
            SubscriptionStatus.Active => true,
            SubscriptionStatus.Grace => subscription.GraceEndsAt is { } grace && today <= grace,
            _ => false
        };

    private SubscriptionResponse ToResponse(TenantSubscription subscription, SubscriptionPlan plan)
    {
        return new SubscriptionResponse(
            subscription.Id, plan.Code, plan.Name, subscription.Status.ToString(),
            subscription.CurrentPeriodStart, subscription.CurrentPeriodEnd, subscription.GraceEndsAt,
            subscription.NextBillingDate, IsAllowed(subscription, clock.TodayUtc), plan.AiMonthlyQuota);
    }
}
