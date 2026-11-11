-- EduCore PostgreSQL Row-Level Security.
--
-- Run after the EF Core migrations and db/roles.sql, as the schema owner
-- (educore_migrator) or a superuser:
--
--   psql "$EDUCORE_MIGRATION_CONNECTION" -f db/rls.sql
--
-- Design:
--   * Every tenant-owned table is ENABLE + FORCE row level security.
--   * The normal policy compares tenant_id with the transaction-local
--     app.current_tenant_id setting.
--   * A small number of narrow, pre-tenant lookup policies are explicit. They
--     are enabled only around a verified token/webhook/membership lookup.
--   * Platform operations are limited to tenant discovery and provisioning.
--     There is no general-purpose RLS bypass for application code.
--   * The worker may lease queue rows across tenants. It must set
--     app.current_tenant_id before touching tenant data.
--
-- This file is idempotent because policies are dropped and recreated.

\set ON_ERROR_STOP on

BEGIN;

CREATE SCHEMA IF NOT EXISTS app_private;
REVOKE ALL ON SCHEMA app_private FROM PUBLIC;
GRANT USAGE ON SCHEMA app_private TO educore_app;

CREATE OR REPLACE FUNCTION app_private.current_tenant_id()
RETURNS uuid
LANGUAGE sql
STABLE
PARALLEL SAFE
AS $fn$
    SELECT NULLIF(current_setting('app.current_tenant_id', true), '')::uuid
$fn$;

CREATE OR REPLACE FUNCTION app_private.current_user_id()
RETURNS uuid
LANGUAGE sql
STABLE
PARALLEL SAFE
AS $fn$
    SELECT NULLIF(current_setting('app.current_user_id', true), '')::uuid
$fn$;

CREATE OR REPLACE FUNCTION app_private.flag(setting_name text)
RETURNS boolean
LANGUAGE sql
STABLE
PARALLEL SAFE
AS $fn$
    SELECT COALESCE(NULLIF(current_setting(setting_name, true), '')::boolean, false)
$fn$;

CREATE OR REPLACE FUNCTION app_private.is_platform_operator()
RETURNS boolean
LANGUAGE sql
STABLE
PARALLEL SAFE
AS $fn$
    SELECT app_private.flag('app.is_platform_operator')
$fn$;

CREATE OR REPLACE FUNCTION app_private.is_worker()
RETURNS boolean
LANGUAGE sql
STABLE
PARALLEL SAFE
AS $fn$
    SELECT app_private.flag('app.worker')
$fn$;

REVOKE ALL ON FUNCTION app_private.current_tenant_id() FROM PUBLIC;
REVOKE ALL ON FUNCTION app_private.current_user_id() FROM PUBLIC;
REVOKE ALL ON FUNCTION app_private.flag(text) FROM PUBLIC;
REVOKE ALL ON FUNCTION app_private.is_platform_operator() FROM PUBLIC;
REVOKE ALL ON FUNCTION app_private.is_worker() FROM PUBLIC;
GRANT EXECUTE ON FUNCTION app_private.current_tenant_id() TO educore_app;
GRANT EXECUTE ON FUNCTION app_private.current_user_id() TO educore_app;
GRANT EXECUTE ON FUNCTION app_private.flag(text) TO educore_app;
GRANT EXECUTE ON FUNCTION app_private.is_platform_operator() TO educore_app;
GRANT EXECUTE ON FUNCTION app_private.is_worker() TO educore_app;

-- ---------------------------------------------------------------------------
-- Standard tenant-owned tables.
-- ---------------------------------------------------------------------------

ALTER TABLE tenancy.tenant_sequences ENABLE ROW LEVEL SECURITY;
ALTER TABLE tenancy.tenant_sequences FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS tenant_isolation ON tenancy.tenant_sequences;
CREATE POLICY tenant_isolation ON tenancy.tenant_sequences
    FOR ALL TO educore_app
    USING (tenant_id = app_private.current_tenant_id())
    WITH CHECK (tenant_id = app_private.current_tenant_id());

