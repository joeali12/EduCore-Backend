using EduCore.Application.Abstractions;
using EduCore.Application.Abstractions.Services;
using EduCore.Contracts.Auth;
using EduCore.Domain.Common;
using EduCore.Infrastructure.Options;
using EduCore.Infrastructure.Persistence;
using EduCore.Infrastructure.Services;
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
        OwnerActAsService actAs,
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

        var bearer = context.GetBearerAccessToken();
        var cookieToken = context.GetSessionToken(authOptions.Value);
        Contracts.Auth.SessionResponse? session;

        if (!string.IsNullOrWhiteSpace(bearer))
        {
            session = await authService.ResolveBearerAsync(bearer, context.RequestAborted);
            if (session is null)
            {
                await ApiSecurity.Unauthorized("The access token has expired or is no longer valid.").ExecuteAsync(context);
                return;
            }

            // Bearer API clients are not browser cookie sessions; CSRF does not apply.
            context.Items[ApiSecurity.SessionItemKey] = session;
            context.Items["educore.auth_mode"] = "bearer";
            context.Response.Headers.CacheControl = "no-store";
        }
        else if (!string.IsNullOrWhiteSpace(cookieToken))
        {
            session = await authService.ResolveSessionAsync(cookieToken, context.RequestAborted);
            if (session is null)
            {
                context.ClearAuthCookies();
                await ApiSecurity.Unauthorized("The session has expired or is no longer valid.").ExecuteAsync(context);
                return;
            }

            context.Items[ApiSecurity.SessionItemKey] = session;
            context.Items["educore.auth_mode"] = "cookie";
            context.Response.Headers.CacheControl = "no-store";

            if (IsUnsafe(context.Request.Method) && !context.ValidateCsrf())
            {
                await ApiSecurity.CsrfFailed().ExecuteAsync(context);
                return;
            }
        }
        else
        {
            await ApiSecurity.Unauthorized().ExecuteAsync(context);
            return;
        }

        await db.Database.OpenConnectionAsync(context.RequestAborted);
        try
        {
            await SetDatabaseContextAsync(db, tenantContext, context.RequestAborted);
            var updatedSession = await TryApplyActAsAsync(context, session, actAs, context.RequestAborted);
            if (!ReferenceEquals(updatedSession, session))
            {
                session = updatedSession;
                context.Items[ApiSecurity.SessionItemKey] = session;
                await SetDatabaseContextAsync(db, tenantContext, context.RequestAborted);
            }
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

    private static async Task<SessionResponse> TryApplyActAsAsync(
        HttpContext context,
        SessionResponse session,
        OwnerActAsService actAs,
        CancellationToken cancellationToken)
    {
        if (!context.Request.Headers.TryGetValue(OwnerActAsService.HeaderName, out var raw) ||
            string.IsNullOrWhiteSpace(raw))
        {
            return session;
        }

        if (!Guid.TryParse(raw.ToString(), out var teacherUserId))
        {
            throw new DomainException("INVALID_ACT_AS", "X-EduCore-Act-As must be a teacher user id.");
        }

        return await actAs.ApplyAsync(session, teacherUserId, cancellationToken);
    }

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
