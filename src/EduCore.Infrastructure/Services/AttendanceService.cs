using EduCore.Application.Abstractions;
using EduCore.Application.Common;
using EduCore.Application.Abstractions.Services;
using EduCore.Contracts.Attendance;
using EduCore.Domain.Attendance;
using EduCore.Domain.Common;
using EduCore.Domain.Platform;
using Microsoft.EntityFrameworkCore;

namespace EduCore.Infrastructure.Services;

public sealed class AttendanceService(
    Persistence.EduCoreDbContext db,
    ITenantContextAccessor tenantContext,
    IAuditWriter audit,
    IUnitOfWork unitOfWork) : IAttendanceService
{
    public async Task<IReadOnlyList<AttendanceResponse>> UpsertAsync(UpsertAttendanceRequest request, CancellationToken cancellationToken)
    {
        if (request.Entries.Count == 0)
        {
            throw new DomainException("ATTENDANCE_EMPTY", "At least one attendance entry is required.");
        }

        var duplicateStudent = request.Entries.GroupBy(x => x.StudentId).FirstOrDefault(x => x.Count() > 1);
        if (duplicateStudent is not null)
        {
            throw new DomainException("DUPLICATE_ATTENDANCE_STUDENT", "Each student may appear only once per attendance submission.");
        }

        var session = await db.ClassSessions.Where(x => TeacherScope.Groups(db, tenantContext).Any(group => group.Id == x.GroupId))
            .SingleOrDefaultAsync(x => x.Id == request.ClassSessionId, cancellationToken)
            ?? throw new DomainException("CLASS_SESSION_NOT_FOUND", "Class session not found.");
        if (session.Status == ClassSessionStatus.Cancelled)
        {
            throw new DomainException("CLASS_SESSION_CANCELLED", "Attendance cannot be recorded for a cancelled class session.");
        }

        var studentIds = request.Entries.Select(x => x.StudentId).ToList();
        var enrolled = await db.Enrollments.AsNoTracking()
            .Where(x => x.GroupId == session.GroupId && studentIds.Contains(x.StudentId) && x.Status == EnrollmentStatus.Active)
            .Select(x => x.StudentId)
            .ToListAsync(cancellationToken);

        if (enrolled.Count != studentIds.Count)
        {
            throw new DomainException("STUDENT_NOT_ENROLLED", "Every attendance student must be actively enrolled in the session's group.");
        }

        var userId = TenantScope.RequireUser(tenantContext);
        var now = DateTimeOffset.UtcNow;
        await using var transaction = await unitOfWork.BeginAsync(cancellationToken);
        try
        {
            var existing = await db.AttendanceRecords
                .Where(x => x.ClassSessionId == request.ClassSessionId && studentIds.Contains(x.StudentId))
                .ToDictionaryAsync(x => x.StudentId, cancellationToken);

            foreach (var entry in request.Entries)
            {
                var status = EnumValues.ParseRequired<AttendanceStatus>(entry.Status);
                if (existing.TryGetValue(entry.StudentId, out var record))
                {
                    record.Status = status;
                    record.Notes = Clean(entry.Notes);
                    record.CorrectedAt = now;
                    record.CorrectedByUserId = userId;
                }
                else
                {
                    record = new AttendanceRecord
                    {
                        TenantId = session.TenantId,
                        ClassSessionId = session.Id,
                        StudentId = entry.StudentId,
                        Status = status,
                        Notes = Clean(entry.Notes),
                        RecordedAt = now,
                        RecordedByUserId = userId
                    };
                    db.AttendanceRecords.Add(record);
                    existing[entry.StudentId] = record;
                }
            }

            if (session.Status == ClassSessionStatus.Scheduled && session.EndsAt <= now)
            {
                session.Status = ClassSessionStatus.Completed;
            }

            await db.SaveChangesAsync(cancellationToken);
            await audit.WriteAsync(session.TenantId, userId, AuditActorType.User, "attendance.upserted", "ClassSession", session.Id,
                null, new { Count = request.Entries.Count, Students = studentIds }, null, null, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return await BuildResponsesAsync(session.Id, studentIds, cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<IReadOnlyList<AttendanceResponse>> ListBySessionAsync(Guid classSessionId, CancellationToken cancellationToken)
    {
        var exists = await db.ClassSessions.Where(x => TeacherScope.Groups(db, tenantContext).Any(group => group.Id == x.GroupId))
            .AnyAsync(x => x.Id == classSessionId, cancellationToken);
        if (!exists)
        {
            throw new DomainException("CLASS_SESSION_NOT_FOUND", "Class session not found.");
        }

        return await BuildResponsesAsync(classSessionId, null, cancellationToken);
    }

    private async Task<IReadOnlyList<AttendanceResponse>> BuildResponsesAsync(
        Guid classSessionId,
        IReadOnlyCollection<Guid>? studentIds,
        CancellationToken cancellationToken)
    {
        var query = db.AttendanceRecords.AsNoTracking().Where(x => x.ClassSessionId == classSessionId &&
            db.ClassSessions.Where(session => TeacherScope.Groups(db, tenantContext).Any(group => group.Id == session.GroupId))
                .Any(session => session.Id == x.ClassSessionId));
        if (studentIds is { Count: > 0 })
        {
            query = query.Where(x => studentIds.Contains(x.StudentId));
        }

        var records = await query.OrderBy(x => x.RecordedAt).ToListAsync(cancellationToken);
        var ids = records.Select(x => x.StudentId).Distinct().ToList();
        var names = await TeacherScope.Students(db, tenantContext).AsNoTracking()
            .Where(x => ids.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => x.FullName, cancellationToken);

        return records.Select(x => new AttendanceResponse(
            x.Id, x.ClassSessionId, x.StudentId, names.GetValueOrDefault(x.StudentId, string.Empty),
            x.Status.ToString(), x.Notes, x.RecordedAt, x.CorrectedAt)).ToList();
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
