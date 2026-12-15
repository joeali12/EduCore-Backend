using System.Data;
using System.Text;
using Dapper;
using EduCore.Application.Abstractions;
using EduCore.Domain.Common;
using EduCore.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace EduCore.Infrastructure.Services;

internal static class TenantScope
{
    public static Guid RequireTenant(ITenantContextAccessor context) =>
        context.TenantId ?? throw new TenantContextRequiredException();

    public static Guid RequireUser(ITenantContextAccessor context) =>
        context.UserId ?? throw new DomainException("AUTHENTICATION_REQUIRED", "An authenticated user is required.");

    /// <summary>Audit actor: the real owner when impersonating, otherwise the effective user.</summary>
    public static Guid RequireActor(ITenantContextAccessor context) =>
        context.RealUserId ?? RequireUser(context);
}

internal static class TeacherScope
{
    public static bool CanReadParents(ITenantContextAccessor context) =>
        context.HasPermission(EduCore.Contracts.Common.PermissionNames.StudentsRead) ||
        context.HasPermission(EduCore.Contracts.Common.PermissionNames.StudentsParentsRead);

    public static IQueryable<EduCore.Domain.Academic.Group> Groups(
        EduCoreDbContext db,
        ITenantContextAccessor context)
    {
        var userId = context.UserId ?? Guid.Empty;
        var isTeacher = db.Memberships.Any(m => m.UserId == userId &&
            m.Role == MembershipRole.Teacher && m.Status == MembershipStatus.Active);
        var isStudent = db.Memberships.Any(m => m.UserId == userId &&
            m.Role == MembershipRole.Student && m.Status == MembershipStatus.Active);
        return db.Groups.Where(group =>
            (!isTeacher || group.TeacherId == userId) &&
            (!isStudent || db.Enrollments.Any(enrollment =>
                enrollment.GroupId == group.Id &&
                enrollment.Status == EnrollmentStatus.Active &&
                db.Students.Any(student => student.Id == enrollment.StudentId && student.UserId == userId))));
    }

    public static IQueryable<EduCore.Domain.Academic.Student> Students(
        EduCoreDbContext db,
        ITenantContextAccessor context)
    {
        var userId = context.UserId ?? Guid.Empty;
        var isTeacher = db.Memberships.Any(m => m.UserId == userId &&
            m.Role == MembershipRole.Teacher && m.Status == MembershipStatus.Active);
        var isStudent = db.Memberships.Any(m => m.UserId == userId &&
            m.Role == MembershipRole.Student && m.Status == MembershipStatus.Active);
        return db.Students.Where(student =>
            (!isStudent || student.UserId == userId) &&
            (!isTeacher || db.Enrollments.Any(enrollment =>
                enrollment.StudentId == student.Id && enrollment.Status == EnrollmentStatus.Active &&
                db.Groups.Any(group => group.Id == enrollment.GroupId && group.TeacherId == userId))));
    }

    public static IQueryable<EduCore.Domain.Exams.Exam> Exams(
        EduCoreDbContext db,
        ITenantContextAccessor context)
    {
        var userId = context.UserId ?? Guid.Empty;
        var isStudent = db.Memberships.Any(m => m.UserId == userId &&
            m.Role == MembershipRole.Student && m.Status == MembershipStatus.Active);
        return db.Exams.Where(exam =>
            Groups(db, context).Any(group => group.Id == exam.GroupId) &&
            (!isStudent || exam.Status == ExamStatus.Approved || exam.Status == ExamStatus.Published));
    }

    public static async Task<bool> IsTeacherAsync(
        EduCoreDbContext db,
        ITenantContextAccessor context,
        CancellationToken cancellationToken) =>
        context.UserId is { } userId && await db.Memberships.AnyAsync(m =>
            m.UserId == userId && m.Role == MembershipRole.Teacher && m.Status == MembershipStatus.Active,
            cancellationToken);

    public static async Task<bool> HasRoleAsync(
        EduCoreDbContext db,
        ITenantContextAccessor context,
        MembershipRole role,
        CancellationToken cancellationToken) =>
        context.UserId is { } userId && await db.Memberships.AnyAsync(m =>
            m.UserId == userId && m.Role == role && m.Status == MembershipStatus.Active,
            cancellationToken);

    public static async Task RequireOwnerAsync(
        EduCoreDbContext db,
        ITenantContextAccessor context,
        CancellationToken cancellationToken)
    {
        if (!await HasRoleAsync(db, context, MembershipRole.Owner, cancellationToken))
        {
            throw new DomainException("OWNER_REQUIRED", "Only an active tenant owner can perform this action.");
        }
    }

    public static async Task EnsureGroupAccessAsync(
        EduCoreDbContext db,
        ITenantContextAccessor context,
        Guid groupId,
        CancellationToken cancellationToken)
    {
        if (!await Groups(db, context).AnyAsync(group => group.Id == groupId, cancellationToken))
        {
            throw new DomainException("GROUP_NOT_FOUND", "Group not found.");
        }
    }
}

internal readonly record struct PageCursor(DateTimeOffset CreatedAt, Guid Id)
{
    public static string? Encode(DateTimeOffset createdAt, Guid id) =>
        Convert.ToBase64String(Encoding.UTF8.GetBytes($"{createdAt.UtcTicks}:{id:N}"))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

    public static PageCursor? Decode(string? cursor)
    {
        if (string.IsNullOrWhiteSpace(cursor))
        {
            return null;
        }

        try
        {
            var raw = cursor.Replace('-', '+').Replace('_', '/');
            raw = raw.PadRight(raw.Length + ((4 - raw.Length % 4) % 4), '=');
            var text = Encoding.UTF8.GetString(Convert.FromBase64String(raw));
            var parts = text.Split(':');
            return new PageCursor(new DateTimeOffset(long.Parse(parts[0]), TimeSpan.Zero), Guid.Parse(parts[1]));
        }
        catch
        {
            throw new DomainException("INVALID_CURSOR", "The pagination cursor is invalid.");
        }
    }
}

public sealed class NumberSequence(EduCoreDbContext db, ITenantContextAccessor tenantContext)
{
    public async Task<long> NextAsync(string name, CancellationToken cancellationToken)
    {
        var tenantId = TenantScope.RequireTenant(tenantContext);
        var connection = db.Database.GetDbConnection();
        if (connection.State != ConnectionState.Open)
        {
            await connection.OpenAsync(cancellationToken);
        }

        const string sql = """
            INSERT INTO tenancy.tenant_sequences (id, tenant_id, name, next_value, created_at, updated_at)
            VALUES (@Id, @TenantId, @Name, 2, now(), now())
            ON CONFLICT (tenant_id, name)
            DO UPDATE SET next_value = tenancy.tenant_sequences.next_value + 1, updated_at = now()
            RETURNING next_value - 1;
            """;

        return await connection.ExecuteScalarAsync<long>(new CommandDefinition(
            sql,
            new { Id = Guid.NewGuid(), TenantId = tenantId, Name = name },
            db.Database.CurrentTransaction?.GetDbTransaction(),
            cancellationToken: cancellationToken));
    }

    public async Task<string> NextFormattedAsync(string name, string prefix, CancellationToken cancellationToken)
    {
        var value = await NextAsync(name, cancellationToken);
        return $"{prefix}-{DateTime.UtcNow:yyyy}-{value:000000}";
    }
}

internal static class ExcelSafety
{
    public static string? Text(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return value;
        }

        return value[0] is '=' or '+' or '-' or '@' or '\t' or '\r' ? $"'{value}" : value;
    }
}