ALTER TABLE academic.students ENABLE ROW LEVEL SECURITY;
ALTER TABLE academic.students FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS tenant_isolation ON academic.students;
CREATE POLICY tenant_isolation ON academic.students
    FOR ALL TO educore_app
    USING (tenant_id = app_private.current_tenant_id())
    WITH CHECK (tenant_id = app_private.current_tenant_id());

ALTER TABLE academic.groups ENABLE ROW LEVEL SECURITY;
ALTER TABLE academic.groups FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS tenant_isolation ON academic.groups;
CREATE POLICY tenant_isolation ON academic.groups
    FOR ALL TO educore_app
    USING (tenant_id = app_private.current_tenant_id())
    WITH CHECK (tenant_id = app_private.current_tenant_id());

ALTER TABLE academic.enrollments ENABLE ROW LEVEL SECURITY;
ALTER TABLE academic.enrollments FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS tenant_isolation ON academic.enrollments;
CREATE POLICY tenant_isolation ON academic.enrollments
    FOR ALL TO educore_app
    USING (tenant_id = app_private.current_tenant_id())
    WITH CHECK (tenant_id = app_private.current_tenant_id());

ALTER TABLE academic.class_sessions ENABLE ROW LEVEL SECURITY;
ALTER TABLE academic.class_sessions FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS tenant_isolation ON academic.class_sessions;
CREATE POLICY tenant_isolation ON academic.class_sessions
    FOR ALL TO educore_app
    USING (tenant_id = app_private.current_tenant_id())
    WITH CHECK (tenant_id = app_private.current_tenant_id());

ALTER TABLE attendance.attendance_records ENABLE ROW LEVEL SECURITY;
ALTER TABLE attendance.attendance_records FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS tenant_isolation ON attendance.attendance_records;
CREATE POLICY tenant_isolation ON attendance.attendance_records
    FOR ALL TO educore_app
    USING (tenant_id = app_private.current_tenant_id())
    WITH CHECK (tenant_id = app_private.current_tenant_id());

ALTER TABLE exams.exams ENABLE ROW LEVEL SECURITY;
ALTER TABLE exams.exams FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS tenant_isolation ON exams.exams;
CREATE POLICY tenant_isolation ON exams.exams
    FOR ALL TO educore_app
    USING (tenant_id = app_private.current_tenant_id())
    WITH CHECK (tenant_id = app_private.current_tenant_id());

ALTER TABLE exams.exam_questions ENABLE ROW LEVEL SECURITY;
ALTER TABLE exams.exam_questions FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS tenant_isolation ON exams.exam_questions;
CREATE POLICY tenant_isolation ON exams.exam_questions
    FOR ALL TO educore_app
    USING (tenant_id = app_private.current_tenant_id())
    WITH CHECK (tenant_id = app_private.current_tenant_id());

ALTER TABLE exams.exam_marks ENABLE ROW LEVEL SECURITY;
ALTER TABLE exams.exam_marks FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS tenant_isolation ON exams.exam_marks;
CREATE POLICY tenant_isolation ON exams.exam_marks
    FOR ALL TO educore_app
    USING (tenant_id = app_private.current_tenant_id())
    WITH CHECK (tenant_id = app_private.current_tenant_id());

ALTER TABLE finance.invoices ENABLE ROW LEVEL SECURITY;
ALTER TABLE finance.invoices FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS tenant_isolation ON finance.invoices;
CREATE POLICY tenant_isolation ON finance.invoices
    FOR ALL TO educore_app
    USING (tenant_id = app_private.current_tenant_id())
    WITH CHECK (tenant_id = app_private.current_tenant_id());

