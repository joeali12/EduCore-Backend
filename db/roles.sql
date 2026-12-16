-- EduCore runtime grants.
--
-- Run after the EF Core migrations (which create the schemas and tables) and
-- before the API or worker starts. Run as the schema owner (educore_migrator)
-- or a superuser:
--
--   psql "$EDUCORE_MIGRATION_CONNECTION" -f db/roles.sql
--
-- The runtime role receives DML privileges only. It does not own tables, cannot
-- bypass RLS and cannot change schema objects.

\set ON_ERROR_STOP on

BEGIN;

REVOKE CREATE ON SCHEMA public FROM PUBLIC;

GRANT USAGE ON SCHEMA
    identity,
    tenancy,
    academic,
    attendance,
    exams,
    finance,
    subscriptions,
    notifications,
    learning,
    platform
TO educore_app;

GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA
    identity,
    tenancy,
    academic,
    attendance,
    exams,
    finance,
    subscriptions,
    notifications,
    learning,
    platform
TO educore_app;

GRANT USAGE, SELECT ON ALL SEQUENCES IN SCHEMA
    identity,
    tenancy,
    academic,
    attendance,
    exams,
    finance,
    subscriptions,
    notifications,
    learning,
    platform
TO educore_app;

ALTER DEFAULT PRIVILEGES FOR ROLE educore_migrator IN SCHEMA identity
    GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO educore_app;
ALTER DEFAULT PRIVILEGES FOR ROLE educore_migrator IN SCHEMA tenancy
    GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO educore_app;
ALTER DEFAULT PRIVILEGES FOR ROLE educore_migrator IN SCHEMA academic
    GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO educore_app;
ALTER DEFAULT PRIVILEGES FOR ROLE educore_migrator IN SCHEMA attendance
    GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO educore_app;
ALTER DEFAULT PRIVILEGES FOR ROLE educore_migrator IN SCHEMA exams
    GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO educore_app;
ALTER DEFAULT PRIVILEGES FOR ROLE educore_migrator IN SCHEMA finance
    GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO educore_app;
ALTER DEFAULT PRIVILEGES FOR ROLE educore_migrator IN SCHEMA subscriptions
    GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO educore_app;
ALTER DEFAULT PRIVILEGES FOR ROLE educore_migrator IN SCHEMA notifications
    GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO educore_app;
ALTER DEFAULT PRIVILEGES FOR ROLE educore_migrator IN SCHEMA learning
    GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO educore_app;
ALTER DEFAULT PRIVILEGES FOR ROLE educore_migrator IN SCHEMA platform
    GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO educore_app;

-- Financial rows are append-only from the runtime role. Corrections are
-- reversals, never deletes or in-place rewrites of approved records. The
-- application does not expose financial deletion, and the database rejects it
-- even if a future bug tries.
REVOKE DELETE ON
    finance.invoices,
    finance.invoice_lines,
    finance.payments,
    finance.payment_allocations,
    finance.reversals,
    finance.reversal_allocations,
    finance.payment_attempts,
    finance.reconciliation_records,
    finance.receipts,
    finance.expenses,
    subscriptions.invoices
FROM educore_app;

-- Class attendance may mark a scheduled session complete, but neither owners
-- nor teachers use the runtime API to rewrite its group, title, location, or
-- scheduled start/end times. Keep that schedule metadata read-only at SQL level.
REVOKE UPDATE ON academic.class_sessions FROM educore_app;
GRANT UPDATE (status) ON academic.class_sessions TO educore_app;

REVOKE UPDATE, DELETE ON finance.reversals FROM educore_app;
REVOKE UPDATE, DELETE ON finance.reversal_allocations FROM educore_app;

-- Audit rows are append-only. Retention cleanup may delete expired rows, but
-- the runtime role must not rewrite history.
REVOKE UPDATE ON platform.audit_logs FROM educore_app;

-- H-01 identity least-privilege (no blanket RLS on identity.*).
-- Accounts are disabled via status updates; sessions are revoked via
-- revoked_at. The runtime role must not hard-delete users or sessions, and
-- must not truncate identity tables even if a future code path tries.
REVOKE DELETE ON
    identity.users,
    identity.sessions
FROM educore_app;

REVOKE TRUNCATE ON ALL TABLES IN SCHEMA identity FROM educore_app;

-- Timed retention of expired/revoked sessions is allowed only through this
-- SECURITY DEFINER helper owned by the migrator. Direct DELETE stays revoked.
CREATE OR REPLACE FUNCTION identity.purge_expired_sessions(p_limit integer DEFAULT 1000)
RETURNS integer
LANGUAGE plpgsql
SECURITY DEFINER
SET search_path = identity, pg_temp
AS $$
DECLARE
    deleted_count integer;
BEGIN
    IF p_limit IS NULL OR p_limit < 1 THEN
        RAISE EXCEPTION 'p_limit must be a positive integer';
    END IF;

    WITH expired AS (
        SELECT id
        FROM identity.sessions
        WHERE (revoked_at IS NOT NULL AND revoked_at < now() - interval '30 days')
           OR (revoked_at IS NULL AND
               (expires_at < now() - interval '30 days' OR idle_expires_at < now() - interval '30 days'))
        ORDER BY COALESCE(revoked_at, expires_at), id
        LIMIT p_limit
        FOR UPDATE SKIP LOCKED
    )
    DELETE FROM identity.sessions s
    USING expired e
    WHERE s.id = e.id;

    GET DIAGNOSTICS deleted_count = ROW_COUNT;
    RETURN deleted_count;
END;
$$;

ALTER FUNCTION identity.purge_expired_sessions(integer) OWNER TO educore_migrator;
REVOKE ALL ON FUNCTION identity.purge_expired_sessions(integer) FROM PUBLIC;
GRANT EXECUTE ON FUNCTION identity.purge_expired_sessions(integer) TO educore_app;

COMMIT;
