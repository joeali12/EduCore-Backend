using EduCore.Infrastructure.Authentication;
using EduCore.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace EduCore.Infrastructure.Persistence;

public sealed class EduCoreDbContextFactory : IDesignTimeDbContextFactory<EduCoreDbContext>
{
    public EduCoreDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("EDUCORE_DESIGN_CONNECTION")
            ?? "Host=localhost;Port=5432;Database=educore;Username=educore_migrator;Password=educore_migrator_local_only";
        var options = new DbContextOptionsBuilder<EduCoreDbContext>()
            .UseNpgsql(connectionString, npgsql =>
                npgsql.MigrationsHistoryTable("__ef_migrations_history", "platform"))
            .Options;
        return new EduCoreDbContext(options, new TenantContext(), new SystemClock());
    }
}
