using System.Threading.RateLimiting;
using EduCore.Api.Features.Academic.Routes;
using EduCore.Api.Features.Auth.Routes;
using EduCore.Api.Features.Exams.Routes;
using EduCore.Api.Features.Finance.Routes;
using EduCore.Api.Features.Learning.Routes;
using EduCore.Api.Features.Platform.Routes;
using EduCore.Api.Features.Subscriptions.Routes;
using EduCore.Api.Infrastructure;
using EduCore.Api.Infrastructure.Errors;
using EduCore.Api.Infrastructure.Telemetry;
using EduCore.Contracts.Common;
using EduCore.Infrastructure;
using EduCore.Infrastructure.Configuration;
using EduCore.Infrastructure.Options;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(kestrel => kestrel.Limits.MaxRequestBodySize = 50L * 1024 * 1024);

ProductionSecurityConfiguration.ValidateDatabaseForEnvironment(builder.Configuration, builder.Environment);
ProductionSecurityConfiguration.ValidateWebHostForEnvironment(builder.Configuration, builder.Environment);

builder.Services.AddEduCoreInfrastructure(builder.Configuration);
builder.Services.AddEduCoreApiFeatures();
builder.Services.AddOpenApi("v1");
builder.Services.AddHealthChecks()
    .AddCheck<DatabaseHealthCheck>("database", tags: ["ready"]);

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
    options.SerializerOptions.DictionaryKeyPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
});

var allowedOrigins = BuildAllowedOrigins(builder.Configuration, builder.Environment);
if (allowedOrigins.Length > 0)
{
    builder.Services.AddCors(options =>
        options.AddPolicy("web", policy => policy
            .WithOrigins(allowedOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials()));
}

var trustForwardedHeaders = builder.Configuration.GetValue<bool>($"{PlatformOptions.SectionName}:TrustForwardedHeaders");
if (trustForwardedHeaders)
{
    var trustedProxyNetworks = builder.Configuration
        .GetSection($"{PlatformOptions.SectionName}:TrustedProxyNetworks")
        .Get<string[]>() ?? [];
    if (trustedProxyNetworks.Length == 0)
    {
        throw new InvalidOperationException(
            "Platform:TrustForwardedHeaders is enabled but Platform:TrustedProxyNetworks is empty. " +
            "Configure the exact load-balancer proxy CIDRs before trusting forwarded headers.");
    }

    builder.Services.Configure<ForwardedHeadersOptions>(options =>
    {
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        options.KnownProxies.Clear();
        options.KnownIPNetworks.Clear();
        foreach (var network in trustedProxyNetworks)
        {
            if (!System.Net.IPNetwork.TryParse(network, out var parsedNetwork))
            {
                throw new InvalidOperationException(
                    $"Platform:TrustedProxyNetworks contains an invalid CIDR value: '{network}'.");
            }

            options.KnownIPNetworks.Add(parsedNetwork);
        }
    });
}

var rateLimitOptions = builder.Configuration
    .GetSection(RateLimitOptions.SectionName)
    .Get<RateLimitOptions>() ?? new RateLimitOptions();
var authRateLimitOptions = builder.Configuration
    .GetSection(AuthOptions.SectionName)
    .Get<AuthOptions>() ?? new AuthOptions();

if (authRateLimitOptions.LoginPerIpPerMinute < 1 ||
    authRateLimitOptions.LoginPerAccountPerMinute < 1 ||
    authRateLimitOptions.ResetPerHour < 1 ||
    authRateLimitOptions.ResetPerAccountPerHour < 1 ||
    authRateLimitOptions.InvitationsPerTenantPerHour < 1)
{
    throw new InvalidOperationException("Auth login, reset, and invitation rate limits must be positive.");
}

if (rateLimitOptions.GlobalPermitLimit < 1 ||
    rateLimitOptions.GlobalWindowSeconds < 1 ||
    rateLimitOptions.LoadTestPermitLimit < 1 ||
    rateLimitOptions.LoadTestWindowSeconds < 1)
{
    throw new InvalidOperationException("RateLimit limits and windows must be positive.");
}

var loadTestNetworks = new List<System.Net.IPNetwork>();
if (rateLimitOptions.LoadTestEnabled)
{
    if (builder.Environment.IsProduction() && !rateLimitOptions.AllowLoadTestInProduction)
    {
        throw new InvalidOperationException(
            "RateLimit:LoadTest:Enabled is not allowed in Production without " +
            "RateLimit:AllowLoadTestInProduction=true.");
    }

    if (rateLimitOptions.LoadTestAllowedNetworks.Length == 0)
    {
        throw new InvalidOperationException(
            "RateLimit:LoadTest:Enabled requires at least one exact IP or CIDR in " +
            "RateLimit:LoadTestAllowedNetworks.");
    }

    foreach (var network in rateLimitOptions.LoadTestAllowedNetworks)
    {
        if (!System.Net.IPNetwork.TryParse(network, out var parsedNetwork))
        {
            throw new InvalidOperationException(
                $"RateLimit:LoadTestAllowedNetworks contains an invalid CIDR value: '{network}'.");
        }

        loadTestNetworks.Add(parsedNetwork);
    }
}

bool IsLoadTestClient(HttpContext context)
{
    if (!rateLimitOptions.LoadTestEnabled || context.Connection.RemoteIpAddress is not { } address)
    {
        return false;
    }

    if (address.IsIPv4MappedToIPv6)
    {
        address = address.MapToIPv4();
    }

    return loadTestNetworks.Any(network => network.Contains(address));
}

RateLimitPartition<string> LimitPartition(
    HttpContext context,
    string name,
    int permitLimit,
    TimeSpan window)
{
    var loadTest = IsLoadTestClient(context);
    var partitionName = loadTest ? $"loadtest:{name}" : name;
    return RateLimitPartition.GetFixedWindowLimiter(
        $"{partitionName}:{ClientKey(context)}",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = loadTest ? rateLimitOptions.LoadTestPermitLimit : permitLimit,
            Window = loadTest ? TimeSpan.FromSeconds(rateLimitOptions.LoadTestWindowSeconds) : window,
            QueueLimit = 0,
            AutoReplenishment = true
        });
}

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, cancellationToken) =>
    {
        context.HttpContext.Response.ContentType = "application/json";
        await context.HttpContext.Response.WriteAsJsonAsync(
            new ApiError("RATE_LIMITED", "Too many requests. Try again later.", System.Diagnostics.Activity.Current?.Id),
            cancellationToken);
    };

    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
        LimitPartition(context, "ip", rateLimitOptions.GlobalPermitLimit,
            TimeSpan.FromSeconds(rateLimitOptions.GlobalWindowSeconds)));

    options.AddPolicy("login", context =>
        LimitPartition(context, "login", authRateLimitOptions.LoginPerIpPerMinute, TimeSpan.FromMinutes(1)));

    options.AddPolicy("password-reset", context =>
        LimitPartition(context, "reset", authRateLimitOptions.ResetPerHour, TimeSpan.FromHours(1)));

    options.AddPolicy("webhook", context =>
        LimitPartition(context, "webhook", 300, TimeSpan.FromMinutes(1)));

    options.AddPolicy("public-print", context =>
        LimitPartition(context, "print", 60, TimeSpan.FromMinutes(1)));
});

