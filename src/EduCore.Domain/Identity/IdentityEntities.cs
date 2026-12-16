using EduCore.Domain.Common;

namespace EduCore.Domain.Identity;

public sealed class User : GlobalEntity
{
    public string Email { get; set; } = string.Empty;
    public string NormalizedEmail { get; set; } = string.Empty;
    public string? PasswordHash { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public UserStatus Status { get; set; } = UserStatus.Pending;
    public bool EmailConfirmed { get; set; }
    public DateTimeOffset? LastLoginAt { get; set; }
    public DateTimeOffset? DisabledAt { get; set; }
    public int FailedLoginCount { get; set; }
    public DateTimeOffset? LockoutEndsAt { get; set; }
}

public sealed class Session : GlobalEntity
{
    public Guid UserId { get; set; }
    public string TokenHash { get; set; } = string.Empty;
    public Guid? ActiveTenantId { get; set; }
    public int PermissionsVersion { get; set; }
    public DateTimeOffset LastSeenAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset IdleExpiresAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
    public string? IpHash { get; set; }
    public string? UserAgentHash { get; set; }
}

public sealed class PasswordResetToken : GlobalEntity
{
    public Guid UserId { get; set; }
    public string TokenHash { get; set; } = string.Empty;
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? UsedAt { get; set; }
}

public sealed class EmailVerificationToken : GlobalEntity
{
    public Guid UserId { get; set; }
    public string TokenHash { get; set; } = string.Empty;
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? UsedAt { get; set; }
}

public sealed class PlatformOperator : GlobalEntity
{
    public Guid UserId { get; set; }
    public PlatformOperatorStatus Status { get; set; } = PlatformOperatorStatus.Active;
    public string? Notes { get; set; }
}

public sealed class Membership : TenantEntity
{
    public Guid UserId { get; set; }
    public MembershipRole Role { get; set; }
    public MembershipStatus Status { get; set; } = MembershipStatus.Invited;
    public int PermissionsVersion { get; set; } = 1;
    public List<string> Permissions { get; set; } = [];
    public DateTimeOffset? AcceptedAt { get; set; }
}

public sealed class Invitation : TenantEntity
{
    public string Email { get; set; } = string.Empty;
    public string NormalizedEmail { get; set; } = string.Empty;
    public string TokenHash { get; set; } = string.Empty;
    public MembershipRole Role { get; set; } = MembershipRole.Secretary;
    public List<string> Permissions { get; set; } = [];
    public InvitationStatus Status { get; set; } = InvitationStatus.Pending;
    public DateTimeOffset ExpiresAt { get; set; }
    public Guid InvitedByUserId { get; set; }
    public DateTimeOffset? AcceptedAt { get; set; }
}

public static class WebAuthnChallengePurposes
{
    public const string Register = "Register";
    public const string Assert = "Assert";
    public const string PendingLogin = "PendingLogin";
}

public sealed class WebAuthnCredential : GlobalEntity
{
    public Guid UserId { get; set; }
    public byte[] CredentialId { get; set; } = [];
    public byte[] PublicKey { get; set; } = [];
    public uint SignCount { get; set; }
    public string? Transports { get; set; }
    public Guid AaGuid { get; set; }
    public DateTimeOffset? LastUsedAt { get; set; }
}

public sealed class WebAuthnChallenge : GlobalEntity
{
    public Guid UserId { get; set; }
    public string Purpose { get; set; } = WebAuthnChallengePurposes.PendingLogin;
    public string PendingTokenHash { get; set; } = string.Empty;
    public string OptionsJson { get; set; } = string.Empty;
    public Guid? RequestedTenantId { get; set; }
    public string? IpHash { get; set; }
    public string? UserAgentHash { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? ConsumedAt { get; set; }
}

/// <summary>DEMO 1: opaque refresh tokens for hybrid Bearer JWT API clients.</summary>
public sealed class RefreshToken : GlobalEntity
{
    public Guid UserId { get; set; }
    public Guid SessionId { get; set; }
    public string TokenHash { get; set; } = string.Empty;
    public string? AccessJti { get; set; }
    public Guid? FamilyId { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
    public DateTimeOffset? ReplacedAt { get; set; }
}

/// <summary>DEMO 1: revoked access JWT ids so logout kills Bearer access before natural expiry.</summary>
public sealed class AccessTokenDenial : GlobalEntity
{
    public string Jti { get; set; } = string.Empty;
    public Guid UserId { get; set; }
    public Guid? SessionId { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
}
