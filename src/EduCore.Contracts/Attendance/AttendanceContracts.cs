namespace EduCore.Contracts.Attendance;

public sealed record AttendanceEntry(Guid StudentId, string Status, string? Notes);

public sealed record UpsertAttendanceRequest(Guid ClassSessionId, IReadOnlyList<AttendanceEntry> Entries);

public sealed record AttendanceResponse(
    Guid Id,
    Guid ClassSessionId,
    Guid StudentId,
    string StudentName,
    string Status,
    string? Notes,
    DateTimeOffset RecordedAt,
    DateTimeOffset? CorrectedAt);
