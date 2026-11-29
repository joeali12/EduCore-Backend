using EduCore.Application.Abstractions;
using EduCore.Application.Abstractions.Services;
using EduCore.Contracts.Auth;
using EduCore.Contracts.Common;
using EduCore.Infrastructure.Authentication;
using EduCore.Infrastructure.Options;
using Microsoft.Extensions.Options;

namespace EduCore.Api.Features.Auth.Controllers;

/// <summary>Thin HTTP adapter over IAuthService (DEMO 1 Controller layer).</summary>
public sealed class AuthController(
    IAuthService auth,
    AccountRateLimiter rateLimiter,
    IOptions<AuthOptions> options,
    ITenantContextAccessor tenantContext)
{
    public IAuthService Auth => auth;
    public AccountRateLimiter RateLimiter => rateLimiter;
    public AuthOptions Options => options.Value;
    public ITenantContextAccessor TenantContext => tenantContext;

    public static IResult RateLimited() =>
        Results.Json(new ApiError("RATE_LIMITED", "Too many requests. Try again later."),
            statusCode: StatusCodes.Status429TooManyRequests);
}
