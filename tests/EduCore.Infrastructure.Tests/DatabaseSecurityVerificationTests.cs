using EduCore.Domain.Common;
using EduCore.Domain.Finance;
using EduCore.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace EduCore.Infrastructure.Tests;

[Collection(PostgresCollection.Name)]
public sealed class DatabaseSecurityVerificationTests(PostgresFixture postgres) : IAsyncLifetime
{
    public Task InitializeAsync() => postgres.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Every_migration_is_applied_and_no_migration_is_pending()
    {
        await using var db = postgres.CreateAppContext();
        var expected = db.Database.GetMigrations().ToArray();

        Assert.True(expected.Length > 0);
        Assert.Equal((long)expected.Length, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM platform.__ef_migrations_history"));
        foreach (var migrationId in expected)
        {
            Assert.Equal(1L, await postgres.ReadAsync<long>(
                "SELECT count(*) FROM platform.__ef_migrations_history WHERE \"MigrationId\" = @id",
                new { id = migrationId }));
        }
    }

    [Fact]
    public async Task Application_role_is_neither_superuser_nor_able_to_bypass_row_level_security()
    {
        Assert.Equal(1L, await postgres.ReadAsync<long>("""
            SELECT count(*) FROM pg_roles
            WHERE rolname = 'educore_app'
              AND NOT rolsuper
              AND NOT rolbypassrls
              AND NOT rolcreatedb
              AND NOT rolcreaterole
              AND NOT rolreplication
            """));
    }

    [Fact]
    public async Task Every_table_carrying_a_tenant_id_has_forced_row_level_security_and_a_policy()
    {
        Assert.Equal(0L, await postgres.ReadAsync<long>("""
            SELECT count(*) FROM (
                SELECT DISTINCT c.table_schema, c.table_name, k.relrowsecurity, k.relforcerowsecurity
                FROM information_schema.columns c
                JOIN pg_namespace n ON n.nspname = c.table_schema
                JOIN pg_class k ON k.relnamespace = n.oid
                               AND k.relname = c.table_name
                               AND k.relkind IN ('r', 'p')
                WHERE c.column_name = 'tenant_id'
                  AND c.table_schema NOT IN ('pg_catalog', 'information_schema')
            ) tenant_tables
            WHERE NOT relrowsecurity OR NOT relforcerowsecurity
            """));

        Assert.Equal(0L, await postgres.ReadAsync<long>("""
            SELECT count(*) FROM (
                SELECT DISTINCT c.table_schema, c.table_name
                FROM information_schema.columns c
                JOIN pg_namespace n ON n.nspname = c.table_schema
                JOIN pg_class k ON k.relnamespace = n.oid
                               AND k.relname = c.table_name
                               AND k.relkind IN ('r', 'p')
                WHERE c.column_name = 'tenant_id'
                  AND c.table_schema NOT IN ('pg_catalog', 'information_schema')
            ) tenant_tables
            WHERE NOT EXISTS (
                SELECT 1 FROM pg_policies p
                WHERE p.schemaname = tenant_tables.table_schema
                  AND p.tablename = tenant_tables.table_name)
            """));
    }

    [Fact]
    public async Task Report_and_reconciliation_indexes_are_present()
    {
        Assert.Equal(6L, await postgres.ReadAsync<long>("""
            SELECT count(*) FROM pg_indexes
            WHERE schemaname IN ('finance', 'platform')
              AND indexname IN (
                'i_x_payments_tenant_id_paid_at',
                'i_x_reversals_tenant_id_created_at',
                'i_x_invoices_tenant_id_issue_date',
                'i_x_invoices_tenant_id_status_due_date',
                'i_x_payment_attempts_provider_status_updated_at',
                'i_x_background_jobs_tenant_id_idempotency_key')
            """));
    }

    [Fact]
    public async Task Rls_blocks_cross_tenant_reads_updates_and_inserts_through_the_application_role()
    {
        var first = await postgres.SeedPaymentAsync(10m, 10m, PaymentStatus.Completed);
        var second = await postgres.SeedPaymentAsync(20m, 20m, PaymentStatus.Completed);

        var context = new TenantContext();
        context.SetUser(Guid.NewGuid(), false);
        context.SetTenant(first.TenantId, 0, []);
        await using var db = postgres.CreateAppContext(context);
        await db.Database.OpenConnectionAsync();
        await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.current_tenant_id', {0}, false)",
            first.TenantId.ToString());
        await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.current_user_id', {0}, false)",
            Guid.NewGuid().ToString());

        Assert.Equal(1, await db.Payments.CountAsync());
        Assert.Equal(0, await db.Payments.CountAsync(x => x.TenantId == second.TenantId));
        Assert.Equal(1, await db.Invoices.CountAsync());
        Assert.Equal(0, await db.Invoices.CountAsync(x => x.TenantId == second.TenantId));
        Assert.Equal(0, await db.AuditLogs.CountAsync(x => x.TenantId == second.TenantId));

        var updated = await db.Database.ExecuteSqlRawAsync(
            "UPDATE finance.payments SET notes = 'cross tenant write' WHERE id = {0}", second.PaymentId);
        Assert.Equal(0, updated);

        var rejected = await Assert.ThrowsAsync<PostgresException>(() =>
            db.Database.ExecuteSqlRawAsync("""
                INSERT INTO academic.students
                    (id,student_code,full_name,status,enrolled_at,tenant_id,created_at,updated_at)
                VALUES ({0},{1},'Cross Tenant Student','Active',CURRENT_DATE,{2},now(),now())
                """, Guid.NewGuid(), Guid.NewGuid().ToString("N"), second.TenantId));
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, rejected.SqlState);
    }
}
