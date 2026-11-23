using EduCore.Domain.Common;

namespace EduCore.Domain.Subscriptions;

public sealed class SubscriptionPlan : Entity
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public decimal MonthlyPrice { get; set; }
    public string Currency { get; set; } = "EGP";
    public int AiMonthlyQuota { get; set; }
    public int MaxStudents { get; set; }
    public int MaxStaff { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class TenantSubscription : TenantEntity
{
    public Guid PlanId { get; set; }
    public SubscriptionStatus Status { get; set; } = SubscriptionStatus.Active;
    public DateOnly CurrentPeriodStart { get; set; }
    public DateOnly CurrentPeriodEnd { get; set; }
    public DateOnly? GraceEndsAt { get; set; }
    public DateOnly NextBillingDate { get; set; }
}

public sealed class SubscriptionInvoice : TenantEntity
{
    public Guid SubscriptionId { get; set; }
    public string Number { get; set; } = string.Empty;
    public DateOnly PeriodStart { get; set; }
    public DateOnly PeriodEnd { get; set; }
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "EGP";
    public DateOnly DueDate { get; set; }
    public SubscriptionInvoiceStatus Status { get; set; } = SubscriptionInvoiceStatus.Draft;
    public DateTimeOffset? PaidAt { get; set; }
    public string? ProviderReference { get; set; }
}
