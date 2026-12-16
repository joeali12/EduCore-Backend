namespace EduCore.Contracts.Academic;

public sealed record StudentResponse(
    Guid Id,
    string StudentCode,
    string FullName,
    string? GuardianName,
    string? GuardianPhone,
    string? GuardianEmail,
    DateOnly? DateOfBirth,
    string Status,
    DateOnly EnrolledAt,
    DateTimeOffset UpdatedAt,
    Guid? GroupId = null,
    string? GroupName = null,
    string? ActivationUrl = null,
    bool PortalActive = false,
    string? Phone = null,
    string? QrPayload = null,
    decimal? AgreedFee = null);

public sealed record CreateStudentRequest(
    string FullName,
    string? StudentCode,
    string? GuardianName,
    string? GuardianPhone,
    string? GuardianEmail,
    DateOnly? DateOfBirth,
    string? Gender,
    string? Notes,
    Guid? GroupId = null,
    string? Phone = null,
    decimal? AgreedFee = null);

public sealed record UpdateStudentRequest(
    string? FullName,
    string? GuardianName,
    string? GuardianPhone,
    string? GuardianEmail,
    DateOnly? DateOfBirth,
    string? Status,
    string? Notes,
    string? Phone = null,
    decimal? AgreedFee = null);

public sealed record GroupResponse(
    Guid Id,
    string Name,
    string? Description,
    string? Subject,
    decimal MonthlyFee,
    int? Capacity,
    string Status,
    string AcademicYear,
    int ActiveEnrollments,
    Guid? TeacherId,
    IReadOnlyList<string> ScheduleDays,
    TimeOnly? ScheduleTime);

public sealed record CreateGroupRequest(
    string Name,
    string? Description,
    string? Subject,
    decimal MonthlyFee,
    int? Capacity,
    string AcademicYear,
    Guid? TeacherId = null,
    IReadOnlyList<string>? ScheduleDays = null,
    TimeOnly? ScheduleTime = null);

public sealed record AssignGroupTeacherRequest(Guid? TeacherId);

public sealed record UpdateGroupScheduleRequest(IReadOnlyList<string> Days, TimeOnly? Time);

public sealed record GroupAnnouncementResponse(Guid Id, Guid GroupId, string Title, string Body, DateTimeOffset PublishedAt);

public sealed record CreateGroupAnnouncementRequest(string Title, string Body, DateTimeOffset? PublishedAt = null);

public sealed record GroupAssignmentResponse(
    Guid Id,
    Guid GroupId,
    string Title,
    string? Instructions,
    DateOnly? DueOn,
    Guid? AttachmentFileId,
    Guid? LinkedExamId,
    DateTimeOffset CreatedAt);

public sealed record CreateGroupAssignmentRequest(
    string Title,
    string? Instructions,
    DateOnly? DueOn,
    Guid? AttachmentFileId,
    Guid? LinkedExamId);

public sealed record GroupAssignmentSubmissionResponse(
    Guid Id,
    Guid AssignmentId,
    Guid StudentId,
    string StudentName,
    Guid? FileId,
    string? Notes,
    DateTimeOffset SubmittedAt);

public sealed record SubmitGroupAssignmentRequest(Guid? FileId, string? Notes);

public sealed record GroupAnalysisResponse(
    Guid GroupId,
    string Name,
    string? Subject,
    int ActiveStudents,
    int ExamsCount,
    int AssignmentsCount,
    int AnnouncementsCount,
    int PendingSubmissions,
    decimal OutstandingTotal,
    decimal MonthlyFee);

public sealed record StudentAttendanceSummaryItem(
    Guid StudentId,
    int PresentCount,
    int AbsentCount,
    int LateCount,
    int ExcusedCount,
    string? LastStatus);

public sealed record GroupAttendanceSummaryResponse(
    Guid GroupId,
    int TotalSessions,
    int PresentTotal,
    int AbsentTotal,
    int LateTotal,
    IReadOnlyList<StudentAttendanceSummaryItem> Students);

public sealed record GroupOperationalSignalResponse(
    Guid Id,
    Guid GroupId,
    Guid? StudentId,
    string SignalType,
    string Severity,
    string Title,
    string? Detail,
    string? SuggestedMessage,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ResolvedAt);

public sealed record CreateGroupOperationalSignalRequest(
    Guid? StudentId,
    string SignalType,
    string Severity,
    string Title,
    string? Detail,
    string? SuggestedMessage);

public sealed record EnrollmentRequest(Guid StudentId);

public sealed record TransferStudentRequest(Guid? FromGroupId, Guid ToGroupId);

public sealed record ClassSessionResponse(
    Guid Id,
    Guid GroupId,
    string Title,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    string? Location,
    string Status);

public sealed record CreateClassSessionRequest(
    string Title,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    string? Location);

public sealed record ImportResult(int Imported, int Skipped, IReadOnlyList<string> Errors);

public sealed record StudentImportRow(
    string FullName,
    string? StudentCode,
    string? GuardianName,
    string? GuardianPhone,
    string? GuardianEmail);
