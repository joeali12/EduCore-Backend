using EduCore.Domain.Common;

namespace EduCore.Domain.Tenancy;

public sealed class Tenant : Entity
{
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public TenantType Type { get; set; }
    public TenantStatus Status { get; set; } = TenantStatus.Active;
    public string TimeZoneId { get; set; } = "Africa/Cairo";
    public int AcademicYearStartMonth { get; set; } = 9;
    public int AcademicYearStartDay { get; set; } = 1;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class TenantSequence : TenantEntity
{
    public string Name { get; set; } = string.Empty;
    public long NextValue { get; set; } = 1;
}
