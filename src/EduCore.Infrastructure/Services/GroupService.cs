using EduCore.Application.Abstractions;
using EduCore.Application.Common;
using EduCore.Application.Abstractions.Services;
using EduCore.Contracts.Academic;
using EduCore.Contracts.Common;
using EduCore.Domain.Academic;
using EduCore.Domain.Common;
using EduCore.Domain.Platform;
using EduCore.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EduCore.Infrastructure.Services;

public sealed class GroupService(
    Persistence.EduCoreDbContext db,
    ITenantContextAccessor tenantContext,
    IAuditWriter audit,
    IUnitOfWork unitOfWork) : IGroupService
{
    public async Task<PagedResult<GroupResponse>> ListAsync(string? cursor, int limit, CancellationToken cancellationToken)
    {
        limit = Math.Clamp(limit, 1, 100);
        var page = PageCursor.Decode(cursor);
        var query = db.Groups.AsNoTracking().Where(x => x.Status != GroupStatus.Archived);
        if (page is { } p)
        {
            query = query.Where(x => x.CreatedAt < p.CreatedAt || (x.CreatedAt == p.CreatedAt && x.Id.CompareTo(p.Id) < 0));
        }

        var rows = await query.OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id).Take(limit + 1).ToListAsync(cancellationToken);
        var hasMore = rows.Count > limit;
        var groups = rows.Take(limit).ToList();
        var counts = await ActiveEnrollmentCountsAsync(groups.Select(x => x.Id).ToList(), cancellationToken);
        var next = hasMore && groups.Count > 0 ? PageCursor.Encode(groups[^1].CreatedAt, groups[^1].Id) : null;

        return new PagedResult<GroupResponse>(groups.Select(x => ToResponse(x, counts.GetValueOrDefault(x.Id))).ToList(), next);
    }

    public async Task<GroupResponse> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var group = await db.Groups.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new DomainException("GROUP_NOT_FOUND", "Group not found.");
        var counts = await ActiveEnrollmentCountsAsync([id], cancellationToken);
        return ToResponse(group, counts.GetValueOrDefault(id));
    }

    public async Task<GroupResponse> CreateAsync(CreateGroupRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Trim().Length > 200)
        {
            throw new DomainException("INVALID_GROUP_NAME", "Group name is required and must be at most 200 characters.");
        }
        if (request.MonthlyFee < 0)
        {
            throw new DomainException("INVALID_MONTHLY_FEE", "Monthly fee cannot be negative.");
        }
        if (request.Capacity is <= 0)
        {
            throw new DomainException("INVALID_CAPACITY", "Capacity must be greater than zero when supplied.");
        }
        if (string.IsNullOrWhiteSpace(request.AcademicYear) || request.AcademicYear.Trim().Length > 40)
        {
            throw new DomainException("INVALID_ACADEMIC_YEAR", "Academic year is required and must be at most 40 characters.");
        }

        var tenantId = TenantScope.RequireTenant(tenantContext);
        var userId = TenantScope.RequireUser(tenantContext);
        var group = new Group
        {
            TenantId = tenantId,
            Name = request.Name.Trim(),
            Description = Clean(request.Description),
            Subject = Clean(request.Subject),
            MonthlyFee = Money.Round(request.MonthlyFee),
            Capacity = request.Capacity,
            AcademicYear = request.AcademicYear.Trim(),
            CreatedByUserId = userId
        };

        await using var transaction = await unitOfWork.BeginAsync(cancellationToken);
        try
        {
            db.Groups.Add(group);
            await db.SaveChangesAsync(cancellationToken);
            await audit.WriteAsync(tenantId, userId, AuditActorType.User, "group.created", "Group", group.Id,
                null, new { group.Name, group.MonthlyFee }, null, null, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return ToResponse(group, 0);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<ClassSessionResponse> CreateSessionAsync(Guid groupId, CreateClassSessionRequest request, CancellationToken cancellationToken)
    {
        if (request.EndsAt <= request.StartsAt)
        {
            throw new DomainException("INVALID_SESSION_TIME", "Session end time must be after the start time.");
        }
        if (string.IsNullOrWhiteSpace(request.Title))
        {
            throw new DomainException("INVALID_SESSION_TITLE", "Session title is required.");
        }

        var group = await db.Groups.SingleOrDefaultAsync(x => x.Id == groupId, cancellationToken)
            ?? throw new DomainException("GROUP_NOT_FOUND", "Group not found.");
        if (group.Status != GroupStatus.Active)
        {
            throw new DomainException("GROUP_NOT_ACTIVE", "Sessions can only be scheduled for active groups.");
        }

        var tenantId = TenantScope.RequireTenant(tenantContext);
        var userId = TenantScope.RequireUser(tenantContext);
        var session = new ClassSession
        {
            TenantId = tenantId,
            GroupId = groupId,
            Title = request.Title.Trim(),
            StartsAt = request.StartsAt,
            EndsAt = request.EndsAt,
            Location = Clean(request.Location),
            CreatedByUserId = userId
        };

        await using var transaction = await unitOfWork.BeginAsync(cancellationToken);
        try
        {
            db.ClassSessions.Add(session);
            await db.SaveChangesAsync(cancellationToken);
            await audit.WriteAsync(tenantId, userId, AuditActorType.User, "class_session.created", "ClassSession", session.Id,
                null, new { session.GroupId, session.StartsAt, session.EndsAt }, null, null, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return ToResponse(session);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<IReadOnlyList<ClassSessionResponse>> ListSessionsAsync(Guid groupId, CancellationToken cancellationToken)
    {
        var exists = await db.Groups.AnyAsync(x => x.Id == groupId, cancellationToken);
        if (!exists)
        {
            throw new DomainException("GROUP_NOT_FOUND", "Group not found.");
        }

        var sessions = await db.ClassSessions.AsNoTracking()
            .Where(x => x.GroupId == groupId)
            .OrderByDescending(x => x.StartsAt)
            .ToListAsync(cancellationToken);
        return sessions.Select(ToResponse).ToList();
    }

    public async Task EnrollAsync(Guid groupId, Guid studentId, CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginAsync(cancellationToken);
        try
        {
            // Serialize capacity checks for one group with the enrollment
            // insert. Without this lock two requests can both observe the last
            // free seat and overfill the group.
            await db.AcquireAdvisoryXactLockAsync($"group-capacity:{groupId:N}", cancellationToken);
            var group = await db.Groups.SingleOrDefaultAsync(x => x.Id == groupId, cancellationToken)
                ?? throw new DomainException("GROUP_NOT_FOUND", "Group not found.");
            if (group.Status != GroupStatus.Active)
            {
                throw new DomainException("GROUP_NOT_ACTIVE", "Students can only be enrolled in an active group.");
            }

            var student = await db.Students.SingleOrDefaultAsync(x => x.Id == studentId, cancellationToken)
                ?? throw new DomainException("STUDENT_NOT_FOUND", "Student not found.");
            if (student.Status != StudentStatus.Active)
            {
                throw new DomainException("STUDENT_NOT_ACTIVE", "Only active students can be enrolled.");
            }

            var enrollment = await db.Enrollments.SingleOrDefaultAsync(
                x => x.GroupId == groupId && x.StudentId == studentId, cancellationToken);

            var activeCount = await db.Enrollments.CountAsync(
                x => x.GroupId == groupId && x.Status == EnrollmentStatus.Active, cancellationToken);

            if (enrollment is { Status: EnrollmentStatus.Active })
            {
                throw new DomainException("ALREADY_ENROLLED", "The student is already enrolled in this group.");
            }

            if (group.Capacity is { } capacity && activeCount >= capacity)
            {
                throw new DomainException("GROUP_CAPACITY_REACHED", "The group has reached its capacity.");
            }

            if (enrollment is null)
            {
                enrollment = new Enrollment
                {
                    TenantId = group.TenantId,
                    GroupId = groupId,
                    StudentId = studentId,
                    EnrolledAt = DateOnly.FromDateTime(DateTime.UtcNow),
                    Status = EnrollmentStatus.Active
                };
                db.Enrollments.Add(enrollment);
            }
            else
            {
                enrollment.Status = EnrollmentStatus.Active;
                enrollment.EnrolledAt = DateOnly.FromDateTime(DateTime.UtcNow);
            }

            await db.SaveChangesAsync(cancellationToken);
            await audit.WriteAsync(group.TenantId, tenantContext.UserId, AuditActorType.User, "enrollment.activated", "Enrollment", enrollment.Id,
                null, new { enrollment.GroupId, enrollment.StudentId }, null, null, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    private async Task<Dictionary<Guid, int>> ActiveEnrollmentCountsAsync(IReadOnlyCollection<Guid> groupIds, CancellationToken cancellationToken)
    {
        if (groupIds.Count == 0)
        {
            return [];
        }

        return await db.Enrollments.AsNoTracking()
            .Where(x => groupIds.Contains(x.GroupId) && x.Status == EnrollmentStatus.Active)
            .GroupBy(x => x.GroupId)
            .Select(x => new { GroupId = x.Key, Count = x.Count() })
            .ToDictionaryAsync(x => x.GroupId, x => x.Count, cancellationToken);
    }

    private static GroupResponse ToResponse(Group group, int activeEnrollments) =>
        new(group.Id, group.Name, group.Description, group.Subject, group.MonthlyFee, group.Capacity,
            group.Status.ToString(), group.AcademicYear, activeEnrollments);

    private static ClassSessionResponse ToResponse(ClassSession session) =>
        new(session.Id, session.GroupId, session.Title, session.StartsAt, session.EndsAt, session.Location, session.Status.ToString());

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
