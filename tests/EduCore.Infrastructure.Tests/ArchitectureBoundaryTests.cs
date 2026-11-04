using EduCore.Application.Abstractions;
using EduCore.Contracts.Common;
using EduCore.Domain.Common;
using EduCore.Infrastructure;
using Xunit;

namespace EduCore.Infrastructure.Tests;

public sealed class ArchitectureBoundaryTests
{
    [Fact]
    public void Domain_and_contracts_do_not_depend_on_other_EduCore_projects()
    {
        Assert.Empty(EduCoreDependencies(typeof(Entity).Assembly));
        Assert.Empty(EduCoreDependencies(typeof(ApiError).Assembly));
    }

    [Fact]
    public void Application_depends_only_on_domain_and_contracts()
    {
        Assert.Subset(
            new HashSet<string>(["EduCore.Domain", "EduCore.Contracts"], StringComparer.Ordinal),
            EduCoreDependencies(typeof(IClock).Assembly));
        Assert.DoesNotContain("EduCore.Infrastructure", EduCoreDependencies(typeof(IClock).Assembly));
        Assert.DoesNotContain("EduCore.Api", EduCoreDependencies(typeof(IClock).Assembly));
    }

    [Fact]
    public void Infrastructure_does_not_depend_on_api_or_worker()
    {
        var dependencies = EduCoreDependencies(typeof(DependencyInjection).Assembly);
        Assert.DoesNotContain("EduCore.Api", dependencies);
        Assert.DoesNotContain("EduCore.Worker", dependencies);
    }

    private static HashSet<string> EduCoreDependencies(System.Reflection.Assembly assembly) =>
        assembly.GetReferencedAssemblies()
            .Select(reference => reference.Name)
            .Where(name => name is not null && name.StartsWith("EduCore.", StringComparison.Ordinal))
            .Cast<string>()
            .ToHashSet(StringComparer.Ordinal);
}
