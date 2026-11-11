using EduCore.Infrastructure.Options;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Npgsql;

namespace EduCore.Infrastructure.Configuration;

/// <summary>
/// Fail-fast production guards for transport and host configuration.
/// Live TLS edge inventory remains a deployment gate; these checks only
/// enforce settings the process can validate locally at startup.
/// </summary>
public static class ProductionSecurityConfiguration
{
    /// <summary>
    /// SslMode values that encrypt the session. Prefer is rejected in
    /// Production because the client may silently fall back to cleartext.
    /// </summary>
    private static readonly HashSet<SslMode> AllowedProductionSslModes =
    [
        SslMode.Require,
        SslMode.VerifyCA,
        SslMode.VerifyFull
    ];

    /// <summary>
    /// Production hardening applies when the host environment is Production
    /// or when either process environment variable names Production. Generic
    /// hosts prefer <c>DOTNET_ENVIRONMENT</c>; web hosts prefer
    /// <c>ASPNETCORE_ENVIRONMENT</c>. Either signal must fail closed.
    /// </summary>
    public static bool RequiresProductionHardening(
        IHostEnvironment environment,
        string? aspNetCoreEnvironment = null,
        string? dotnetEnvironment = null)
    {
        ArgumentNullException.ThrowIfNull(environment);

        if (environment.IsProduction())
        {
            return true;
        }

        aspNetCoreEnvironment ??= Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT");
        dotnetEnvironment ??= Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT");
        return IsProductionName(aspNetCoreEnvironment) || IsProductionName(dotnetEnvironment);
    }

    /// <summary>
    /// Production checks shared by API and worker processes.
    /// Optional environment-name overrides exist for tests; production callers
    /// omit them so process environment variables are read.
    /// </summary>
    public static void ValidateDatabaseForEnvironment(
        IConfiguration configuration,
        IHostEnvironment environment,
        string? aspNetCoreEnvironment = null,
        string? dotnetEnvironment = null)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environment);

        if (!RequiresProductionHardening(environment, aspNetCoreEnvironment, dotnetEnvironment))
        {
            return;
        }

        var connectionString = configuration["Platform:ConnectionString"]
            ?? configuration.GetConnectionString("EduCore")
            ?? throw new InvalidOperationException(
                "Production requires Platform:ConnectionString or ConnectionStrings:EduCore.");

        EnsureDatabaseSsl(connectionString);
    }

    /// <summary>
    /// Production checks for the public HTTP API host only.
    /// </summary>
    public static void ValidateWebHostForEnvironment(
        IConfiguration configuration,
        IHostEnvironment environment,
        string? aspNetCoreEnvironment = null,
        string? dotnetEnvironment = null)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environment);

        if (!RequiresProductionHardening(environment, aspNetCoreEnvironment, dotnetEnvironment))
        {
            return;
        }

        EnsureAllowedHosts(configuration);
        ValidateWebAuthnForEnvironment(configuration, environment, aspNetCoreEnvironment, dotnetEnvironment);
    }

    /// <summary>
    /// Production must not allow WebAuthn bypass or synthetic authenticators.
    /// </summary>
    public static void ValidateWebAuthnForEnvironment(
        IConfiguration configuration,
        IHostEnvironment environment,
        string? aspNetCoreEnvironment = null,
        string? dotnetEnvironment = null)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environment);

        if (!RequiresProductionHardening(environment, aspNetCoreEnvironment, dotnetEnvironment))
        {
            return;
        }

        var webAuthn = configuration.GetSection(WebAuthnOptions.SectionName).Get<WebAuthnOptions>() ?? new WebAuthnOptions();
        if (webAuthn.BypassForDevelopment)
        {
            throw new InvalidOperationException(
                "Production rejects Auth:WebAuthn:BypassForDevelopment. Platform MFA must remain enabled.");
        }

        if (webAuthn.AllowTestAuthenticators)
        {
            throw new InvalidOperationException(
                "Production rejects Auth:WebAuthn:AllowTestAuthenticators.");
        }
    }

    public static void EnsureDatabaseSsl(string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        NpgsqlConnectionStringBuilder builder;
        try
        {
            builder = new NpgsqlConnectionStringBuilder(connectionString);
        }
        catch (ArgumentException exception)
        {
            throw new InvalidOperationException(
                "The PostgreSQL connection string is invalid and cannot be validated for SSL Mode.",
                exception);
        }

        if (!AllowedProductionSslModes.Contains(builder.SslMode))
        {
            throw new InvalidOperationException(
                "Production PostgreSQL connections require SSL Mode=Require, VerifyCA, or VerifyFull " +
                $"(ADR-002). Documented production default is VerifyFull. Current SslMode={builder.SslMode}.");
        }
    }

    public static void EnsureAllowedHosts(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var allowedHosts = configuration["AllowedHosts"];
        if (string.IsNullOrWhiteSpace(allowedHosts) ||
            allowedHosts.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                .Any(host => host == "*"))
        {
            throw new InvalidOperationException(
                "Production requires an explicit AllowedHosts value. Wildcard '*' is not permitted.");
        }
    }

    private static bool IsProductionName(string? name) =>
        string.Equals(name, Environments.Production, StringComparison.OrdinalIgnoreCase);
}
