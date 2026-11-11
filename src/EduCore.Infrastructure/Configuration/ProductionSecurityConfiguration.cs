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
    /// Production checks shared by API and worker processes.
    /// </summary>
    public static void ValidateDatabaseForEnvironment(IConfiguration configuration, IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environment);

        if (!environment.IsProduction())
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
    public static void ValidateWebHostForEnvironment(IConfiguration configuration, IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environment);

        if (!environment.IsProduction())
        {
            return;
        }

        EnsureAllowedHosts(configuration);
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
                $"(ADR-002). Current SslMode={builder.SslMode}.");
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
}
