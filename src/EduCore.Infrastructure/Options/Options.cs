namespace EduCore.Infrastructure.Options;

public sealed class AuthOptions
{
    public const string SectionName = "Auth";
    public int SessionIdleMinutes { get; set; } = 60;
    public int SessionAbsoluteHours { get; set; } = 12;

    /// <summary>
    /// Minimum interval between sliding-expiry writes for a session. Reads are
    /// served without a write in between, so the idle deadline can lag by at
    /// most this many seconds. Set to 0 to write on every request.
    /// </summary>
    public int SessionTouchSeconds { get; set; } = 60;
    public int InvitationDays { get; set; } = 7;
    public int PasswordResetMinutes { get; set; } = 30;
    public int PasswordMinLength { get; set; } = 12;
    public int LoginPerIpPerMinute { get; set; } = 10;
    public int LoginPerAccountPerMinute { get; set; } = 5;
    public int ResetPerHour { get; set; } = 5;
    public int ResetPerAccountPerHour { get; set; } = 5;
    public int InvitationsPerTenantPerHour { get; set; } = 20;
    public int LockoutMinutes { get; set; } = 15;
    public int MaxFailedAttempts { get; set; } = 5;
    public string CookieName { get; set; } = "educore.sid";
    public string ProductionCookieName { get; set; } = "__Host-educore.sid";
    public string CookieSameSite { get; set; } = "Lax";
    public bool ExposeDevelopmentTokens { get; set; }
    public string? PublicWebBaseUrl { get; set; }

    /// <summary>DEMO 1: local signing secret for experimental access tokens. Generate with openssl rand -base64 48.</summary>
    public string? AccessSecret { get; set; }

    /// <summary>DEMO 1: local signing secret for experimental refresh tokens. Generate with openssl rand -base64 48.</summary>
    public string? RefreshSecret { get; set; }

    /// <summary>DEMO 1 hybrid JWT: access token lifetime in minutes (short-lived).</summary>
    public int AccessTokenMinutes { get; set; } = 5;

    /// <summary>DEMO 1 hybrid JWT: refresh token lifetime in minutes (experiment default 1).</summary>
    public int RefreshTokenMinutes { get; set; } = 1;

    /// <summary>When true and secrets are set, Bearer JWT API auth is enabled alongside cookies.</summary>
    public bool JwtEnabled { get; set; } = true;
}

public sealed class AiServiceOptions
{
    public const string SectionName = "AiService";
    public string BaseUrl { get; set; } = "http://localhost:8000";
    public int TimeoutSeconds { get; set; } = 60;
    public bool Enabled { get; set; }
    public string? InternalApiKey { get; set; }
}

public sealed class WebAuthnOptions
{
    public const string SectionName = "Auth:WebAuthn";
    public string ServerDomain { get; set; } = "localhost";
    public string ServerName { get; set; } = "EduCore";
    public string[] Origins { get; set; } = ["http://localhost:5173", "https://localhost:8443"];
    public int ChallengeMinutes { get; set; } = 5;
    public bool BypassForDevelopment { get; set; }
    public bool AllowTestAuthenticators { get; set; }
}

public sealed class RateLimitOptions
{
    public const string SectionName = "RateLimit";
    public int GlobalPermitLimit { get; set; } = 600;
    public int GlobalWindowSeconds { get; set; } = 60;
    public bool LoadTestEnabled { get; set; }
    public bool AllowLoadTestInProduction { get; set; }
    public int LoadTestPermitLimit { get; set; } = 30000;
    public int LoadTestWindowSeconds { get; set; } = 60;
    public string[] LoadTestAllowedNetworks { get; set; } = [];
}

public sealed class PlatformOptions
{
    public const string SectionName = "Platform";
    public string? ConnectionString { get; set; }
    public bool ExposeInvitationTokens { get; set; }
    public bool TrustForwardedHeaders { get; set; }
    public string[] TrustedProxyNetworks { get; set; } = [];
    public string PublicApiBaseUrl { get; set; } = "http://localhost:5152";
}