-- Scheduled paid_amount repair scans allocations across tenants while
-- app.worker is set, then enqueues per-tenant repair jobs.
DROP POLICY IF EXISTS worker_read ON finance.invoices;
CREATE POLICY worker_read ON finance.invoices
    FOR SELECT TO educore_app
    USING (app_private.is_worker());

ALTER TABLE finance.invoice_lines ENABLE ROW LEVEL SECURITY;
ALTER TABLE finance.invoice_lines FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS tenant_isolation ON finance.invoice_lines;
CREATE POLICY tenant_isolation ON finance.invoice_lines
    FOR ALL TO educore_app
    USING (tenant_id = app_private.current_tenant_id())
    WITH CHECK (tenant_id = app_private.current_tenant_id());

ALTER TABLE finance.payments ENABLE ROW LEVEL SECURITY;
ALTER TABLE finance.payments FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS tenant_isolation ON finance.payments;
CREATE POLICY tenant_isolation ON finance.payments
    FOR ALL TO educore_app
    USING (tenant_id = app_private.current_tenant_id())
    WITH CHECK (tenant_id = app_private.current_tenant_id());
DROP POLICY IF EXISTS worker_read ON finance.payments;
CREATE POLICY worker_read ON finance.payments
    FOR SELECT TO educore_app
    USING (app_private.is_worker());

ALTER TABLE finance.payment_allocations ENABLE ROW LEVEL SECURITY;
ALTER TABLE finance.payment_allocations FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS tenant_isolation ON finance.payment_allocations;
CREATE POLICY tenant_isolation ON finance.payment_allocations
    FOR ALL TO educore_app
    USING (tenant_id = app_private.current_tenant_id())
    WITH CHECK (tenant_id = app_private.current_tenant_id());
DROP POLICY IF EXISTS worker_read ON finance.payment_allocations;
CREATE POLICY worker_read ON finance.payment_allocations
    FOR SELECT TO educore_app
    USING (app_private.is_worker());

ALTER TABLE finance.reversals ENABLE ROW LEVEL SECURITY;
ALTER TABLE finance.reversals FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS tenant_isolation ON finance.reversals;
CREATE POLICY tenant_isolation ON finance.reversals
    FOR ALL TO educore_app
    USING (tenant_id = app_private.current_tenant_id())
    WITH CHECK (tenant_id = app_private.current_tenant_id());

ALTER TABLE finance.reversal_allocations ENABLE ROW LEVEL SECURITY;
ALTER TABLE finance.reversal_allocations FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS tenant_isolation ON finance.reversal_allocations;
CREATE POLICY tenant_isolation ON finance.reversal_allocations
    FOR ALL TO educore_app
    USING (tenant_id = app_private.current_tenant_id())
    WITH CHECK (tenant_id = app_private.current_tenant_id());

ALTER TABLE finance.reconciliation_records ENABLE ROW LEVEL SECURITY;
ALTER TABLE finance.reconciliation_records FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS tenant_isolation ON finance.reconciliation_records;
CREATE POLICY tenant_isolation ON finance.reconciliation_records
    FOR ALL TO educore_app
    USING (tenant_id = app_private.current_tenant_id())
    WITH CHECK (tenant_id = app_private.current_tenant_id());

ALTER TABLE finance.receipts ENABLE ROW LEVEL SECURITY;
ALTER TABLE finance.receipts FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS tenant_isolation ON finance.receipts;
CREATE POLICY tenant_isolation ON finance.receipts
    FOR ALL TO educore_app
    USING (tenant_id = app_private.current_tenant_id())
    WITH CHECK (tenant_id = app_private.current_tenant_id());

ALTER TABLE finance.expenses ENABLE ROW LEVEL SECURITY;
ALTER TABLE finance.expenses FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS tenant_isolation ON finance.expenses;
CREATE POLICY tenant_isolation ON finance.expenses
    FOR ALL TO educore_app
    USING (tenant_id = app_private.current_tenant_id())
    WITH CHECK (tenant_id = app_private.current_tenant_id());

