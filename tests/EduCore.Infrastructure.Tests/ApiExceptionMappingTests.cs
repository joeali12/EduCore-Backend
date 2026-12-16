using System.Text.Json;
using EduCore.Api.Infrastructure.Errors;
using EduCore.Contracts.Common;
using EduCore.Domain.Common;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace EduCore.Infrastructure.Tests;

public sealed class ApiExceptionMappingTests
{
    [Fact]
    public async Task Suspended_subscription_maps_to_payment_required_and_has_no_past_due_alias()
    {
        var (status, error) = await InvokeAsync(
            new DomainException("SUBSCRIPTION_SUSPENDED", "The subscription is suspended."));

        Assert.Equal(StatusCodes.Status402PaymentRequired, status);
        Assert.Equal("SUBSCRIPTION_SUSPENDED", error.Code);
    }

    [Theory]
    [InlineData("IDEMPOTENCY_IN_PROGRESS")]
    [InlineData("IDEMPOTENCY_KEY_REUSED")]
    [InlineData("INVITATION_EXISTS")]
    public async Task Conflict_codes_map_to_409(string code)
    {
        var (status, error) = await InvokeAsync(new DomainException(code, "conflict"));

        Assert.Equal(StatusCodes.Status409Conflict, status);
        Assert.Equal(code, error.Code);
    }

    [Theory]
    [InlineData("EXAM_APPROVAL_FORBIDDEN")]
    [InlineData("OWNER_REQUIRED")]
    public async Task Permission_codes_map_to_403(string code)
    {
        var (status, error) = await InvokeAsync(new DomainException(code, "forbidden"));

        Assert.Equal(StatusCodes.Status403Forbidden, status);
        Assert.Equal(code, error.Code);
    }

    private static async Task<(int Status, ApiError Error)> InvokeAsync(DomainException exception)
    {
        var middleware = new ErrorMonitoringMiddleware(
            _ => throw exception,
            NullLogger<ErrorMonitoringMiddleware>.Instance);
        var context = new DefaultHttpContext();
        context.Request.Method = HttpMethods.Post;
        context.Response.Body = new MemoryStream();

        await middleware.InvokeAsync(context);

        context.Response.Body.Seek(0, SeekOrigin.Begin);
        var error = await JsonSerializer.DeserializeAsync<ApiError>(
            context.Response.Body, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.NotNull(error);
        return (context.Response.StatusCode, error);
    }
}
