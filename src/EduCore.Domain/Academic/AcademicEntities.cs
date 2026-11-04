using EduCore.Domain.Common;

namespace EduCore.Domain.Academic;

public sealed class Student : TenantEntity
{
    public string StudentCode { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string? GuardianName { get; set; }
    public string? GuardianPhone { get; set; }
    public string? GuardianEmail { get; set; }
    public DateOnly? DateOfBirth { get; set; }
    public string? Gender { get; set; }
    public StudentStatus Status { get; set; } = StudentStatus.Active;
    public string? Notes { get; set; }
    public DateOnly EnrolledAt { get; set; }
    public DateTimeOffset? AnonymizedAt { get; set; }
    public Guid? CreatedByUserId { get; set; }
}

public sealed class Group : TenantEntity
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? Subject { get; set; }
    public decimal MonthlyFee { get; set; }
    public int? Capacity { get; set; }
    public GroupStatus Status { get; set; } = GroupStatus.Active;
    public string AcademicYear { get; set; } = string.Empty;
    public Guid? CreatedByUserId { get; set; }
}

public sealed class Enrollment : TenantEntity
{
    public Guid StudentId { get; set; }
    public Guid GroupId { get; set; }
    public DateOnly EnrolledAt { get; set; }
    public EnrollmentStatus Status { get; set; } = EnrollmentStatus.Active;
}

public sealed class ClassSession : TenantEntity
{
    public Guid GroupId { get; set; }
    public string Title { get; set; } = string.Empty;
    public DateTimeOffset StartsAt { get; set; }
    public DateTimeOffset EndsAt { get; set; }
    public string? Location { get; set; }
    public ClassSessionStatus Status { get; set; } = ClassSessionStatus.Scheduled;
    public Guid? CreatedByUserId { get; set; }
}