ALTER TABLE subscriptions.tenant_subscriptions ENABLE ROW LEVEL SECURITY;
ALTER TABLE subscriptions.tenant_subscriptions FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS tenant_isolation ON subscriptions.tenant_subscriptions;
CREATE POLICY tenant_isolation ON subscriptions.tenant_subscriptions
    FOR ALL TO educore_app
    USING (tenant_id = app_private.current_tenant_id())
    WITH CHECK (tenant_id = app_private.current_tenant_id());

ALTER TABLE subscriptions.invoices ENABLE ROW LEVEL SECURITY;
ALTER TABLE subscriptions.invoices FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS tenant_isolation ON subscriptions.invoices;
CREATE POLICY tenant_isolation ON subscriptions.invoices
    FOR ALL TO educore_app
    USING (tenant_id = app_private.current_tenant_id())
    WITH CHECK (tenant_id = app_private.current_tenant_id());

ALTER TABLE notifications.notifications ENABLE ROW LEVEL SECURITY;
ALTER TABLE notifications.notifications FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS tenant_isolation ON notifications.notifications;
CREATE POLICY tenant_isolation ON notifications.notifications
    FOR ALL TO educore_app
    USING (tenant_id = app_private.current_tenant_id())
    WITH CHECK (tenant_id = app_private.current_tenant_id());

ALTER TABLE notifications.communication_preferences ENABLE ROW LEVEL SECURITY;
ALTER TABLE notifications.communication_preferences FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS tenant_isolation ON notifications.communication_preferences;
CREATE POLICY tenant_isolation ON notifications.communication_preferences
    FOR ALL TO educore_app
    USING (tenant_id = app_private.current_tenant_id())
    WITH CHECK (tenant_id = app_private.current_tenant_id());

ALTER TABLE learning.ai_jobs ENABLE ROW LEVEL SECURITY;
ALTER TABLE learning.ai_jobs FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS tenant_isolation ON learning.ai_jobs;
CREATE POLICY tenant_isolation ON learning.ai_jobs
    FOR ALL TO educore_app
    USING (tenant_id = app_private.current_tenant_id())
    WITH CHECK (tenant_id = app_private.current_tenant_id());

ALTER TABLE learning.video_assets ENABLE ROW LEVEL SECURITY;
ALTER TABLE learning.video_assets FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS tenant_isolation ON learning.video_assets;
CREATE POLICY tenant_isolation ON learning.video_assets
    FOR ALL TO educore_app
    USING (tenant_id = app_private.current_tenant_id())
    WITH CHECK (tenant_id = app_private.current_tenant_id());

ALTER TABLE platform.file_objects ENABLE ROW LEVEL SECURITY;
ALTER TABLE platform.file_objects FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS tenant_isolation ON platform.file_objects;
CREATE POLICY tenant_isolation ON platform.file_objects
    FOR ALL TO educore_app
    USING (tenant_id = app_private.current_tenant_id())
    WITH CHECK (tenant_id = app_private.current_tenant_id());

ALTER TABLE platform.idempotency_records ENABLE ROW LEVEL SECURITY;
ALTER TABLE platform.idempotency_records FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS tenant_isolation ON platform.idempotency_records;
CREATE POLICY tenant_isolation ON platform.idempotency_records
    FOR ALL TO educore_app
    USING (tenant_id = app_private.current_tenant_id())
    WITH CHECK (tenant_id = app_private.current_tenant_id());

ALTER TABLE platform.legal_holds ENABLE ROW LEVEL SECURITY;
ALTER TABLE platform.legal_holds FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS tenant_isolation ON platform.legal_holds;
CREATE POLICY tenant_isolation ON platform.legal_holds
    FOR ALL TO educore_app
    USING (tenant_id = app_private.current_tenant_id())
    WITH CHECK (tenant_id = app_private.current_tenant_id());

