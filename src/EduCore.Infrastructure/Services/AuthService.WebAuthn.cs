using EduCore.Application.Abstractions.Services;
using EduCore.Contracts.Auth;
using EduCore.Domain.Common;
using EduCore.Domain.Identity;
using EduCore.Infrastructure.Authentication;
using EduCore.Infrastructure.Options;
using Fido2NetLib;
using Fido2NetLib.Objects;
using Microsoft.EntityFrameworkCore;

namespace EduCore.Infrastructure.Services;

public sealed partial class AuthService
{
    private readonly WebAuthnOptions _webAuthnOptions = webAuthnOptions.Value;

    public async Task<string> GetWebAuthnRegisterOptionsAsync(string mfaToken, CancellationToken cancellationToken)
    {
        var (challenge, user) = await LoadActiveMfaChallengeAsync(mfaToken, cancellationToken);
        if (await HasActiveCredentialAsync(user.Id, cancellationToken))
        {
            throw new DomainException("WEBAUTHN_INVALID", "A passkey is already registered for this account.");
        }

        if (challenge.Purpose is not (WebAuthnChallengePurposes.PendingLogin or WebAuthnChallengePurposes.Register))
        {
            throw new DomainException("MFA_INVALID", "This MFA challenge cannot start registration.");
        }

        var existing = await db.WebAuthnCredentials.IgnoreQueryFilters()
            .Where(x => x.UserId == user.Id)
            .ToListAsync(cancellationToken);
        var options = webAuthn.CreateRegisterOptions(user, existing);
        challenge.Purpose = WebAuthnChallengePurposes.Register;
        challenge.OptionsJson = webAuthn.SerializeOptions(options);
        challenge.UpdatedAt = clock.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return challenge.OptionsJson;
    }

