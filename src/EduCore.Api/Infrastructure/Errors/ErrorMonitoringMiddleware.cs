using EduCore.Contracts.Common;
using EduCore.Domain.Common;
using EduCore.Api.Infrastructure.Telemetry;

namespace EduCore.Api.Infrastructure.Errors;

/// <summary>
/// DEMO 1 replacement for ApiExceptionMiddleware with metrics for every error class:
/// validation (via filter), domain, provider-tagged domain, unhandled, and client cancel.
/// </summary>
public sealed class ErrorMonitoringMiddleware(RequestDelegate next, ILogger<ErrorMonitoringMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            ErrorMetrics.RecordCancellation();
        }
        catch (DomainException ex) when (!context.Response.HasStarted)
        {
            var status = MapStatus(ex);
            ErrorMetrics.RecordDomain(ex.Code, status);
            logger.LogWarning(ex, "Domain error {ErrorCode} on {Method} {Path}.", ex.Code, context.Request.Method, context.Request.Path);
            await WriteErrorAsync(context, status, ex.Code, ex.Message);
        }
        catch (BadHttpRequestException ex) when (!context.Response.HasStarted)
        {
            ErrorMetrics.RecordHttpError("bad_request", "INVALID_REQUEST", StatusCodes.Status400BadRequest);
            await WriteErrorAsync(context, StatusCodes.Status400BadRequest, "INVALID_REQUEST", ex.Message);
        }
        catch (Exception ex) when (!context.Response.HasStarted)
        {
            ErrorMetrics.RecordUnhandled();
            logger.LogError(ex, "Unhandled exception while processing {Method} {Path}.", context.Request.Method, context.Request.Path);
            await WriteErrorAsync(context, StatusCodes.Status500InternalServerError, "INTERNAL_ERROR",
                "An unexpected error occurred. Use the trace id when contacting support.");
        }
    }

    private static int MapStatus(DomainException exception)
    {
        var code = exception.Code;
        if (code.Contains("NOT_FOUND", StringComparison.Ordinal) || code == "NO_ACTIVE_MEMBERSHIP")
        {
            return StatusCodes.Status404NotFound;
        }

        if (code is "INVALID_CREDENTIALS" or "SESSION_INVALID" or "ACCOUNT_LOCKED")
        {
            return StatusCodes.Status401Unauthorized;
        }

        if (code is "OWNER_REQUIRED" or "FORBIDDEN" or "EXAM_APPROVAL_FORBIDDEN" or "TENANT_MISMATCH" or "CSRF_FAILED")
        {
            return StatusCodes.Status403Forbidden;
        }

        if (code == "PROVIDER_NOT_CONFIGURED")
        {
            return StatusCodes.Status503ServiceUnavailable;
        }

        if (code == "PAYMENT_PROVIDER_TIMEOUT")
        {
            return StatusCodes.Status504GatewayTimeout;
        }

        if (code is "PAYMENT_PROVIDER_ERROR" or "PAYMENT_PROVIDER_STATUS_MISMATCH" or "AI_SERVICE_ERROR")
        {
            return StatusCodes.Status502BadGateway;
        }

        if (code == "PAYMENT_CHECKOUT_EXPIRED")
        {
            return StatusCodes.Status410Gone;
        }

        if (code is "PAYMENT_FULLY_REVERSED" or "RECEIPT_NOT_AVAILABLE")
        {
            return StatusCodes.Status409Conflict;
        }

        if (code is "AI_QUOTA_EXCEEDED" or "SUBSCRIPTION_SUSPENDED")
        {
            return StatusCodes.Status402PaymentRequired;
        }

        if (code.Contains("EXISTS", StringComparison.Ordinal) ||
            code.Contains("ALREADY", StringComparison.Ordinal) ||
            code.Contains("DUPLICATE", StringComparison.Ordinal) ||
            code.Contains("NOT_PENDING", StringComparison.Ordinal) ||
            code is "PAYMENT_ALLOCATION_MISMATCH" or "MEMBERSHIP_EXISTS" or
                "IDEMPOTENCY_IN_PROGRESS" or "IDEMPOTENCY_KEY_REUSED")
        {
            return StatusCodes.Status409Conflict;
        }

        return StatusCodes.Status400BadRequest;
    }

    private static async Task WriteErrorAsync(HttpContext context, int statusCode, string code, string message)
    {
        if (statusCode is StatusCodes.Status401Unauthorized or StatusCodes.Status403Forbidden)
        {
            context.Response.Headers.CacheControl = "no-store";
        }

        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsJsonAsync(
            new ApiError(code, message, System.Diagnostics.Activity.Current?.Id),
            context.RequestAborted);
    }
}