-- A platform operator must resolve a hold's tenant before switching the
-- transaction into that tenant to release it. Keep this pre-tenant path
-- read-only; all writes still use the normal tenant-scoped policy.
DROP POLICY IF EXISTS platform_lookup ON platform.legal_holds;
CREATE POLICY platform_lookup ON platform.legal_holds
    FOR SELECT TO educore_app
    USING (app_private.is_platform_operator());

ALTER TABLE platform.retention_runs ENABLE ROW LEVEL SECURITY;
ALTER TABLE platform.retention_runs FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS tenant_isolation ON platform.retention_runs;
CREATE POLICY tenant_isolation ON platform.retention_runs
    FOR ALL TO educore_app
    USING (tenant_id = app_private.current_tenant_id())
    WITH CHECK (tenant_id = app_private.current_tenant_id());

-- ---------------------------------------------------------------------------
-- Tenants: normal tenant self-access, pre-tenant membership discovery for an
-- authenticated user, and narrowly scoped platform provisioning/read access.
-- ---------------------------------------------------------------------------

ALTER TABLE tenancy.tenants ENABLE ROW LEVEL SECURITY;
ALTER TABLE tenancy.tenants FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS tenant_self ON tenancy.tenants;
CREATE POLICY tenant_self ON tenancy.tenants
    FOR ALL TO educore_app
    USING (id = app_private.current_tenant_id())
    WITH CHECK (id = app_private.current_tenant_id());

DROP POLICY IF EXISTS membership_tenant_read ON tenancy.tenants;
CREATE POLICY membership_tenant_read ON tenancy.tenants
    FOR SELECT TO educore_app
    USING (
        app_private.current_user_id() IS NOT NULL
        AND EXISTS (
            SELECT 1
            FROM tenancy.memberships m
            WHERE m.tenant_id = tenancy.tenants.id
              AND m.user_id = app_private.current_user_id()
              AND m.status = 'Active'
        )
    );

DROP POLICY IF EXISTS platform_read ON tenancy.tenants;
CREATE POLICY platform_read ON tenancy.tenants
    FOR SELECT TO educore_app
    USING (app_private.is_platform_operator());

DROP POLICY IF EXISTS platform_provision ON tenancy.tenants;
CREATE POLICY platform_provision ON tenancy.tenants
    FOR INSERT TO educore_app
    WITH CHECK (app_private.is_platform_operator());

DROP POLICY IF EXISTS platform_update ON tenancy.tenants;
CREATE POLICY platform_update ON tenancy.tenants
    FOR UPDATE TO educore_app
    USING (app_private.is_platform_operator())
    WITH CHECK (app_private.is_platform_operator());

-- ---------------------------------------------------------------------------
-- Memberships: tenant-scoped writes/reads plus a pre-tenant self-read used by
-- session resolution. A user can see only their own membership rows before a
-- tenant is selected.
-- ---------------------------------------------------------------------------

ALTER TABLE tenancy.memberships ENABLE ROW LEVEL SECURITY;
ALTER TABLE tenancy.memberships FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS tenant_isolation ON tenancy.memberships;
CREATE POLICY tenant_isolation ON tenancy.memberships
    FOR ALL TO educore_app
    USING (tenant_id = app_private.current_tenant_id())
    WITH CHECK (tenant_id = app_private.current_tenant_id());

DROP POLICY IF EXISTS membership_self_read ON tenancy.memberships;
CREATE POLICY membership_self_read ON tenancy.memberships
    FOR SELECT TO educore_app
    USING (user_id = app_private.current_user_id());

-- ---------------------------------------------------------------------------
-- Invitations: pre-tenant acceptance looks up a hashed token. The application
-- sets app.invitation_lookup only for that one query and then selects the
-- resolved tenant.
-- ---------------------------------------------------------------------------

