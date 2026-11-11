using EduCore.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace EduCore.Api.Infrastructure;

public sealed class DatabaseHealthCheck(EduCoreDbContext db) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (!await db.Database.CanConnectAsync(cancellationToken))
            {
                return HealthCheckResult.Unhealthy("PostgreSQL is not reachable.");
            }

            var expected = db.Database.GetMigrations().ToArray();
            // History lives in platform.__ef_migrations_history (see DI / fixture).
            // Query it directly so readiness does not depend on the DbContext
            // options carrying MigrationsHistoryTable for the app role.
            var appliedCount = await db.Database
                .SqlQueryRaw<int>("""
                    SELECT count(*)::int AS "Value"
                    FROM platform.__ef_migrations_history
                    """)
                .SingleAsync(cancellationToken);
            if (appliedCount < expected.Length)
            {
                return HealthCheckResult.Unhealthy(
                    $"PostgreSQL has {appliedCount} of {expected.Length} expected EF migrations applied.");
            }

            var rlsEnabled = await db.Database
                .SqlQueryRaw<bool>("""
                    SELECT (c.relrowsecurity AND c.relforcerowsecurity) AS "Value"
                    FROM pg_class c
                    INNER JOIN pg_namespace n ON n.oid = c.relnamespace
                    WHERE n.nspname = 'finance' AND c.relname = 'payments'
                    """)
                .SingleAsync(cancellationToken);
            if (!rlsEnabled)
            {
                return HealthCheckResult.Unhealthy(
                    "Forced row-level security is not enabled on finance.payments.");
            }

            return HealthCheckResult.Healthy(
                $"PostgreSQL is reachable with {appliedCount} applied migration(s) and forced RLS.");
        }
        catch (Exception exception)
        {
            return HealthCheckResult.Unhealthy("PostgreSQL readiness check failed.", exception);
        }
    }
}
