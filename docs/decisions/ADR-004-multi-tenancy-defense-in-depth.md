# ADR-004 - Multi-tenancy defense in depth (EF filters + RLS)

- **Status:** Accepted for implementation (owner-approved 2026-10-27; production prerequisites in section 9.4)
- **Date:** 2026-10-27
- **Decision owner:** Project Owner (legal name not recorded in the repository)
- **Source authority:** Binding D1; baseline section 6; sections 5, 9, 11, 12
- **Traceability:** lines 33, 40, 316-335, 426-483, 981-1002, 1319-1342

## 1. Context

Tenant isolation is the most critical security boundary in EduCore. A shared
PostgreSQL database with module schemas means a missing predicate, a raw Dapper
query, a background job, a report, or a cache key can expose another tenant's
data. The source requires two independent enforcement layers: EF Core Global
Query Filters plus a SaveChanges interceptor, and PostgreSQL Row-Level Security
(RLS).

## 2. Decision

### Binding input (D1)

- Tenant context and `permissionsVersion` are verified against an active
  membership on **each request** (line 33).
- A client-supplied `tenantId` header or body field is not trusted by itself; the
  server must verify active membership before establishing tenant context
  (line 453).

### Baseline (pending ADR approval)

- **Shared database:** module-specific schemas; `tenant_id` on all tenant-owned
  tables (lines 430-431).
- **Application layer:**
  - every entity implementing `ITenantScoped` receives an EF Core Global Query
    Filter: `builder.HasQueryFilter(e => e.TenantId == _tenantContext.TenantId)`
    (line 433);
  - a mandatory `TenantSaveChangesInterceptor` stamps `TenantId` from the
    verified `ITenantContext` on `Added` entities and blocks mutation of
    `TenantId` or saving a mismatched `TenantId` (line 434).
- **Database layer:**
  - `ENABLE ROW LEVEL SECURITY` and `FORCE ROW LEVEL SECURITY` on tenant-owned
    tables (line 436);
  - set `app.current_tenant_id` transaction-locally with
    `SELECT set_config('app.current_tenant_id', @tenantId, true)` (lines
    437-440);
  - RLS policy with both `USING` and `WITH CHECK`:
    `tenant_id = current_setting('app.current_tenant_id', true)::uuid`
    (line 438);
  - the application role must not own tables and must not have `BYPASSRLS` or
    superuser; migrations use a separate role; platform operations use a
    separate, tightly controlled path (line 439);
  - missing tenant context must fail closed, never silently disable isolation
    (line 441).
- **Trusted tenant context flow** (lines 445-451):
  1. authenticate the user;
  2. resolve the tenant from the authenticated server-side session plus a
     server-validated membership lookup;
  3. verify the membership is active and the session's `permissionsVersion`
     equals the membership's current `permissions_version`;
  4. populate a strongly typed scoped `ITenantContext`;
  5. apply EF filters and PostgreSQL `app.current_tenant_id`;
  6. verify ownership of referenced foreign-key IDs within the same tenant
     (composite FKs `(tenant_id, id)` where critical);
  7. test cross-tenant read, update, delete, and action attempts.
- **Mandatory isolation tests** (lines 474-483):
  - Tenant A cannot list/fetch Tenant B's student through EF Core **or** Dapper;
  - Tenant A cannot update/delete Tenant B's student by guessing a UUID;
  - Tenant A cannot register a payment/allocation against Tenant B's invoice;
  - staff cannot perform owner-only operations;
  - disabled membership/revoked permission loses access on the next request;
  - background jobs carry explicit tenant scope and configure `ITenantContext`
    and RLS before executing;
  - reports/exports apply the same tenant filters;
  - cache keys include `tenantId` and authorization scope.

### Proposed recommendation (NOT approved)

None. The source selects the two-layer model. The items below are blocking
clarifications, not proposed design changes.

## 3. Consequences

- Two independent layers reduce the chance that a missing application predicate
  leaks data, at the cost of significant implementation and operational
  complexity.
- Every tenant-scoped database operation must run with a valid tenant context;
  otherwise it fails closed.
- Raw SQL/Dapper is covered by RLS but still must be parameterised and tested.
- Connection pooling and `PgBouncer` require transaction-local context; a
  session-level setting would leak across tenants.
- Platform-level operations, migrations, retention, reporting, and health checks
  need explicitly designed paths that do not weaken tenant isolation.
- Background jobs and exports become security-sensitive execution paths, not
  just batch utilities.

## 4. Alternatives considered

- **Schema-per-tenant or database-per-tenant:** not addressed by the source;
  the baseline is a shared database with module schemas.
- **Application-layer filtering only:** explicitly rejected by the
  defense-in-depth requirement (lines 430-441).
- **RLS only without EF filters:** not the selected model; the source requires
  both layers.
