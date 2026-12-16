using EduCore.Api.Infrastructure;
using EduCore.Api.Infrastructure.Validation;
using EduCore.Application.Abstractions;
using EduCore.Application.Abstractions.Services;
using EduCore.Contracts.Platform;
using EduCore.Contracts.Subscriptions;
using EduCore.Contracts.Tenancy;
using EduCore.Infrastructure;
using EduCore.Infrastructure.Options;
using Microsoft.Extensions.Options;

using EduCore.Api.Features.Platform.Controllers;

namespace EduCore.Api.Features.Platform.Routes;

public static class PlatformRoutes
{
    public static IEndpointRouteBuilder MapPlatformRoutes(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/platform").WithTags("Platform").WithFeatureValidation();

        group.MapPost("/tenants", async (
                CreateTenantRequest request,
                PlatformController controller,
                CancellationToken cancellationToken) =>
            {
                var userId = controller.TenantContext.UserId
                    ?? throw new InvalidOperationException("The platform operator was not resolved.");
                var result = await controller.Provisioning.ProvisionAsync(request, userId,
                    controller.PlatformOptions.ExposeInvitationTokens, cancellationToken);
                return Results.Created($"/api/v1/platform/tenants/{result.Tenant.Id}", result);
            })
            .RequirePlatformOperator()
            .WithSummary("Provision a tenant and atomically invite its owner. Platform team only.");

        group.MapGet("/tenants", async (PlatformController controller, CancellationToken cancellationToken) =>
                Results.Ok(await controller.Provisioning.ListAsync(cancellationToken)))
            .RequirePlatformOperator();

        group.MapGet("/tenants/{tenantId:guid}", async (
                Guid tenantId,
                PlatformController controller,
                CancellationToken cancellationToken) =>
            {
                var tenant = await controller.Provisioning.GetAsync(tenantId, cancellationToken);
                return tenant is null ? Results.NotFound() : Results.Ok(tenant);
            })
            .RequirePlatformOperator();

        group.MapGet("/audit-logs", async (
                int? limit,
                PlatformController controller,
                CancellationToken cancellationToken) =>
                Results.Ok(await controller.Platform.ListAuditLogsAsync(limit ?? 100, cancellationToken)))
            .RequirePlatformOperator();

        group.MapPost("/tenants/{tenantId:guid}/subscription", async (
                Guid tenantId,
                ChangeSubscriptionRequest request,
                PlatformController controller,
                CancellationToken cancellationToken) =>
            {
                var userId = controller.TenantContext.UserId
                    ?? throw new InvalidOperationException("The platform operator was not resolved.");
                return Results.Ok(await controller.Subscriptions.ChangeForTenantAsync(tenantId, request, userId, cancellationToken));
            })
            .RequirePlatformOperator()
            .WithSummary("Assign a subscription plan to a tenant. Platform team only; tenant owners cannot raise their own entitlements.");

        group.MapGet("/retention/policies", async (PlatformController controller, CancellationToken cancellationToken) =>
                Results.Ok(await controller.Retention.ListPoliciesAsync(cancellationToken)))
            .RequirePlatformOperator();

        group.MapPost("/retention/policies", async (
                CreateRetentionPolicyRequest request,
                PlatformController controller,
                CancellationToken cancellationToken) =>
                Results.Ok(await controller.Retention.CreatePolicyAsync(request, cancellationToken)))
            .RequirePlatformOperator();

        group.MapPost("/retention/runs", async (
                RetentionRunRequest request,
                PlatformController controller,
                CancellationToken cancellationToken) =>
                Results.Ok(await controller.Retention.RunAsync(request, cancellationToken)))
            .RequirePlatformOperator();

        group.MapGet("/retention/legal-holds", async (
                Guid tenantId,
                PlatformController controller,
                CancellationToken cancellationToken) =>
                Results.Ok(await controller.Retention.ListLegalHoldsAsync(tenantId, cancellationToken)))
            .RequirePlatformOperator();

        group.MapPost("/retention/legal-holds", async (
                CreateLegalHoldRequest request,
                PlatformController controller,
                CancellationToken cancellationToken) =>
            {
                var hold = await controller.Retention.CreateLegalHoldAsync(request, cancellationToken);
                return Results.Created($"/api/v1/platform/retention/legal-holds/{hold.Id}", hold);
            })
            .RequirePlatformOperator()
            .WithSummary("Apply an audited legal hold to a tenant record.");

        group.MapPost("/retention/legal-holds/{holdId:guid}/release", async (
                Guid holdId,
                PlatformController controller,
                CancellationToken cancellationToken) =>
                Results.Ok(await controller.Retention.ReleaseLegalHoldAsync(holdId, cancellationToken)))
            .RequirePlatformOperator()
            .WithSummary("Release an audited legal hold.");

        group.MapGet("/providers", (PlatformController controller) =>
                Results.Ok(DependencyInjection.DescribeProviders(controller.ProviderOptions)))
            .RequirePlatformOperator()
            .WithSummary("Report provider configuration readiness without returning secrets.");

        group.MapPost("/users/{userId:guid}/disable", async (
                Guid userId,
                PlatformController controller,
                CancellationToken cancellationToken) =>
            {
                var actorUserId = controller.TenantContext.UserId
                    ?? throw new InvalidOperationException("The platform operator was not resolved.");
                return Results.Ok(await controller.Auth.DisableAccountAsync(userId, actorUserId, cancellationToken));
            })
            .RequirePlatformOperator()
            .WithSummary("Disable a user account and revoke all of its active sessions.");

        return app;
    }
}
