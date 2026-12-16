using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using EduCore.Infrastructure.Options;
using Microsoft.Extensions.Options;

namespace EduCore.Infrastructure.Authentication;

public sealed record AccessTokenClaims(
    string Jti,
    Guid UserId,
    Guid SessionId,
    Guid? TenantId,
    int PermissionsVersion,
    DateTimeOffset ExpiresAt);

/// <summary>
/// DEMO 1: compact HS256 JWT for hybrid Bearer API auth (no JwtBearer package).
/// </summary>
public sealed class JwtAccessTokenService(IOptions<AuthOptions> options)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public bool IsConfigured
    {
        get
        {
            var o = options.Value;
            return o.JwtEnabled && !string.IsNullOrWhiteSpace(o.AccessSecret);
        }
    }

    public (string Token, AccessTokenClaims Claims) CreateAccessToken(
        Guid userId,
        Guid sessionId,
        Guid? tenantId,
        int permissionsVersion,
        DateTimeOffset now)
    {
        EnsureConfigured();
        var minutes = Math.Clamp(options.Value.AccessTokenMinutes, 1, 180);
        var expires = now.AddMinutes(minutes);
        var jti = Guid.NewGuid().ToString("N");
        var header = Base64Url(Encoding.UTF8.GetBytes("""{"alg":"HS256","typ":"JWT"}"""));
        var payloadObj = new Dictionary<string, object?>
        {
            ["jti"] = jti,
            ["sub"] = userId.ToString("D"),
            ["sid"] = sessionId.ToString("D"),
            ["tid"] = tenantId?.ToString("D"),
            ["pv"] = permissionsVersion,
            ["iat"] = now.ToUnixTimeSeconds(),
            ["exp"] = expires.ToUnixTimeSeconds()
        };
        var payload = Base64Url(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(payloadObj, JsonOptions)));
        var signingInput = $"{header}.{payload}";
        var signature = Base64Url(HmacSha256(signingInput, options.Value.AccessSecret!));
        var token = $"{signingInput}.{signature}";
        return (token, new AccessTokenClaims(jti, userId, sessionId, tenantId, permissionsVersion, expires));
    }

    public AccessTokenClaims? ValidateAccessToken(string token, DateTimeOffset now) =>
        TryReadClaims(token, now, requireUnexpired: true);

    /// <summary>Read claims for logout/denylist even when the access token has already expired.</summary>
    public AccessTokenClaims? ReadClaimsIgnoreExpiry(string token) =>
        TryReadClaims(token, DateTimeOffset.UnixEpoch, requireUnexpired: false);

    private AccessTokenClaims? TryReadClaims(string token, DateTimeOffset now, bool requireUnexpired)
    {
        if (!IsConfigured || string.IsNullOrWhiteSpace(token))
        {
            return null;
        }

        var parts = token.Split('.');
        if (parts.Length != 3)
        {
            return null;
        }

        var signingInput = $"{parts[0]}.{parts[1]}";
        var expectedSig = HmacSha256(signingInput, options.Value.AccessSecret!);
        byte[] actualSig;
        try
        {
            actualSig = Base64UrlDecode(parts[2]);
        }
        catch
        {
            return null;
        }

        if (expectedSig.Length != actualSig.Length ||
            !CryptographicOperations.FixedTimeEquals(expectedSig, actualSig))
        {
            return null;
        }

        try
        {
            var json = Encoding.UTF8.GetString(Base64UrlDecode(parts[1]));
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (!root.TryGetProperty("exp", out var expEl) ||
                !root.TryGetProperty("jti", out var jtiEl) ||
                !root.TryGetProperty("sub", out var subEl) ||
                !root.TryGetProperty("sid", out var sidEl))
            {
                return null;
            }

            var exp = DateTimeOffset.FromUnixTimeSeconds(expEl.GetInt64());
            if (requireUnexpired && exp <= now)
            {
                return null;
            }

            if (!Guid.TryParse(subEl.GetString(), out var userId) ||
                !Guid.TryParse(sidEl.GetString(), out var sessionId))
            {
                return null;
            }

            Guid? tenantId = null;
            if (root.TryGetProperty("tid", out var tidEl) &&
                tidEl.ValueKind == JsonValueKind.String &&
                Guid.TryParse(tidEl.GetString(), out var tid))
            {
                tenantId = tid;
            }

            var pv = root.TryGetProperty("pv", out var pvEl) ? pvEl.GetInt32() : 0;
            return new AccessTokenClaims(jtiEl.GetString()!, userId, sessionId, tenantId, pv, exp);
        }
        catch
        {
            return null;
        }
    }

    private void EnsureConfigured()
    {
        if (!IsConfigured)
        {
            throw new InvalidOperationException(
                "JWT access tokens are not configured. Set Auth:JwtEnabled and Auth:AccessSecret.");
        }
    }

    private static byte[] HmacSha256(string input, string secret)
    {
        var key = SHA256.HashData(Encoding.UTF8.GetBytes(secret));
        return HMACSHA256.HashData(key, Encoding.UTF8.GetBytes(input));
    }

    private static string Base64Url(byte[] data) =>
        Convert.ToBase64String(data).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static byte[] Base64UrlDecode(string value)
    {
        var padded = value.Replace('-', '+').Replace('_', '/');
        switch (padded.Length % 4)
        {
            case 2: padded += "=="; break;
            case 3: padded += "="; break;
        }

        return Convert.FromBase64String(padded);
    }
}
