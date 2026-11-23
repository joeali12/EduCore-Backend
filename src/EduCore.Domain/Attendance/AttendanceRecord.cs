using EduCore.Domain.Common;

namespace EduCore.Domain.Attendance;

public sealed class AttendanceRecord : TenantEntity
{
    public Guid ClassSessionId { get; set; }
    public Guid StudentId { get; set; }
    public AttendanceStatus Status { get; set; }
    public string? Notes { get; set; }
    public DateTimeOffset RecordedAt { get; set; }
    public Guid RecordedByUserId { get; set; }
    public DateTimeOffset? CorrectedAt { get; set; }
    public Guid? CorrectedByUserId { get; set; }
}
