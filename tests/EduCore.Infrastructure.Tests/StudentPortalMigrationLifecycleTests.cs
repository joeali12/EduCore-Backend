using EduCore.Infrastructure.Authentication;
using EduCore.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Testcontainers.PostgreSql;
using Xunit;

namespace EduCore.Infrastructure.Tests;

/// <summary>
/// Uses a private disposable PostgreSQL instance so Down() cannot mutate the
/// shared collection schema used by other tests.
/// </summary>
public sealed class StudentPortalMigrationLifecycleTests : IAsyncLifetime
{
    private const string PreviousMigration = "20261129224514_TeacherGroupScope";
    private PostgreSqlContainer? _postgres;

    public async Task InitializeAsync()
    {
        _postgres = new PostgreSqlBuilder("postgres:17-alpine")
            .WithDatabase("educore")
            .WithUsername("postgres")
            .WithPassword("educore_lifecycle_test_only")
            .Build();
        await _postgres.StartAsync();
    }

    public async Task DisposeAsync()
    {
        if (_postgres is not null)
        {
            await _postgres.DisposeAsync();
        }
    }

    [Fact]
    public async Task Student_portal_migration_applies_and_rolls_back_on_a_disposable_database()
    {
        var admin = _postgres?.GetConnectionString()
            ?? throw new InvalidOperationException("The disposable PostgreSQL container did not start.");

        await using (var setup = new NpgsqlConnection(admin))
        {
            await setup.OpenAsync();
            await using var command = new NpgsqlCommand("""
                DO $$
                BEGIN
                    IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'educore_migrator') THEN
                        CREATE ROLE educore_migrator LOGIN PASSWORD 'educore_migrator_test_only'
                            NOSUPERUSER NOBYPASSRLS NOCREATEDB NOCREATEROLE NOREPLICATION;
                    END IF;
                END $$;
                """, setup);
            await command.ExecuteNonQueryAsync();
            var databaseName = new NpgsqlConnectionStringBuilder(admin).Database
                ?? throw new InvalidOperationException("The admin connection must include a database name.");
            await using var owner = new NpgsqlCommand(
                $"ALTER DATABASE \"{databaseName.Replace("\"", "\"\"", StringComparison.Ordinal)}\" OWNER TO educore_migrator",
                setup);
            await owner.ExecuteNonQueryAsync();
        }

        var migrator = new NpgsqlConnectionStringBuilder(admin)
        {
            Username = "educore_migrator",
            Password = "educore_migrator_test_only"
        }.ConnectionString;

        var options = new DbContextOptionsBuilder<EduCoreDbContext>()
            .UseNpgsql(migrator, npgsql =>
                npgsql.MigrationsHistoryTable("__ef_migrations_history", "platform"))
            .Options;

        await using (var db = new EduCoreDbContext(options, new TenantContext(), new SystemClock()))
        {
            Assert.Contains(
                "20261213225403_StudentPortalAndAssignmentSubmissions",
                db.Database.GetPendingMigrations());
            await db.Database.MigrateAsync();
            Assert.Empty(db.Database.GetPendingMigrations());
            Assert.Contains(
                "20261213225403_StudentPortalAndAssignmentSubmissions",
                db.Database.GetAppliedMigrations());
        }

        await using (var check = new NpgsqlConnection(migrator))
        {
            await check.OpenAsync();
            await using var exists = new NpgsqlCommand(
                "SELECT to_regclass('academic.assignment_submissions') IS NOT NULL", check);
            Assert.True((bool)(await exists.ExecuteScalarAsync() ?? false));
        }

        await using (var db = new EduCoreDbContext(options, new TenantContext(), new SystemClock()))
        {
            await db.Database.MigrateAsync(PreviousMigration);
            Assert.DoesNotContain(
                "20261213225403_StudentPortalAndAssignmentSubmissions",
                db.Database.GetAppliedMigrations());
        }

        await using (var check = new NpgsqlConnection(migrator))
        {
            await check.OpenAsync();
            await using var exists = new NpgsqlCommand(
                "SELECT to_regclass('academic.assignment_submissions') IS NOT NULL", check);
            Assert.False((bool)(await exists.ExecuteScalarAsync() ?? true));
            await using var codeLength = new NpgsqlCommand("""
                SELECT character_maximum_length
                FROM information_schema.columns
                WHERE table_schema = 'academic' AND table_name = 'students' AND column_name = 'student_code'
                """, check);
            Assert.Equal(40, (int)(await codeLength.ExecuteScalarAsync() ?? 0));
        }

        await using (var db = new EduCoreDbContext(options, new TenantContext(), new SystemClock()))
        {
            await db.Database.MigrateAsync();
            Assert.Empty(db.Database.GetPendingMigrations());
        }
    }
}
