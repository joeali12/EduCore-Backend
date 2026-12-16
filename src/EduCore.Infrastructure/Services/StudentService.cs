using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using ClosedXML.Excel;
using EduCore.Application.Abstractions;
using EduCore.Application.Abstractions.Providers;
using EduCore.Application.Common;
using EduCore.Application.Abstractions.Services;
using EduCore.Contracts.Academic;
using EduCore.Contracts.Common;
using EduCore.Contracts.Reporting;
using EduCore.Domain.Academic;
using EduCore.Domain.Common;
using EduCore.Domain.Identity;
using EduCore.Domain.Platform;
using Microsoft.EntityFrameworkCore;

namespace EduCore.Infrastructure.Services;

public sealed partial class StudentService(
    Persistence.EduCoreDbContext db,
    ITenantContextAccessor tenantContext,
    IAuditWriter audit,
    IUnitOfWork unitOfWork,
    ISubscriptionService subscriptions,
    NumberSequence sequences,
    IObjectStorage? storage = null,
    IClock? clock = null,
    IOpaqueTokenService? tokens = null) : IStudentService
{
    private const int MaxImportRows = 5000;
    // Reserved for tenant-scoped student codes; keep the injected sequencer in DI.
    private readonly NumberSequence _sequences = sequences ?? throw new ArgumentNullException(nameof(sequences));

    public async Task<PagedResult<StudentResponse>> ListAsync(string? cursor, int limit, string? search, CancellationToken cancellationToken)
    {
        _ = _sequences;
        limit = Math.Clamp(limit, 1, 100);
        var page = PageCursor.Decode(cursor);
        var query = TeacherScope.Students(db, tenantContext).AsNoTracking()
            .Where(x => x.Status != StudentStatus.Archived);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x =>
                EF.Functions.ILike(x.FullName, $"%{term}%") ||
                EF.Functions.ILike(x.StudentCode, $"%{term}%") ||
                (x.Phone != null && EF.Functions.ILike(x.Phone, $"%{term}%")) ||
                (x.GuardianPhone != null && EF.Functions.ILike(x.GuardianPhone, $"%{term}%")));
        }

        if (page is { } p)
        {
            query = query.Where(x => x.CreatedAt < p.CreatedAt || (x.CreatedAt == p.CreatedAt && x.Id.CompareTo(p.Id) < 0));
        }

        var rows = await query.OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id).Take(limit + 1).ToListAsync(cancellationToken);
        var hasMore = rows.Count > limit;
        var items = rows.Take(limit).ToList();
        var next = hasMore && items.Count > 0 ? PageCursor.Encode(items[^1].CreatedAt, items[^1].Id) : null;
        var canReadParents = TeacherScope.CanReadParents(tenantContext);
        var studentIds = items.Select(x => x.Id).ToList();
        var activeGroups = studentIds.Count == 0
            ? new Dictionary<Guid, (Guid GroupId, string GroupName)>()
            : (await (
                from enrollment in db.Enrollments.AsNoTracking()
                join grp in db.Groups.AsNoTracking() on enrollment.GroupId equals grp.Id
                where studentIds.Contains(enrollment.StudentId) && enrollment.Status == EnrollmentStatus.Active
                orderby enrollment.EnrolledAt descending
                select new { enrollment.StudentId, GroupId = grp.Id, GroupName = grp.Name }
            ).ToListAsync(cancellationToken))
                .GroupBy(x => x.StudentId)
                .ToDictionary(g => g.Key, g => (g.First().GroupId, g.First().GroupName));

        return new PagedResult<StudentResponse>(items.Select(student =>
        {
            var hasGroup = activeGroups.TryGetValue(student.Id, out var pair);
            return ToResponse(student, canReadParents, hasGroup ? pair.GroupId : null, hasGroup ? pair.GroupName : null);
        }).ToList(), next);
    }

    public async Task<StudentResponse> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var student = await TeacherScope.Students(db, tenantContext).AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new DomainException("STUDENT_NOT_FOUND", "Student not found.");
        var activeGroup = await (
            from enrollment in db.Enrollments.AsNoTracking()
            join grp in db.Groups.AsNoTracking() on enrollment.GroupId equals grp.Id
            where enrollment.StudentId == student.Id && enrollment.Status == EnrollmentStatus.Active
            orderby enrollment.EnrolledAt descending
            select new { grp.Id, grp.Name }
        ).FirstOrDefaultAsync(cancellationToken);
        return ToResponse(student, TeacherScope.CanReadParents(tenantContext), activeGroup?.Id, activeGroup?.Name);
    }

    public async Task<StudentResponse> CreateAsync(CreateStudentRequest request, CancellationToken cancellationToken)
    {
        Validate(request.FullName, request.GuardianEmail, request.GuardianPhone);
        var tenantId = TenantScope.RequireTenant(tenantContext);
        var userId = TenantScope.RequireUser(tenantContext);
        await using var transaction = await unitOfWork.BeginAsync(cancellationToken);
        try
        {
            // The plan check, advisory lock, and insert are one transaction so
            // concurrent creates cannot both consume the last student slot.
            await subscriptions.EnsureStudentCapacityAsync(1, cancellationToken);
            EduCore.Domain.Academic.Group? group = null;
            if (request.GroupId is { } groupId)
            {
                group = await TeacherScope.Groups(db, tenantContext)
                    .SingleOrDefaultAsync(x => x.Id == groupId, cancellationToken)
                    ?? throw new DomainException("GROUP_NOT_FOUND", "Group not found.");
                if (group.Status != GroupStatus.Active)
                {
                    throw new DomainException("GROUP_NOT_ACTIVE", "Students can only be enrolled in an active group.");
                }
            }

            var teacherName = await TeacherDisplayNameAsync(group, userId, cancellationToken);
            var code = string.IsNullOrWhiteSpace(request.StudentCode)
                ? await UniqueStudentUsernameAsync(group?.Subject, request.FullName, teacherName, cancellationToken)
                : request.StudentCode.Trim();

            if (await db.Students.AnyAsync(x => x.StudentCode == code, cancellationToken))
            {
                throw new DomainException("STUDENT_CODE_EXISTS", "That student code is already in use.");
            }

            var now = clock?.UtcNow ?? DateTimeOffset.UtcNow;
            var rawToken = tokens?.CreateToken(16) ?? Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
            var student = new Student
            {
                TenantId = tenantId,
                StudentCode = code,
                FullName = request.FullName.Trim(),
                GuardianName = Clean(request.GuardianName),
                GuardianPhone = Clean(request.GuardianPhone),
                GuardianEmail = Clean(request.GuardianEmail)?.ToLowerInvariant(),
                DateOfBirth = request.DateOfBirth,
                Gender = Clean(request.Gender),
                Notes = Clean(request.Notes),
                Phone = Clean(request.Phone),
                AgreedFee = request.AgreedFee is >= 0 ? Money.Round(request.AgreedFee.Value) : group?.MonthlyFee,
                EnrolledAt = DateOnly.FromDateTime(DateTime.UtcNow),
                CreatedByUserId = userId,
                ActivationTokenHash = tokens?.HashToken(rawToken) ?? Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken))),
                ActivationExpiresAt = now.AddDays(14)
            };
            db.Students.Add(student);
            await db.SaveChangesAsync(cancellationToken);
            student.QrPayload = StudentUsername.QrPayload(student.Id, code);
            await db.SaveChangesAsync(cancellationToken);

            if (group is not null)
            {
                db.Enrollments.Add(new Enrollment
                {
                    TenantId = tenantId,
                    GroupId = group.Id,
                    StudentId = student.Id,
                    EnrolledAt = DateOnly.FromDateTime(DateTime.UtcNow),
                    Status = EnrollmentStatus.Active
                });
                await db.SaveChangesAsync(cancellationToken);
            }

            await audit.WriteAsync(tenantId, userId, AuditActorType.User, "student.created", "Student", student.Id,
                null, new { student.StudentCode, student.FullName, GroupId = group?.Id }, null, null, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return ToResponse(student, true, group?.Id, group?.Name, BuildActivationUrl(code, rawToken));
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<StudentResponse> UpdateAsync(Guid id, UpdateStudentRequest request, CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginAsync(cancellationToken);
        try
        {
            var student = await TeacherScope.Students(db, tenantContext)
                .SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
                ?? throw new DomainException("STUDENT_NOT_FOUND", "Student not found.");
            Validate(request.FullName ?? student.FullName, request.GuardianEmail, request.GuardianPhone);

            var targetStatus = string.IsNullOrWhiteSpace(request.Status)
                ? student.Status
                : EnumValues.ParseRequired<StudentStatus>(request.Status);

            // Leaving the archived state consumes a plan student slot, exactly
            // like creating or importing a student. The advisory lock inside
            // EnsureStudentCapacityAsync serializes concurrent reactivations.
            if (student.Status == StudentStatus.Archived && targetStatus != StudentStatus.Archived)
            {
                await subscriptions.EnsureStudentCapacityAsync(1, cancellationToken);
            }

            // Status updates must not bypass the archive invariant enforced by
            // ArchiveAsync: a student with active enrollments stays active.
            if (targetStatus == StudentStatus.Archived && student.Status != StudentStatus.Archived)
            {
                var hasActiveEnrollment = await db.Enrollments.AnyAsync(
                    x => x.StudentId == id && x.Status == EnrollmentStatus.Active, cancellationToken);
                if (hasActiveEnrollment)
                {
                    throw new DomainException("STUDENT_HAS_ACTIVE_ENROLLMENTS",
                        "Withdraw the student from active groups before archiving.");
                }
            }

            if (!string.IsNullOrWhiteSpace(request.FullName))
            {
                student.FullName = request.FullName.Trim();
            }
            if (request.GuardianName is not null) student.GuardianName = Clean(request.GuardianName);
            if (request.GuardianPhone is not null) student.GuardianPhone = Clean(request.GuardianPhone);
            if (request.GuardianEmail is not null) student.GuardianEmail = Clean(request.GuardianEmail)?.ToLowerInvariant();
            if (request.Notes is not null) student.Notes = Clean(request.Notes);
            if (request.Phone is not null) student.Phone = Clean(request.Phone);
            if (request.AgreedFee is >= 0) student.AgreedFee = Money.Round(request.AgreedFee.Value);
            if (request.DateOfBirth is not null) student.DateOfBirth = request.DateOfBirth;
            student.Status = targetStatus;

            await audit.WriteAsync(student.TenantId, tenantContext.UserId, AuditActorType.User, "student.updated", "Student", student.Id,
                null, new { student.FullName, student.Status }, null, null, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return ToResponse(student, TeacherScope.CanReadParents(tenantContext));
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<StudentResponse> ReissueInviteAsync(Guid id, CancellationToken cancellationToken)
    {
        var tenantId = TenantScope.RequireTenant(tenantContext);
        var userId = TenantScope.RequireUser(tenantContext);
        var student = await TeacherScope.Students(db, tenantContext)
            .SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new DomainException("STUDENT_NOT_FOUND", "Student not found.");

        if (student.UserId is not null)
        {
            throw new DomainException("STUDENT_ALREADY_ACTIVE", "الحساب متفعل بالفعل.");
        }

        var now = clock?.UtcNow ?? DateTimeOffset.UtcNow;
        var rawToken = tokens?.CreateToken(16) ?? Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        student.ActivationTokenHash = tokens?.HashToken(rawToken) ?? Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken)));
        student.ActivationExpiresAt = now.AddDays(14);
        if (string.IsNullOrWhiteSpace(student.QrPayload))
        {
            student.QrPayload = StudentUsername.QrPayload(student.Id, student.StudentCode);
        }

        var activeGroup = await (
            from enrollment in db.Enrollments.AsNoTracking()
            join grp in db.Groups.AsNoTracking() on enrollment.GroupId equals grp.Id
            where enrollment.StudentId == student.Id && enrollment.Status == EnrollmentStatus.Active
            orderby enrollment.EnrolledAt descending
            select new { grp.Id, grp.Name }
        ).FirstOrDefaultAsync(cancellationToken);

        await audit.WriteAsync(tenantId, userId, AuditActorType.User, "student.invite.reissued", "Student", student.Id,
            null, new { student.StudentCode }, null, null, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        return ToResponse(
            student,
            TeacherScope.CanReadParents(tenantContext),
            activeGroup?.Id,
            activeGroup?.Name,
            BuildActivationUrl(student.StudentCode, rawToken));
    }

    public async Task ArchiveAsync(Guid id, CancellationToken cancellationToken)
    {
        var student = await TeacherScope.Students(db, tenantContext)
            .SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new DomainException("STUDENT_NOT_FOUND", "Student not found.");

        var hasActiveEnrollment = await db.Enrollments.AnyAsync(
            x => x.StudentId == id && x.Status == EnrollmentStatus.Active, cancellationToken);
        if (hasActiveEnrollment)
        {
            throw new DomainException("STUDENT_HAS_ACTIVE_ENROLLMENTS", "Withdraw the student from active groups before archiving.");
        }

        student.Status = StudentStatus.Archived;
        await audit.WriteAsync(student.TenantId, tenantContext.UserId, AuditActorType.User, "student.archived", "Student", student.Id,
            null, new { student.Status }, null, null, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<ImportResult> ImportAsync(Stream stream, CancellationToken cancellationToken)
    {
        if (stream is null || !stream.CanRead)
        {
            throw new DomainException("INVALID_IMPORT", "A readable .xlsx stream is required.");
        }

        var tenantId = TenantScope.RequireTenant(tenantContext);
        var userId = TenantScope.RequireUser(tenantContext);
        var errors = new List<string>();
        var imported = 0;
        var skipped = 0;

        using var workbook = new XLWorkbook(stream);
        var sheet = workbook.Worksheets.FirstOrDefault()
            ?? throw new DomainException("INVALID_IMPORT", "The workbook has no worksheets.");

        var headers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var cell in sheet.Row(1).CellsUsed())
        {
            headers[cell.GetString().Trim()] = cell.Address.ColumnNumber;
        }

        foreach (var required in new[] { "FullName" })
        {
            if (!headers.ContainsKey(required))
            {
                throw new DomainException("INVALID_IMPORT", $"Missing required column '{required}'.");
            }
        }

        var lastRow = sheet.LastRowUsed()?.RowNumber() ?? 1;
        if (lastRow - 1 > MaxImportRows)
        {
            throw new DomainException("IMPORT_TOO_LARGE", $"Imports are limited to {MaxImportRows} rows per file.");
        }

        var existingCodes = await db.Students.AsNoTracking().Select(x => x.StudentCode).ToListAsync(cancellationToken);
        var knownCodes = new HashSet<string>(existingCodes, StringComparer.OrdinalIgnoreCase);
        var newStudents = new List<Student>();

        await using var transaction = await unitOfWork.BeginAsync(cancellationToken);
        try
        {
            for (var row = 2; row <= lastRow; row++)
            {
                var fullName = GetCell(sheet, row, headers, "FullName")?.Trim();
                if (string.IsNullOrWhiteSpace(fullName))
                {
                    continue;
                }

                var code = GetCell(sheet, row, headers, "StudentCode")?.Trim();
                if (string.IsNullOrWhiteSpace(code))
                {
                    code = StudentUsername.Build(null, fullName, "Teacher EduCore");
                }

                if (!knownCodes.Add(code))
                {
                    skipped++;
                    errors.Add($"Row {row}: student code '{code}' already exists or is duplicated in the file.");
                    continue;
                }

                var email = GetCell(sheet, row, headers, "GuardianEmail")?.Trim();
                var phone = GetCell(sheet, row, headers, "GuardianPhone")?.Trim();
                try
                {
                    Validate(fullName, email, phone);
                }
                catch (DomainException ex)
                {
                    errors.Add($"Row {row}: {ex.Message}");
                    skipped++;
                    continue;
                }

                newStudents.Add(new Student
                {
                    TenantId = tenantId,
                    StudentCode = code,
                    FullName = fullName,
                    GuardianName = Clean(GetCell(sheet, row, headers, "GuardianName")),
                    GuardianPhone = Clean(phone),
                    GuardianEmail = Clean(email)?.ToLowerInvariant(),
                    Phone = Clean(GetCell(sheet, row, headers, "Phone")),
                    EnrolledAt = DateOnly.FromDateTime(DateTime.UtcNow),
                    CreatedByUserId = userId
                });
                imported++;
            }

            db.Students.AddRange(newStudents);
            await subscriptions.EnsureStudentCapacityAsync(newStudents.Count, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            foreach (var importedStudent in newStudents)
            {
                importedStudent.QrPayload = StudentUsername.QrPayload(importedStudent.Id, importedStudent.StudentCode);
            }
            await db.SaveChangesAsync(cancellationToken);
            await audit.WriteAsync(tenantId, userId, AuditActorType.User, "student.imported", "Student", null,
                null, new { Imported = imported, Skipped = skipped }, null, null, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new ImportResult(imported, skipped, errors);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public Task<byte[]> BuildExportAsync(CancellationToken cancellationToken) => ExportAsync(cancellationToken);

    public async Task<ExportJobResponse> QueueExportAsync(CancellationToken cancellationToken)
    {
        if (storage?.IsConfigured != true)
        {
            throw new ProviderNotConfiguredException(storage?.Name ?? "Amazon S3");
        }

        var tenantId = TenantScope.RequireTenant(tenantContext);
        var userId = TenantScope.RequireUser(tenantContext);
        var now = clock?.UtcNow ?? DateTimeOffset.UtcNow;
        var expiresAt = now.AddHours(24);
        var jobId = Guid.NewGuid();
        var fileName = $"students-{now:yyyyMMdd}.xlsx";
        var objectKey = $"tenants/{tenantId:N}/exports/{jobId:N}/{fileName}";
        var jsonOptions = new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web);
        db.BackgroundJobs.Add(new BackgroundJob
        {
            Id = jobId,
            TenantId = tenantId,
            JobType = "academic.students.export",
            PayloadJson = System.Text.Json.JsonSerializer.Serialize(new { objectKey, fileName, expiresAt }, jsonOptions),
            Status = BackgroundJobStatus.Queued,
            ScheduledAt = now,
            NextAttemptAt = now,
            IdempotencyKey = $"student-export:{jobId:N}",
            CreatedAt = now
        });
        db.BackgroundJobs.Add(new BackgroundJob
        {
            TenantId = tenantId,
            JobType = "report.export.delete",
            PayloadJson = System.Text.Json.JsonSerializer.Serialize(new { objectKey, exportJobId = jobId }, jsonOptions),
            Status = BackgroundJobStatus.Queued,
            ScheduledAt = expiresAt,
            NextAttemptAt = expiresAt,
            IdempotencyKey = $"student-export-expiry:{jobId:N}",
            CreatedAt = now
        });
        await audit.WriteAsync(tenantId, userId, AuditActorType.User, "students.export_queued",
            "StudentExport", jobId, null, new { fileName, expiresAt }, null, null, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return new ExportJobResponse(jobId, "Queued", fileName, null, expiresAt, null);
    }

    public async Task<byte[]> ExportAsync(CancellationToken cancellationToken)
    {
        var students = await TeacherScope.Students(db, tenantContext).AsNoTracking()
            .Where(x => x.Status != StudentStatus.Archived)
            .OrderBy(x => x.FullName)
            .ToListAsync(cancellationToken);

        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Students");
        var headers = new[] { "StudentCode", "FullName", "GuardianName", "GuardianPhone", "GuardianEmail", "DateOfBirth", "Status", "EnrolledAt" };
        for (var i = 0; i < headers.Length; i++)
        {
            sheet.Cell(1, i + 1).Value = headers[i];
        }

        var row = 2;
        foreach (var student in students)
        {
            sheet.Cell(row, 1).Value = ExcelSafety.Text(student.StudentCode);
            sheet.Cell(row, 2).Value = ExcelSafety.Text(student.FullName);
            sheet.Cell(row, 3).Value = ExcelSafety.Text(student.GuardianName);
            sheet.Cell(row, 4).Value = ExcelSafety.Text(student.GuardianPhone);
            sheet.Cell(row, 5).Value = ExcelSafety.Text(student.GuardianEmail);
            if (student.DateOfBirth is { } dob)
            {
                sheet.Cell(row, 6).Value = dob.ToDateTime(TimeOnly.MinValue);
                sheet.Cell(row, 6).Style.DateFormat.Format = "yyyy-mm-dd";
            }
            sheet.Cell(row, 7).Value = student.Status.ToString();
            sheet.Cell(row, 8).Value = student.EnrolledAt.ToDateTime(TimeOnly.MinValue);
            sheet.Cell(row, 8).Style.DateFormat.Format = "yyyy-mm-dd";
            row++;
        }

        sheet.SheetView.FreezeRows(1);
        sheet.Columns().AdjustToContents(1, 60);
        using var output = new MemoryStream();
        workbook.SaveAs(output);
        return output.ToArray();
    }

    private static void Validate(string? fullName, string? guardianEmail, string? guardianPhone)
    {
        if (string.IsNullOrWhiteSpace(fullName) || fullName.Trim().Length < 2 || fullName.Trim().Length > 200)
        {
            throw new DomainException("INVALID_STUDENT_NAME", "Student full name must be between 2 and 200 characters.");
        }

        if (!string.IsNullOrWhiteSpace(guardianEmail) &&
            (!guardianEmail.Contains('@', StringComparison.Ordinal) || guardianEmail.Length > 320))
        {
            throw new DomainException("INVALID_GUARDIAN_EMAIL", "Guardian email is not a valid email address.");
        }

        if (!string.IsNullOrWhiteSpace(guardianPhone) &&
            (guardianPhone.Length > 40 || !PhonePattern().IsMatch(guardianPhone)))
        {
            throw new DomainException("INVALID_GUARDIAN_PHONE", "Guardian phone contains unsupported characters.");
        }
    }

    private static string? GetCell(IXLWorksheet sheet, int row, Dictionary<string, int> headers, string name) =>
        headers.TryGetValue(name, out var column) ? sheet.Cell(row, column).GetString().Trim() : null;

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private async Task<string> UniqueStudentUsernameAsync(
        string? subject, string fullName, string teacherName, CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < 12; attempt++)
        {
            var code = StudentUsername.Build(subject, fullName, teacherName);
            if (!await db.Students.AnyAsync(x => x.StudentCode == code, cancellationToken))
            {
                return code;
            }
        }

        throw new DomainException("STUDENT_CODE_EXISTS", "Could not allocate a unique student username.");
    }

    private async Task<string> TeacherDisplayNameAsync(EduCore.Domain.Academic.Group? group, Guid userId, CancellationToken cancellationToken)
    {
        var teacherId = group?.TeacherId ?? userId;
        var name = await db.Users.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.Id == teacherId)
            .Select(x => x.FullName)
            .FirstOrDefaultAsync(cancellationToken);
        return string.IsNullOrWhiteSpace(name) ? "مدرس" : name;
    }

    private static string BuildActivationUrl(string username, string token) =>
        $"/activate?username={Uri.EscapeDataString(username)}&token={Uri.EscapeDataString(token)}";

    private static StudentResponse ToResponse(
        Student student,
        bool canReadParents = true,
        Guid? groupId = null,
        string? groupName = null,
        string? activationUrl = null) =>
        new(student.Id, student.StudentCode, student.FullName,
            canReadParents ? student.GuardianName : null,
            canReadParents ? student.GuardianPhone : null,
            canReadParents ? student.GuardianEmail : null,
            student.DateOfBirth, student.Status.ToString(), student.EnrolledAt, student.UpdatedAt,
            groupId, groupName, activationUrl, student.UserId is not null, student.Phone, student.QrPayload, student.AgreedFee);

    [GeneratedRegex(@"^\+?[0-9()\-\s]{5,40}$", RegexOptions.CultureInvariant)]
    private static partial Regex PhonePattern();
}
