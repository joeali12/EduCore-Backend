using EduCore.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace EduCore.Api.Infrastructure;

public sealed class DatabaseHealthCheck(EduCoreDbContext db) : IHealthCheck
{
    private sealed record TenantTableRlsGap(string SchemaName, string TableName);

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

            var expected = db.Database.GetMigrations()
                .ToHashSet(StringComparer.Ordinal);
            // History lives in platform.__ef_migrations_history (see DI / fixture).
            var applied = (await db.Database
                    .SqlQueryRaw<string>("""
                        SELECT "MigrationId" AS "Value"
                        FROM platform.__ef_migrations_history
                        """)
                    .ToListAsync(cancellationToken))
                .ToHashSet(StringComparer.Ordinal);

            var missing = expected.Except(applied, StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToArray();
            if (missing.Length > 0)
            {
                return HealthCheckResult.Unhealthy(
                    $"PostgreSQL is missing EF migration ID(s): {string.Join(", ", missing)}.");
            }

            // Every base table that owns a tenant_id column must have forced RLS.
            var gaps = await db.Database
                .SqlQueryRaw<TenantTableRlsGap>("""
                    SELECT n.nspname AS "SchemaName", c.relname AS "TableName"
                    FROM pg_class c
                    INNER JOIN pg_namespace n ON n.oid = c.relnamespace
                    INNER JOIN pg_attribute a
                        ON a.attrelid = c.oid
                       AND a.attname = 'tenant_id'
                       AND NOT a.attisdropped
                       AND a.attnum > 0
                    WHERE c.relkind = 'r'
                      AND n.nspname NOT IN ('pg_catalog', 'information_schema')
                      AND (NOT c.relrowsecurity OR NOT c.relforcerowsecurity)
                    ORDER BY n.nspname, c.relname
                    """)
                .ToListAsync(cancellationToken);
            if (gaps.Count > 0)
            {
                var sample = string.Join(", ",
                    gaps.Take(5).Select(g => $"{g.SchemaName}.{g.TableName}"));
                return HealthCheckResult.Unhealthy(
                    $"Forced row-level security is missing on {gaps.Count} tenant_id table(s), including {sample}.");
            }

            return HealthCheckResult.Healthy(
                $"PostgreSQL is reachable with {applied.Count} applied migration ID(s) and forced RLS on all tenant_id tables.");
        }
        catch (Exception exception)
        {
            return HealthCheckResult.Unhealthy("PostgreSQL readiness check failed.", exception);
        }
    }
}