ALTER TABLE tenancy.invitations ENABLE ROW LEVEL SECURITY;
ALTER TABLE tenancy.invitations FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS tenant_isolation ON tenancy.invitations;
CREATE POLICY tenant_isolation ON tenancy.invitations
    FOR ALL TO educore_app
    USING (tenant_id = app_private.current_tenant_id())
    WITH CHECK (tenant_id = app_private.current_tenant_id());

DROP POLICY IF EXISTS invitation_token_lookup ON tenancy.invitations;
CREATE POLICY invitation_token_lookup ON tenancy.invitations
    FOR SELECT TO educore_app
    USING (app_private.flag('app.invitation_lookup'));

-- ---------------------------------------------------------------------------
-- Exam print assignments: public QR resolution looks up one opaque token before
-- the tenant is known. The token query is read-only and the service immediately
-- switches to the resolved tenant for all other reads.
-- ---------------------------------------------------------------------------

ALTER TABLE exams.exam_print_assignments ENABLE ROW LEVEL SECURITY;
ALTER TABLE exams.exam_print_assignments FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS tenant_isolation ON exams.exam_print_assignments;
CREATE POLICY tenant_isolation ON exams.exam_print_assignments
    FOR ALL TO educore_app
    USING (tenant_id = app_private.current_tenant_id())
    WITH CHECK (tenant_id = app_private.current_tenant_id());

DROP POLICY IF EXISTS print_token_lookup ON exams.exam_print_assignments;
CREATE POLICY print_token_lookup ON exams.exam_print_assignments
    FOR SELECT TO educore_app
    USING (app_private.flag('app.print_lookup'));

-- ---------------------------------------------------------------------------
-- Payment attempts: a provider webhook is verified before the tenant is known.
-- The webhook lookup is read-only; processing immediately switches to the
-- resolved tenant and all writes are tenant-scoped.
-- ---------------------------------------------------------------------------

ALTER TABLE finance.payment_attempts ENABLE ROW LEVEL SECURITY;
ALTER TABLE finance.payment_attempts FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS tenant_isolation ON finance.payment_attempts;
CREATE POLICY tenant_isolation ON finance.payment_attempts
    FOR ALL TO educore_app
    USING (tenant_id = app_private.current_tenant_id())
    WITH CHECK (tenant_id = app_private.current_tenant_id());

DROP POLICY IF EXISTS payment_webhook_lookup ON finance.payment_attempts;
CREATE POLICY payment_webhook_lookup ON finance.payment_attempts
    FOR SELECT TO educore_app
    USING (app_private.flag('app.webhook_lookup'));

-- Worker maintenance may cancel abandoned pending attempts across tenants
-- during reconciliation sweeps. Reads still use webhook_lookup / tenant policies.
DROP POLICY IF EXISTS payment_attempt_worker_maintain ON finance.payment_attempts;
CREATE POLICY payment_attempt_worker_maintain ON finance.payment_attempts
    FOR UPDATE TO educore_app
    USING (app_private.is_worker())
    WITH CHECK (app_private.is_worker());

-- ---------------------------------------------------------------------------
-- Audit logs: tenant rows follow normal isolation. Authentication failures and
-- password events happen before a tenant exists, so a null-tenant, user-actor
-- audit row is accepted. Only platform operators can read across tenants.
-- ---------------------------------------------------------------------------

ALTER TABLE platform.audit_logs ENABLE ROW LEVEL SECURITY;
ALTER TABLE platform.audit_logs FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS tenant_isolation ON platform.audit_logs;
CREATE POLICY tenant_isolation ON platform.audit_logs
    FOR ALL TO educore_app
    USING (tenant_id = app_private.current_tenant_id())
    WITH CHECK (tenant_id = app_private.current_tenant_id());

DROP POLICY IF EXISTS global_auth_audit_insert ON platform.audit_logs;
CREATE POLICY global_auth_audit_insert ON platform.audit_logs
    FOR INSERT TO educore_app
    WITH CHECK (
        tenant_id IS NULL AND (
            actor_type = 'User'
            OR (actor_type = 'PlatformOperator' AND app_private.is_platform_operator())
        )
    );

