using EduCore.Application.Abstractions;
using EduCore.Application.Abstractions.Services;
using EduCore.Infrastructure.Options;
using Microsoft.Extensions.Options;

namespace EduCore.Api.Features.Platform.Controllers;

public sealed class PlatformController(
    ITenantProvisioningService provisioning,
    IPlatformService platform,
    ISubscriptionService subscriptions,
    IRetentionService retention,
    IAuthService auth,
    ITenantContextAccessor tenantContext,
    IOptions<PlatformOptions> platformOptions,
    IOptions<ProviderOptions> providerOptions)
{
    public ITenantProvisioningService Provisioning => provisioning;
    public IPlatformService Platform => platform;
    public ISubscriptionService Subscriptions => subscriptions;
    public IRetentionService Retention => retention;
    public IAuthService Auth => auth;
    public ITenantContextAccessor TenantContext => tenantContext;
    public PlatformOptions PlatformOptions => platformOptions.Value;
    public ProviderOptions ProviderOptions => providerOptions.Value;
}
