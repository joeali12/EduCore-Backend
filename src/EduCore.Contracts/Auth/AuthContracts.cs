namespace EduCore.Contracts.Auth;

public sealed record LoginRequest(string Email, string Password, Guid? TenantId = null);

/// <summary>
/// Cookie-authenticated login/switch-tenant HTTP body. The opaque session
/// token is issued only via the HttpOnly session cookie and must never appear
/// in JSON responses or OpenAPI contracts.
/// </summary>
public sealed record LoginHttpResponse(
    SessionResponse? Session,
    DateTimeOffset? ExpiresAt,
    bool MfaRequired = false,
    string? MfaToken = null,
    bool WebAuthnRegistrationRequired = false);

public sealed record WebAuthnMfaTokenRequest(string MfaToken);

public sealed record WebAuthnCeremonyCompleteRequest(string MfaToken, string CeremonyJson);

public sealed record SessionResponse(
    Guid UserId,
    string Email,
    string FullName,
    Guid? ActiveTenantId,
    string? ActiveTenantName,
    string Role,
    IReadOnlyList<string> Permissions,
    IReadOnlyList<TenantChoice> AvailableTenants,
    bool IsPlatformOperator,
    Guid? RealUserId = null,
    Guid? ActingAsUserId = null,
    string? ActingAsFullName = null);

public sealed record ActAsTeacherRequest(Guid TeacherUserId);

public sealed record TenantChoice(Guid Id, string Name, string Role);

public sealed record SwitchTenantRequest(Guid TenantId);

public sealed record ForgotPasswordRequest(string Email);

public sealed record ResetPasswordRequest(string Token, string NewPassword);

public sealed record AcceptInvitationRequest(string Token, string FullName, string Password);

public sealed record ActivateStudentRequest(string Username, string Token, string Password);

public sealed record StudentTokenLoginRequest(string Username, string Password, Guid? TenantId = null);

public sealed record CreateInvitationRequest(string Email, string? FullName, string Role, IReadOnlyList<string>? Permissions);

public sealed record InvitationResponse(Guid InvitationId, string Email, DateTimeOffset ExpiresAt, string? DevelopmentToken);

public sealed record MembershipResponse(
    Guid Id,
    Guid UserId,
    string Email,
    string FullName,
    string Role,
    string Status,
    int PermissionsVersion,
    IReadOnlyList<string> Permissions,
    DateTimeOffset? AcceptedAt);

public sealed record UpdateMembershipRequest(string? Role, IReadOnlyList<string>? Permissions, string? Status);

public sealed record DisableAccountResponse(
    Guid UserId,
    DateTimeOffset DisabledAt,
    int RevokedSessionCount);

/// <summary>DEMO 1 hybrid: password login that returns Bearer access + refresh (no session cookie required).</summary>
public sealed record TokenLoginRequest(string Email, string Password, Guid? TenantId = null);

/// <summary>Local Development welcome: first owner of a new workspace.</summary>
public sealed record WelcomeSignupRequest(
    string FullName,
    string Email,
    string Password,
    string WorkspaceName,
    string Type = "EducationCenter");

public sealed record RefreshTokenRequest(string RefreshToken);

public sealed record TokenResponse(
    string AccessToken,
    string RefreshToken,
    string TokenType,
    DateTimeOffset AccessExpiresAt,
    DateTimeOffset RefreshExpiresAt,
    SessionResponse Session);
