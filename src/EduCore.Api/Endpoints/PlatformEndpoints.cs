using EduCore.Api.Infrastructure;
using EduCore.Application.Abstractions;
using EduCore.Application.Abstractions.Services;
using EduCore.Contracts.Platform;
using EduCore.Contracts.Subscriptions;
using EduCore.Contracts.Tenancy;
using EduCore.Infrastructure;
using EduCore.Infrastructure.Options;
using Microsoft.Extensions.Options;

namespace EduCore.Api.Endpoints;

public static class PlatformEndpoints
{
    public static IEndpointRouteBuilder MapPlatformEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/platform").WithTags("Platform");

        group.MapPost("/tenants", async (
                CreateTenantRequest request,
                ITenantContextAccessor tenantContext,
                ITenantProvisioningService provisioning,
                IOptions<PlatformOptions> platformOptions,
                CancellationToken cancellationToken) =>
            {
                var userId = tenantContext.UserId
                    ?? throw new InvalidOperationException("The platform operator was not resolved.");
                var result = await provisioning.ProvisionAsync(request, userId,
                    platformOptions.Value.ExposeInvitationTokens, cancellationToken);
                return Results.Created($"/api/v1/platform/tenants/{result.Tenant.Id}", result);
            })
            .RequirePlatformOperator()
            .WithSummary("Provision a tenant and atomically invite its owner. Platform team only.");

        group.MapGet("/tenants", async (ITenantProvisioningService provisioning, CancellationToken cancellationToken) =>
                Results.Ok(await provisioning.ListAsync(cancellationToken)))
            .RequirePlatformOperator();

        group.MapGet("/tenants/{tenantId:guid}", async (
                Guid tenantId,
                ITenantProvisioningService provisioning,
                CancellationToken cancellationToken) =>
            {
                var tenant = await provisioning.GetAsync(tenantId, cancellationToken);
                return tenant is null ? Results.NotFound() : Results.Ok(tenant);
            })
            .RequirePlatformOperator();

        group.MapGet("/audit-logs", async (
                int? limit,
                IPlatformService platform,
                CancellationToken cancellationToken) =>
                Results.Ok(await platform.ListAuditLogsAsync(limit ?? 100, cancellationToken)))
            .RequirePlatformOperator();

        group.MapPost("/tenants/{tenantId:guid}/subscription", async (
                Guid tenantId,
                ChangeSubscriptionRequest request,
                ITenantContextAccessor tenantContext,
                ISubscriptionService subscriptions,
                CancellationToken cancellationToken) =>
            {
                var userId = tenantContext.UserId
                    ?? throw new InvalidOperationException("The platform operator was not resolved.");
                return Results.Ok(await subscriptions.ChangeForTenantAsync(tenantId, request, userId, cancellationToken));
            })
            .RequirePlatformOperator()
            .WithSummary("Assign a subscription plan to a tenant. Platform team only; tenant owners cannot raise their own entitlements.");

        group.MapGet("/retention/policies", async (IRetentionService retention, CancellationToken cancellationToken) =>
                Results.Ok(await retention.ListPoliciesAsync(cancellationToken)))
            .RequirePlatformOperator();

        group.MapPost("/retention/policies", async (
                CreateRetentionPolicyRequest request,
                IRetentionService retention,
                CancellationToken cancellationToken) =>
                Results.Ok(await retention.CreatePolicyAsync(request, cancellationToken)))
            .RequirePlatformOperator();

        group.MapPost("/retention/runs", async (
                RetentionRunRequest request,
                IRetentionService retention,
                CancellationToken cancellationToken) =>
                Results.Ok(await retention.RunAsync(request, cancellationToken)))
            .RequirePlatformOperator();

        group.MapGet("/retention/legal-holds", async (
                Guid tenantId,
                IRetentionService retention,
                CancellationToken cancellationToken) =>
                Results.Ok(await retention.ListLegalHoldsAsync(tenantId, cancellationToken)))
            .RequirePlatformOperator();

        group.MapPost("/retention/legal-holds", async (
                CreateLegalHoldRequest request,
                IRetentionService retention,
                CancellationToken cancellationToken) =>
            {
                var hold = await retention.CreateLegalHoldAsync(request, cancellationToken);
                return Results.Created($"/api/v1/platform/retention/legal-holds/{hold.Id}", hold);
            })
            .RequirePlatformOperator()
            .WithSummary("Apply an audited legal hold to a tenant record.");

        group.MapPost("/retention/legal-holds/{holdId:guid}/release", async (
                Guid holdId,
                IRetentionService retention,
                CancellationToken cancellationToken) =>
                Results.Ok(await retention.ReleaseLegalHoldAsync(holdId, cancellationToken)))
            .RequirePlatformOperator()
            .WithSummary("Release an audited legal hold.");

        group.MapGet("/providers", (IOptions<ProviderOptions> options) =>
                Results.Ok(DependencyInjection.DescribeProviders(options.Value)))
            .RequirePlatformOperator()
            .WithSummary("Report provider configuration readiness without returning secrets.");

        group.MapPost("/users/{userId:guid}/disable", async (
                Guid userId,
                ITenantContextAccessor tenantContext,
                IAuthService auth,
                CancellationToken cancellationToken) =>
            {
                var actorUserId = tenantContext.UserId
                    ?? throw new InvalidOperationException("The platform operator was not resolved.");
                return Results.Ok(await auth.DisableAccountAsync(userId, actorUserId, cancellationToken));
            })
            .RequirePlatformOperator()
            .WithSummary("Disable a user account and revoke all of its active sessions.");

        return app;
    }
}
