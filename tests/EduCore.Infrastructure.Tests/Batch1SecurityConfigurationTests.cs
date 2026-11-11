using System.Reflection;
using System.Text;
using System.Text.Json;
using EduCore.Api.Infrastructure;
using EduCore.Application.Abstractions.Services;
using EduCore.Contracts.Auth;
using EduCore.Infrastructure.Configuration;
using EduCore.Infrastructure.Options;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace EduCore.Infrastructure.Tests;

public sealed class Batch1SecurityConfigurationTests
{
    [Theory]
    [InlineData("Host=db;Username=u;Password=p;Database=educore;SSL Mode=Disable")]
    [InlineData("Host=db;Username=u;Password=p;Database=educore;SSL Mode=Allow")]
    [InlineData("Host=db;Username=u;Password=p;Database=educore;SSL Mode=Prefer")]
    [InlineData("Host=db;Username=u;Password=p;Database=educore")]
    public void Production_database_ssl_rejects_non_encrypting_modes(string connectionString)
    {
        var exception = Assert.Throws<InvalidOperationException>(
            () => ProductionSecurityConfiguration.EnsureDatabaseSsl(connectionString));
        Assert.Contains("SSL Mode=Require, VerifyCA, or VerifyFull", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Host=db;Username=u;Password=p;Database=educore;SSL Mode=Require")]
    [InlineData("Host=db;Username=u;Password=p;Database=educore;SSL Mode=VerifyCA")]
    [InlineData("Host=db;Username=u;Password=p;Database=educore;SSL Mode=VerifyFull")]
    public void Production_database_ssl_accepts_encrypting_modes(string connectionString)
    {
        ProductionSecurityConfiguration.EnsureDatabaseSsl(connectionString);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("*")]
    [InlineData("api.educore.example;*")]
    public void Production_allowed_hosts_rejects_missing_or_wildcard(string? allowedHosts)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["AllowedHosts"] = allowedHosts
            })
            .Build();

