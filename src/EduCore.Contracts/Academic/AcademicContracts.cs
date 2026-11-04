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
    DateTimeOffset UpdatedAt);

public sealed record CreateStudentRequest(
    string FullName,
    string? StudentCode,
    string? GuardianName,
    string? GuardianPhone,
    string? GuardianEmail,
    DateOnly? DateOfBirth,
    string? Gender,
    string? Notes);

public sealed record UpdateStudentRequest(
    string? FullName,
    string? GuardianName,
    string? GuardianPhone,
    string? GuardianEmail,
    DateOnly? DateOfBirth,
    string? Status,
    string? Notes);

public sealed record GroupResponse(
    Guid Id,
    string Name,
    string? Description,
    string? Subject,
    decimal MonthlyFee,
    int? Capacity,
    string Status,
    string AcademicYear,
    int ActiveEnrollments);

public sealed record CreateGroupRequest(
    string Name,
    string? Description,
    string? Subject,
    decimal MonthlyFee,
    int? Capacity,
    string AcademicYear);

public sealed record EnrollmentRequest(Guid StudentId);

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
