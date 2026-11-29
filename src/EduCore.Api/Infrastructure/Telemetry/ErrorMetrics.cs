using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace EduCore.Api.Infrastructure.Telemetry;

/// <summary>DEMO 1: centralized counters for HTTP, validation, domain, provider, and worker failures.</summary>
public static class ErrorMetrics
{
    public const string MeterName = "EduCore.Errors";

    private static readonly Meter Meter = new(MeterName, "1.0.0");
    private static readonly Counter<long> HttpErrors = Meter.CreateCounter<long>("http.errors");
    private static readonly Counter<long> ValidationErrors = Meter.CreateCounter<long>("http.validation_errors");
    private static readonly Counter<long> DomainErrors = Meter.CreateCounter<long>("http.domain_errors");
    private static readonly Counter<long> ProviderErrors = Meter.CreateCounter<long>("provider.errors");
    private static readonly Counter<long> JobFailures = Meter.CreateCounter<long>("jobs.failed");
    private static readonly Counter<long> Cancellations = Meter.CreateCounter<long>("http.client_cancellations");

    public static void RecordHttpError(string category, string? code, int statusCode)
    {
        HttpErrors.Add(1,
            new KeyValuePair<string, object?>("error.category", category),
            new KeyValuePair<string, object?>("error.code", code ?? "UNKNOWN"),
            new KeyValuePair<string, object?>("http.status_code", statusCode));

        Activity.Current?.SetTag("error.category", category);
        if (!string.IsNullOrWhiteSpace(code))
        {
            Activity.Current?.SetTag("error.code", code);
        }
    }

    public static void RecordValidation()
    {
        ValidationErrors.Add(1);
        RecordHttpError("validation", "VALIDATION_ERROR", StatusCodes.Status400BadRequest);
    }

    public static void RecordDomain(string code, int statusCode)
    {
        DomainErrors.Add(1,
            new KeyValuePair<string, object?>("error.code", code));
        RecordHttpError("domain", code, statusCode);
        if (code.Contains("PROVIDER", StringComparison.OrdinalIgnoreCase) ||
            code.Contains("AI_SERVICE", StringComparison.OrdinalIgnoreCase) ||
            code.Contains("PAYMENT_PROVIDER", StringComparison.OrdinalIgnoreCase))
        {
            ProviderErrors.Add(1, new KeyValuePair<string, object?>("error.code", code));
        }
    }

    public static void RecordUnhandled()
    {
        RecordHttpError("unhandled", "INTERNAL_ERROR", StatusCodes.Status500InternalServerError);
    }

    public static void RecordCancellation() => Cancellations.Add(1);

    public static void RecordJobFailure(string jobType) =>
        JobFailures.Add(1, new KeyValuePair<string, object?>("job.type", jobType));
}
