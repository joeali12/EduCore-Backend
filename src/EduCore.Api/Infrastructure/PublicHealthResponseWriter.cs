using System.Text.Json;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace EduCore.Api.Infrastructure;

/// <summary>
/// Writes anonymous health payloads without migration IDs, table names,
/// exception text, or other readiness diagnostics useful to attackers.
/// Detailed descriptions remain available to in-process callers of
/// <see cref="IHealthCheck.CheckHealthAsync"/>.
/// </summary>
public static class PublicHealthResponseWriter
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static async Task WriteAsync(HttpContext context, HealthReport report)
    {
        context.Response.ContentType = "application/json; charset=utf-8";
        // Keep Healthy at 200 and Unhealthy/Degraded at 503 so orchestrators
        // still get a usable probe signal without diagnostic detail.
        context.Response.StatusCode = report.Status == HealthStatus.Healthy
            ? StatusCodes.Status200OK
            : StatusCodes.Status503ServiceUnavailable;

        await context.Response.WriteAsync(
            JsonSerializer.Serialize(new PublicHealthBody(report.Status.ToString()), JsonOptions),
            context.RequestAborted);
    }

    public sealed record PublicHealthBody(string Status);
}
