using EduCore.Application.Abstractions.Services;
using EduCore.Contracts.Auth;
using EduCore.Domain.Common;
using EduCore.Domain.Identity;
using EduCore.Infrastructure.Authentication;
using Microsoft.EntityFrameworkCore;

namespace EduCore.Infrastructure.Services;

public sealed partial class AuthService
{
    public async Task<TokenResponse> IssueApiTokensAsync(
        TokenLoginRequest request,
        string? ip,
        string? userAgent,
        CancellationToken cancellationToken)
    {
        EnsureJwtConfigured();
        var login = await LoginAsync(new LoginRequest(request.Email, request.Password, request.TenantId), ip, userAgent, cancellationToken);
        if (login.MfaRequired || login.Session is null)
        {
            throw new DomainException("MFA_REQUIRED", "Complete MFA before requesting API tokens.");
        }

        var tokens = await IssueTokensForSessionTokenAsync(login.Session.SessionToken, cancellationToken);
        // Login materializes tenant/role inside the auth transaction. Minting
        // tokens after commit can see empty memberships under RLS and return role None.
        return tokens with { Session = login.Session.Session };
    }

    public async Task<TokenResponse> RefreshApiTokensAsync(string refreshToken, CancellationToken cancellationToken)
    {
        EnsureJwtConfigured();
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            throw new DomainException("INVALID_REFRESH_TOKEN", "A refresh token is required.");
        }

        var now = clock.UtcNow;
        var hash = tokens.HashToken(refreshToken);
        var stored = await db.RefreshTokens.IgnoreQueryFilters()
            .SingleOrDefaultAsync(x => x.TokenHash == hash, cancellationToken);
        if (stored is null || stored.RevokedAt is not null || stored.ExpiresAt <= now)
        {
            throw new DomainException("INVALID_REFRESH_TOKEN", "The refresh token is invalid or expired.");
        }

        var session = await db.Sessions.IgnoreQueryFilters()
            .SingleOrDefaultAsync(x => x.Id == stored.SessionId, cancellationToken);
        if (session is null || session.RevokedAt is not null || session.ExpiresAt <= now)
        {
            stored.RevokedAt = now;
            await db.SaveChangesAsync(cancellationToken);
            throw new DomainException("INVALID_REFRESH_TOKEN", "The refresh token session is no longer valid.");
        }

        session.LastSeenAt = now;
        var nextIdle = now.AddMinutes(Math.Max(5, _options.SessionIdleMinutes));
        session.IdleExpiresAt = nextIdle > session.ExpiresAt ? session.ExpiresAt : nextIdle;

        if (!string.IsNullOrWhiteSpace(stored.AccessJti))
        {
            await DenyAccessJtiAsync(stored.AccessJti, stored.UserId, stored.SessionId, now.AddMinutes(Math.Max(5, _options.AccessTokenMinutes)), cancellationToken);
        }

        stored.RevokedAt = now;
        stored.ReplacedAt = now;
        await db.SaveChangesAsync(cancellationToken);

