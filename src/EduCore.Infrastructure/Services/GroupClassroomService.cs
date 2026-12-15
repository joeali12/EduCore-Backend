using EduCore.Application.Abstractions;
using EduCore.Application.Abstractions.Services;
using EduCore.Contracts.Academic;
using EduCore.Domain.Academic;
using EduCore.Domain.Common;
using EduCore.Domain.Platform;
using EduCore.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EduCore.Infrastructure.Services;

public sealed class GroupClassroomService(
    EduCoreDbContext db,
    ITenantContextAccessor tenantContext,
    IAuditWriter audit,
    IClock clock) : IGroupClassroomService
{
    private static readonly HashSet<string> SignalTypes = new(StringComparer.OrdinalIgnoreCase)
        { "absence", "homework", "watch", "fee", "quiz" };
    private static readonly HashSet<string> Severities = new(StringComparer.OrdinalIgnoreCase)
        { "Info", "Warning", "Critical" };

    public async Task<IReadOnlyList<GroupAnnouncementResponse>> ListAnnouncementsAsync(Guid groupId, CancellationToken cancellationToken)
    {
        await TeacherScope.EnsureGroupAccessAsync(db, tenantContext, groupId, cancellationToken);
        return (await db.GroupAnnouncements.AsNoTracking().Where(x => x.GroupId == groupId)
            .OrderByDescending(x => x.PublishedAt).ThenByDescending(x => x.Id)
            .Take(100).ToListAsync(cancellationToken)).Select(ToResponse).ToList();
    }

    public async Task<GroupAnnouncementResponse> CreateAnnouncementAsync(
        Guid groupId, CreateGroupAnnouncementRequest request, CancellationToken cancellationToken)
    {
        await RequireContentWriterAsync(groupId, cancellationToken);
        if (string.IsNullOrWhiteSpace(request.Title) || request.Title.Trim().Length > 200 ||
            string.IsNullOrWhiteSpace(request.Body) || request.Body.Trim().Length > 8000)
        {
            throw new DomainException("INVALID_ANNOUNCEMENT", "An announcement needs a title and body within the supported limits.");
        }

        var tenantId = TenantScope.RequireTenant(tenantContext);
        var announcement = new GroupAnnouncement
        {
            TenantId = tenantId,
            GroupId = groupId,
            Title = request.Title.Trim(),
            Body = request.Body.Trim(),
            PublishedAt = request.PublishedAt ?? clock.UtcNow,
            CreatedByUserId = TenantScope.RequireUser(tenantContext)
        };
        db.GroupAnnouncements.Add(announcement);
        await audit.WriteAsync(tenantId, tenantContext.UserId, AuditActorType.User,
            "group.announcement.created", "GroupAnnouncement", announcement.Id,
            null, new { announcement.GroupId, announcement.Title }, null, null, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(announcement);
    }

    public async Task<IReadOnlyList<GroupAssignmentResponse>> ListAssignmentsAsync(Guid groupId, CancellationToken cancellationToken)
    {
        await TeacherScope.EnsureGroupAccessAsync(db, tenantContext, groupId, cancellationToken);
        return (await db.GroupAssignments.AsNoTracking().Where(x => x.GroupId == groupId)
            .OrderBy(x => x.DueOn).ThenByDescending(x => x.CreatedAt)
            .Take(100).ToListAsync(cancellationToken)).Select(ToResponse).ToList();
    }

    public async Task<GroupAssignmentResponse> CreateAssignmentAsync(
        Guid groupId, CreateGroupAssignmentRequest request, CancellationToken cancellationToken)
    {
        await RequireContentWriterAsync(groupId, cancellationToken);
        if (string.IsNullOrWhiteSpace(request.Title) || request.Title.Trim().Length > 200 ||
            request.Instructions?.Length > 4000 || (request.AttachmentFileId is null && request.LinkedExamId is null &&
                string.IsNullOrWhiteSpace(request.Instructions)))
        {
            throw new DomainException("INVALID_GROUP_ASSIGNMENT", "Provide a title and assignment instructions, image/file, or linked exam.");
        }

        if (request.AttachmentFileId is { } fileId)
        {
            var attachment = await db.FileObjects.AsNoTracking().SingleOrDefaultAsync(x => x.Id == fileId &&
                x.GroupId == groupId && x.Status == FileStatus.Uploaded, cancellationToken);
            if (attachment is null)
            {
                throw new DomainException("ASSIGNMENT_FILE_NOT_FOUND", "The uploaded attachment does not belong to this group.");
            }
        }
        if (request.LinkedExamId is { } examId && !await db.Exams.AnyAsync(x => x.Id == examId && x.GroupId == groupId, cancellationToken))
        {
            throw new DomainException("ASSIGNMENT_EXAM_NOT_FOUND", "The linked exam does not belong to this group.");
        }

        var assignment = new GroupAssignment
        {
            TenantId = TenantScope.RequireTenant(tenantContext),
            GroupId = groupId,
            Title = request.Title.Trim(),
            Instructions = Clean(request.Instructions),
            DueOn = request.DueOn,
            AttachmentFileId = request.AttachmentFileId,
            LinkedExamId = request.LinkedExamId,
            CreatedByUserId = TenantScope.RequireUser(tenantContext)
        };
        db.GroupAssignments.Add(assignment);
        await audit.WriteAsync(assignment.TenantId, tenantContext.UserId, AuditActorType.User,
            "group.assignment.created", "GroupAssignment", assignment.Id,
            null, new { assignment.GroupId, assignment.Title, assignment.DueOn }, null, null, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(assignment);
    }

    public async Task<IReadOnlyList<GroupAssignmentSubmissionResponse>> ListSubmissionsAsync(
        Guid groupId, Guid? assignmentId, CancellationToken cancellationToken)
    {
        await TeacherScope.EnsureGroupAccessAsync(db, tenantContext, groupId, cancellationToken);
        var query = db.GroupAssignmentSubmissions.AsNoTracking()
            .Where(x => db.GroupAssignments.Any(assignment => assignment.Id == x.AssignmentId && assignment.GroupId == groupId));
        if (await TeacherScope.HasRoleAsync(db, tenantContext, MembershipRole.Student, cancellationToken))
        {
            var userId = TenantScope.RequireUser(tenantContext);
            var studentId = await db.Students.AsNoTracking()
                .Where(s => s.UserId == userId)
                .Select(s => (Guid?)s.Id)
                .FirstOrDefaultAsync(cancellationToken);
            if (studentId is null)
            {
                return [];
            }

            query = query.Where(x => x.StudentId == studentId.Value);
        }

        if (assignmentId is { } id)
        {
            query = query.Where(x => x.AssignmentId == id);
        }

        var rows = await query.OrderByDescending(x => x.SubmittedAt).Take(200).ToListAsync(cancellationToken);
        var studentIds = rows.Select(x => x.StudentId).Distinct().ToList();
        var names = await db.Students.AsNoTracking()
            .Where(student => studentIds.Contains(student.Id))
            .ToDictionaryAsync(student => student.Id, student => student.FullName, cancellationToken);
        return rows.Select(row => ToResponse(row, names.GetValueOrDefault(row.StudentId, "طالب"))).ToList();
    }

    public async Task<GroupAssignmentSubmissionResponse> SubmitAssignmentAsync(
        Guid assignmentId, SubmitGroupAssignmentRequest request, CancellationToken cancellationToken)
    {
        var assignment = await db.GroupAssignments.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == assignmentId, cancellationToken)
            ?? throw new DomainException("ASSIGNMENT_NOT_FOUND", "Assignment not found.");
        await TeacherScope.EnsureGroupAccessAsync(db, tenantContext, assignment.GroupId, cancellationToken);

        var userId = TenantScope.RequireUser(tenantContext);
        var student = await db.Students.SingleOrDefaultAsync(x => x.UserId == userId, cancellationToken)
            ?? throw new DomainException("STUDENT_PORTAL_REQUIRED", "Only an activated student can submit homework.");
        if (!await db.Enrollments.AnyAsync(x =>
                x.GroupId == assignment.GroupId && x.StudentId == student.Id && x.Status == EnrollmentStatus.Active,
                cancellationToken))
        {
            throw new DomainException("STUDENT_NOT_ENROLLED", "You are not enrolled in this group.");
        }

        if (request.FileId is { } fileId)
        {
            var file = await db.FileObjects.AsNoTracking().SingleOrDefaultAsync(x => x.Id == fileId &&
                x.Status == FileStatus.Uploaded && x.CreatedByUserId == userId, cancellationToken);
            if (file is null)
            {
                throw new DomainException("ASSIGNMENT_FILE_NOT_FOUND", "Upload the homework file first.");
            }
        }

        var existing = await db.GroupAssignmentSubmissions
            .SingleOrDefaultAsync(x => x.AssignmentId == assignmentId && x.StudentId == student.Id, cancellationToken);
        if (existing is null)
        {
            existing = new GroupAssignmentSubmission
            {
                TenantId = assignment.TenantId,
                AssignmentId = assignmentId,
                StudentId = student.Id,
                FileId = request.FileId,
                Notes = Clean(request.Notes),
                SubmittedAt = clock.UtcNow
            };
            db.GroupAssignmentSubmissions.Add(existing);
        }
        else
        {
            existing.FileId = request.FileId ?? existing.FileId;
            existing.Notes = Clean(request.Notes) ?? existing.Notes;
            existing.SubmittedAt = clock.UtcNow;
        }

        await audit.WriteAsync(assignment.TenantId, userId, AuditActorType.User,
            "group.assignment.submitted", "GroupAssignmentSubmission", existing.Id,
            null, new { assignmentId, student.Id }, null, null, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(existing, student.FullName);
    }

    public async Task<IReadOnlyList<GroupOperationalSignalResponse>> ListSignalsAsync(
        Guid? groupId, bool unresolvedOnly, CancellationToken cancellationToken)
    {
        var query = db.GroupOperationalSignals.AsNoTracking();
        if (groupId is { } requestedGroup)
        {
            await TeacherScope.EnsureGroupAccessAsync(db, tenantContext, requestedGroup, cancellationToken);
            query = query.Where(x => x.GroupId == requestedGroup);
        }
        else if (await TeacherScope.IsTeacherAsync(db, tenantContext, cancellationToken))
        {
            query = query.Where(x => TeacherScope.Groups(db, tenantContext).Any(group => group.Id == x.GroupId));
        }

        if (unresolvedOnly)
        {
            query = query.Where(x => x.ResolvedAt == null);
        }
        return (await query.OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id)
            .Take(200).ToListAsync(cancellationToken)).Select(ToResponse).ToList();
    }

    public async Task<GroupOperationalSignalResponse> CreateSignalAsync(
        Guid groupId, CreateGroupOperationalSignalRequest request, CancellationToken cancellationToken)
    {
        await TeacherScope.EnsureGroupAccessAsync(db, tenantContext, groupId, cancellationToken);
        if (!await TeacherScope.HasRoleAsync(db, tenantContext, MembershipRole.Owner, cancellationToken) &&
            !await TeacherScope.IsTeacherAsync(db, tenantContext, cancellationToken))
        {
            throw new DomainException("FORBIDDEN", "Only an owner or assigned teacher may create group signals.");
        }
        if (!SignalTypes.Contains(request.SignalType) || !Severities.Contains(request.Severity) ||
            string.IsNullOrWhiteSpace(request.Title) || request.Title.Trim().Length > 200 ||
            request.Detail?.Length > 4000 || request.SuggestedMessage?.Length > 4000)
        {
            throw new DomainException("INVALID_OPERATIONAL_SIGNAL", "Signal type, severity, title, or message is invalid.");
        }
        if (request.StudentId is { } studentId && !await db.Enrollments.AnyAsync(x =>
            x.GroupId == groupId && x.StudentId == studentId && x.Status == EnrollmentStatus.Active, cancellationToken))
        {
            throw new DomainException("STUDENT_NOT_ENROLLED", "The signal student must have an active enrollment in this group.");
        }

        var signal = new GroupOperationalSignal
        {
            TenantId = TenantScope.RequireTenant(tenantContext),
            GroupId = groupId,
            StudentId = request.StudentId,
            SignalType = request.SignalType.Trim().ToLowerInvariant(),
            Severity = Severities.First(x => string.Equals(x, request.Severity, StringComparison.OrdinalIgnoreCase)),
            Title = request.Title.Trim(),
            Detail = Clean(request.Detail),
            SuggestedMessage = Clean(request.SuggestedMessage),
            CreatedByUserId = TenantScope.RequireUser(tenantContext),
            CreatedAt = clock.UtcNow,
            UpdatedAt = clock.UtcNow
        };
        db.GroupOperationalSignals.Add(signal);
        await audit.WriteAsync(signal.TenantId, tenantContext.UserId, AuditActorType.User,
            "group.operational_signal.created", "GroupOperationalSignal", signal.Id,
            null, new { signal.GroupId, signal.StudentId, signal.SignalType, signal.Severity }, null, null, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(signal);
    }

    public async Task<GroupOperationalSignalResponse> ResolveSignalAsync(Guid signalId, CancellationToken cancellationToken)
    {
        var signal = await db.GroupOperationalSignals.SingleOrDefaultAsync(x => x.Id == signalId, cancellationToken)
            ?? throw new DomainException("OPERATIONAL_SIGNAL_NOT_FOUND", "Operational signal not found.");
        await TeacherScope.EnsureGroupAccessAsync(db, tenantContext, signal.GroupId, cancellationToken);
        if (!await TeacherScope.HasRoleAsync(db, tenantContext, MembershipRole.Owner, cancellationToken) &&
            !await TeacherScope.IsTeacherAsync(db, tenantContext, cancellationToken))
        {
            throw new DomainException("FORBIDDEN", "Only an owner or assigned teacher may resolve group signals.");
        }
        if (signal.ResolvedAt is null)
        {
            signal.ResolvedAt = clock.UtcNow;
            await audit.WriteAsync(signal.TenantId, tenantContext.UserId, AuditActorType.User,
                "group.operational_signal.resolved", "GroupOperationalSignal", signal.Id,
                null, new { signal.ResolvedAt }, null, null, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
        }
        return ToResponse(signal);
    }

    private async Task RequireContentWriterAsync(Guid groupId, CancellationToken cancellationToken)
    {
        await TeacherScope.EnsureGroupAccessAsync(db, tenantContext, groupId, cancellationToken);
        if (!await TeacherScope.HasRoleAsync(db, tenantContext, MembershipRole.Owner, cancellationToken) &&
            (!await TeacherScope.IsTeacherAsync(db, tenantContext, cancellationToken) ||
             !tenantContext.HasPermission(EduCore.Contracts.Common.PermissionNames.ContentWrite)))
        {
            throw new DomainException("FORBIDDEN", "Only an owner or a teacher with content.write may publish group content.");
        }
    }

    private static GroupAnnouncementResponse ToResponse(GroupAnnouncement x) =>
        new(x.Id, x.GroupId, x.Title, x.Body, x.PublishedAt);

    private static GroupAssignmentResponse ToResponse(GroupAssignment x) =>
        new(x.Id, x.GroupId, x.Title, x.Instructions, x.DueOn, x.AttachmentFileId, x.LinkedExamId, x.CreatedAt);

    private static GroupAssignmentSubmissionResponse ToResponse(GroupAssignmentSubmission x, string studentName) =>
        new(x.Id, x.AssignmentId, x.StudentId, studentName, x.FileId, x.Notes, x.SubmittedAt);

    private static GroupOperationalSignalResponse ToResponse(GroupOperationalSignal x) =>
        new(x.Id, x.GroupId, x.StudentId, x.SignalType, x.Severity, x.Title, x.Detail, x.SuggestedMessage, x.CreatedAt, x.ResolvedAt);

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