- **`BYPASSRLS` application role:** explicitly prohibited (line 439).

**TBD:** record the actual alternatives and rationale before acceptance. This
review does not select a different tenancy model.

## 5. Open decisions / TBD (blocking)

| ID | Open item | Exact clarification needed |
|---|---|---|
| 004-A | Bootstrap tables and RLS | `identity.users` is global (line 345); `identity.sessions` stores `tenant_id` but must be read before tenant context exists (lines 346, 493); `tenancy.memberships` is needed to validate the session (line 447); `tenancy.tenants` is the tenant root (line 347). Which of these tables are RLS-exempt or have a special bootstrap policy, and how does the application role access them without `BYPASSRLS`? |
| 004-B | Tenant-root policy | The generic policy uses `tenant_id` (line 438), but `tenancy.tenants` uses `id` as the tenant identifier (line 347). Approve the RLS policy and EF filter for the tenant root. |
| 004-C | Platform/global access | Line 439 permits "a separate, tightly controlled path for platform-level operations" but does not define it. Which operations use it, what role/connection does it use, how is it authorized/audited, and how is `BYPASSRLS` avoided? |
| 004-D | Platform table scope | `platform.audit_logs` is "tenant and/or platform scope" (line 360); `platform.background_jobs` is "usually tenant scoped" (line 363); `platform.outbox_events` is "scope according to event" (line 362); the blanket rule requires `tenant_id UUID NOT NULL` (line 372). Approve nullable tenant scope, separate tables, or another model. |
| 004-E | `set_config` lifecycle | `set_config(..., true)` is transaction-local. Line 437 says "when opening a database connection or transaction"; line 440 requires the same transaction/connection scope. Confirm that every tenant-scoped command runs inside an explicit transaction with the setting applied, or approve a connection/command interceptor. Define the fail-closed error when context is absent. |
| 004-F | PgBouncer/pooling | Confirm the pooling mode (transaction vs session) and how the tenant setting is applied per transaction. Session-level `SET` would leak across tenants. |
| 004-G | Migrations/backfills | Which role runs migrations and data backfills? How are `FORCE ROW LEVEL SECURITY` and the non-owner application role handled during DDL and backfill? |
| 004-H | Global retention | D8 requires a tenant-scoped retention job (line 49), but identity users, sessions, platform audit, and platform jobs are global or mixed. Define how global retention runs without violating RLS. |
| 004-I | Reporting/Materialized Views | Reports must apply the same tenant filters (lines 481-482, 987), but Materialized Views are proposed for reporting (line 853). Define the access path and prove tenant isolation for MVs/read models. |
| 004-J | Cross-tenant FK verification | Composite FKs `(tenant_id, id)` are required "where critical" (line 450), but the schema map does not define them for every relationship. Approve the critical relationships and constraints. |
| 004-K | Session/membership mismatch | Line 447 allows "reject with 401/403 or re-establish the session context according to the revocation policy." Which response/policy applies when `permissionsVersion` changes? |
| 004-L | Platform administrators | Section 6.3 requires platform-admin privileges distinct from tenant admins (line 472), but no platform-admin identity/provisioning/audit model exists. Is platform administration in the MVP? If yes, approve the model. |
| 004-M | Database roles/grants | Define the role names, ownership, grants, and connection strings for application, migrations, read-only reporting, and platform operations. |
| 004-N | Test harness | How do integration tests create the non-owner application role, migration role, RLS policies, and cross-tenant fixtures with Testcontainers? |
| 004-O | Cache | No cache is in the MVP, but future cache keys must include tenant/authorization scope (line 483). Confirm the rule before any cache is added. |
| 004-P | Tenant termination | How does tenant termination/deletion interact with RLS, FKs, retention, and platform access? See ADR-012. |
| 004-Q | Payment webhook before tenant context | Line 795 requires idempotency for external payment webhooks; line 361 makes `platform.idempotency_records` tenant-scoped; line 413 keys on `tenant_id`; line 441 fails closed without context. How is the tenant resolved from a signed provider event before RLS and idempotency apply? Which role handles the pre-tenant lookup, and how is that path audited? See report P1-17. |

## 6. Security and operational impact

- This is the highest-risk ADR. A defect can expose student, attendance,
  financial, or staff data across tenants.
- RLS does not protect data copied into reports, caches, exports, logs, or AI
  context; each derived copy needs its own tenant/authorization control.
- The application role must be least-privilege; migrations and platform
  operations must be separately authorized and audited.
- Test coverage must include EF Core, Dapper, raw SQL, background jobs, reports,
  exports, and cache keys (lines 474-483).
- Health checks must not require tenant context or leak tenant data.
- Incident response must include a cross-tenant exposure runbook (line 1046).

## 7. Review trigger

Revisit this ADR if:

