using EduCore.Application.Abstractions;
using EduCore.Application.Abstractions.Providers;
using EduCore.Application.Abstractions.Services;
using EduCore.Application.Common;
using EduCore.Contracts.Tenancy;
using EduCore.Domain.Common;
using EduCore.Domain.Identity;
using EduCore.Domain.Subscriptions;
using EduCore.Domain.Tenancy;
using EduCore.Infrastructure.Options;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;

namespace EduCore.Infrastructure.Services;

public sealed class TenantProvisioningService(
    Persistence.EduCoreDbContext db,
    IClock clock,
    IOpaqueTokenService tokens,
    IEmailProvider email,
    IAuditWriter audit,
    ITenantContextAccessor tenantContext,
    IOptions<AuthOptions> authOptions,
    IOptions<PlatformOptions> platformOptions,
    ILogger<TenantProvisioningService> logger) : ITenantProvisioningService
{
    public async Task<ProvisionTenantResponse> ProvisionAsync(CreateTenantRequest request, Guid platformUserId, bool exposeDevelopmentToken, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || string.IsNullOrWhiteSpace(request.Slug))
        {
            throw new DomainException("INVALID_TENANT", "Tenant name and slug are required.");
        }

        var tenantType = EnumValues.ParseRequired<TenantType>(request.Type);
        var normalizedSlug = request.Slug.Trim().ToLowerInvariant();
        var now = clock.UtcNow;
        var normalizedEmail = request.OwnerEmail.Trim().ToLowerInvariant();
        if (request.AcademicYearStartMonth is < 1 or > 12 || request.AcademicYearStartDay < 1 ||
            request.AcademicYearStartDay > DateTime.DaysInMonth(2000, request.AcademicYearStartMonth))
        {
            throw new DomainException("INVALID_ACADEMIC_YEAR_START", "The academic-year start date is invalid.");
        }

        var timeZoneId = string.IsNullOrWhiteSpace(request.TimeZoneId) ? "Africa/Cairo" : request.TimeZoneId.Trim();
        try
        {
            _ = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
        }
        catch (TimeZoneNotFoundException)
        {
            throw new DomainException("INVALID_TIME_ZONE", "The tenant time zone is not recognized.");
        }
        catch (InvalidTimeZoneException)
        {
            throw new DomainException("INVALID_TIME_ZONE", "The tenant time zone is invalid.");
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var committed = false;
        try
        {
            // Serialize concurrent provisioning for the same slug so one request
            // wins with 201 and the other maps to TENANT_SLUG_EXISTS instead of 500.
            await db.Database.ExecuteSqlRawAsync(
                "SELECT pg_advisory_xact_lock(hashtextextended({0}, 0))",
                [$"tenant-slug:{normalizedSlug}"], cancellationToken);

            if (await db.Tenants.IgnoreQueryFilters().AnyAsync(x => x.Slug == normalizedSlug, cancellationToken))
            {
                throw new DomainException("TENANT_SLUG_EXISTS", "That tenant slug is already in use.");
            }

            tenantContext.SetUser(platformUserId, true);
            await SetDbUserContextAsync(platformUserId, cancellationToken);

            var tenant = new Tenant
            {
                Name = request.Name.Trim(),
                Slug = normalizedSlug,
                Type = tenantType,
                Status = TenantStatus.Active,
                TimeZoneId = timeZoneId,
                AcademicYearStartMonth = request.AcademicYearStartMonth,
                AcademicYearStartDay = request.AcademicYearStartDay,
                CreatedAt = now,
                UpdatedAt = now
            };
            db.Tenants.Add(tenant);
            await SetDbTenantContextAsync(tenant.Id, cancellationToken);

            var owner = await db.Users.IgnoreQueryFilters().SingleOrDefaultAsync(x => x.NormalizedEmail == normalizedEmail, cancellationToken);
            if (owner is null)
            {
                owner = new User
                {
                    Email = request.OwnerEmail.Trim(),
                    NormalizedEmail = normalizedEmail,
                    FullName = request.OwnerFullName.Trim(),
                    Status = UserStatus.Pending,
                    CreatedAt = now,
                    UpdatedAt = now
                };
                db.Users.Add(owner);
            }
            else if (owner.Status == UserStatus.Disabled)
            {
                throw new DomainException("OWNER_DISABLED", "The requested owner account is disabled.");
            }

            await SetDbUserContextAsync(owner.Id, cancellationToken);
            db.Memberships.Add(new Membership
            {
                TenantId = tenant.Id,
                UserId = owner.Id,
                Role = MembershipRole.Owner,
                Status = MembershipStatus.Invited,
                Permissions = PermissionCatalog.ForRole(MembershipRole.Owner).ToList(),
                PermissionsVersion = 1,
                CreatedAt = now,
                UpdatedAt = now
            });

            var inviteToken = tokens.CreateToken();
            var invitation = new Invitation
            {
                TenantId = tenant.Id,
                Email = owner.Email,
                NormalizedEmail = owner.NormalizedEmail,
                TokenHash = tokens.HashToken(inviteToken),
                Role = MembershipRole.Owner,
                Permissions = PermissionCatalog.ForRole(MembershipRole.Owner).ToList(),
                Status = InvitationStatus.Pending,
                ExpiresAt = now.AddDays(Math.Max(1, authOptions.Value.InvitationDays)),
                InvitedByUserId = platformUserId,
                CreatedAt = now,
                UpdatedAt = now
            };
            db.Invitations.Add(invitation);

            var plan = await db.SubscriptionPlans.IgnoreQueryFilters().FirstAsync(x => x.Code == "starter", cancellationToken);
            var periodStart = DateOnly.FromDateTime(now.UtcDateTime);
            db.TenantSubscriptions.Add(new TenantSubscription
            {
                TenantId = tenant.Id,
                PlanId = plan.Id,
                Status = SubscriptionStatus.Active,
                CurrentPeriodStart = periodStart,
                CurrentPeriodEnd = periodStart.AddMonths(1),
                NextBillingDate = periodStart.AddMonths(1),
                GraceEndsAt = null,
                CreatedAt = now,
                UpdatedAt = now
            });

            await db.SaveChangesAsync(cancellationToken);
            await audit.WriteAsync(tenant.Id, platformUserId, AuditActorType.PlatformOperator, "platform.tenant.provisioned", "Tenant", tenant.Id,
                null, new { tenant.Name, tenant.Slug, tenant.Type, OwnerUserId = owner.Id }, null, null, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            committed = true;

            var invitationUrl = BuildInvitationUrl(inviteToken);
            try
            {
                var emailResult = await email.SendAsync(owner.Email, "Your EduCore workspace is ready",
                    $"<p>Your EduCore workspace '{System.Net.WebUtility.HtmlEncode(tenant.Name)}' has been created.</p><p><a href=\"{invitationUrl}\">Set your password and sign in</a></p>",
                    $"Set your EduCore password: {invitationUrl}", cancellationToken);
                if (!emailResult.Sent)
                {
                    logger.LogWarning("The workspace invitation email was not sent. Provider: {Provider}. Error: {Error}",
                        email.Name, emailResult.Error);
                }
            }
            catch (Exception exception)
            {
                // The tenant, owner, invitation, subscription, and audit records are
                // already committed. Never roll back a completed transaction because
                // a post-commit notification failed.
                logger.LogWarning(exception, "The workspace invitation email could not be sent.");
            }

            logger.LogInformation("Provisioned tenant {TenantId} with owner {OwnerUserId}.", tenant.Id, owner.Id);
            var developmentToken = exposeDevelopmentToken || platformOptions.Value.ExposeInvitationTokens ? inviteToken : null;
            return new ProvisionTenantResponse(ToResponse(tenant), owner.Id, invitation.Id, developmentToken);
        }
        catch (DbUpdateException exception) when (!committed && IsTenantSlugUniqueViolation(exception))
        {
            await transaction.RollbackAsync(cancellationToken);
            throw new DomainException("TENANT_SLUG_EXISTS", "That tenant slug is already in use.");
        }
        catch
        {
            if (!committed)
            {
                await transaction.RollbackAsync(cancellationToken);
            }

            throw;
        }
    }

    private static bool IsTenantSlugUniqueViolation(DbUpdateException exception) =>
        exception.InnerException is PostgresException postgres &&
        postgres.SqlState == PostgresErrorCodes.UniqueViolation &&
        postgres.ConstraintName is { } constraint &&
        constraint.Contains("slug", StringComparison.OrdinalIgnoreCase);

    public async Task<IReadOnlyList<TenantResponse>> ListAsync(CancellationToken cancellationToken)
    {
        var tenants = await db.Tenants.IgnoreQueryFilters().OrderBy(x => x.Name).ToListAsync(cancellationToken);
        return tenants.Select(ToResponse).ToList();
    }

    public async Task<TenantResponse?> GetAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        var tenant = await db.Tenants.IgnoreQueryFilters().SingleOrDefaultAsync(x => x.Id == tenantId, cancellationToken);
        return tenant is null ? null : ToResponse(tenant);
    }

    private static TenantResponse ToResponse(Tenant tenant) =>
        new(tenant.Id, tenant.Name, tenant.Slug, tenant.Type.ToString(), tenant.Status.ToString(),
            tenant.TimeZoneId, tenant.AcademicYearStartMonth, tenant.AcademicYearStartDay, tenant.CreatedAt);

    private async Task SetDbUserContextAsync(Guid userId, CancellationToken cancellationToken) =>
        await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.current_user_id', {0}, true)", [userId.ToString()], cancellationToken);

    private async Task SetDbTenantContextAsync(Guid tenantId, CancellationToken cancellationToken) =>
        await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.current_tenant_id', {0}, true)", [tenantId.ToString()], cancellationToken);

    private string BuildInvitationUrl(string token)
    {
        var baseUrl = (authOptions.Value.PublicWebBaseUrl ?? "http://localhost:5173").TrimEnd('/');
        return $"{baseUrl}/accept-invitation?token={Uri.EscapeDataString(token)}";
    }
}
