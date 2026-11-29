using System.Security.Cryptography;
using System.Text;
using EduCore.Application.Abstractions;
using EduCore.Contracts.Common;
using EduCore.Infrastructure.Options;
using Microsoft.Extensions.Options;

namespace EduCore.Api.Infrastructure;

[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class)]
public sealed class PublicEndpointAttribute : Attribute;

public static class ApiSecurity
{
    public const string CsrfHeaderName = "X-CSRF-Token";
    public const string SessionItemKey = "educore.session";
    public const string CsrfCookieName = "educore.csrf";
    public const string ProductionCsrfCookieName = "__Host-educore.csrf";

    public static AuthOptions AuthOptions(this HttpContext context) =>
        context.RequestServices.GetRequiredService<IOptions<AuthOptions>>().Value;

    public static bool IsProduction(this HttpContext context) =>
        context.RequestServices.GetRequiredService<IHostEnvironment>().IsProduction();

    public static string SessionCookieName(this HttpContext context, AuthOptions options) =>
        context.IsProduction() ? options.ProductionCookieName : options.CookieName;

    public static string CsrfCookieNameFor(this HttpContext context) =>
        context.IsProduction() ? ProductionCsrfCookieName : CsrfCookieName;

    public static string? GetSessionToken(this HttpContext context, AuthOptions options) =>
        context.Request.Cookies[context.SessionCookieName(options)];

    /// <summary>DEMO 1 hybrid: Bearer access token from Authorization header (API clients).</summary>
    public static string? GetBearerAccessToken(this HttpContext context)
    {
        var header = context.Request.Headers.Authorization.ToString();
        if (string.IsNullOrWhiteSpace(header) ||
            !header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var token = header["Bearer ".Length..].Trim();
        return string.IsNullOrWhiteSpace(token) ? null : token;
    }

    public static void SetSessionCookie(this HttpContext context, string token, DateTimeOffset expiresAt, AuthOptions options)
    {
        context.Response.Cookies.Append(context.SessionCookieName(options), token, new CookieOptions
        {
            HttpOnly = true,
            Secure = context.IsProduction() || context.Request.IsHttps,
            SameSite = ParseSameSite(options.CookieSameSite),
            Path = "/",
            Expires = expiresAt,
            IsEssential = true
        });
    }

    public static void IssueCsrfCookie(this HttpContext context)
    {
        var existing = context.Request.Cookies[context.CsrfCookieNameFor()];
        if (!string.IsNullOrWhiteSpace(existing) && existing.Length <= 200)
        {
            return;
        }

        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
        context.Response.Cookies.Append(context.CsrfCookieNameFor(), token, new CookieOptions
        {
            HttpOnly = false,
            Secure = context.IsProduction() || context.Request.IsHttps,
            SameSite = ParseSameSite(context.AuthOptions().CookieSameSite),
            Path = "/",
            IsEssential = true
        });
    }

    public static bool ValidateCsrf(this HttpContext context)
    {
        var cookie = context.Request.Cookies[context.CsrfCookieNameFor()];
        var header = context.Request.Headers[CsrfHeaderName].ToString();
        if (string.IsNullOrWhiteSpace(cookie) || string.IsNullOrWhiteSpace(header))
        {
            return false;
        }

        var cookieBytes = Encoding.UTF8.GetBytes(cookie);
        var headerBytes = Encoding.UTF8.GetBytes(header);
        return cookieBytes.Length == headerBytes.Length &&
               CryptographicOperations.FixedTimeEquals(cookieBytes, headerBytes);
    }

    public static void ClearAuthCookies(this HttpContext context)
    {
        var options = context.AuthOptions();
        context.Response.Cookies.Delete(context.SessionCookieName(options), CookieDeleteOptions(context));
        context.Response.Cookies.Delete(context.CsrfCookieNameFor(), CookieDeleteOptions(context));
    }

    private static CookieOptions CookieDeleteOptions(HttpContext context) => new()
    {
        Secure = context.IsProduction() || context.Request.IsHttps,
        SameSite = ParseSameSite(context.AuthOptions().CookieSameSite),
        Path = "/"
    };

    private static SameSiteMode ParseSameSite(string? value) =>
        Enum.TryParse<SameSiteMode>(value, true, out var parsed) ? parsed : SameSiteMode.Lax;

    public static IResult Unauthorized(string message = "Authentication is required.") =>
        Results.Json(new ApiError("UNAUTHENTICATED", message, ActivityId()), statusCode: StatusCodes.Status401Unauthorized);

    public static IResult Forbidden(string message = "You do not have permission to perform that operation.") =>
        Results.Json(new ApiError("FORBIDDEN", message, ActivityId()), statusCode: StatusCodes.Status403Forbidden);

    public static IResult CsrfFailed() =>
        Results.Json(new ApiError("CSRF_FAILED", "The CSRF token is missing or invalid.", ActivityId()),
            statusCode: StatusCodes.Status403Forbidden);

    private static string? ActivityId() =>
        System.Diagnostics.Activity.Current?.Id;

    public static RouteHandlerBuilder RequirePermission(this RouteHandlerBuilder builder, string permission) =>
        builder.AddEndpointFilter(new PermissionFilter(permission));

    /// <summary>
    /// Requires any one of the listed permissions (OR). Used when the service ACL
    /// accepts multiple permission names for the same HTTP verb.
    /// </summary>
    public static RouteHandlerBuilder RequireAnyPermission(
        this RouteHandlerBuilder builder,
        params string[] permissions) =>
        builder.AddEndpointFilter(new AnyPermissionFilter(permissions));

    public static RouteHandlerBuilder RequirePlatformOperator(this RouteHandlerBuilder builder) =>
        builder.AddEndpointFilter(new PlatformOperatorFilter());

    public static RouteHandlerBuilder AllowPublic(this RouteHandlerBuilder builder) =>
        builder.WithMetadata(new PublicEndpointAttribute());
}

public sealed class PermissionFilter(string permission) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var principal = context.HttpContext.RequestServices.GetRequiredService<ICurrentPrincipal>();
        if (principal.TenantId is null)
        {
            return ApiSecurity.Forbidden("An active tenant is required for this operation.");
        }

        if (!principal.HasPermission(permission))
        {
            return ApiSecurity.Forbidden();
        }

        return await next(context);
    }
}

public sealed class AnyPermissionFilter(IReadOnlyList<string> permissions) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var principal = context.HttpContext.RequestServices.GetRequiredService<ICurrentPrincipal>();
        if (principal.TenantId is null)
        {
            return ApiSecurity.Forbidden("An active tenant is required for this operation.");
        }

        if (permissions.Count == 0 || !permissions.Any(principal.HasPermission))
        {
            return ApiSecurity.Forbidden();
        }

        return await next(context);
    }
}

public sealed class PlatformOperatorFilter : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var principal = context.HttpContext.RequestServices.GetRequiredService<ICurrentPrincipal>();
        if (!principal.IsPlatformOperator)
        {
            return ApiSecurity.Forbidden("A platform operator identity is required for this operation.");
        }

        return await next(context);
    }
}
