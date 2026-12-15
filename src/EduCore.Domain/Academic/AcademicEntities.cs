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
    public Guid? UserId { get; set; }
    public string? Phone { get; set; }
    public decimal? AgreedFee { get; set; }
    public string? QrPayload { get; set; }
    public string? ActivationTokenHash { get; set; }
    public DateTimeOffset? ActivationExpiresAt { get; set; }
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
    public Guid? TeacherId { get; set; }
    public List<string> ScheduleDays { get; set; } = [];
    public TimeOnly? ScheduleTime { get; set; }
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

public sealed class GroupAnnouncement : TenantEntity
{
    public Guid GroupId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public DateTimeOffset PublishedAt { get; set; }
    public Guid CreatedByUserId { get; set; }
}

public sealed class GroupAssignment : TenantEntity
{
    public Guid GroupId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Instructions { get; set; }
    public DateOnly? DueOn { get; set; }
    public Guid? AttachmentFileId { get; set; }
    public Guid? LinkedExamId { get; set; }
    public Guid CreatedByUserId { get; set; }
}

public sealed class GroupAssignmentSubmission : TenantEntity
{
    public Guid AssignmentId { get; set; }
    public Guid StudentId { get; set; }
    public Guid? FileId { get; set; }
    public string? Notes { get; set; }
    public DateTimeOffset SubmittedAt { get; set; }
}

public sealed class GroupOperationalSignal : TenantEntity
{
    public Guid GroupId { get; set; }
    public Guid? StudentId { get; set; }
    public string SignalType { get; set; } = string.Empty;
    public string Severity { get; set; } = "Info";
    public string Title { get; set; } = string.Empty;
    public string? Detail { get; set; }
    public string? SuggestedMessage { get; set; }
    public DateTimeOffset? ResolvedAt { get; set; }
    public Guid CreatedByUserId { get; set; }
}
