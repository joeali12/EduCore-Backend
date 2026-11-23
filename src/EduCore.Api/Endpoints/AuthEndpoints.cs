using EduCore.Api.Infrastructure;
using EduCore.Application.Abstractions;
using EduCore.Application.Abstractions.Services;
using EduCore.Contracts.Auth;
using EduCore.Contracts.Common;
using EduCore.Infrastructure.Authentication;
using EduCore.Infrastructure.Options;
using Microsoft.Extensions.Options;

namespace EduCore.Api.Endpoints;

public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/auth").WithTags("Auth");

        group.MapPost("/login", async (
                LoginRequest request,
                HttpContext context,
                IAuthService auth,
                AccountRateLimiter rateLimiter,
                IOptions<AuthOptions> options,
                CancellationToken cancellationToken) =>
            {
                if (!rateLimiter.TryAcquire(AccountRateLimiter.KeyForEmail(request.Email),
                        options.Value.LoginPerAccountPerMinute, TimeSpan.FromMinutes(1)))
                {
                    return RateLimited();
                }

                var ip = context.Connection.RemoteIpAddress?.ToString();
                var userAgent = context.Request.Headers.UserAgent.ToString();
                var result = await auth.LoginAsync(request, ip, userAgent, cancellationToken);
                if (result.MfaRequired)
                {
                    return Results.Ok(new LoginHttpResponse(
                        null,
                        null,
                        true,
                        result.MfaToken,
                        result.WebAuthnRegistrationRequired));
                }

                var session = result.Session
                    ?? throw new InvalidOperationException("Login completed without a session.");
                context.SetSessionCookie(session.SessionToken, session.ExpiresAt, options.Value);
                context.IssueCsrfCookie();
                return Results.Ok(new LoginHttpResponse(session.Session, session.ExpiresAt));
            })
            .AllowPublic()
            .RequireRateLimiting("login")
            .WithSummary("Start a server-side session and set the session cookie. The session token is cookie-only.");

        group.MapPost("/logout", async (
                HttpContext context,
                IAuthService auth,
                IOptions<AuthOptions> options,
                CancellationToken cancellationToken) =>
            {
                var token = context.GetSessionToken(options.Value);
                if (!string.IsNullOrWhiteSpace(token))
                {
                    await auth.LogoutAsync(token, cancellationToken);
                }

                context.ClearAuthCookies();
                return Results.NoContent();
            })
            .WithSummary("Revoke the current session.");

        group.MapGet("/session", (HttpContext context) =>
            {
                var session = context.Items[ApiSecurity.SessionItemKey] as SessionResponse
                    ?? throw new InvalidOperationException("The session was not resolved.");
                context.IssueCsrfCookie();
                return Results.Ok(session);
            })
            .WithSummary("Return the current user, active tenant, role, and permissions.");

        group.MapGet("/csrf", (HttpContext context) =>
            {
                context.IssueCsrfCookie();
                return Results.NoContent();
            })
            .WithSummary("Issue a CSRF cookie for the current session.");

        group.MapPost("/switch-tenant", async (
                SwitchTenantRequest request,
                HttpContext context,
                IAuthService auth,
                IOptions<AuthOptions> options,
                CancellationToken cancellationToken) =>
            {
                var token = context.GetSessionToken(options.Value)
                    ?? throw new InvalidOperationException("The session was not resolved.");
                var result = await auth.SwitchTenantAsync(token, request.TenantId, cancellationToken);
                context.SetSessionCookie(result.SessionToken, result.ExpiresAt, options.Value);
                context.IssueCsrfCookie();
                return Results.Ok(new LoginHttpResponse(result.Session, result.ExpiresAt));
            })
            .WithSummary("Switch the active tenant and rotate the session token.");

        group.MapPost("/forgot-password", async (
                ForgotPasswordRequest request,
                IAuthService auth,
                AccountRateLimiter rateLimiter,
                IOptions<AuthOptions> options,
                CancellationToken cancellationToken) =>
            {
                if (!rateLimiter.TryAcquire(AccountRateLimiter.KeyForEmail(request.Email),
                        options.Value.ResetPerAccountPerHour, TimeSpan.FromHours(1)))
                {
                    return RateLimited();
                }

                await auth.RequestPasswordResetAsync(request.Email, cancellationToken);
                return Results.Accepted();
            })
            .AllowPublic()
            .RequireRateLimiting("password-reset")
            .WithSummary("Request a password reset email without disclosing account existence.");

        group.MapPost("/reset-password", async (
                ResetPasswordRequest request,
                IAuthService auth,
                AccountRateLimiter rateLimiter,
                IOptions<AuthOptions> options,
                CancellationToken cancellationToken) =>
            {
                if (!rateLimiter.TryAcquire(AccountRateLimiter.KeyForToken(request.Token),
                        options.Value.ResetPerAccountPerHour, TimeSpan.FromHours(1)))
                {
                    return RateLimited();
                }

                await auth.ResetPasswordAsync(request.Token, request.NewPassword, cancellationToken);
                return Results.NoContent();
            })
            .AllowPublic()
            .RequireRateLimiting("password-reset")
            .WithSummary("Reset a password using a single-use token.");

        group.MapPost("/accept-invitation", async (
                AcceptInvitationRequest request,
                IAuthService auth,
                AccountRateLimiter rateLimiter,
                IOptions<AuthOptions> options,
                CancellationToken cancellationToken) =>
            {
                if (!rateLimiter.TryAcquire(AccountRateLimiter.KeyForToken(request.Token),
                        options.Value.ResetPerAccountPerHour, TimeSpan.FromHours(1)))
                {
                    return RateLimited();
                }

                await auth.AcceptInvitationAsync(request.Token, request.FullName, request.Password, cancellationToken);
                return Results.NoContent();
            })
            .AllowPublic()
            .RequireRateLimiting("password-reset")
            .WithSummary("Accept an invitation and set the account password.");

        group.MapGet("/memberships", async (
                ITenantContextAccessor tenantContext,
                IAuthService auth,
                CancellationToken cancellationToken) =>
            {
                var tenantId = tenantContext.TenantId
                    ?? throw new InvalidOperationException("The tenant was not resolved.");
                return Results.Ok(await auth.ListMembershipsAsync(tenantId, cancellationToken));
            })
            .RequirePermission(PermissionNames.UsersManage)
            .WithSummary("List memberships in the active tenant.");

        group.MapPost("/invitations", async (
                CreateInvitationRequest request,
                ITenantContextAccessor tenantContext,
                IAuthService auth,
                AccountRateLimiter rateLimiter,
                IOptions<AuthOptions> options,
                CancellationToken cancellationToken) =>
            {
                var tenantId = tenantContext.TenantId
                    ?? throw new InvalidOperationException("The tenant was not resolved.");
                if (!rateLimiter.TryAcquire($"tenant:{tenantId:N}",
                        options.Value.InvitationsPerTenantPerHour, TimeSpan.FromHours(1)))
                {
                    return RateLimited();
                }

                var userId = tenantContext.UserId
                    ?? throw new InvalidOperationException("The user was not resolved.");
                var invitation = await auth.CreateInvitationAsync(tenantId, request, userId,
                    options.Value.ExposeDevelopmentTokens, cancellationToken);
                return Results.Ok(invitation);
            })
            .RequirePermission(PermissionNames.UsersManage)
            .WithSummary("Invite a secretary or additional owner to the active tenant.");

        group.MapPatch("/memberships/{membershipId:guid}", async (
                Guid membershipId,
                UpdateMembershipRequest request,
                ITenantContextAccessor tenantContext,
                IAuthService auth,
                CancellationToken cancellationToken) =>
            {
                var tenantId = tenantContext.TenantId
                    ?? throw new InvalidOperationException("The tenant was not resolved.");
                var userId = tenantContext.UserId
                    ?? throw new InvalidOperationException("The user was not resolved.");
                return Results.Ok(await auth.UpdateMembershipAsync(tenantId, membershipId, request, userId, cancellationToken));
            })
            .RequirePermission(PermissionNames.UsersManage)
            .WithSummary("Change a membership role, permissions, or status.");

        var webAuthn = group.MapGroup("/webauthn");

        webAuthn.MapPost("/register/options", async (
                WebAuthnMfaTokenRequest request,
                IAuthService auth,
                CancellationToken cancellationToken) =>
            Results.Content(
                await auth.GetWebAuthnRegisterOptionsAsync(request.MfaToken, cancellationToken),
                "application/json"))
            .AllowPublic()
            .RequireRateLimiting("login")
            .WithSummary("Begin WebAuthn registration for a pending platform-operator login.");

        webAuthn.MapPost("/register/complete", async (
                WebAuthnCeremonyCompleteRequest request,
                IAuthService auth,
                CancellationToken cancellationToken) =>
            {
                await auth.CompleteWebAuthnRegisterAsync(request.MfaToken, request.CeremonyJson, cancellationToken);
                return Results.NoContent();
            })
            .AllowPublic()
            .RequireRateLimiting("login")
            .WithSummary("Finish WebAuthn registration for a pending platform-operator login.");

        webAuthn.MapPost("/assert/options", async (
                WebAuthnMfaTokenRequest request,
                IAuthService auth,
                CancellationToken cancellationToken) =>
            Results.Content(
                await auth.GetWebAuthnAssertOptionsAsync(request.MfaToken, cancellationToken),
                "application/json"))
            .AllowPublic()
            .RequireRateLimiting("login")
            .WithSummary("Begin WebAuthn assertion for a pending platform-operator login.");

        webAuthn.MapPost("/assert/complete", async (
                WebAuthnCeremonyCompleteRequest request,
                HttpContext context,
                IAuthService auth,
                IOptions<AuthOptions> options,
                CancellationToken cancellationToken) =>
            {
                var ip = context.Connection.RemoteIpAddress?.ToString();
                var userAgent = context.Request.Headers.UserAgent.ToString();
                var session = await auth.CompleteWebAuthnAssertAsync(
                    request.MfaToken,
                    request.CeremonyJson,
                    ip,
                    userAgent,
                    cancellationToken);
                context.SetSessionCookie(session.SessionToken, session.ExpiresAt, options.Value);
                context.IssueCsrfCookie();
                return Results.Ok(new LoginHttpResponse(session.Session, session.ExpiresAt));
            })
            .AllowPublic()
            .RequireRateLimiting("login")
            .WithSummary("Finish WebAuthn assertion and issue the session cookie.");

        return app;
    }

    private static IResult RateLimited() =>
        Results.Json(new ApiError("RATE_LIMITED", "Too many requests. Try again later."),
            statusCode: StatusCodes.Status429TooManyRequests);
}