        // Re-issue against the same session row (opaque cookie token is not needed by the client).
        return await MintTokenPairAsync(session, stored.FamilyId ?? stored.Id, cancellationToken);
    }

    public async Task<SessionResponse?> ResolveBearerAsync(string accessToken, CancellationToken cancellationToken)
    {
        if (!jwtTokens.IsConfigured)
        {
            return null;
        }

        var now = clock.UtcNow;
        var claims = jwtTokens.ValidateAccessToken(accessToken, now);
        if (claims is null)
        {
            return null;
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var denied = await db.AccessTokenDenials.IgnoreQueryFilters()
                .AnyAsync(x => x.Jti == claims.Jti && x.ExpiresAt > now, cancellationToken);
            if (denied)
            {
                tenantContext.Clear();
                return null;
            }

            var session = await db.Sessions.IgnoreQueryFilters()
                .SingleOrDefaultAsync(x => x.Id == claims.SessionId, cancellationToken);
            if (session is null || session.RevokedAt is not null || session.ExpiresAt <= now || session.IdleExpiresAt <= now)
            {
                tenantContext.Clear();
                return null;
            }

            if (session.UserId != claims.UserId)
            {
                tenantContext.Clear();
                return null;
            }

            var user = await db.Users.IgnoreQueryFilters().SingleOrDefaultAsync(x => x.Id == session.UserId, cancellationToken);
            if (user is null || user.Status != UserStatus.Active)
            {
                tenantContext.Clear();
                return null;
            }

            if (user.LockoutEndsAt is { } activeLockout && activeLockout > now)
            {
                tenantContext.Clear();
                return null;
            }

            var platformOperator = await db.PlatformOperators.IgnoreQueryFilters()
                .SingleOrDefaultAsync(x => x.UserId == user.Id && x.Status == PlatformOperatorStatus.Active, cancellationToken);

            await SetDbUserContextAsync(user.Id, cancellationToken);
            tenantContext.SetUser(user.Id, platformOperator is not null);
            var memberships = await LoadActiveMembershipsAsync(user.Id, cancellationToken);

            if (session.ActiveTenantId is { } activeTenantId)
            {
                var activeMembership = memberships.SingleOrDefault(x => x.TenantId == activeTenantId);
                if (activeMembership is null || session.PermissionsVersion != activeMembership.PermissionsVersion)
                {
                    tenantContext.Clear();
                    return null;
                }

                if (claims.PermissionsVersion != activeMembership.PermissionsVersion)
                {
                    tenantContext.Clear();
                    return null;
                }

                await SetDbTenantContextAsync(activeTenantId, cancellationToken);
                tenantContext.SetTenant(activeTenantId, activeMembership.PermissionsVersion, PermissionsFor(activeMembership));
            }

            var response = await BuildSessionResponseAsync(user, session, memberships, platformOperator is not null, cancellationToken);
            if (now - session.LastSeenAt >= TimeSpan.FromSeconds(Math.Max(15, _options.SessionTouchSeconds)))
            {
                session.LastSeenAt = now;
                var nextIdle = now.AddMinutes(Math.Max(5, _options.SessionIdleMinutes));
                session.IdleExpiresAt = nextIdle > session.ExpiresAt ? session.ExpiresAt : nextIdle;
                await db.SaveChangesAsync(cancellationToken);
            }
            await transaction.CommitAsync(cancellationToken);
            return response;
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    public async Task LogoutBearerAsync(string accessToken, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var claims = jwtTokens.ReadClaimsIgnoreExpiry(accessToken);
        if (claims is null)
        {
            return;
        }

        var session = await db.Sessions.IgnoreQueryFilters()
            .SingleOrDefaultAsync(x => x.Id == claims.SessionId, cancellationToken);
        if (session is not null && session.RevokedAt is null)
        {
            session.RevokedAt = now;
            await RevokeRefreshTokensForSessionAsync(session.Id, now, denyAccessJtis: true, cancellationToken);
            await audit.WriteAsync(session.ActiveTenantId, session.UserId, AuditActorType.User, "auth.logout", "Session", session.Id,
                null, new { Via = "bearer" }, null, null, cancellationToken);
        }

        await DenyAccessJtiAsync(claims.Jti, claims.UserId, claims.SessionId, claims.ExpiresAt, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        tenantContext.Clear();
    }

    private async Task<TokenResponse> IssueTokensForSessionTokenAsync(string sessionToken, CancellationToken cancellationToken)
    {
        var hash = tokens.HashToken(sessionToken);
        var session = await db.Sessions.IgnoreQueryFilters()
            .SingleOrDefaultAsync(x => x.TokenHash == hash, cancellationToken)
            ?? throw new DomainException("SESSION_NOT_FOUND", "Session not found after login.");
        return await MintTokenPairAsync(session, Guid.NewGuid(), cancellationToken);
    }

    private async Task<TokenResponse> MintTokenPairAsync(Session session, Guid familyId, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var user = await db.Users.IgnoreQueryFilters().SingleAsync(x => x.Id == session.UserId, cancellationToken);
        var platformOperator = await db.PlatformOperators.IgnoreQueryFilters()
            .SingleOrDefaultAsync(x => x.UserId == user.Id && x.Status == PlatformOperatorStatus.Active, cancellationToken);
        await SetDbUserContextAsync(user.Id, cancellationToken);
        if (session.ActiveTenantId is { } tid)
        {
            await SetDbTenantContextAsync(tid, cancellationToken);
        }

        var memberships = await LoadActiveMembershipsAsync(user.Id, cancellationToken);
        var response = await BuildSessionResponseAsync(user, session, memberships, platformOperator is not null, cancellationToken);

        var (accessToken, claims) = jwtTokens.CreateAccessToken(
            session.UserId,
            session.Id,
            session.ActiveTenantId,
            session.PermissionsVersion,
            now);

        var refreshRaw = tokens.CreateToken();
        var refreshMinutes = Math.Clamp(_options.RefreshTokenMinutes, 1, 1440);
        var refreshExpires = now.AddMinutes(refreshMinutes);
        db.RefreshTokens.Add(new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = session.UserId,
            SessionId = session.Id,
            TokenHash = tokens.HashToken(refreshRaw),
            AccessJti = claims.Jti,
            FamilyId = familyId,
            ExpiresAt = refreshExpires,
            CreatedAt = now,
            UpdatedAt = now
        });
        await db.SaveChangesAsync(cancellationToken);

        return new TokenResponse(
            accessToken,
            refreshRaw,
            "Bearer",
            claims.ExpiresAt,
            refreshExpires,
            response);
    }

    private async Task RevokeRefreshTokensForSessionAsync(
        Guid sessionId,
        DateTimeOffset now,
        bool denyAccessJtis,
        CancellationToken cancellationToken)
    {
        List<(string Jti, Guid UserId)>? jtis = null;
        if (denyAccessJtis)
        {
            jtis = await db.RefreshTokens.IgnoreQueryFilters()
                .Where(x => x.SessionId == sessionId && x.AccessJti != null)
                .Select(x => new ValueTuple<string, Guid>(x.AccessJti!, x.UserId))
                .Distinct()
                .ToListAsync(cancellationToken);
        }

        await db.RefreshTokens.IgnoreQueryFilters()
            .Where(x => x.SessionId == sessionId && x.RevokedAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.RevokedAt, now), cancellationToken);

        if (jtis is null)
        {
            return;
        }

        foreach (var (jti, userId) in jtis.DistinctBy(x => x.Jti))
        {
            await DenyAccessJtiAsync(
                jti,
                userId,
                sessionId,
                now.AddMinutes(Math.Max(5, _options.AccessTokenMinutes)),
                cancellationToken);
        }
    }

    private async Task DenyAccessJtiAsync(
        string jti,
        Guid userId,
        Guid? sessionId,
        DateTimeOffset expiresAt,
        CancellationToken cancellationToken)
    {
        if (db.AccessTokenDenials.Local.Any(x => x.Jti == jti))
        {
            return;
        }

        var exists = await db.AccessTokenDenials.IgnoreQueryFilters()
            .AnyAsync(x => x.Jti == jti, cancellationToken);
        if (exists)
        {
            return;
        }

        var now = clock.UtcNow;
        db.AccessTokenDenials.Add(new AccessTokenDenial
        {
            Id = Guid.NewGuid(),
            Jti = jti,
            UserId = userId,
            SessionId = sessionId,
            ExpiresAt = expiresAt,
            CreatedAt = now,
            UpdatedAt = now
        });
    }

    private void EnsureJwtConfigured()
    {
        if (!jwtTokens.IsConfigured)
        {
            throw new DomainException("JWT_DISABLED", "API JWT tokens are not enabled on this server.");
        }
    }
}
