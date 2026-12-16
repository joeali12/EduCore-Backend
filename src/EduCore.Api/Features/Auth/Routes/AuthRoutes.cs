using EduCore.Api.Infrastructure;
using EduCore.Api.Infrastructure.Validation;
using EduCore.Application.Abstractions;
using EduCore.Application.Abstractions.Services;
using EduCore.Contracts.Auth;
using EduCore.Contracts.Common;
using EduCore.Infrastructure.Authentication;
using EduCore.Infrastructure.Options;
using Microsoft.Extensions.Options;

using EduCore.Api.Features.Auth.Controllers;

namespace EduCore.Api.Features.Auth.Routes;

public static class AuthRoutes
{
    public static IEndpointRouteBuilder MapAuthRoutes(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/auth").WithTags("Auth").WithFeatureValidation();

        group.MapPost("/login", async (
                LoginRequest request,
                HttpContext context,
                AuthController controller,
                CancellationToken cancellationToken) =>
            {
                if (!controller.RateLimiter.TryAcquire(AccountRateLimiter.KeyForEmail(request.Email),
                        controller.Options.LoginPerAccountPerMinute, TimeSpan.FromMinutes(1)))
                {
                    return AuthController.RateLimited();
                }

                var ip = context.Connection.RemoteIpAddress?.ToString();
                var userAgent = context.Request.Headers.UserAgent.ToString();
                var result = await controller.Auth.LoginAsync(request, ip, userAgent, cancellationToken);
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
                context.SetSessionCookie(session.SessionToken, session.ExpiresAt, controller.Options);
                context.IssueCsrfCookie();
                return Results.Ok(new LoginHttpResponse(session.Session, session.ExpiresAt));
            })
            .AllowPublic()
            .RequireRateLimiting("login")
            .WithSummary("Start a server-side session and set the session cookie. The session token is cookie-only.");

        group.MapPost("/token", async (
                TokenLoginRequest request,
                HttpContext context,
                AuthController controller,
                CancellationToken cancellationToken) =>
            {
                if (!controller.RateLimiter.TryAcquire(AccountRateLimiter.KeyForEmail(request.Email),
                        controller.Options.LoginPerAccountPerMinute, TimeSpan.FromMinutes(1)))
                {
                    return AuthController.RateLimited();
                }

                var ip = context.Connection.RemoteIpAddress?.ToString();
                var userAgent = context.Request.Headers.UserAgent.ToString();
                var tokens = await controller.Auth.IssueApiTokensAsync(request, ip, userAgent, cancellationToken);
                return Results.Ok(tokens);
            })
            .AllowPublic()
            .RequireRateLimiting("login")
            .WithSummary("DEMO 1 hybrid: issue Bearer access + refresh tokens (no session cookie).");

        group.MapPost("/welcome", async (
                WelcomeSignupRequest request,
                HttpContext context,
                AuthController controller,
                IHostEnvironment environment,
                CancellationToken cancellationToken) =>
            {
                if (!environment.IsDevelopment())
                {
                    return Results.NotFound();
                }

                if (!controller.RateLimiter.TryAcquire(AccountRateLimiter.KeyForEmail(request.Email),
                        controller.Options.LoginPerAccountPerMinute, TimeSpan.FromMinutes(1)))
                {
                    return AuthController.RateLimited();
                }

                var ip = context.Connection.RemoteIpAddress?.ToString();
                var userAgent = context.Request.Headers.UserAgent.ToString();
                var tokens = await controller.Auth.WelcomeSignupAsync(request, ip, userAgent, cancellationToken);
                return Results.Ok(tokens);
            })
            .AllowPublic()
            .RequireRateLimiting("login")
            .WithSummary("Development: create a new workspace owner and issue API tokens.");

        group.MapPost("/activate-student", async (
                ActivateStudentRequest request,
                HttpContext context,
                AuthController controller,
                CancellationToken cancellationToken) =>
            {
                if (!controller.RateLimiter.TryAcquire(AccountRateLimiter.KeyForEmail(request.Username),
                        controller.Options.LoginPerAccountPerMinute, TimeSpan.FromMinutes(1)))
                {
                    return AuthController.RateLimited();
                }

                var ip = context.Connection.RemoteIpAddress?.ToString();
                var userAgent = context.Request.Headers.UserAgent.ToString();
                return Results.Ok(await controller.Auth.ActivateStudentAsync(request, ip, userAgent, cancellationToken));
            })
            .AllowPublic()
            .RequireRateLimiting("login")
            .WithSummary("Activate a student portal account from the teacher invite.");

        group.MapPost("/student-token", async (
                StudentTokenLoginRequest request,
                HttpContext context,
                AuthController controller,
                CancellationToken cancellationToken) =>
            {
                if (!controller.RateLimiter.TryAcquire(AccountRateLimiter.KeyForEmail(request.Username),
                        controller.Options.LoginPerAccountPerMinute, TimeSpan.FromMinutes(1)))
                {
                    return AuthController.RateLimited();
                }

                var ip = context.Connection.RemoteIpAddress?.ToString();
                var userAgent = context.Request.Headers.UserAgent.ToString();
                return Results.Ok(await controller.Auth.IssueStudentApiTokensAsync(request, ip, userAgent, cancellationToken));
            })
            .AllowPublic()
            .RequireRateLimiting("login")
            .WithSummary("Student portal login by generated username.");

        group.MapPost("/refresh", async (
                RefreshTokenRequest request,
                AuthController controller,
                CancellationToken cancellationToken) =>
            {
                var tokens = await controller.Auth.RefreshApiTokensAsync(request.RefreshToken, cancellationToken);
                return Results.Ok(tokens);
            })
            .AllowPublic()
            .RequireRateLimiting("login")
            .WithSummary("DEMO 1 hybrid: rotate refresh token and mint a new access token.");

        group.MapPost("/logout", async (
                HttpContext context,
                AuthController controller,
                CancellationToken cancellationToken) =>
            {
                var bearer = context.GetBearerAccessToken();
                if (!string.IsNullOrWhiteSpace(bearer))
                {
                    await controller.Auth.LogoutBearerAsync(bearer, cancellationToken);
                }

                var token = context.GetSessionToken(controller.Options);
                if (!string.IsNullOrWhiteSpace(token))
                {
                    await controller.Auth.LogoutAsync(token, cancellationToken);
                }

                context.ClearAuthCookies();
                return Results.NoContent();
            })
            .WithSummary("Revoke the current cookie session and/or Bearer access (denylist + refresh revoke).");

        group.MapGet("/session", (HttpContext context) =>
            {
                var session = context.Items[ApiSecurity.SessionItemKey] as SessionResponse
                    ?? throw new InvalidOperationException("The session was not resolved.");
                context.IssueCsrfCookie();
                return Results.Ok(session);
            })
            .WithSummary("Return the current user, active tenant, role, and permissions. Owner may send X-EduCore-Act-As: {teacherUserId} to enter a teacher workspace.");

        group.MapGet("/csrf", (HttpContext context) =>
            {
                context.IssueCsrfCookie();
                return Results.NoContent();
            })
            .WithSummary("Issue a CSRF cookie for the current session.");

        group.MapPost("/switch-tenant", async (
                SwitchTenantRequest request,
                HttpContext context,
                AuthController controller,
                CancellationToken cancellationToken) =>
            {
                var token = context.GetSessionToken(controller.Options)
                    ?? throw new InvalidOperationException("The session was not resolved.");
                var result = await controller.Auth.SwitchTenantAsync(token, request.TenantId, cancellationToken);
                context.SetSessionCookie(result.SessionToken, result.ExpiresAt, controller.Options);
                context.IssueCsrfCookie();
                return Results.Ok(new LoginHttpResponse(result.Session, result.ExpiresAt));
            })
            .WithSummary("Switch the active tenant and rotate the session token.");

        group.MapPost("/forgot-password", async (
                ForgotPasswordRequest request,
                AuthController controller,
                CancellationToken cancellationToken) =>
            {
                if (!controller.RateLimiter.TryAcquire(AccountRateLimiter.KeyForEmail(request.Email),
                        controller.Options.ResetPerAccountPerHour, TimeSpan.FromHours(1)))
                {
                    return AuthController.RateLimited();
                }

                await controller.Auth.RequestPasswordResetAsync(request.Email, cancellationToken);
                return Results.Accepted();
            })
            .AllowPublic()
            .RequireRateLimiting("password-reset")
            .WithSummary("Request a password reset email without disclosing account existence.");

        group.MapPost("/reset-password", async (
                ResetPasswordRequest request,
                AuthController controller,
                CancellationToken cancellationToken) =>
            {
                if (!controller.RateLimiter.TryAcquire(AccountRateLimiter.KeyForToken(request.Token),
                        controller.Options.ResetPerAccountPerHour, TimeSpan.FromHours(1)))
                {
                    return AuthController.RateLimited();
                }

                await controller.Auth.ResetPasswordAsync(request.Token, request.NewPassword, cancellationToken);
                return Results.NoContent();
            })
            .AllowPublic()
            .RequireRateLimiting("password-reset")
            .WithSummary("Reset a password using a single-use token.");

        group.MapPost("/accept-invitation", async (
                AcceptInvitationRequest request,
                AuthController controller,
                CancellationToken cancellationToken) =>
            {
                if (!controller.RateLimiter.TryAcquire(AccountRateLimiter.KeyForToken(request.Token),
                        controller.Options.ResetPerAccountPerHour, TimeSpan.FromHours(1)))
                {
                    return AuthController.RateLimited();
                }

                await controller.Auth.AcceptInvitationAsync(request.Token, request.FullName, request.Password, cancellationToken);
                return Results.NoContent();
            })
            .AllowPublic()
            .RequireRateLimiting("password-reset")
            .WithSummary("Accept an invitation and set the account password.");

        group.MapGet("/memberships", async (AuthController controller,
                CancellationToken cancellationToken) =>
            {
                var tenantId = controller.TenantContext.TenantId
                    ?? throw new InvalidOperationException("The tenant was not resolved.");
                return Results.Ok(await controller.Auth.ListMembershipsAsync(tenantId, cancellationToken));
            })
            .RequirePermission(PermissionNames.UsersManage)
            .WithSummary("List memberships in the active tenant.");

        group.MapPost("/invitations", async (
                CreateInvitationRequest request,
                AuthController controller,
                CancellationToken cancellationToken) =>
            {
                var tenantId = controller.TenantContext.TenantId
                    ?? throw new InvalidOperationException("The tenant was not resolved.");
                if (!controller.RateLimiter.TryAcquire($"tenant:{tenantId:N}",
                        controller.Options.InvitationsPerTenantPerHour, TimeSpan.FromHours(1)))
                {
                    return AuthController.RateLimited();
                }

                var userId = controller.TenantContext.UserId
                    ?? throw new InvalidOperationException("The user was not resolved.");
                var invitation = await controller.Auth.CreateInvitationAsync(tenantId, request, userId,
                    controller.Options.ExposeDevelopmentTokens, cancellationToken);
                return Results.Ok(invitation);
            })
            .RequirePermission(PermissionNames.UsersManage)
            .WithSummary("Invite a secretary or additional owner to the active tenant.");

        group.MapPatch("/memberships/{membershipId:guid}", async (
                Guid membershipId,
                UpdateMembershipRequest request,
                AuthController controller,
                CancellationToken cancellationToken) =>
            {
                var tenantId = controller.TenantContext.TenantId
                    ?? throw new InvalidOperationException("The tenant was not resolved.");
                var userId = controller.TenantContext.UserId
                    ?? throw new InvalidOperationException("The user was not resolved.");
                return Results.Ok(await controller.Auth.UpdateMembershipAsync(tenantId, membershipId, request, userId, cancellationToken));
            })
            .RequirePermission(PermissionNames.UsersManage)
            .WithSummary("Change a membership role, permissions, or status.");

        var webAuthn = group.MapGroup("/webauthn");

        webAuthn.MapPost("/register/options", async (
                WebAuthnMfaTokenRequest request,
                AuthController controller,
                CancellationToken cancellationToken) =>
            Results.Content(
                await controller.Auth.GetWebAuthnRegisterOptionsAsync(request.MfaToken, cancellationToken),
                "application/json"))
            .AllowPublic()
            .RequireRateLimiting("login")
            .WithSummary("Begin WebAuthn registration for a pending platform-operator login.");

        webAuthn.MapPost("/register/complete", async (
                WebAuthnCeremonyCompleteRequest request,
                AuthController controller,
                CancellationToken cancellationToken) =>
            {
                await controller.Auth.CompleteWebAuthnRegisterAsync(request.MfaToken, request.CeremonyJson, cancellationToken);
                return Results.NoContent();
            })
            .AllowPublic()
            .RequireRateLimiting("login")
            .WithSummary("Finish WebAuthn registration for a pending platform-operator login.");

        webAuthn.MapPost("/assert/options", async (
                WebAuthnMfaTokenRequest request,
                AuthController controller,
                CancellationToken cancellationToken) =>
            Results.Content(
                await controller.Auth.GetWebAuthnAssertOptionsAsync(request.MfaToken, cancellationToken),
                "application/json"))
            .AllowPublic()
            .RequireRateLimiting("login")
            .WithSummary("Begin WebAuthn assertion for a pending platform-operator login.");

        webAuthn.MapPost("/assert/complete", async (
                WebAuthnCeremonyCompleteRequest request,
                HttpContext context,
                AuthController controller,
                CancellationToken cancellationToken) =>
            {
                var ip = context.Connection.RemoteIpAddress?.ToString();
                var userAgent = context.Request.Headers.UserAgent.ToString();
                var session = await controller.Auth.CompleteWebAuthnAssertAsync(
                    request.MfaToken,
                    request.CeremonyJson,
                    ip,
                    userAgent,
                    cancellationToken);
                context.SetSessionCookie(session.SessionToken, session.ExpiresAt, controller.Options);
                context.IssueCsrfCookie();
                return Results.Ok(new LoginHttpResponse(session.Session, session.ExpiresAt));
            })
            .AllowPublic()
            .RequireRateLimiting("login")
            .WithSummary("Finish WebAuthn assertion and issue the session cookie.");

        return app;
    }
}
