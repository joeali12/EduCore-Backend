using EduCore.Contracts.Common;
using FluentValidation;

namespace EduCore.Api.Infrastructure.Validation;

/// <summary>Runs FluentValidation for any request DTO that has a registered IValidator&lt;T&gt;.</summary>
public sealed class ValidationEndpointFilter : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        foreach (var argument in context.Arguments)
        {
            if (argument is null)
            {
                continue;
            }

            var argumentType = argument.GetType();
            var validatorType = typeof(IValidator<>).MakeGenericType(argumentType);
            if (context.HttpContext.RequestServices.GetService(validatorType) is not IValidator validator)
            {
                continue;
            }

            var validationContext = new ValidationContext<object>(argument);
            var result = await validator.ValidateAsync(validationContext, context.HttpContext.RequestAborted);
            if (result.IsValid)
            {
                continue;
            }

            Telemetry.ErrorMetrics.RecordValidation();
            var details = result.Errors
                .GroupBy(error => error.PropertyName)
                .ToDictionary(
                    group => string.IsNullOrWhiteSpace(group.Key) ? "_" : group.Key,
                    group => group.Select(error => error.ErrorMessage).Distinct().ToArray());

            return Results.Json(
                new ApiError(
                    "VALIDATION_ERROR",
                    "One or more validation errors occurred.",
                    System.Diagnostics.Activity.Current?.Id,
                    details),
                statusCode: StatusCodes.Status400BadRequest);
        }

        return await next(context);
    }
}