    public async Task CompleteWebAuthnRegisterAsync(string mfaToken, string attestationJson, CancellationToken cancellationToken)
    {
        var (challenge, user) = await LoadActiveMfaChallengeAsync(mfaToken, cancellationToken);
        if (challenge.Purpose != WebAuthnChallengePurposes.Register)
        {
            throw new DomainException("MFA_INVALID", "Registration is not active for this MFA challenge.");
        }

        if (string.IsNullOrWhiteSpace(challenge.OptionsJson))
        {
            throw new DomainException("WEBAUTHN_INVALID", "Registration options are missing.");
        }

        var registered = await webAuthn.VerifyRegistrationAsync(
            attestationJson,
            challenge.OptionsJson,
            async (credentialId, ct) =>
            {
                var exists = await db.WebAuthnCredentials.IgnoreQueryFilters()
                    .AnyAsync(x => x.UserId == user.Id && x.CredentialId == credentialId, ct);
                return !exists;
            },
            cancellationToken);

        var now = clock.UtcNow;
        db.WebAuthnCredentials.Add(new WebAuthnCredential
        {
            UserId = user.Id,
            CredentialId = registered.Id,
            PublicKey = registered.PublicKey,
            SignCount = registered.SignCount,
            AaGuid = Guid.Empty,
            Transports = registered.Transports is null ? null : string.Join(',', registered.Transports),
            CreatedAt = now,
            UpdatedAt = now
        });

        challenge.Purpose = WebAuthnChallengePurposes.Assert;
        challenge.OptionsJson = string.Empty;
        challenge.UpdatedAt = now;
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<string> GetWebAuthnAssertOptionsAsync(string mfaToken, CancellationToken cancellationToken)
    {
        var (challenge, user) = await LoadActiveMfaChallengeAsync(mfaToken, cancellationToken);
        var credentials = await db.WebAuthnCredentials.IgnoreQueryFilters()
            .Where(x => x.UserId == user.Id)
            .ToListAsync(cancellationToken);
        if (credentials.Count == 0)
        {
            throw new DomainException("WEBAUTHN_INVALID", "No passkey is registered for this account.");
        }

        if (challenge.Purpose is not (WebAuthnChallengePurposes.PendingLogin
            or WebAuthnChallengePurposes.Register
            or WebAuthnChallengePurposes.Assert))
        {
            throw new DomainException("MFA_INVALID", "This MFA challenge cannot start assertion.");
        }

        var options = webAuthn.CreateAssertOptions(credentials);
        challenge.Purpose = WebAuthnChallengePurposes.Assert;
        challenge.OptionsJson = webAuthn.SerializeOptions(options);
        challenge.UpdatedAt = clock.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return challenge.OptionsJson;
    }

    public async Task<AuthenticatedSession> CompleteWebAuthnAssertAsync(
        string mfaToken,
        string assertionJson,
        string? ip,
        string? userAgent,
        CancellationToken cancellationToken)
    {
        var (challenge, user) = await LoadActiveMfaChallengeAsync(mfaToken, cancellationToken);
        if (challenge.Purpose != WebAuthnChallengePurposes.Assert)
        {
            throw new DomainException("MFA_INVALID", "Assertion is not active for this MFA challenge.");
        }

        if (string.IsNullOrWhiteSpace(challenge.OptionsJson))
        {
            throw new DomainException("WEBAUTHN_INVALID", "Assertion options are missing.");
        }

        var credentials = await db.WebAuthnCredentials.IgnoreQueryFilters()
            .Where(x => x.UserId == user.Id)
            .ToListAsync(cancellationToken);
        if (credentials.Count == 0)
        {
            throw new DomainException("WEBAUTHN_INVALID", "No passkey is registered for this account.");
        }

        WebAuthnCredential? matched = null;
        VerifyAssertionResult? verifyResult = null;
        foreach (var credential in credentials)
        {
            try
            {
                verifyResult = await webAuthn.VerifyAssertionAsync(assertionJson, challenge.OptionsJson, credential, cancellationToken);
                matched = credential;
                break;
            }
            catch (DomainException)
            {
                // Try the next stored credential when the client did not disclose an id.
            }
        }

        if (matched is null || verifyResult is null)
        {
            throw new DomainException("WEBAUTHN_INVALID", "Assertion could not be verified.");
        }

        var now = clock.UtcNow;
        matched.SignCount = verifyResult.SignCount;
        matched.LastUsedAt = now;
        matched.UpdatedAt = now;
        challenge.ConsumedAt = now;
        challenge.UpdatedAt = now;

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            await SetDbUserContextAsync(user.Id, cancellationToken);
            var memberships = await LoadActiveMembershipsAsync(user.Id, cancellationToken);
            var platformOperator = await db.PlatformOperators.IgnoreQueryFilters()
                .SingleOrDefaultAsync(x => x.UserId == user.Id && x.Status == PlatformOperatorStatus.Active, cancellationToken);

            Membership? activeMembership = null;
            if (challenge.RequestedTenantId is { } tenantId)
            {
                activeMembership = memberships.SingleOrDefault(x => x.TenantId == tenantId)
                    ?? throw new DomainException("NO_ACTIVE_MEMBERSHIP", "No active membership exists for the requested tenant.");
                await SetDbTenantContextAsync(tenantId, cancellationToken);
            }
            else if (memberships.Count == 1)
            {
                activeMembership = memberships[0];
                await SetDbTenantContextAsync(activeMembership.TenantId, cancellationToken);
            }

            var (token, session) = await CreateSessionAsync(user, activeMembership, ip, userAgent, cancellationToken);
            user.LastLoginAt = now;
            await db.SaveChangesAsync(cancellationToken);

            await audit.WriteAsync(activeMembership?.TenantId, user.Id, AuditActorType.User, "auth.login.succeeded", "User", user.Id,
                null, new { ActiveTenantId = activeMembership?.TenantId, WebAuthn = true }, Hashing.Optional(ip), null, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);

            var response = await BuildSessionResponseAsync(user, session, memberships, platformOperator is not null, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new AuthenticatedSession(token, session.ExpiresAt, response);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    private async Task<bool> HasActiveCredentialAsync(Guid userId, CancellationToken cancellationToken) =>
        await db.WebAuthnCredentials.IgnoreQueryFilters().AnyAsync(x => x.UserId == userId, cancellationToken);

    private async Task<LoginResult> BeginPlatformWebAuthnLoginAsync(
        User user,
        LoginRequest request,
        string? ip,
        string? userAgent,
        CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var mfaToken = tokens.CreateToken();
        var registrationRequired = !await HasActiveCredentialAsync(user.Id, cancellationToken);
        db.WebAuthnChallenges.Add(new WebAuthnChallenge
        {
            UserId = user.Id,
            Purpose = WebAuthnChallengePurposes.PendingLogin,
            PendingTokenHash = tokens.HashToken(mfaToken),
            RequestedTenantId = request.TenantId,
            IpHash = Hashing.Optional(ip),
            UserAgentHash = Hashing.Optional(userAgent),
            ExpiresAt = now.AddMinutes(Math.Max(1, _webAuthnOptions.ChallengeMinutes)),
            CreatedAt = now,
            UpdatedAt = now
        });

        await audit.WriteAsync(null, user.Id, AuditActorType.User, "auth.login.mfa_required", "User", user.Id,
            null, new { WebAuthnRegistrationRequired = registrationRequired }, Hashing.Optional(ip), null, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        return new LoginResult(true, mfaToken, registrationRequired, null);
    }

    private async Task<(WebAuthnChallenge Challenge, User User)> LoadActiveMfaChallengeAsync(
        string mfaToken,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(mfaToken))
        {
            throw new DomainException("MFA_INVALID", "MFA token is required.");
        }

        var now = clock.UtcNow;
        var tokenHash = tokens.HashToken(mfaToken);
        var challenge = await db.WebAuthnChallenges.IgnoreQueryFilters()
            .SingleOrDefaultAsync(x => x.PendingTokenHash == tokenHash, cancellationToken)
            ?? throw new DomainException("MFA_INVALID", "MFA token is invalid.");

        if (challenge.ConsumedAt is not null)
        {
            throw new DomainException("MFA_INVALID", "MFA token has already been used.");
        }

        if (challenge.ExpiresAt <= now)
        {
            throw new DomainException("MFA_EXPIRED", "MFA challenge has expired.");
        }

        var user = await db.Users.IgnoreQueryFilters().SingleOrDefaultAsync(x => x.Id == challenge.UserId, cancellationToken)
            ?? throw new DomainException("MFA_INVALID", "MFA token is invalid.");
        if (user.Status != UserStatus.Active)
        {
            throw new DomainException("MFA_INVALID", "Account is not active.");
        }

        var isOperator = await db.PlatformOperators.IgnoreQueryFilters()
            .AnyAsync(x => x.UserId == user.Id && x.Status == PlatformOperatorStatus.Active, cancellationToken);
        if (!isOperator)
        {
            throw new DomainException("MFA_INVALID", "MFA token is invalid.");
        }

        return (challenge, user);
    }
}
