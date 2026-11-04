using EduCore.Application.Abstractions.Providers;
using EduCore.Infrastructure;
using EduCore.Infrastructure.Providers;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EduCore.Infrastructure.Tests;

/// <summary>DI registration checks that do not require PostgreSQL.</summary>
public sealed class ProviderRegistrationTests
{
    [Fact]
    public void Sandbox_without_Paymob_registers_fake_payment_and_never_paymob()
    {
        using var services = new ServiceCollection()
            .AddEduCoreInfrastructure(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Platform:ConnectionString"] = "Host=localhost;Database=educore;Username=educore_app;Password=local-test",
                ["Providers:Mode"] = "Sandbox"
            }).Build())
            .BuildServiceProvider(new ServiceProviderOptions
            {
                ValidateOnBuild = true,
                ValidateScopes = true
            });

        var payment = services.GetRequiredService<IPaymentProvider>();
        Assert.IsType<FakePaymentProvider>(payment);
        Assert.True(payment.IsConfigured);
        Assert.Equal(FakePaymentProvider.ProviderName, payment.Name);
        Assert.IsType<SandboxEmailProvider>(services.GetRequiredService<IEmailProvider>());
    }

    [Fact]
    public void Live_mode_never_registers_the_fake_payment_provider()
    {
        var exception = Assert.Throws<InvalidOperationException>(() => new ServiceCollection()
            .AddEduCoreInfrastructure(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Platform:ConnectionString"] = "Host=localhost;Database=educore;Username=educore_app;Password=local-test",
                ["Providers:Mode"] = "Live"
            }).Build()).BuildServiceProvider(new ServiceProviderOptions
            {
                ValidateOnBuild = true,
                ValidateScopes = true
            }));

        Assert.Contains("Providers:Mode is Live", exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(FakePaymentProvider.ProviderName, exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Disabled_mode_keeps_payment_provider_unconfigured()
    {
        using var services = new ServiceCollection()
            .AddEduCoreInfrastructure(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Platform:ConnectionString"] = "Host=localhost;Database=educore;Username=educore_app;Password=local-test",
                ["Providers:Mode"] = "Disabled"
            }).Build())
            .BuildServiceProvider(new ServiceProviderOptions
            {
                ValidateOnBuild = true,
                ValidateScopes = true
            });

        var payment = services.GetRequiredService<IPaymentProvider>();
        Assert.False(payment.IsConfigured);
        Assert.IsNotType<FakePaymentProvider>(payment);
    }
}
