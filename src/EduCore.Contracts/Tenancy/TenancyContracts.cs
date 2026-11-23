namespace EduCore.Contracts.Tenancy;

public sealed record CreateTenantRequest(
    string Name,
    string Slug,
    string Type,
    string OwnerEmail,
    string OwnerFullName,
    string TimeZoneId = "Africa/Cairo",
    int AcademicYearStartMonth = 9,
    int AcademicYearStartDay = 1);

public sealed record TenantResponse(
    Guid Id,
    string Name,
    string Slug,
    string Type,
    string Status,
    string TimeZoneId,
    int AcademicYearStartMonth,
    int AcademicYearStartDay,
    DateTimeOffset CreatedAt);

public sealed record ProvisionTenantResponse(TenantResponse Tenant, Guid OwnerUserId, Guid InvitationId, string? DevelopmentInvitationToken);
