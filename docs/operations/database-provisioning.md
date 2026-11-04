# Database Provisioning and RLS Verification

**Status:** Validated against isolated integration-test and developer-local
Compose PostgreSQL databases; not executed against a persistent shared or
production database.
**Scope:** PostgreSQL 17, EF Core migrations, the runtime role, RLS, and the
initial schema. No paid resource or production credential is created by this
document.

## Roles

| Role | Purpose | Security properties |
|---|---|---|
| `educore_migrator` | Owns schemas/tables, runs EF migrations and RLS DDL | Login, not superuser, no `BYPASSRLS`, no createdb/createrole |
| `educore_app` | API and worker runtime | Login, owns nothing, not superuser, no `BYPASSRLS` |

The application must never connect as `educore_migrator`. Migrations are a
release/operations step, not an API startup step.

## Provisioning sequence

1. Create the roles and empty database as a cluster superuser:
   ```bash
   psql -v migrator_password="$MIGRATOR_PASSWORD" \
        -v app_password="$APP_PASSWORD" \
        -f db/00-bootstrap.sql
   ```
2. Apply every EF Core migration using the migration connection:
   ```bash
   export EDUCORE_DESIGN_CONNECTION="Host=<host>;Port=5432;Database=educore;Username=educore_migrator;Password=<...>;SSL Mode=Require"
   dotnet ef database update \
     --project src/EduCore.Infrastructure \
     --startup-project src/EduCore.Api
   ```
   The initial migration has been exercised against isolated integration-test
   and developer-local Compose databases. Confirm the data dictionary review is
   complete before applying it to a persistent shared or production database.
3. Grant runtime DML privileges:
   ```bash
   psql "$EDUCORE_MIGRATION_CONNECTION" -f db/roles.sql
   ```
4. Enable RLS and install the policies:
   ```bash
   psql "$EDUCORE_MIGRATION_CONNECTION" -f db/rls.sql
   ```
5. Start the API and worker with `Platform__ConnectionString` using
   `educore_app`. Never use the migration connection there.

`db/rls.sql` is idempotent. It must be re-run after any migration that adds a
tenant-owned table, and the policy list must be reviewed in code review.

## Verification before traffic

Run these checks as a superuser or `educore_migrator`:

```sql
-- The runtime role must not be a superuser and must not bypass RLS.
SELECT rolname, rolsuper, rolbypassrls, rolcreatedb, rolcreaterole
FROM pg_roles
WHERE rolname IN ('educore_migrator', 'educore_app');

-- Every tenant-owned table must have RLS enabled and forced.
SELECT n.nspname, c.relname, c.relrowsecurity, c.relforcerowsecurity
FROM pg_class c
JOIN pg_namespace n ON n.oid = c.relnamespace
WHERE n.nspname IN ('tenancy','academic','attendance','exams','finance',
                    'subscriptions','notifications','learning','platform')
  AND c.relkind = 'r'
  AND c.relname IN ('students','groups','enrollments','class_sessions',
      'attendance_records','exams','exam_questions','exam_marks',
      'exam_print_assignments','invoices','invoice_lines','payments',
      'payment_allocations','reversals','payment_attempts',
      'reconciliation_records','receipts','expenses','tenant_subscriptions',
      'notifications','communication_preferences','ai_jobs','video_assets',
      'file_objects','audit_logs','outbox_events','background_jobs',
      'idempotency_records','retention_policies','legal_holds','retention_runs',
      'memberships','invitations','tenant_sequences','tenants')
ORDER BY n.nspname, c.relname;

-- List the policies and confirm each tenant table has an isolation policy.
SELECT schemaname, tablename, policyname, roles, cmd
FROM pg_policies
WHERE schemaname NOT IN ('pg_catalog','information_schema')
ORDER BY schemaname, tablename, policyname;
```

Then connect as `educore_app` and verify that an unset tenant returns no tenant
rows, while a set tenant returns only that tenant:

```sql
-- Must return zero rows without a tenant setting.
SELECT count(*) FROM academic.students;

-- Must return only tenant A rows.
BEGIN;
SELECT set_config('app.current_tenant_id', '<tenant-a-uuid>', true);
SELECT count(*) FROM academic.students;
COMMIT;
```

The repository's PostgreSQL Testcontainers suite verifies no-tenant and
cross-tenant RLS reads, and checks that every table with a `tenant_id` column
has forced RLS and an application policy. Run it with `dotnet test EduCore.slnx`.
The test fixture applies the current EF migrations and both SQL policy scripts
to a fresh disposable PostgreSQL 17 container; it does not connect to the local
development database or any production database. This automated suite does not
replace a release-time review of future table/policy changes or end-to-end API
and worker isolation tests.

## Failure modes

- API starts with `educore_app` before `db/rls.sql`: readiness checks should be
  treated as failed; do not route traffic. The application does not silently
  bypass tenant isolation.
- A migration adds a tenant table without RLS: treat the release as blocked and
  add the policy before deploying.
- A connection string points at `educore_migrator` or a superuser: stop the
  release. Table owners can alter policies; superusers bypass RLS.