var otlpEndpoint = builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"];
builder.Services.AddOpenTelemetry()
    .WithMetrics(metrics =>
    {
        metrics.AddMeter(ErrorMetrics.MeterName);
        if (!string.IsNullOrWhiteSpace(otlpEndpoint))
        {
            metrics.AddOtlpExporter();
        }
    })
    .WithTracing(tracing =>
    {
        tracing.AddAspNetCoreInstrumentation().AddHttpClientInstrumentation();
        if (!string.IsNullOrWhiteSpace(otlpEndpoint))
        {
            tracing.AddOtlpExporter();
        }
    });

var app = builder.Build();

if (trustForwardedHeaders)
{
    app.UseForwardedHeaders();
}

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseMiddleware<ErrorMonitoringMiddleware>();

app.UseRouting();

if (allowedOrigins.Length > 0)
{
    app.UseCors("web");
}

app.UseRateLimiter();
app.UseMiddleware<SessionMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi("/openapi/{documentName}.json").AllowAnonymous();
}

app.MapHealthChecks("/health/live", new HealthCheckOptions
{
    Predicate = _ => false,
    ResponseWriter = PublicHealthResponseWriter.WriteAsync
}).AllowAnonymous();
app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("ready"),
    ResponseWriter = PublicHealthResponseWriter.WriteAsync
}).AllowAnonymous();

app.MapAuthRoutes();
app.MapPlatformRoutes();
app.MapAcademicRoutes();
app.MapExamRoutes();
app.MapFinanceRoutes();
app.MapSubscriptionRoutes();
app.MapReportingRoutes();
app.MapLearningRoutes();

app.Run();

static string ClientKey(HttpContext context) =>
    context.Connection.RemoteIpAddress?.ToString() ?? "unknown";

static string[] BuildAllowedOrigins(IConfiguration configuration, IHostEnvironment environment)
{
    var configured = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
    if (!environment.IsDevelopment())
    {
        if (configured.Length > 0)
        {
            return configured.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        }

        var prodPublicWeb = configuration[$"{AuthOptions.SectionName}:PublicWebBaseUrl"];
        if (Uri.TryCreate(prodPublicWeb, UriKind.Absolute, out var prodUri) &&
            prodUri.Scheme == Uri.UriSchemeHttps)
        {
            return [prodUri.GetLeftPart(UriPartial.Authority)];
        }

        return [];
    }

    string[] desktop =
    [
        "https://tauri.localhost",
        "http://tauri.localhost",
        "tauri://localhost",
        "https://asset.localhost",
        "http://asset.localhost",
        "https://volt-iq-drab.vercel.app",
        "http://localhost:5173",
        "http://127.0.0.1:5173",
    ];
    if (configured.Length > 0)
    {
        return configured.Concat(desktop).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }

    var publicWeb = configuration[$"{AuthOptions.SectionName}:PublicWebBaseUrl"];
    if (Uri.TryCreate(publicWeb, UriKind.Absolute, out var uri) &&
        (uri.Scheme == Uri.UriSchemeHttps || uri.Host is "localhost" or "127.0.0.1"))
    {
        return desktop.Append(uri.GetLeftPart(UriPartial.Authority)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }

    return desktop;
}
