using System.Security.Cryptography;
using System.Text;
using EduCore.Application.Abstractions.Services;
using EduCore.Application.Common;
using EduCore.Contracts.Auth;
using EduCore.Domain.Academic;
using EduCore.Domain.Common;
using EduCore.Domain.Identity;
using Microsoft.EntityFrameworkCore;

namespace EduCore.Infrastructure.Services;

public sealed partial class AuthService
{
    public async Task<TokenResponse> ActivateStudentAsync(
        ActivateStudentRequest request,
        string? ip,
        string? userAgent,
        CancellationToken cancellationToken)
    {
        EnsureJwtConfigured();
        passwordPolicy.Validate(request.Password);

        var username = request.Username.Trim();
        var tokenHash = tokens.HashToken(request.Token);
        var now = clock.UtcNow;
        Student student;
        User user;

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            List<Student> matches;
            await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.student_lookup', 'true', true)", cancellationToken);
            try
            {
                matches = await db.Students.IgnoreQueryFilters()
                    .Where(x => x.StudentCode == username && x.ActivationTokenHash == tokenHash)
                    .Take(2)
                    .ToListAsync(cancellationToken);
            }
            finally
            {
                await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.student_lookup', 'false', true)", cancellationToken);
            }

            if (matches.Count != 1)
            {
                throw new DomainException("STUDENT_INVITE_INVALID", "اسم المستخدم أو رابط التفعيل غير صحيح أو منتهي.");
            }

            student = matches[0];
            if (student.UserId is not null ||
                student.ActivationExpiresAt is null ||
                student.ActivationExpiresAt <= now ||
                string.IsNullOrWhiteSpace(student.ActivationTokenHash) ||
                !CryptographicOperations.FixedTimeEquals(
                    Encoding.UTF8.GetBytes(student.ActivationTokenHash),
                    Encoding.UTF8.GetBytes(tokenHash)))
            {
                throw new DomainException("STUDENT_INVITE_INVALID", "اسم المستخدم أو رابط التفعيل غير صحيح أو منتهي.");
            }

            var email = StudentPortalEmail(student.Id);
            if (await db.Users.IgnoreQueryFilters().AnyAsync(x => x.NormalizedEmail == email, cancellationToken))
            {
                throw new DomainException("EMAIL_EXISTS", "An account with that email already exists. Sign in instead.");
            }

            user = new User
            {
                Email = email,
                NormalizedEmail = email,
                PasswordHash = passwords.Hash(request.Password),
                FullName = student.FullName,
                Status = UserStatus.Active,
                EmailConfirmed = true,
                CreatedAt = now,
                UpdatedAt = now
            };
            db.Users.Add(user);
            await db.SaveChangesAsync(cancellationToken);

            await db.Database.ExecuteSqlRawAsync("""
                SELECT set_config('app.current_user_id', {0}, true)
                """, [user.Id.ToString()], cancellationToken);
            tenantContext.SetUser(user.Id, false);
            await SetDbTenantContextAsync(student.TenantId, cancellationToken);

            var permissions = PermissionCatalog.ForRole(MembershipRole.Student).ToList();
            db.Memberships.Add(new Membership
            {
                TenantId = student.TenantId,
                UserId = user.Id,
                Role = MembershipRole.Student,
                Status = MembershipStatus.Active,
                Permissions = permissions,
                PermissionsVersion = 1,
                AcceptedAt = now
            });
            student.UserId = user.Id;
            student.ActivationTokenHash = null;
            student.ActivationExpiresAt = null;
            tenantContext.SetTenant(student.TenantId, 1, permissions);
            await db.SaveChangesAsync(cancellationToken);
            await audit.WriteAsync(student.TenantId, user.Id, AuditActorType.User, "auth.student.activated", "Student", student.Id,
                null, new { student.StudentCode }, null, null, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            if (db.Database.CurrentTransaction is not null)
            {
                await transaction.RollbackAsync(cancellationToken);
            }
            throw;
        }

        db.ChangeTracker.Clear();
        tenantContext.SetUser(user.Id, false);
        return await IssueApiTokensAsync(new TokenLoginRequest(user.Email, request.Password, student.TenantId), ip, userAgent, cancellationToken);
    }

    public async Task<TokenResponse> IssueStudentApiTokensAsync(
        StudentTokenLoginRequest request,
        string? ip,
        string? userAgent,
        CancellationToken cancellationToken)
    {
        var username = request.Username.Trim();
        Student? student;
        await using (var lookupTx = await db.Database.BeginTransactionAsync(cancellationToken))
        {
            await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.student_lookup', 'true', true)", cancellationToken);
            try
            {
                var query = db.Students.IgnoreQueryFilters().AsNoTracking()
                    .Where(x => x.StudentCode == username);
                if (request.TenantId is { } requestedTenantId)
                {
                    query = query.Where(x => x.TenantId == requestedTenantId);
                }

                var matches = await query.Take(2).ToListAsync(cancellationToken);
                if (matches.Count > 1)
                {
                    throw new DomainException("TENANT_REQUIRED", "يرجى تحديد المركز الدراسي لتسجيل الدخول.");
                }

                student = matches.Count == 1 ? matches[0] : null;
            }
            finally
            {
                await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.student_lookup', 'false', true)", cancellationToken);
            }

            await lookupTx.CommitAsync(cancellationToken);
        }

        if (student is null || student.UserId is null)
        {
            throw new DomainException("INVALID_CREDENTIALS", "اسم المستخدم أو كلمة المرور غير صحيحين.");
        }

        var user = await db.Users.IgnoreQueryFilters().AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == student.UserId, cancellationToken)
            ?? throw new DomainException("INVALID_CREDENTIALS", "اسم المستخدم أو كلمة المرور غير صحيحين.");

        return await IssueApiTokensAsync(
            new TokenLoginRequest(user.Email, request.Password, request.TenantId ?? student.TenantId),
            ip, userAgent, cancellationToken);
    }

    internal static string StudentPortalEmail(Guid studentId) =>
        $"stu-{studentId:N}@students.educore.local";
}
