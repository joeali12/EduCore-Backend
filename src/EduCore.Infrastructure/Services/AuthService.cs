using EduCore.Application.Abstractions;
using EduCore.Application.Abstractions.Providers;
using EduCore.Application.Abstractions.Services;
using EduCore.Application.Common;
using EduCore.Contracts.Auth;
using EduCore.Domain.Common;
using EduCore.Domain.Identity;
using EduCore.Domain.Platform;
using EduCore.Infrastructure.Authentication;
using EduCore.Infrastructure.Options;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;

namespace EduCore.Infrastructure.Services;

public sealed partial class AuthService(
    Persistence.EduCoreDbContext db,
    IOptions<AuthOptions> authOptions,
    IOptions<WebAuthnOptions> webAuthnOptions,
    IClock clock,
    IPasswordService passwords,
    IOpaqueTokenService tokens,
    JwtAccessTokenService jwtTokens,
    PasswordPolicy passwordPolicy,
    IEmailProvider email,
    IAuditWriter audit,
    ISubscriptionService subscriptions,
    ITenantContextAccessor tenantContext,
    WebAuthnCeremony webAuthn,
    ILogger<AuthService> logger) : IAuthService
{
    private readonly AuthOptions _options = authOptions.Value;

    public async Task<LoginResult> LoginAsync(LoginRequest request, string? ip, string? userAgent, CancellationToken cancellationToken)
    {
        var emailAddress = NormalizeEmail(request.Email);
        var now = clock.UtcNow;

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            // Serialize failed-attempt accounting per account. Without the row
            // lock, concurrent guesses read the same counter and lose
            // increments, delaying or entirely bypassing the lockout.
            await db.Database.ExecuteSqlRawAsync(
                "SELECT 1 FROM identity.users WHERE normalized_email = {0} FOR UPDATE",
                [emailAddress], cancellationToken);

            var user = await db.Users.IgnoreQueryFilters()
                .SingleOrDefaultAsync(x => x.NormalizedEmail == emailAddress, cancellationToken);

            if (user?.LockoutEndsAt is { } lockoutEndsAt && lockoutEndsAt > now)
            {
                await audit.WriteAsync(null, user.Id, AuditActorType.User, "auth.login.failed", "User", user.Id,
                    null, new { Email = emailAddress, Reason = "locked_out" }, Hashing.Optional(ip), null, cancellationToken);
                await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                // Do not disclose whether the account exists or is locked. The
                // audit row retains the precise reason for operators.
                throw new DomainException("INVALID_CREDENTIALS", "Invalid email or password.");
            }

            if (user is null || string.IsNullOrWhiteSpace(user.PasswordHash) ||
                user.Status != UserStatus.Active || !passwords.Verify(user.PasswordHash, request.Password))
            {
                if (user is not null)
                {
                    user.FailedLoginCount++;
                    if (user.FailedLoginCount >= Math.Max(1, _options.MaxFailedAttempts))
                    {
                        user.FailedLoginCount = 0;
                        user.LockoutEndsAt = now.AddMinutes(Math.Max(1, _options.LockoutMinutes));
                        // Lockout must invalidate every existing session, not only
                        // block new logins (owner session-revocation decision).
                        await RevokeAllActiveSessionsAsync(user.Id, now, cancellationToken);
                    }
                }

                await audit.WriteAsync(null, user?.Id, AuditActorType.User, "auth.login.failed", "User", user?.Id,
                    null, new { Email = emailAddress, Reason = "invalid_credentials" }, Hashing.Optional(ip), null, cancellationToken);
                await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                throw new DomainException("INVALID_CREDENTIALS", "Invalid email or password.");
            }

            user.FailedLoginCount = 0;
            user.LockoutEndsAt = null;
            await SetDbUserContextAsync(user.Id, cancellationToken);
            var memberships = await LoadActiveMembershipsAsync(user.Id, cancellationToken);

            var platformOperator = await db.PlatformOperators.IgnoreQueryFilters()
                .SingleOrDefaultAsync(x => x.UserId == user.Id && x.Status == PlatformOperatorStatus.Active, cancellationToken);

            if (request.TenantId is { } requestedTenant)
            {
                var requestedMembership = memberships.SingleOrDefault(x => x.TenantId == requestedTenant);
                if (requestedMembership is null)
                {
                    throw new DomainException("NO_ACTIVE_MEMBERSHIP", "No active membership exists for the requested tenant.");
                }
            }

            Membership? activeMembership = null;
            if (request.TenantId is { } tenantId)
            {
                activeMembership = memberships.Single(x => x.TenantId == tenantId);
            }
            else if (memberships.Count == 1)
            {
                activeMembership = memberships[0];
            }

            if (activeMembership is null && platformOperator is null && memberships.Count == 0)
            {
                throw new DomainException("NO_ACTIVE_MEMBERSHIP", "No active tenant membership exists for this account.");
            }

            if (platformOperator is not null && !_webAuthnOptions.BypassForDevelopment)
            {
                var mfa = await BeginPlatformWebAuthnLoginAsync(user, request, ip, userAgent, cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return mfa;
            }

            if (activeMembership is not null)
            {
                await SetDbTenantContextAsync(activeMembership.TenantId, cancellationToken);
            }

            var (token, session) = await CreateSessionAsync(user, activeMembership, ip, userAgent, cancellationToken);
            user.LastLoginAt = now;
            await db.SaveChangesAsync(cancellationToken);

            await audit.WriteAsync(activeMembership?.TenantId, user.Id, AuditActorType.User, "auth.login.succeeded", "User", user.Id,
                null, new { ActiveTenantId = activeMembership?.TenantId }, Hashing.Optional(ip), null, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);

            // Tenant display data is protected by RLS and depends on the
            // transaction-local user/tenant settings, so materialize it before
            // the transaction commits and clears those settings.
            var response = await BuildSessionResponseAsync(user, session, memberships, platformOperator is not null, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new LoginResult(false, null, false, new AuthenticatedSession(token, session.ExpiresAt, response));
        }
        catch
        {
            if (db.Database.CurrentTransaction is not null)
            {
                await transaction.RollbackAsync(cancellationToken);
            }

            throw;
        }
    }

    public async Task<SessionResponse?> ResolveSessionAsync(string sessionToken, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(sessionToken))
        {
            return null;
        }

        var now = clock.UtcNow;
        var tokenHash = tokens.HashToken(sessionToken);

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var session = await db.Sessions.IgnoreQueryFilters()
                .SingleOrDefaultAsync(x => x.TokenHash == tokenHash, cancellationToken);

            if (session is null || session.RevokedAt is not null || session.ExpiresAt <= now || session.IdleExpiresAt <= now)
            {
                tenantContext.Clear();
                return null;
            }

            var user = await db.Users.IgnoreQueryFilters().SingleOrDefaultAsync(x => x.Id == session.UserId, cancellationToken);
            if (user is null || user.Status != UserStatus.Active)
            {
                session.RevokedAt = now;
                await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                tenantContext.Clear();
                return null;
            }

            if (user.LockoutEndsAt is { } activeLockout && activeLockout > now)
            {
                // Defense in depth: a lockout that did not clear every session
                // still cannot keep cookie-authenticated access alive.
                await RevokeAllActiveSessionsAsync(user.Id, now, cancellationToken);
                await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                tenantContext.Clear();
                return null;
            }

            var platformOperator = await db.PlatformOperators.IgnoreQueryFilters()
                .SingleOrDefaultAsync(x => x.UserId == user.Id && x.Status == PlatformOperatorStatus.Active, cancellationToken);

            await SetDbUserContextAsync(user.Id, cancellationToken);
            tenantContext.SetUser(user.Id, platformOperator is not null);
            var memberships = await LoadActiveMembershipsAsync(user.Id, cancellationToken);

            Membership? activeMembership = null;
            if (session.ActiveTenantId is { } activeTenantId)
            {
                activeMembership = memberships.SingleOrDefault(x => x.TenantId == activeTenantId);
                if (activeMembership is null)
                {
                    session.RevokedAt = now;
                    await db.SaveChangesAsync(cancellationToken);
                    await transaction.CommitAsync(cancellationToken);
                    tenantContext.Clear();
                    return null;
                }

                if (session.PermissionsVersion != activeMembership.PermissionsVersion)
                {
                    session.RevokedAt = now;
                    await db.SaveChangesAsync(cancellationToken);
                    await transaction.CommitAsync(cancellationToken);
                    tenantContext.Clear();
                    return null;
                }

                await SetDbTenantContextAsync(activeTenantId, cancellationToken);
                tenantContext.SetTenant(activeTenantId, activeMembership.PermissionsVersion, PermissionsFor(activeMembership));
            }

            // Session validation is on every authenticated request, but writing
            // last_seen_at/idle_expires_at every time creates avoidable row
            // contention. Touch at most once per configured interval. The
            // conditional UPDATE is atomic with respect to logout: a session
            // revoked concurrently can never be extended by a stale reader.
            var touchSeconds = Math.Max(0, _options.SessionTouchSeconds);
            var cutoff = now.AddSeconds(-touchSeconds);
            if (touchSeconds == 0 || session.LastSeenAt <= cutoff)
            {
                var idleExpiresAt = now.AddMinutes(Math.Max(5, _options.SessionIdleMinutes));
                var touched = await db.Sessions.IgnoreQueryFilters()
                    .Where(x => x.Id == session.Id &&
                                x.RevokedAt == null &&
                                (touchSeconds == 0 || x.LastSeenAt <= cutoff))
                    .ExecuteUpdateAsync(setters => setters
                        .SetProperty(x => x.LastSeenAt, now)
                        .SetProperty(x => x.IdleExpiresAt, idleExpiresAt), cancellationToken);
                if (touched > 0)
                {
                    session.LastSeenAt = now;
                    session.IdleExpiresAt = idleExpiresAt;
                }
            }

            var response = await BuildSessionResponseAsync(user, session, memberships, platformOperator is not null, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return response;
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task LogoutAsync(string sessionToken, CancellationToken cancellationToken)
    {
        var tokenHash = tokens.HashToken(sessionToken);
        var session = await db.Sessions.IgnoreQueryFilters().SingleOrDefaultAsync(x => x.TokenHash == tokenHash, cancellationToken);
        if (session is null)
        {
            return;
        }

        var now = clock.UtcNow;
        session.RevokedAt = now;
        await RevokeRefreshTokensForSessionAsync(session.Id, now, denyAccessJtis: true, cancellationToken);
        await audit.WriteAsync(session.ActiveTenantId, session.UserId, AuditActorType.User, "auth.logout", "Session", session.Id,
            null, null, null, null, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        tenantContext.Clear();
    }

    public async Task<AuthenticatedSession> SwitchTenantAsync(string sessionToken, Guid tenantId, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var tokenHash = tokens.HashToken(sessionToken);

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var session = await db.Sessions.IgnoreQueryFilters()
                .SingleOrDefaultAsync(x => x.TokenHash == tokenHash, cancellationToken);

            if (session is null || session.RevokedAt is not null || session.ExpiresAt <= now || session.IdleExpiresAt <= now)
            {
                throw new DomainException("SESSION_INVALID", "The session is not valid.");
            }

            var user = await db.Users.IgnoreQueryFilters().SingleAsync(x => x.Id == session.UserId, cancellationToken);
            await SetDbUserContextAsync(user.Id, cancellationToken);
            var membership = await db.Memberships.IgnoreQueryFilters()
                .SingleOrDefaultAsync(x => x.TenantId == tenantId && x.UserId == user.Id && x.Status == MembershipStatus.Active, cancellationToken);

            if (membership is null)
            {
                throw new DomainException("NO_ACTIVE_MEMBERSHIP", "No active membership exists for the requested tenant.");
            }

            var previousTenantId = session.ActiveTenantId;
            var newToken = tokens.CreateToken();
            session.TokenHash = tokens.HashToken(newToken);
            session.ActiveTenantId = tenantId;
            session.PermissionsVersion = membership.PermissionsVersion;
            session.LastSeenAt = now;
            session.IdleExpiresAt = now.AddMinutes(Math.Max(5, _options.SessionIdleMinutes));
            // Tenant switching rotates the token and active tenant but must not
            // extend the session's absolute lifetime.
            await db.SaveChangesAsync(cancellationToken);

            await SetDbTenantContextAsync(tenantId, cancellationToken);
            await audit.WriteAsync(tenantId, user.Id, AuditActorType.User, "auth.tenant.switched", "Session", session.Id,
                new { PreviousTenantId = previousTenantId }, new { TenantId = tenantId }, null, null, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);

            var memberships = await LoadActiveMembershipsAsync(user.Id, cancellationToken);
            var response = await BuildSessionResponseAsync(user, session, memberships, false, cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            tenantContext.SetUser(user.Id, false);
            tenantContext.SetTenant(tenantId, membership.PermissionsVersion, PermissionsFor(membership));
            return new AuthenticatedSession(newToken, session.ExpiresAt, response);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task RequestPasswordResetAsync(string emailAddress, CancellationToken cancellationToken)
    {
        var normalized = NormalizeEmail(emailAddress);
        var user = await db.Users.IgnoreQueryFilters().SingleOrDefaultAsync(x => x.NormalizedEmail == normalized, cancellationToken);
        if (user is null || user.Status == UserStatus.Disabled)
        {
            logger.LogInformation("Password reset requested for an unknown or disabled account.");
            return;
        }

        var token = tokens.CreateToken();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            db.PasswordResetTokens.Add(new PasswordResetToken
            {
                UserId = user.Id,
                TokenHash = tokens.HashToken(token),
                CreatedAt = clock.UtcNow,
                UpdatedAt = clock.UtcNow,
                ExpiresAt = clock.UtcNow.AddMinutes(Math.Max(5, _options.PasswordResetMinutes))
            });
            await audit.WriteAsync(null, user.Id, AuditActorType.User, "auth.password.reset_requested", "User", user.Id,
                null, null, null, null, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }

        var resetUrl = BuildPublicUrl($"/reset-password?token={Uri.EscapeDataString(token)}");
        await SendEmailSafelyAsync(user.Email, "Reset your EduCore password",
            $"<p>Use this link to reset your password. It expires in {_options.PasswordResetMinutes} minutes.</p><p><a href=\"{resetUrl}\">Reset password</a></p>",
            $"Use this link to reset your password: {resetUrl}", cancellationToken);
    }

    public async Task ResetPasswordAsync(string token, string newPassword, CancellationToken cancellationToken)
    {
        passwordPolicy.Validate(newPassword);
        var hash = tokens.HashToken(token);
        var now = clock.UtcNow;

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            // Serialize consumption of this reset token. The subsequent read
            // must observe UsedAt set by the winner; two concurrent requests
            // must not both reset the password.
            await db.Database.ExecuteSqlRawAsync(
                "SELECT 1 FROM identity.password_reset_tokens WHERE token_hash = {0} FOR UPDATE",
                [hash], cancellationToken);
            var reset = await db.PasswordResetTokens.IgnoreQueryFilters()
                .SingleOrDefaultAsync(x => x.TokenHash == hash, cancellationToken);
            if (reset is null || reset.UsedAt is not null || reset.ExpiresAt <= now)
            {
                throw new DomainException("RESET_TOKEN_INVALID", "The reset token is invalid or expired.");
            }

            var user = await db.Users.IgnoreQueryFilters().SingleAsync(x => x.Id == reset.UserId, cancellationToken);
            // Also serialize per user so two different valid reset tokens for
            // the same account cannot apply concurrently.
            await db.Database.ExecuteSqlRawAsync(
                "SELECT 1 FROM identity.users WHERE id = {0} FOR UPDATE", [user.Id], cancellationToken);
            // A valid reset token issued before an account was disabled must not
            // reactivate the account. Disabled users cannot request new tokens,
            // but stale tokens can still exist.
            if (user.Status == UserStatus.Disabled)
            {
                throw new DomainException("ACCOUNT_DISABLED",
                    "This account is disabled. Contact a platform administrator.");
            }

            user.PasswordHash = passwords.Hash(newPassword);
            reset.UsedAt = now;
            await RevokeAllActiveSessionsAsync(user.Id, now, cancellationToken);

            await db.SaveChangesAsync(cancellationToken);
            await audit.WriteAsync(null, user.Id, AuditActorType.User, "auth.password.reset", "User", user.Id,
                null, null, null, null, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<DisableAccountResponse> DisableAccountAsync(Guid userId, Guid actorUserId, CancellationToken cancellationToken)
    {
        if (!tenantContext.IsPlatformOperator)
        {
            throw new DomainException("FORBIDDEN", "Only platform operators may disable accounts.");
        }

        if (userId == actorUserId)
        {
            throw new DomainException("CANNOT_DISABLE_SELF", "A platform operator cannot disable their own account.");
        }

        var now = clock.UtcNow;
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            await db.Database.ExecuteSqlRawAsync(
                "SELECT 1 FROM identity.users WHERE id = {0} FOR UPDATE", [userId], cancellationToken);
            var user = await db.Users.IgnoreQueryFilters()
                .SingleOrDefaultAsync(x => x.Id == userId, cancellationToken)
                ?? throw new DomainException("USER_NOT_FOUND", "The user account was not found.");

            if (user.Status == UserStatus.Disabled)
            {
                var revokedWhileDisabled = await RevokeAllActiveSessionsAsync(user.Id, now, cancellationToken);
                if (revokedWhileDisabled > 0)
                {
                    await db.SaveChangesAsync(cancellationToken);
                }

                await transaction.CommitAsync(cancellationToken);
                return new DisableAccountResponse(user.Id, user.DisabledAt ?? now, revokedWhileDisabled);
            }

            user.Status = UserStatus.Disabled;
            user.DisabledAt = now;
            user.LockoutEndsAt = null;
            user.FailedLoginCount = 0;
            var revoked = await RevokeAllActiveSessionsAsync(user.Id, now, cancellationToken);

            // Null-tenant platform audit inserts require the transaction-local
            // platform-operator flag (see global_auth_audit_insert in db/rls.sql).
            await db.Database.ExecuteSqlRawAsync("""
                SELECT set_config('app.current_user_id', {0}, true),
                       set_config('app.is_platform_operator', 'true', true)
                """, [actorUserId.ToString()], cancellationToken);
            await audit.WriteAsync(null, actorUserId, AuditActorType.PlatformOperator, "auth.account.disabled",
                "User", user.Id, null, new { RevokedSessionCount = revoked }, null, null, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new DisableAccountResponse(user.Id, now, revoked);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task AcceptInvitationAsync(string token, string fullName, string password, CancellationToken cancellationToken)
    {
        passwordPolicy.Validate(password);
        var hash = tokens.HashToken(token);
        var now = clock.UtcNow;

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            // Serialize consumption of this invitation. Without the row lock,
            // two concurrent requests both observe Pending and both create or
            // overwrite the account.
            await db.Database.ExecuteSqlRawAsync(
                "SELECT 1 FROM tenancy.invitations WHERE token_hash = {0} FOR UPDATE",
                [hash], cancellationToken);
            await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.invitation_lookup', 'true', true)", cancellationToken);
            var invitation = await db.Invitations.IgnoreQueryFilters()
                .SingleOrDefaultAsync(x => x.TokenHash == hash, cancellationToken);
            await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.invitation_lookup', 'false', true)", cancellationToken);
            if (invitation is null || invitation.Status != InvitationStatus.Pending || invitation.ExpiresAt <= now)
            {
                throw new DomainException("INVITATION_INVALID", "The invitation is invalid or expired.");
            }

            // Two different invitations for the same email must not race user
            // creation or password overwrite.
            await db.Database.ExecuteSqlRawAsync(
                "SELECT pg_advisory_xact_lock(hashtextextended({0}, 0))",
                [$"invitation-email:{invitation.NormalizedEmail}"], cancellationToken);

            await SetDbTenantContextAsync(invitation.TenantId, cancellationToken);
            var user = await db.Users.IgnoreQueryFilters()
                .SingleOrDefaultAsync(x => x.NormalizedEmail == invitation.NormalizedEmail, cancellationToken);

            // Disabling an account is an administrative security decision. An
            // outstanding invitation must not silently undo it.
            if (user is not null && user.Status == UserStatus.Disabled)
            {
                throw new DomainException("ACCOUNT_DISABLED",
                    "This account is disabled. Contact a platform administrator.");
            }

            if (user is null)
            {
                user = new User
                {
                    Email = invitation.Email,
                    NormalizedEmail = invitation.NormalizedEmail,
                    FullName = string.IsNullOrWhiteSpace(fullName) ? invitation.Email : fullName.Trim(),
                    Status = UserStatus.Active,
                    EmailConfirmed = true,
                    PasswordHash = passwords.Hash(password),
                    CreatedAt = now,
                    UpdatedAt = now
                };
                db.Users.Add(user);
            }
            else
            {
                user.FullName = string.IsNullOrWhiteSpace(fullName) ? user.FullName : fullName.Trim();
                user.PasswordHash = passwords.Hash(password);
                user.Status = UserStatus.Active;
                user.EmailConfirmed = true;
            }

            await db.SaveChangesAsync(cancellationToken);
            await SetDbUserContextAsync(user.Id, cancellationToken);
            await SetDbTenantContextAsync(invitation.TenantId, cancellationToken);

            var membership = await db.Memberships.IgnoreQueryFilters()
                .SingleOrDefaultAsync(x => x.TenantId == invitation.TenantId && x.UserId == user.Id, cancellationToken);

            if (membership is null)
            {
                membership = new Membership
                {
                    TenantId = invitation.TenantId,
                    UserId = user.Id,
                    Role = invitation.Role,
                    Status = MembershipStatus.Active,
                    Permissions = invitation.Permissions,
                    PermissionsVersion = 1,
                    CreatedAt = now,
                    UpdatedAt = now,
                    AcceptedAt = now
                };
                db.Memberships.Add(membership);
            }
            else
            {
                membership.Role = invitation.Role;
                membership.Status = MembershipStatus.Active;
                membership.Permissions = invitation.Permissions;
                membership.PermissionsVersion++;
                membership.AcceptedAt = now;
            }

            invitation.Status = InvitationStatus.Accepted;
            invitation.AcceptedAt = now;
            await RevokeAllActiveSessionsAsync(user.Id, now, cancellationToken);

            // AcceptInvitation is public, so SessionMiddleware has not populated
            // the scoped tenant context. The write guard and tenant stamping both
            // require it before membership/invitation changes are saved.
            tenantContext.SetUser(user.Id, false);
            tenantContext.SetTenant(invitation.TenantId, membership.PermissionsVersion,
                membership.Role == MembershipRole.Owner ? PermissionCatalog.ForRole(MembershipRole.Owner) : membership.Permissions);

            await db.SaveChangesAsync(cancellationToken);
            await audit.WriteAsync(invitation.TenantId, user.Id, AuditActorType.User, "auth.invitation.accepted", "Invitation", invitation.Id,
                null, new { invitation.Role }, null, null, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<InvitationResponse> CreateInvitationAsync(Guid tenantId, CreateInvitationRequest request, Guid actorUserId, bool exposeDevelopmentToken, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var normalized = NormalizeEmail(request.Email);
        await EnsureOwnerOrPlatformAsync(tenantId, actorUserId, cancellationToken);

        var role = EnumValues.ParseRequired<MembershipRole>(request.Role);
        if (role is MembershipRole.Student)
        {
            throw new DomainException("INVALID_ROLE", "Student accounts are created from the roster, not staff invitations.");
        }

        var permissions = PermissionCatalog.Normalize(request.Permissions, role);

        var existingMembership = await db.Memberships.IgnoreQueryFilters()
            .SingleOrDefaultAsync(x => x.TenantId == tenantId && x.UserId == db.Users.IgnoreQueryFilters()
                .Where(u => u.NormalizedEmail == normalized).Select(u => u.Id).FirstOrDefault(), cancellationToken);

        if (existingMembership is not null && existingMembership.Status is MembershipStatus.Active or MembershipStatus.Invited)
        {
            throw new DomainException("MEMBERSHIP_EXISTS", "This account already has an active or pending membership.");
        }

        var token = tokens.CreateToken();
        var invitation = new Invitation
        {
            TenantId = tenantId,
            Email = request.Email.Trim(),
            NormalizedEmail = normalized,
            TokenHash = tokens.HashToken(token),
            Role = role,
            Permissions = permissions,
            Status = InvitationStatus.Pending,
            ExpiresAt = now.AddDays(Math.Max(1, _options.InvitationDays)),
            InvitedByUserId = actorUserId,
            CreatedAt = now,
            UpdatedAt = now
        };

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            // The staff capacity check and the invitation insert must share one
            // transaction and one tenant-scoped lock, otherwise concurrent
            // invitations can both observe a free slot. The filtered unique
            // index on (tenant_id, normalized_email) WHERE status = 'Pending'
            // is the final guard against duplicate pending invitations.
            await subscriptions.EnsureStaffCapacityAsync(cancellationToken);

            var pendingInvitations = await db.Invitations.IgnoreQueryFilters()
                .Where(x => x.TenantId == tenantId &&
                            x.NormalizedEmail == normalized &&
                            x.Status == InvitationStatus.Pending)
                .ToListAsync(cancellationToken);
            // An expired invitation is terminal and must not reserve the email
            // forever. Flip stale rows before the new insert so the filtered
            // unique index cannot reject a legitimate re-invitation.
            foreach (var stale in pendingInvitations.Where(x => x.ExpiresAt <= now))
            {
                stale.Status = InvitationStatus.Expired;
                stale.UpdatedAt = now;
            }

            if (pendingInvitations.Any(x => x.ExpiresAt > now))
            {
                throw new DomainException("INVITATION_EXISTS", "A pending invitation already exists for this email address.");
            }

            if (pendingInvitations.Count > 0)
            {
                await db.SaveChangesAsync(cancellationToken);
            }

            db.Invitations.Add(invitation);
            await audit.WriteAsync(tenantId, actorUserId, ActorType(), "auth.invitation.created", "Invitation", invitation.Id,
                null, new { invitation.Email, invitation.Role }, null, null, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (
            exception.InnerException is PostgresException postgres &&
            postgres.SqlState == PostgresErrorCodes.UniqueViolation &&
            postgres.ConstraintName == "i_x_invitations_tenant_id_normalized_email")
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw new DomainException("INVITATION_EXISTS", "A pending invitation already exists for this email address.");
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }

        var inviteUrl = BuildPublicUrl($"/accept-invitation?token={Uri.EscapeDataString(token)}");
        await SendEmailSafelyAsync(request.Email.Trim(), "You are invited to EduCore",
            $"<p>{System.Net.WebUtility.HtmlEncode(request.FullName ?? request.Email)} has invited you to join an EduCore workspace.</p><p><a href=\"{inviteUrl}\">Accept invitation</a></p>",
            $"Accept your EduCore invitation: {inviteUrl}", cancellationToken);

        return new InvitationResponse(invitation.Id, invitation.Email, invitation.ExpiresAt,
            exposeDevelopmentToken ? token : null);
    }

    public async Task<IReadOnlyList<MembershipResponse>> ListMembershipsAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        var memberships = await db.Memberships.IgnoreQueryFilters()
            .Where(x => x.TenantId == tenantId)
            .OrderBy(x => x.CreatedAt)
            .ToListAsync(cancellationToken);
        var users = await db.Users.IgnoreQueryFilters()
            .Where(x => memberships.Select(m => m.UserId).Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, cancellationToken);

        return memberships.Select(m =>
        {
            var user = users[m.UserId];
            return new MembershipResponse(m.Id, m.UserId, user.Email, user.FullName, m.Role.ToString(), m.Status.ToString(),
                m.PermissionsVersion, PermissionsFor(m).ToArray(), m.AcceptedAt);
        }).ToList();
    }

    public async Task<MembershipResponse> UpdateMembershipAsync(Guid tenantId, Guid membershipId, UpdateMembershipRequest request, Guid actorUserId, CancellationToken cancellationToken)
    {
        await EnsureOwnerOrPlatformAsync(tenantId, actorUserId, cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            // Serialize membership changes per tenant so two concurrent demotions
            // cannot both observe another owner and leave the tenant ownerless.
            await LockTenantAsync(tenantId, cancellationToken);
            var membership = await db.Memberships.IgnoreQueryFilters()
                .SingleOrDefaultAsync(x => x.Id == membershipId && x.TenantId == tenantId, cancellationToken)
                ?? throw new DomainException("MEMBERSHIP_NOT_FOUND", "Membership not found.");

            var newRole = request.Role is null ? membership.Role : EnumValues.ParseRequired<MembershipRole>(request.Role);
            var newStatus = request.Status is null ? membership.Status : EnumValues.ParseRequired<MembershipStatus>(request.Status);

            if (membership.Role == MembershipRole.Teacher &&
                (newRole != MembershipRole.Teacher || newStatus != MembershipStatus.Active) &&
                await db.Groups.IgnoreQueryFilters().AnyAsync(x => x.TenantId == tenantId && x.TeacherId == membership.UserId,
                    cancellationToken))
            {
                throw new DomainException("TEACHER_GROUPS_MUST_BE_REASSIGNED",
                    "Reassign this teacher's groups before changing or suspending the teacher membership.");
            }

            // Reactivating a suspended/removed membership consumes a staff
            // slot. Take the same tenant-scoped advisory lock used by
            // invitations so concurrent reactivations cannot overbook the plan.
            var statusWasCounted = membership.Status is MembershipStatus.Active or MembershipStatus.Invited;
            var statusWillBeCounted = newStatus is MembershipStatus.Active or MembershipStatus.Invited;
            if (!statusWasCounted && statusWillBeCounted)
            {
                await subscriptions.EnsureStaffCapacityAsync(cancellationToken);
            }

            if (membership.Role == MembershipRole.Owner && membership.Status == MembershipStatus.Active &&
                (newRole != MembershipRole.Owner || newStatus != MembershipStatus.Active))
            {
                var otherActiveOwners = await db.Memberships.IgnoreQueryFilters()
                    .CountAsync(x => x.TenantId == tenantId && x.Id != membership.Id &&
                                     x.Role == MembershipRole.Owner && x.Status == MembershipStatus.Active,
                        cancellationToken);
                if (otherActiveOwners == 0)
                {
                    throw new DomainException("LAST_OWNER_REQUIRED", "A tenant must retain at least one active owner.");
                }
            }

            var roleChanged = newRole != membership.Role;
            membership.Role = newRole;
            if (request.Permissions is not null)
            {
                membership.Permissions = PermissionCatalog.Normalize(request.Permissions, newRole);
            }
            else if (roleChanged)
            {
                // A role change without an explicit permission list must not carry
                // the previous role's permissions across the privilege boundary.
                membership.Permissions = PermissionCatalog.ForRole(newRole).ToList();
            }
            else
            {
                membership.Permissions = PermissionsFor(membership).ToList();
            }

            membership.Status = newStatus;
            membership.PermissionsVersion++;

            var sessions = await db.Sessions.IgnoreQueryFilters()
                .Where(x => x.UserId == membership.UserId && x.ActiveTenantId == tenantId && x.RevokedAt == null)
                .ToListAsync(cancellationToken);
            foreach (var session in sessions)
            {
                session.RevokedAt = clock.UtcNow;
            }

            await audit.WriteAsync(tenantId, actorUserId, ActorType(), "membership.updated", "Membership", membership.Id,
                null, new { membership.Role, membership.Status, membership.PermissionsVersion }, null, null, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);

            var user = await db.Users.IgnoreQueryFilters().SingleAsync(x => x.Id == membership.UserId, cancellationToken);
            var response = new MembershipResponse(membership.Id, user.Id, user.Email, user.FullName, membership.Role.ToString(),
                membership.Status.ToString(), membership.PermissionsVersion, membership.Permissions, membership.AcceptedAt);
            await transaction.CommitAsync(cancellationToken);
            return response;
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    private async Task<int> RevokeAllActiveSessionsAsync(Guid userId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var sessions = await db.Sessions.IgnoreQueryFilters()
            .Where(x => x.UserId == userId && x.RevokedAt == null)
            .ToListAsync(cancellationToken);
        foreach (var session in sessions)
        {
            session.RevokedAt = now;
        }

        return sessions.Count;
    }

    private async Task<(string Token, Session Session)> CreateSessionAsync(User user, Membership? membership, string? ip, string? userAgent, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var token = tokens.CreateToken();
        var session = new Session
        {
            UserId = user.Id,
            TokenHash = tokens.HashToken(token),
            ActiveTenantId = membership?.TenantId,
            PermissionsVersion = membership?.PermissionsVersion ?? 0,
            CreatedAt = now,
            UpdatedAt = now,
            LastSeenAt = now,
            IdleExpiresAt = now.AddMinutes(Math.Max(5, _options.SessionIdleMinutes)),
            ExpiresAt = now.AddHours(Math.Max(1, _options.SessionAbsoluteHours)),
            IpHash = Hashing.Optional(ip),
            UserAgentHash = Hashing.Optional(userAgent)
        };
        db.Sessions.Add(session);
        await db.SaveChangesAsync(cancellationToken);
        return (token, session);
    }

    private async Task<SessionResponse> BuildSessionResponseAsync(User user, Session session, IReadOnlyList<Membership> memberships, bool isPlatformOperator, CancellationToken cancellationToken)
    {
        var tenantIds = memberships.Select(x => x.TenantId).Distinct().ToList();
        var tenants = await db.Tenants.IgnoreQueryFilters()
            .Where(x => tenantIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, cancellationToken);

        var choices = memberships.Select(m => new TenantChoice(m.TenantId, tenants.TryGetValue(m.TenantId, out var tenant) ? tenant.Name : m.TenantId.ToString(), m.Role.ToString())).ToList();
        var activeMembership = session.ActiveTenantId is { } activeId ? memberships.SingleOrDefault(x => x.TenantId == activeId) : null;
        var permissions = activeMembership is null ? Array.Empty<string>() : PermissionsFor(activeMembership).ToArray();

        return new SessionResponse(
            user.Id,
            user.Email,
            user.FullName,
            session.ActiveTenantId,
            activeMembership is not null && tenants.TryGetValue(activeMembership.TenantId, out var activeTenant) ? activeTenant.Name : null,
            activeMembership?.Role.ToString() ?? (isPlatformOperator ? "PlatformOperator" : "None"),
            permissions,
            choices,
            isPlatformOperator);
    }

    private async Task<IReadOnlyList<Membership>> LoadActiveMembershipsAsync(Guid userId, CancellationToken cancellationToken) =>
        await db.Memberships.IgnoreQueryFilters()
            .Where(x => x.UserId == userId && x.Status == MembershipStatus.Active)
            .OrderBy(x => x.CreatedAt)
            .ToListAsync(cancellationToken);

    private AuditActorType ActorType() =>
        tenantContext.IsPlatformOperator ? AuditActorType.PlatformOperator : AuditActorType.User;

    private async Task EnsureOwnerOrPlatformAsync(Guid tenantId, Guid actorUserId, CancellationToken cancellationToken)
    {
        // Platform-operator status is not tenant ownership. A platform operator
        // must still hold an active Owner membership in the tenant to change
        // that tenant's memberships or invitations.
        var owner = await db.Memberships.IgnoreQueryFilters()
            .SingleOrDefaultAsync(x => x.TenantId == tenantId && x.UserId == actorUserId && x.Status == MembershipStatus.Active, cancellationToken);
        if (owner is null || owner.Role != MembershipRole.Owner)
        {
            throw new DomainException("OWNER_REQUIRED", "Only an owner of this tenant may perform that operation.");
        }
    }

    private async Task SetDbUserContextAsync(Guid userId, CancellationToken cancellationToken) =>
        await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.current_user_id', {0}, true)", [userId.ToString()], cancellationToken);

    private async Task SetDbTenantContextAsync(Guid tenantId, CancellationToken cancellationToken) =>
        await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.current_tenant_id', {0}, true)", [tenantId.ToString()], cancellationToken);

    private static IReadOnlyCollection<string> PermissionsFor(Membership membership)
    {
        if (membership.Role == MembershipRole.Owner)
        {
            return PermissionCatalog.ForRole(MembershipRole.Owner);
        }

        var allowed = PermissionCatalog.AllowedForRole(membership.Role).ToHashSet(StringComparer.Ordinal);
        return membership.Permissions.Where(allowed.Contains).Distinct(StringComparer.Ordinal).ToList();
    }

    private static string NormalizeEmail(string value) => value.Trim().ToLowerInvariant();

    private async Task LockTenantAsync(Guid tenantId, CancellationToken cancellationToken) =>
        await db.Database.ExecuteSqlRawAsync(
            "SELECT 1 FROM tenancy.tenants WHERE id = {0} FOR UPDATE",
            [tenantId],
            cancellationToken);

    private async Task SendEmailSafelyAsync(string to, string subject, string htmlBody, string textBody, CancellationToken cancellationToken)
    {
        try
        {
            var result = await email.SendAsync(to, subject, htmlBody, textBody, cancellationToken);
            if (!result.Sent)
            {
                logger.LogWarning("Email provider {Provider} did not send an account message. Error: {Error}",
                    email.Name, result.Error);
            }
        }
        catch (Exception exception)
        {
            // The database state is already committed. Failing the request now
            // would make a retry create a duplicate token/invitation.
            logger.LogWarning(exception, "Email provider {Provider} failed to send an account message after commit.", email.Name);
        }
    }

    private string BuildPublicUrl(string relativePath)
    {
        var baseUrl = _options.PublicWebBaseUrl?.TrimEnd('/') ?? "http://localhost:5173";
        return baseUrl + relativePath;
    }
}
