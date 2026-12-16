using EduCore.Application.Abstractions;
using EduCore.Application.Common;
using EduCore.Application.Abstractions.Services;
using EduCore.Contracts.Academic;
using EduCore.Contracts.Common;
using EduCore.Domain.Academic;
using EduCore.Domain.Common;
using EduCore.Domain.Finance;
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
        var query = TeacherScope.Groups(db, tenantContext).AsNoTracking().Where(x => x.Status != GroupStatus.Archived);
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
        var group = await TeacherScope.Groups(db, tenantContext).AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new DomainException("GROUP_NOT_FOUND", "Group not found.");
        var counts = await ActiveEnrollmentCountsAsync([id], cancellationToken);
        return ToResponse(group, counts.GetValueOrDefault(id));
    }

    public async Task<GroupResponse> CreateAsync(CreateGroupRequest request, CancellationToken cancellationToken)
    {
        await TeacherScope.RequireOwnerAsync(db, tenantContext, cancellationToken);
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
        var schedule = ValidateSchedule(request.ScheduleDays ?? [], request.ScheduleTime);
        if (request.TeacherId is { } teacherId)
        {
            await EnsureTeacherAssignmentAllowedAsync(tenantId, teacherId, cancellationToken);
        }
        var group = new Group
        {
            TenantId = tenantId,
            Name = request.Name.Trim(),
            Description = Clean(request.Description),
            Subject = Clean(request.Subject),
            MonthlyFee = Money.Round(request.MonthlyFee),
            Capacity = request.Capacity,
            AcademicYear = request.AcademicYear.Trim(),
            TeacherId = request.TeacherId,
            ScheduleDays = schedule,
            ScheduleTime = request.ScheduleTime,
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

    public async Task<GroupResponse> AssignTeacherAsync(Guid groupId, Guid? teacherId, CancellationToken cancellationToken)
    {
        await EnsureOwnerManageAsync(cancellationToken);
        var group = await db.Groups.SingleOrDefaultAsync(x => x.Id == groupId, cancellationToken)
            ?? throw new DomainException("GROUP_NOT_FOUND", "Group not found.");
        if (teacherId is { } assignedTeacherId)
        {
            await EnsureTeacherAssignmentAllowedAsync(group.TenantId, assignedTeacherId, cancellationToken);
        }

        var oldTeacherId = group.TeacherId;
        group.TeacherId = teacherId;
        await audit.WriteAsync(group.TenantId, tenantContext.UserId, AuditActorType.User, "group.teacher_assigned", "Group", group.Id,
            new { TeacherId = oldTeacherId }, new { TeacherId = group.TeacherId }, null, null, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        var counts = await ActiveEnrollmentCountsAsync([group.Id], cancellationToken);
        return ToResponse(group, counts.GetValueOrDefault(group.Id));
    }

    public async Task<GroupResponse> UpdateScheduleAsync(Guid groupId, UpdateGroupScheduleRequest request, CancellationToken cancellationToken)
    {
        await EnsureOwnerManageAsync(cancellationToken);
        var group = await db.Groups.SingleOrDefaultAsync(x => x.Id == groupId, cancellationToken)
            ?? throw new DomainException("GROUP_NOT_FOUND", "Group not found.");
        var days = ValidateSchedule(request.Days, request.Time);
        var oldSchedule = new { group.ScheduleDays, group.ScheduleTime };
        group.ScheduleDays = days;
        group.ScheduleTime = request.Time;
        await audit.WriteAsync(group.TenantId, tenantContext.UserId, AuditActorType.User, "group.schedule_updated", "Group", group.Id,
            oldSchedule, new { group.ScheduleDays, group.ScheduleTime }, null, null, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        var counts = await ActiveEnrollmentCountsAsync([group.Id], cancellationToken);
        return ToResponse(group, counts.GetValueOrDefault(group.Id));
    }

    public async Task<PagedResult<StudentResponse>> ListStudentsAsync(Guid groupId, string? cursor, int limit, CancellationToken cancellationToken)
    {
        var group = await TeacherScope.Groups(db, tenantContext).AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == groupId, cancellationToken)
            ?? throw new DomainException("GROUP_NOT_FOUND", "Group not found.");
        limit = Math.Clamp(limit, 1, 100);
        var page = PageCursor.Decode(cursor);
        var query = TeacherScope.Students(db, tenantContext).AsNoTracking()
            .Where(student => db.Enrollments.Any(enrollment => enrollment.GroupId == groupId &&
                enrollment.StudentId == student.Id && enrollment.Status == EnrollmentStatus.Active));
        if (page is { } p)
        {
            query = query.Where(student => student.CreatedAt < p.CreatedAt ||
                (student.CreatedAt == p.CreatedAt && student.Id.CompareTo(p.Id) < 0));
        }

        var rows = await query.OrderByDescending(student => student.CreatedAt).ThenByDescending(student => student.Id)
            .Take(limit + 1).ToListAsync(cancellationToken);
        var hasMore = rows.Count > limit;
        var students = rows.Take(limit).ToList();
        var next = hasMore && students.Count > 0
            ? PageCursor.Encode(students[^1].CreatedAt, students[^1].Id)
            : null;
        var canReadParents = TeacherScope.CanReadParents(tenantContext);
        return new PagedResult<StudentResponse>(students.Select(student => new StudentResponse(
            student.Id, student.StudentCode, student.FullName,
            canReadParents ? student.GuardianName : null,
            canReadParents ? student.GuardianPhone : null,
            canReadParents ? student.GuardianEmail : null,
            student.DateOfBirth, student.Status.ToString(), student.EnrolledAt, student.UpdatedAt,
            group.Id, group.Name, null, student.UserId is not null, student.Phone, student.QrPayload)).ToList(), next);
    }

    public async Task<ClassSessionResponse> CreateSessionAsync(Guid groupId, CreateClassSessionRequest request, CancellationToken cancellationToken)
    {
        await TeacherScope.RequireOwnerAsync(db, tenantContext, cancellationToken);
        if (request.EndsAt <= request.StartsAt)
        {
            throw new DomainException("INVALID_SESSION_TIME", "Session end time must be after the start time.");
        }
        if (string.IsNullOrWhiteSpace(request.Title))
        {
            throw new DomainException("INVALID_SESSION_TITLE", "Session title is required.");
        }

        var group = await TeacherScope.Groups(db, tenantContext).SingleOrDefaultAsync(x => x.Id == groupId, cancellationToken)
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
        var exists = await TeacherScope.Groups(db, tenantContext).AnyAsync(x => x.Id == groupId, cancellationToken);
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
        await EnsureCanManageEnrollmentsAsync(cancellationToken);
        await using var transaction = await unitOfWork.BeginAsync(cancellationToken);
        try
        {
            // Serialize capacity checks for one group with the enrollment
            // insert. Without this lock two requests can both observe the last
            // free seat and overfill the group.
            await db.AcquireAdvisoryXactLockAsync($"group-capacity:{groupId:N}", cancellationToken);
            var group = await TeacherScope.Groups(db, tenantContext).SingleOrDefaultAsync(x => x.Id == groupId, cancellationToken)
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

    public async Task<StudentResponse> TransferStudentAsync(
        Guid studentId,
        TransferStudentRequest request,
        CancellationToken cancellationToken)
    {
        await EnsureCanManageEnrollmentsAsync(cancellationToken);
        await using var transaction = await unitOfWork.BeginAsync(cancellationToken);
        try
        {
            await db.AcquireAdvisoryXactLockAsync($"group-capacity:{request.ToGroupId:N}", cancellationToken);
            var targetGroup = await TeacherScope.Groups(db, tenantContext)
                .SingleOrDefaultAsync(x => x.Id == request.ToGroupId, cancellationToken)
                ?? throw new DomainException("GROUP_NOT_FOUND", "Target group not found.");
            if (targetGroup.Status != GroupStatus.Active)
            {
                throw new DomainException("GROUP_NOT_ACTIVE", "Students can only be transferred into an active group.");
            }

            var student = await db.Students.SingleOrDefaultAsync(x => x.Id == studentId, cancellationToken)
                ?? throw new DomainException("STUDENT_NOT_FOUND", "Student not found.");
            if (student.Status != StudentStatus.Active)
            {
                throw new DomainException("STUDENT_NOT_ACTIVE", "Only active students can be transferred.");
            }

            var targetEnrollment = await db.Enrollments.SingleOrDefaultAsync(
                x => x.GroupId == request.ToGroupId && x.StudentId == studentId, cancellationToken);
            if (targetEnrollment is { Status: EnrollmentStatus.Active })
            {
                throw new DomainException("ALREADY_ENROLLED", "The student is already enrolled in the target group.");
            }

            var activeCount = await db.Enrollments.CountAsync(
                x => x.GroupId == request.ToGroupId && x.Status == EnrollmentStatus.Active, cancellationToken);
            if (targetGroup.Capacity is { } capacity && activeCount >= capacity)
            {
                throw new DomainException("GROUP_CAPACITY_REACHED", "The target group has reached its capacity.");
            }

            var existingActive = request.FromGroupId is { } fromGroupId
                ? await db.Enrollments.Where(x => x.StudentId == studentId && x.GroupId == fromGroupId && x.Status == EnrollmentStatus.Active).ToListAsync(cancellationToken)
                : await db.Enrollments.Where(x => x.StudentId == studentId && x.GroupId != request.ToGroupId && x.Status == EnrollmentStatus.Active).ToListAsync(cancellationToken);

            foreach (var old in existingActive)
            {
                old.Status = EnrollmentStatus.Withdrawn;
            }

            if (targetEnrollment is null)
            {
                targetEnrollment = new Enrollment
                {
                    TenantId = targetGroup.TenantId,
                    GroupId = request.ToGroupId,
                    StudentId = studentId,
                    EnrolledAt = DateOnly.FromDateTime(DateTime.UtcNow),
                    Status = EnrollmentStatus.Active
                };
                db.Enrollments.Add(targetEnrollment);
            }
            else
            {
                targetEnrollment.Status = EnrollmentStatus.Active;
                targetEnrollment.EnrolledAt = DateOnly.FromDateTime(DateTime.UtcNow);
            }

            await db.SaveChangesAsync(cancellationToken);
            await audit.WriteAsync(targetGroup.TenantId, tenantContext.UserId, AuditActorType.User,
                "enrollment.transferred", "Student", studentId,
                new { FromGroupId = request.FromGroupId ?? existingActive.FirstOrDefault()?.GroupId },
                new { ToGroupId = request.ToGroupId }, null, null, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            var canReadParents = TeacherScope.CanReadParents(tenantContext);
            return new StudentResponse(
                student.Id, student.StudentCode, student.FullName,
                canReadParents ? student.GuardianName : null,
                canReadParents ? student.GuardianPhone : null,
                canReadParents ? student.GuardianEmail : null,
                student.DateOfBirth, student.Status.ToString(), student.EnrolledAt, student.UpdatedAt,
                targetGroup.Id, targetGroup.Name, null, student.UserId is not null, student.Phone, student.QrPayload);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task UnenrollAsync(Guid groupId, Guid studentId, CancellationToken cancellationToken)
    {
        await EnsureCanManageEnrollmentsAsync(cancellationToken);
        var enrollment = await db.Enrollments.SingleOrDefaultAsync(
            x => x.GroupId == groupId && x.StudentId == studentId && x.Status == EnrollmentStatus.Active,
            cancellationToken)
            ?? throw new DomainException("ENROLLMENT_NOT_FOUND", "Active enrollment not found.");

        enrollment.Status = EnrollmentStatus.Withdrawn;
        await audit.WriteAsync(enrollment.TenantId, tenantContext.UserId, AuditActorType.User,
            "enrollment.withdrawn", "Enrollment", enrollment.Id, null, new { groupId, studentId }, null, null, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task EnsureCanManageEnrollmentsAsync(CancellationToken cancellationToken)
    {
        var isOwner = await TeacherScope.HasRoleAsync(db, tenantContext, MembershipRole.Owner, cancellationToken);
        var isSecretary = await TeacherScope.HasRoleAsync(db, tenantContext, MembershipRole.Secretary, cancellationToken);
        if (!isOwner && !isSecretary)
        {
            throw new DomainException("OWNER_REQUIRED", "Only an active tenant owner or secretary can manage group enrollments.");
        }
    }

    public async Task<GroupAnalysisResponse> GetAnalysisAsync(Guid groupId, CancellationToken cancellationToken)
    {
        if (await TeacherScope.HasRoleAsync(db, tenantContext, MembershipRole.Student, cancellationToken))
        {
            throw new DomainException("FORBIDDEN", "Group analysis is available to staff only.");
        }

        var group = await TeacherScope.Groups(db, tenantContext).AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == groupId, cancellationToken)
            ?? throw new DomainException("GROUP_NOT_FOUND", "Group not found.");

        var students = await db.Enrollments.CountAsync(
            x => x.GroupId == groupId && x.Status == EnrollmentStatus.Active, cancellationToken);
        var exams = await db.Exams.CountAsync(x => x.GroupId == groupId, cancellationToken);
        var assignments = await db.GroupAssignments.CountAsync(x => x.GroupId == groupId, cancellationToken);
        var announcements = await db.GroupAnnouncements.CountAsync(x => x.GroupId == groupId, cancellationToken);
        var submitted = await db.GroupAssignmentSubmissions.CountAsync(x =>
            db.GroupAssignments.Any(assignment => assignment.Id == x.AssignmentId && assignment.GroupId == groupId),
            cancellationToken);
        var outstanding = await db.Invoices
            .Where(invoice => invoice.Status != InvoiceStatus.Void && invoice.Status != InvoiceStatus.Paid &&
                              db.Enrollments.Any(enrollment =>
                                  enrollment.StudentId == invoice.StudentId &&
                                  enrollment.GroupId == groupId &&
                                  enrollment.Status == EnrollmentStatus.Active))
            .SumAsync(invoice => (decimal?)(invoice.TotalAmount - invoice.PaidAmount), cancellationToken) ?? 0m;

        return new GroupAnalysisResponse(
            group.Id, group.Name, group.Subject, students, exams, assignments, announcements,
            Math.Max(0, (assignments * students) - submitted), outstanding, group.MonthlyFee);
    }

    public async Task<GroupAttendanceSummaryResponse> GetAttendanceSummaryAsync(Guid groupId, CancellationToken cancellationToken)
    {
        var group = await TeacherScope.Groups(db, tenantContext).AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == groupId, cancellationToken)
            ?? throw new DomainException("GROUP_NOT_FOUND", "Group not found.");

        var sessionIds = await db.ClassSessions.AsNoTracking()
            .Where(x => x.GroupId == group.Id)
            .OrderByDescending(x => x.StartsAt)
            .Select(x => new { x.Id, x.StartsAt })
            .ToListAsync(cancellationToken);

        var idSet = sessionIds.Select(x => x.Id).ToList();
        var records = idSet.Count == 0
            ? []
            : await db.AttendanceRecords.AsNoTracking()
                .Where(x => idSet.Contains(x.ClassSessionId))
                .Select(x => new { x.StudentId, x.ClassSessionId, x.Status, x.RecordedAt })
                .ToListAsync(cancellationToken);

        var sessionOrder = sessionIds.Select((s, idx) => new { s.Id, idx }).ToDictionary(x => x.Id, x => x.idx);
        var perStudent = records
            .GroupBy(x => x.StudentId)
            .Select(g =>
            {
                var latest = g.OrderBy(r => sessionOrder.GetValueOrDefault(r.ClassSessionId, int.MaxValue))
                    .ThenByDescending(r => r.RecordedAt)
                    .FirstOrDefault();
                return new StudentAttendanceSummaryItem(
                    g.Key,
                    g.Count(r => r.Status == AttendanceStatus.Present),
                    g.Count(r => r.Status == AttendanceStatus.Absent),
                    g.Count(r => r.Status == AttendanceStatus.Late),
                    g.Count(r => r.Status == AttendanceStatus.Excused),
                    latest?.Status.ToString());
            })
            .ToList();

        return new GroupAttendanceSummaryResponse(
            group.Id,
            sessionIds.Count,
            perStudent.Sum(x => x.PresentCount),
            perStudent.Sum(x => x.AbsentCount),
            perStudent.Sum(x => x.LateCount),
            perStudent);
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
            group.Status.ToString(), group.AcademicYear, activeEnrollments, group.TeacherId,
            group.ScheduleDays, group.ScheduleTime);

    private async Task EnsureOwnerManageAsync(CancellationToken cancellationToken)
    {
        await TeacherScope.RequireOwnerAsync(db, tenantContext, cancellationToken);
    }

    private async Task EnsureTeacherAssignmentAllowedAsync(Guid tenantId, Guid teacherId, CancellationToken cancellationToken)
    {
        var tenant = await db.Tenants.SingleOrDefaultAsync(x => x.Id == tenantId, cancellationToken)
            ?? throw new DomainException("TENANT_NOT_FOUND", "Tenant not found.");
        if (tenant.Type != TenantType.EducationCenter)
        {
            throw new DomainException("TEACHER_ASSIGNMENT_REQUIRES_CENTER", "Groups in a private teacher workspace cannot be assigned to staff teachers.");
        }
        var isActiveTeacher = await db.Memberships.AnyAsync(x => x.TenantId == tenantId && x.UserId == teacherId &&
            x.Role == MembershipRole.Teacher && x.Status == MembershipStatus.Active, cancellationToken);
        if (!isActiveTeacher)
        {
            throw new DomainException("TEACHER_MEMBERSHIP_REQUIRED", "The assigned account must be an active Teacher member of this center.");
        }
    }

    private static List<string> ValidateSchedule(IReadOnlyList<string> days, TimeOnly? time)
    {
        if (days is null)
        {
            throw new DomainException("INVALID_GROUP_SCHEDULE", "Schedule days must be provided as a list.");
        }
        var normalized = new List<string>();
        var aliases = new Dictionary<string, DayOfWeek>(StringComparer.OrdinalIgnoreCase)
        {
            ["سبت"] = DayOfWeek.Saturday,
            ["السبت"] = DayOfWeek.Saturday,
            ["أحد"] = DayOfWeek.Sunday,
            ["الاحد"] = DayOfWeek.Sunday,
            ["الأحد"] = DayOfWeek.Sunday,
            ["اثنين"] = DayOfWeek.Monday,
            ["الاثنين"] = DayOfWeek.Monday,
            ["إثنين"] = DayOfWeek.Monday,
            ["اتنين"] = DayOfWeek.Monday,
            ["ثلاثاء"] = DayOfWeek.Tuesday,
            ["الثلاثاء"] = DayOfWeek.Tuesday,
            ["أربعاء"] = DayOfWeek.Wednesday,
            ["الاربعاء"] = DayOfWeek.Wednesday,
            ["الأربعاء"] = DayOfWeek.Wednesday,
            ["خميس"] = DayOfWeek.Thursday,
            ["الخميس"] = DayOfWeek.Thursday,
            ["جمعة"] = DayOfWeek.Friday,
            ["الجمعة"] = DayOfWeek.Friday
        };
        foreach (var day in days)
        {
            if (string.IsNullOrWhiteSpace(day))
            {
                throw new DomainException("INVALID_GROUP_SCHEDULE", "Schedule days must be weekday names.");
            }
            if (!Enum.TryParse<DayOfWeek>(day, true, out var parsed) && !aliases.TryGetValue(day.Trim(), out parsed) ||
                !Enum.IsDefined(parsed))
            {
                throw new DomainException("INVALID_GROUP_SCHEDULE", $"'{day}' is not a valid weekday name.");
            }
            var canonical = parsed.ToString();
            if (!normalized.Contains(canonical, StringComparer.Ordinal))
            {
                normalized.Add(canonical);
            }
        }
        if ((normalized.Count == 0) != (time is null))
        {
            throw new DomainException("INVALID_GROUP_SCHEDULE", "Provide both at least one schedule day and a time, or clear both.");
        }
        return normalized;
    }

    private static ClassSessionResponse ToResponse(ClassSession session) =>
        new(session.Id, session.GroupId, session.Title, session.StartsAt, session.EndsAt, session.Location, session.Status.ToString());

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
