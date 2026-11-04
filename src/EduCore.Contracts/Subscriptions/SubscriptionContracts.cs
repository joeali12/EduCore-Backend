namespace EduCore.Contracts.Subscriptions;

public sealed record PlanResponse(Guid Id, string Code, string Name, decimal MonthlyPrice, string Currency, int AiMonthlyQuota, int MaxStudents, int MaxStaff);

public sealed record SubscriptionResponse(
    Guid Id,
    string PlanCode,
    string PlanName,
    string Status,
    DateOnly CurrentPeriodStart,
    DateOnly CurrentPeriodEnd,
    DateOnly? GraceEndsAt,
    DateOnly NextBillingDate,
    bool NewPaidOperationsAllowed,
    int AiMonthlyQuota);

public sealed record ChangeSubscriptionRequest(string PlanCode);
