using EduCore.Application.Abstractions;
using EduCore.Application.Abstractions.Services;
using EduCore.Infrastructure.Options;
using EduCore.Infrastructure.Persistence;
using Microsoft.Extensions.Options;
using Microsoft.EntityFrameworkCore;

namespace EduCore.Api.Infrastructure;

public sealed class SessionMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(
        HttpContext context,
        IAuthService authService,
        ITenantContextAccessor tenantContext,
        EduCoreDbContext db,
        IOptions<AuthOptions> authOptions)
    {
        if (HttpMethods.IsOptions(context.Request.Method))
        {
            await next(context);
            return;
        }

        var endpoint = context.GetEndpoint();
        if (endpoint?.Metadata.GetMetadata<PublicEndpointAttribute>() is not null)
        {
            await next(context);
            return;
        }

        if (!context.Request.Path.StartsWithSegments("/api"))
        {
            await next(context);
            return;
        }

        var token = context.GetSessionToken(authOptions.Value);
        if (string.IsNullOrWhiteSpace(token))
        {
            await ApiSecurity.Unauthorized().ExecuteAsync(context);
            return;
        }

        var session = await authService.ResolveSessionAsync(token, context.RequestAborted);
        if (session is null)
        {
            context.ClearAuthCookies();
            await ApiSecurity.Unauthorized("The session has expired or is no longer valid.").ExecuteAsync(context);
            return;
        }

        context.Items[ApiSecurity.SessionItemKey] = session;
        context.Response.Headers.CacheControl = "no-store";

        if (IsUnsafe(context.Request.Method) && !context.ValidateCsrf())
        {
            await ApiSecurity.CsrfFailed().ExecuteAsync(context);
            return;
        }

        await db.Database.OpenConnectionAsync(context.RequestAborted);
        try
        {
            await SetDatabaseContextAsync(db, tenantContext, context.RequestAborted);
            await next(context);
        }
        finally
        {
            try
            {
                await ClearDatabaseContextAsync(db, CancellationToken.None);
            }
            catch
            {
                // Connection disposal still returns the connector to Npgsql's
                // reset path if the explicit cleanup cannot complete.
            }

            await db.Database.CloseConnectionAsync();
        }
    }

    private static bool IsUnsafe(string method) =>
        HttpMethods.IsPost(method) || HttpMethods.IsPut(method) ||
        HttpMethods.IsPatch(method) || HttpMethods.IsDelete(method);

    private static async Task SetDatabaseContextAsync(
        EduCoreDbContext db,
        ITenantContextAccessor tenantContext,
        CancellationToken cancellationToken)
    {
        await db.Database.ExecuteSqlRawAsync(
            "SELECT set_config('app.current_tenant_id', {0}, false)",
            [tenantContext.TenantId?.ToString() ?? string.Empty],
            cancellationToken);
        await db.Database.ExecuteSqlRawAsync(
            "SELECT set_config('app.current_user_id', {0}, false)",
            [tenantContext.UserId?.ToString() ?? string.Empty],
            cancellationToken);
        await db.Database.ExecuteSqlRawAsync(
            "SELECT set_config('app.is_platform_operator', {0}, false)",
            [tenantContext.IsPlatformOperator ? "true" : "false"],
            cancellationToken);
    }

    private static Task<int> ClearDatabaseContextAsync(EduCoreDbContext db, CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlRawAsync("""
            SELECT set_config('app.current_tenant_id', '', false),
                   set_config('app.current_user_id', '', false),
                   set_config('app.is_platform_operator', 'false', false),
                   set_config('app.worker', 'false', false);
            """, cancellationToken);
}