public sealed class ProviderOptions
{
    public const string SectionName = "Providers";
    public string Mode { get; set; } = "Disabled";
    public PaymobOptions Paymob { get; set; } = new();
    public SesOptions Ses { get; set; } = new();
    public SmsMisrOptions SmsMisr { get; set; } = new();
    public WhatsAppOptions WhatsApp { get; set; } = new();
    public S3Options S3 { get; set; } = new();
    public OpenAiOptions OpenAi { get; set; } = new();
}

public sealed class PaymobOptions
{
    public string BaseUrl { get; set; } = "https://accept.paymob.com";
    // The legacy API key is retained for transaction inquiry/reconciliation.
    public string? ApiKey { get; set; }
    public string? SecretKey { get; set; }
    public int[] PaymentMethodIntegrationIds { get; set; } = [];
    public string? HmacSecret { get; set; }
    public string? PublicKey { get; set; }
    public string? NotificationUrl { get; set; }
    public string? RedirectionUrl { get; set; }
    public bool Sandbox { get; set; } = true;
}

public sealed class SesOptions
{
    public string Region { get; set; } = "me-central-1";
    public string? FromAddress { get; set; }
    public string? FromName { get; set; }
    public string? AccessKeyId { get; set; }
    public string? SecretAccessKey { get; set; }
}

public sealed class SmsMisrOptions
{
    public string BaseUrl { get; set; } = "https://smsmisr.com/api/SMS/";
    public string? Username { get; set; }
    public string? Password { get; set; }
    public string? Sender { get; set; }
    public int Environment { get; set; } = 2;
}

public sealed class WhatsAppOptions
{
    public string BaseUrl { get; set; } = "https://graph.facebook.com/v22.0";
    public string? PhoneNumberId { get; set; }
    public string? AccessToken { get; set; }
    public string? TemplateName { get; set; }
    public string LanguageCode { get; set; } = "en";
}

public sealed class S3Options
{
    public string Region { get; set; } = "me-central-1";
    public string Bucket { get; set; } = string.Empty;
    public string? AccessKeyId { get; set; }
    public string? SecretAccessKey { get; set; }
    public string? ServiceUrl { get; set; }
    public string? PublicServiceUrl { get; set; }
    public bool ForcePathStyle { get; set; }
    public string? CloudFrontDomain { get; set; }
    public string? CloudFrontKeyPairId { get; set; }
    public string? CloudFrontPrivateKeyPem { get; set; }
    public int UploadUrlMinutes { get; set; } = 15;
    public int DownloadUrlMinutes { get; set; } = 10;
}

public sealed class OpenAiOptions
{
    public string BaseUrl { get; set; } = "https://api.openai.com";
    public string? ApiKey { get; set; }
    public string Model { get; set; } = "gpt-5-mini";
    public string? Organization { get; set; }
    public int TimeoutSeconds { get; set; } = 60;
    public decimal InputCostPerMillionUsd { get; set; }
    public decimal OutputCostPerMillionUsd { get; set; }
}

public sealed class FileOptions
{
    public const string SectionName = "Files";
    public long MaxUploadBytes { get; set; } = 50L * 1024 * 1024;
    public string[] AllowedContentTypes { get; set; } =
    [
        "application/pdf",
        "image/jpeg",
        "image/png",
        "image/webp",
        "video/mp4",
        "video/webm",
        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        "text/plain",
        "text/markdown",
        "text/csv"
    ];
}

public sealed class RetentionOptions
{
    public const string SectionName = "Retention";
    public int OrdinaryDataMonthsAfterAcademicYearEnd { get; set; } = 2;
    public int AuditMonths { get; set; } = 24;
    public int AiRawPayloadDays { get; set; } = 30;
    public int SessionCleanupDays { get; set; } = 30;
    public int IdempotencyDays { get; set; } = 7;
    public int JobRetentionDays { get; set; } = 30;
    public bool FinancialDeletionEnabled { get; set; }
}