DROP POLICY IF EXISTS platform_read ON platform.audit_logs;
CREATE POLICY platform_read ON platform.audit_logs
    FOR SELECT TO educore_app
    USING (app_private.is_platform_operator());

-- ---------------------------------------------------------------------------
-- Queue tables: the worker holds app.worker for queue leasing only. It must set
-- app.current_tenant_id before executing any tenant-scoped work.
-- ---------------------------------------------------------------------------

ALTER TABLE platform.background_jobs ENABLE ROW LEVEL SECURITY;
ALTER TABLE platform.background_jobs FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS tenant_isolation ON platform.background_jobs;
CREATE POLICY tenant_isolation ON platform.background_jobs
    FOR ALL TO educore_app
    USING (tenant_id = app_private.current_tenant_id())
    WITH CHECK (tenant_id = app_private.current_tenant_id());

DROP POLICY IF EXISTS worker_queue_access ON platform.background_jobs;
CREATE POLICY worker_queue_access ON platform.background_jobs
    FOR ALL TO educore_app
    USING (app_private.is_worker())
    WITH CHECK (app_private.is_worker());

-- Operational cleanup may inspect and delete only expired idempotency rows.
-- Tenant-scoped request reads and writes continue to use tenant_isolation.
DROP POLICY IF EXISTS worker_expired_idempotency_read ON platform.idempotency_records;
CREATE POLICY worker_expired_idempotency_read ON platform.idempotency_records
    FOR SELECT TO educore_app
    USING (app_private.is_worker() AND expires_at < now());

DROP POLICY IF EXISTS worker_expired_idempotency_delete ON platform.idempotency_records;
CREATE POLICY worker_expired_idempotency_delete ON platform.idempotency_records
    FOR DELETE TO educore_app
    USING (app_private.is_worker() AND expires_at < now());

ALTER TABLE platform.outbox_events ENABLE ROW LEVEL SECURITY;
ALTER TABLE platform.outbox_events FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS tenant_isolation ON platform.outbox_events;
CREATE POLICY tenant_isolation ON platform.outbox_events
    FOR ALL TO educore_app
    USING (tenant_id = app_private.current_tenant_id())
    WITH CHECK (tenant_id = app_private.current_tenant_id());

DROP POLICY IF EXISTS worker_outbox_access ON platform.outbox_events;
CREATE POLICY worker_outbox_access ON platform.outbox_events
    FOR ALL TO educore_app
    USING (app_private.is_worker())
    WITH CHECK (app_private.is_worker());

-- ---------------------------------------------------------------------------
-- Retention policies: tenant rows are isolated; platform operators manage the
-- global fallback rows (tenant_id IS NULL).
-- ---------------------------------------------------------------------------

ALTER TABLE platform.retention_policies ENABLE ROW LEVEL SECURITY;
ALTER TABLE platform.retention_policies FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS tenant_isolation ON platform.retention_policies;
CREATE POLICY tenant_isolation ON platform.retention_policies
    FOR ALL TO educore_app
    USING (tenant_id = app_private.current_tenant_id())
    WITH CHECK (tenant_id = app_private.current_tenant_id());

DROP POLICY IF EXISTS global_policy_read ON platform.retention_policies;
CREATE POLICY global_policy_read ON platform.retention_policies
    FOR SELECT TO educore_app
    USING (tenant_id IS NULL);

DROP POLICY IF EXISTS platform_global_policy ON platform.retention_policies;
CREATE POLICY platform_global_policy ON platform.retention_policies
    FOR ALL TO educore_app
    USING (tenant_id IS NULL AND app_private.is_platform_operator())
    WITH CHECK (tenant_id IS NULL AND app_private.is_platform_operator());

COMMIT;
