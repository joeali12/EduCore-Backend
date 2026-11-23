using EduCore.Infrastructure;
using EduCore.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EduCore.Infrastructure.Tests;

[Collection(PostgresCollection.Name)]
public sealed class ProductionConfigurationTests(PostgresFixture postgres) : IAsyncLifetime
{
    public Task InitializeAsync() => postgres.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Production_configuration_allows_queries_inside_manual_transactions()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Platform:ConnectionString"] = postgres.AppConnectionString
            })
            .Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddEduCoreInfrastructure(configuration);

        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<EduCoreDbContext>();

        // The application opens manual transactions in its services. EF's
        // retrying execution strategy refuses to run inside a user transaction
        // unless it is the strategy that owns the retry loop, so production DI
        // must not install it alongside EfUnitOfWork's whole-transaction retry.
        await using var transaction = await db.Database.BeginTransactionAsync();
        var count = await db.Students.CountAsync();
        await transaction.CommitAsync();

        Assert.True(count >= 0);
    }
}
