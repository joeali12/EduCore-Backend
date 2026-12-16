using System.Reflection;
using EduCore.Api.Infrastructure.Validation;
using FluentValidation;

namespace EduCore.Api.Infrastructure;

public static class FeatureRegistration
{
    public static IServiceCollection AddEduCoreApiFeatures(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(Assembly.GetExecutingAssembly());

        foreach (var type in Assembly.GetExecutingAssembly().GetTypes()
                     .Where(t => t is { IsClass: true, IsAbstract: false, IsPublic: true }
                                 && t.Namespace is not null
                                 && t.Namespace.Contains(".Controllers", StringComparison.Ordinal)
                                 && t.Name.EndsWith("Controller", StringComparison.Ordinal)))
        {
            services.AddScoped(type);
        }

        return services;
    }

    public static RouteHandlerBuilder WithFeatureValidation(this RouteHandlerBuilder builder) =>
        builder.AddEndpointFilter<ValidationEndpointFilter>();

    public static RouteGroupBuilder WithFeatureValidation(this RouteGroupBuilder group)
    {
        group.AddEndpointFilter<ValidationEndpointFilter>();
        return group;
    }
}