- A cross-tenant access test fails or an incident occurs.
- A new table, module, report, export, job, or cache is added.
- Platform administration is introduced or expanded.
- PostgreSQL/Npgsql/PgBouncer behaviour changes.
- A module is extracted into a separate service or database.
- Performance testing shows RLS/filter overhead is material.

## 8. Traceability

- Binding D1: line 33.
- Tenant/schema ownership: lines 316-335.
- Defense-in-depth model: lines 426-441.
- Trusted tenant context: lines 443-453.
- Mandatory isolation tests: lines 474-483.
- Retention/jobs/reports: lines 40, 49, 481-483.
- Security baseline: lines 981-1002.
- ADR requirement: lines 1319-1342.
## 9. Owner acceptance record — 2026-10-27

**Status:** Accepted for implementation by the Project Owner on 2026-10-27.
**Approval record:** `OWNER-DECISION-ADDENDUM-2026-10-27.md` sections 3 and 8.
Sections 1-8 above are preserved.

### 9.1 Existing architecture text

D1 requires server-side BFF sessions and verified tenant context. Tenant
isolation uses ASP.NET Core authorization, EF Core global query filters,
PostgreSQL RLS, tenant-scoped foreign keys, transaction-local tenant context, and
cross-tenant coverage. A missing tenant context fails closed. A separate,
tightly controlled platform path is allowed but must be audited. Section 2 above
is unchanged.

### 9.2 Owner-approved clarifications

- Tenant provisioning is platform-team-only, with atomic owner membership.
- Tenant types are private teacher and education center. Schools, parent
  accounts, and parent login are out of MVP.
- Platform operators use separate, narrowly scoped, audited identities. They are
  not tenant data superusers.
- No general-purpose RLS bypass is created.
- Session lookup is narrow and occurs before tenant context. Active membership
  and `permissionsVersion` are verified on every request.

### 9.3 Implementation details

| Open item | Disposition |
|---|---|
| 004-A | `identity.users` and `identity.sessions` are global, non-RLS tables; `tenancy.memberships` has a bootstrap policy for the current user and the current tenant; `tenancy.tenants` is filtered by `id`. |
| 004-B | Tenant-root policy: `id = nullif(current_setting('app.current_tenant_id', true), '')::uuid`. |
| 004-C | A separate `educore_platform` role and connection handle provisioning, webhook tenant resolution, and platform audits. The role has explicit grants and no `BYPASSRLS`; operations are audited. |
| 004-D | `platform.audit_logs`, `outbox_events`, and `background_jobs` use nullable `tenant_id`; tenant rows are visible under the tenant policy, global rows only under the platform role. |
| 004-E | Every authenticated tenant request opens an explicit transaction; the application sets `app.current_tenant_id` and `app.current_user_id` transaction-locally. Missing tenant context throws and returns 403/500 without a tenant query. |
| 004-F | Direct PostgreSQL connections are used initially; no PgBouncer. Any future transaction pooler must preserve transaction-local settings. |
| 004-G | `educore_owner` owns schemas and runs migrations; `educore_app` and `educore_platform` are non-owner roles. `FORCE ROW LEVEL SECURITY` is applied to tenant tables. |
| 004-H | Global retention uses the platform role and explicit retention tables; tenant jobs run with tenant context. |
| 004-I | Reports use tenant-scoped SQL; no materialized views are exposed in the MVP. |
| 004-J | Critical relationships use `UNIQUE (tenant_id, id)` targets and composite FKs, including enrollments, attendance, invoice lines, payments, allocations, exams, and sessions. |
| 004-K | A `permissionsVersion` mismatch revokes the session and returns 401; the user must authenticate again. |
| 004-L | Platform administrators are separate platform-operator identities with audited, narrow permissions. |
| 004-M | Roles: `educore_owner` (DDL), `educore_app` (tenant operations), `educore_platform` (platform operations), optional `educore_report` (read-only). |
| 004-N | The integration-test harness for roles/RLS is documented but not added because tests were not authorized. |
| 004-O | No cache is used. Any future cache key must include tenant and authorization scope. |
| 004-P | Tenant termination is a soft administrative state in the MVP; financial and audit records remain subject to retention and legal hold. |
| 004-Q | Paymob webhook signature is verified first; the provider order/attempt is resolved through the platform lookup; tenant context is then set before idempotency and finance writes. |

### 9.4 Remaining TBD / external prerequisites

- `db/roles.sql` and the RLS migration are generated but **not applied**. The
  data dictionary must be approved first.
- Cross-tenant and RLS verification tests are not run. No isolation claim beyond
  code inspection is made.
- Tenant termination hard-delete semantics and legal-hold release remain subject
  to legal review.
- The platform-role grants require review against the deployed PostgreSQL
  version.

### 9.5 Acceptance effect

Accepted for implementation. Production isolation certification requires the
unrun verification suite and applied role/RLS migrations.