        var exception = Assert.Throws<InvalidOperationException>(
            () => ProductionSecurityConfiguration.EnsureAllowedHosts(configuration));
        Assert.Contains("AllowedHosts", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Production_webauthn_rejects_bypass_and_test_authenticators(bool bypass, bool allowTest)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [$"{WebAuthnOptions.SectionName}:{nameof(WebAuthnOptions.BypassForDevelopment)}"] = bypass.ToString(),
                [$"{WebAuthnOptions.SectionName}:{nameof(WebAuthnOptions.AllowTestAuthenticators)}"] = allowTest.ToString()
            })
            .Build();

        Assert.Throws<InvalidOperationException>(() =>
            ProductionSecurityConfiguration.ValidateWebAuthnForEnvironment(
                configuration,
                new StubHostEnvironment(Environments.Production),
                aspNetCoreEnvironment: Environments.Production,
                dotnetEnvironment: Environments.Production));
    }

    [Fact]
    public void Production_allowed_hosts_accepts_explicit_host_list()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["AllowedHosts"] = "api.educore.example;localhost"
            })
            .Build();

        ProductionSecurityConfiguration.EnsureAllowedHosts(configuration);
    }

    [Fact]
    public async Task Public_ready_response_omits_diagnostic_detail()
    {
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();

        var report = new HealthReport(
            new Dictionary<string, HealthReportEntry>
            {
                ["database"] = new HealthReportEntry(
                    HealthStatus.Unhealthy,
                    "PostgreSQL is missing EF migration ID(s): 20261027172703_InitialCreate.",
                    TimeSpan.FromMilliseconds(12),
                    exception: null,
                    data: null)
            },
            totalDuration: TimeSpan.FromMilliseconds(12));

        await PublicHealthResponseWriter.WriteAsync(context, report);

        context.Response.Body.Position = 0;
        var body = await new StreamReader(context.Response.Body, Encoding.UTF8).ReadToEndAsync();
        using var document = JsonDocument.Parse(body);

        Assert.Equal(StatusCodes.Status503ServiceUnavailable, context.Response.StatusCode);
        Assert.Equal("Unhealthy", document.RootElement.GetProperty("status").GetString());
        Assert.False(document.RootElement.TryGetProperty("entries", out _));
        Assert.False(document.RootElement.TryGetProperty("description", out _));
        Assert.DoesNotContain("Migration", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("20261027172703", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Public_ready_response_reports_healthy_status_only()
    {
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();

        var report = new HealthReport(
            new Dictionary<string, HealthReportEntry>
            {
                ["database"] = new HealthReportEntry(
                    HealthStatus.Healthy,
                    "PostgreSQL is reachable with 9 applied migration ID(s) and forced RLS on all tenant_id tables.",
                    TimeSpan.FromMilliseconds(5),
                    exception: null,
                    data: null)
            },
            totalDuration: TimeSpan.FromMilliseconds(5));

        await PublicHealthResponseWriter.WriteAsync(context, report);

        context.Response.Body.Position = 0;
        var body = await new StreamReader(context.Response.Body, Encoding.UTF8).ReadToEndAsync();
        using var document = JsonDocument.Parse(body);

        Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
        Assert.Equal("Healthy", document.RootElement.GetProperty("status").GetString());
        Assert.DoesNotContain("migration", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("RLS", body, StringComparison.Ordinal);
        Assert.Single(document.RootElement.EnumerateObject());
    }

    [Fact]
    public void Public_auth_contracts_do_not_expose_session_token()
    {
        Assert.Null(typeof(LoginHttpResponse).Assembly.GetType("EduCore.Contracts.Auth.LoginResponse"));
        Assert.Null(typeof(LoginHttpResponse).GetProperty(
            "SessionToken",
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.IgnoreCase));

        var httpProperties = typeof(LoginHttpResponse)
            .GetProperties(BindingFlags.Instance | BindingFlags.Public)
            .Select(property => property.Name)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();
        Assert.Equal(
            ["ExpiresAt", "MfaRequired", "MfaToken", "Session", "WebAuthnRegistrationRequired"],
            httpProperties);

        var serverProperties = typeof(AuthenticatedSession)
            .GetProperties(BindingFlags.Instance | BindingFlags.Public)
            .Select(property => property.Name)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();
        Assert.Equal(["ExpiresAt", "Session", "SessionToken"], serverProperties);
        Assert.Equal("EduCore.Application", typeof(AuthenticatedSession).Assembly.GetName().Name);
    }

    [Fact]
    public void Production_hardening_follows_host_environment_name()
    {
        Assert.True(ProductionSecurityConfiguration.RequiresProductionHardening(
            new StubHostEnvironment(Environments.Production),
            aspNetCoreEnvironment: Environments.Development,
            dotnetEnvironment: Environments.Development));
        Assert.False(ProductionSecurityConfiguration.RequiresProductionHardening(
            new StubHostEnvironment(Environments.Development),
            aspNetCoreEnvironment: Environments.Development,
            dotnetEnvironment: Environments.Development));
    }

    [Fact]
    public void Production_hardening_fails_closed_when_only_aspnetcore_environment_is_production()
    {
        // Worker hosts may keep IHostEnvironment as Development when only
        // ASPNETCORE_ENVIRONMENT is set to Production (common .env template).
        Assert.True(ProductionSecurityConfiguration.RequiresProductionHardening(
            new StubHostEnvironment(Environments.Development),
            aspNetCoreEnvironment: Environments.Production,
            dotnetEnvironment: null));
    }

    [Fact]
    public void Production_hardening_fails_closed_when_only_dotnet_environment_is_production()
    {
        Assert.True(ProductionSecurityConfiguration.RequiresProductionHardening(
            new StubHostEnvironment(Environments.Development),
            aspNetCoreEnvironment: null,
            dotnetEnvironment: Environments.Production));
    }

    [Fact]
    public void Worker_style_startup_enforces_ssl_when_aspnetcore_environment_is_production()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Platform:ConnectionString"] =
                    "Host=db;Username=u;Password=p;Database=educore;SSL Mode=Prefer"
            })
            .Build();

        var exception = Assert.Throws<InvalidOperationException>(() =>
            ProductionSecurityConfiguration.ValidateDatabaseForEnvironment(
                configuration,
                new StubHostEnvironment(Environments.Development),
                aspNetCoreEnvironment: Environments.Production,
                dotnetEnvironment: null));

        Assert.Contains("SSL Mode=Require, VerifyCA, or VerifyFull", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Production_env_example_documents_verify_full_as_default()
    {
        var envExample = File.ReadAllText(Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory, "..", "..", "..", "..", "..", ".env.example")));
        Assert.Contains("SSL Mode=VerifyFull", envExample, StringComparison.Ordinal);
        Assert.DoesNotContain(
            "Platform__ConnectionString=Host=<database-host>;Port=5432;Database=educore;Username=educore_app;Password=<runtime-password>;SSL Mode=Require",
            envExample,
            StringComparison.Ordinal);
    }

    [Fact]
    public void Production_accepts_verify_full_as_documented_default()
    {
        ProductionSecurityConfiguration.EnsureDatabaseSsl(
            "Host=db;Username=u;Password=p;Database=educore;SSL Mode=VerifyFull");
    }

    [Fact]
    public void Development_host_skips_ssl_guard_when_both_environment_signals_are_development()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Platform:ConnectionString"] =
                    "Host=db;Username=u;Password=p;Database=educore;SSL Mode=Prefer"
            })
            .Build();

        ProductionSecurityConfiguration.ValidateDatabaseForEnvironment(
            configuration,
            new StubHostEnvironment(Environments.Development),
            aspNetCoreEnvironment: Environments.Development,
            dotnetEnvironment: Environments.Development);
    }

    private sealed class StubHostEnvironment(string environmentName) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = environmentName;
        public string ApplicationName { get; set; } = "EduCore.Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
