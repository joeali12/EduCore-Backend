# EduCore Backend Implementation Plan — 2026-10-27

**Goal:** Implement the owner-approved EduCore backend and web-platform foundation in the existing repository without changing the architecture source document, without deploying, and without creating paid resources.

**Architecture:** Modular monolith in C#/.NET 10 with ASP.NET Core, PostgreSQL 17, EF Core 10 + Dapper, a PostgreSQL outbox/background-job queue using `FOR UPDATE SKIP LOCKED`, server-side BFF sessions, PostgreSQL RLS plus EF Core tenant filters, and provider adapters behind configuration.

**Tech stack:** .NET 10, ASP.NET Core, EF Core 10/Npgsql, PostgreSQL 17, Dapper, ClosedXML, Open XML SDK, QRCoder, OpenTelemetry, AWS SDKs for S3/SES/CloudFront, Paymob/SMS Misr/Meta WhatsApp/OpenAI HTTP adapters.

**Owner constraints:**
- No tests are added or run in this task unless explicitly requested.
- No cloud resources, deployments, paid services, live messages, or live card charges.
- No production credentials are used or invented.
- The architecture source document remains byte-for-byte unchanged.
- Q1–Q3 are resolved by the owner record in `docs/decisions/OWNER-DECISION-ADDENDUM-2026-10-27.md`.

---

## Task 1 — Record owner decisions

**Files:**
- Create: `docs/decisions/OWNER-DECISION-ADDENDUM-2026-10-27.md`
- Modify: `docs/decisions/DECISION-PACKAGE-2026-10-27.md`
- Modify: `docs/decisions/README.md`
- Modify: `docs/decisions/ADR-001` through `ADR-015`

**Steps:**
1. Record approval of v2.1 in full, Section 0.1 precedence, Project Owner, 2026-10-27.
2. Record individual ADR acceptance and phase gates.
3. Record D3 real-provider clarification, retention rule, provider defaults, finance rules, performance targets, security/operations targets, and phase scope.
4. Map Q1–Q28 to answers; mark only genuine legal/provider-account/procurement dependencies TBD.
5. Preserve historical review findings and original architecture text.
6. Verify source SHA-256 remains `07024b761a30572fdb37b72516796fdbd3e65c1bb4dcb57f8d257479c0a517e8`.

## Task 2 — Foundation

**Files:**
- Create: `EduCore.sln`, `global.json`, `Directory.Build.props`, `Directory.Packages.props`, `.editorconfig`, `.gitignore`
- Create: `src/EduCore.Domain`, `src/EduCore.Application`, `src/EduCore.Infrastructure`, `src/EduCore.Contracts`, `src/EduCore.Api`, `workers/EduCore.Worker`
- Create: `docker-compose.yml`, `src/EduCore.Api/Dockerfile`, `.env.example`

**Steps:**
1. Scaffold the solution and project references.
2. Add shared build settings and pinned package versions.
3. Add local PostgreSQL 17/MinIO compose setup.
4. Add health checks, Problem Details, OpenAPI, request logging, and configuration validation.
5. Build the solution with the local .NET 10 SDK.

## Task 3 — Persistence, tenancy, and RLS

**Files:**
- Create: `src/EduCore.Domain/Common/*`
- Create: `src/EduCore.Infrastructure/Persistence/EduCoreDbContext.cs`
- Create: `src/EduCore.Infrastructure/Persistence/Configurations/*`
- Create: `src/EduCore.Infrastructure/Persistence/Interceptors/*`
- Create: `src/EduCore.Infrastructure/Persistence/TenantContext.cs`
- Create: `db/roles.sql`
- Create: EF migrations and RLS migration

**Steps:**
1. Implement entities for identity, tenancy, academic, attendance, finance, subscriptions, notifications, learning, and platform.
2. Configure schemas, composite uniqueness, tenant FKs, checks, indexes, and `xmin` concurrency.
3. Implement EF Core global query filters and `TenantSaveChangesInterceptor`.
4. Implement tenant transaction middleware that sets `app.current_tenant_id` transaction-locally.
5. Add RLS policies and a separate platform role path; no general-purpose application bypass.
6. Generate the initial migration and add RLS SQL.
7. Build without applying migrations.

## Task 4 — Authentication and tenant provisioning

**Files:**
- Create: `src/EduCore.Infrastructure/Authentication/*`
- Create: `src/EduCore.Application/Modules/Identity/*`
- Create: `src/EduCore.Api/Endpoints/AuthEndpoints.cs`
- Create: `src/EduCore.Api/Endpoints/PlatformEndpoints.cs`

**Steps:**
1. Implement server-side session lookup before tenant context.
2. Implement login, logout, session rotation, tenant switching, password reset, and invitations.
3. Implement CSRF protection for cookie-authenticated state-changing requests.
4. Implement platform-only tenant provisioning with atomic owner membership.
5. Implement the role/permission matrix and `permissionsVersion` checks.
6. Implement audited platform operations.

## Task 5 — Academic, attendance, and exams

**Files:**
- Create: `src/EduCore.Application/Modules/Academic/*`
- Create: `src/EduCore.Application/Modules/Attendance/*`
- Create: `src/EduCore.Api/Endpoints/StudentsEndpoints.cs`
- Create: `src/EduCore.Api/Endpoints/GroupsEndpoints.cs`
- Create: `src/EduCore.Api/Endpoints/AttendanceEndpoints.cs`
- Create: `src/EduCore.Api/Endpoints/ExamsEndpoints.cs`

**Steps:**
1. Implement students with tenant-scoped unique codes and keyset pagination.
2. Implement groups, enrollments, and class sessions.
3. Implement attendance upsert and correction with audit.
4. Implement exam authoring, marks, approval, and print assignments.
5. Implement opaque QR tokens with hashed server-side lookup and tenant scoping.
6. Implement HTML print templates and `.docx` import/export.

## Task 6 — Finance and subscriptions

**Files:**
- Create: `src/EduCore.Application/Modules/Finance/*`
- Create: `src/EduCore.Application/Modules/Subscriptions/*`
- Create: `src/EduCore.Api/Endpoints/FinanceEndpoints.cs`
- Create: `src/EduCore.Api/Endpoints/SubscriptionEndpoints.cs`

**Steps:**
1. Implement invoices, invoice lines, payments, allocations, receipts, expenses, reversals, attempts, and reconciliation records.
2. Enforce partial payment, reject overpayment, allocation invariants, row locks, and deterministic lock order.
3. Derive overdue from due date and balance; keep explicit status transitions.
4. Implement idempotency for payment creation and provider events.
5. Implement online/cash payment separation.
6. Implement subscription billing with the five-day grace period and soft suspension of new paid operations only.

## Task 7 — Reporting, imports/exports, and retention

**Files:**
- Create: `src/EduCore.Application/Modules/Reporting/*`
- Create: `src/EduCore.Infrastructure/ImportExport/*`
- Create: `src/EduCore.Infrastructure/Retention/*`
- Create: `src/EduCore.Api/Endpoints/ReportsEndpoints.cs`
- Create: `src/EduCore.Api/Endpoints/RetentionEndpoints.cs`

**Steps:**
1. Implement dashboard/report read models.
2. Implement `.xlsx` student import/export and payment report download with formula-injection protection.
3. Implement `.docx` import/export where practical.
4. Implement configurable retention policies, legal holds, dry-run reporting, audit, and financial-deletion blocking.
5. Implement academic-year-plus-two-months ordinary-data retention.

## Task 8 — AI and provider adapters

**Files:**
- Create: `src/EduCore.Application/Abstractions/Providers/*`
- Create: `src/EduCore.Infrastructure/Providers/*`
- Create: `src/EduCore.Application/Modules/Learning/*`
- Create: `src/EduCore.Api/Endpoints/AiEndpoints.cs`

**Steps:**
1. Implement `IPaymentProvider`, `IEmailProvider`, `ISmsProvider`, `IWhatsAppProvider`, `IObjectStorage`, and `IAiProvider`.
2. Implement Paymob, SES, SMS Misr, Meta WhatsApp Cloud, S3/CloudFront, and OpenAI adapters behind configuration.
3. Implement mock/dev adapters that never claim live delivery.
4. Implement AI exam generation with PII minimization, JSON validation, job state, human approval, quotas, and audit.
5. Implement payment webhook verification, tenant resolution, idempotency, and reconciliation.

## Task 9 — Worker, operations, and production readiness

**Files:**
- Create: `workers/EduCore.Worker/*`
- Create: `src/EduCore.Infrastructure/BackgroundJobs/*`
- Create: `docs/operations/*`
- Create: `.github/workflows/ci.yml`
- Create: `infra/` cost-estimate and deployment notes only

**Steps:**
1. Implement outbox and background-job claiming with `FOR UPDATE SKIP LOCKED`.
2. Implement notification, export, retention, reconciliation, and AI jobs.
3. Implement OpenTelemetry metrics/traces/logs and health checks.
4. Write runbooks for restore, tenant exposure, payment failures, and secret rotation.
5. Add CI build steps; no deployment.
6. Produce a concise AWS cost estimate; create no resources.

## Task 10 — Verification and report

**Execution note — 2026-10-28:** The Project Owner subsequently asked to proceed
with implementation and practical verification. This expressly satisfies the
conditional test authorization above. It supersedes the original Step 3 below
for this execution only; the owner decision addendum and architecture source
remain unchanged.

**Steps:**
1. Build the solution with .NET 10.
2. Verify the architecture source hash.
3. Run the authorized practical tests and record the results; keep all test
   databases disposable and isolated from unrelated local services.
4. Report files changed, implemented scope, provider credentials needed, legal/procurement dependencies, performance evidence (none), and remaining gaps.

### Verification record — 2026-10-28

- Release solution build: passed, 0 warnings, 0 errors.
- PostgreSQL 17 Testcontainers integration suite: 19 passed, 0 failed. The
  database is created and disposed by the test fixture; no existing local
  database or unrelated Docker service is used.
- NuGet vulnerability listing: no vulnerable packages reported by the
  configured NuGet source at verification time.
- Architecture source SHA-256: `07024b761a30572fdb37b72516796fdbd3e65c1bb4dcb57f8d257479c0a517e8`.
- This is local build and integration evidence only. It does not establish
  provider sandbox acceptance, production performance, deployment readiness,
  backup restoration, or legal/accounting compliance.

### Remaining implementation and release gates

- The worker processes AI, notifications, subscription evaluation, retention
  object deletion, payment reconciliation, and payment report exports. A
  15-minute scheduler enqueues tenant-scoped reconciliation jobs for configured
  providers (bounded to 1,000 attempts per sweep); terminal outcomes use the
  same idempotent accounting/integrity path as verified webhooks. Payment
  workbook exports are queued, audited, stored privately, downloadable through
  10-minute signed URLs, and deleted after 24 hours. These paths have focused
  integration tests, but the current sandbox prevented the test runner from
  starting; they are build-verified only in this execution. Operations cadence
  and dead-letter procedures still require production-ops ownership under
  ADR-007.
- Ordinary-data retention now covers eligible groups, completed sessions,
  attendance, enrollments, exams/questions/marks/print assignments, and
  uploaded file/video objects. Platform operators can list, apply, and release
  audited tenant legal holds. File deletion is queued; worker deletion uses
  private storage outside DB transactions, retries idempotently, and coordinates
  with FileObject/VideoAsset legal holds. This code still needs a reviewed dry
  run and legal approval before retention is enabled in production.
- The repository contains the backend and worker only; it has no web frontend.
- No web frontend is in scope for this backend repository; the project owner
  confirmed the frontend is handled separately.
- The data dictionary still requires owner approval before applying the
  migration to any persistent environment. Tests apply migrations only to
  disposable PostgreSQL 17 containers; no persistent database was migrated.
- Live launch still requires provider accounts/secrets and sandbox validation,
  qualified legal/accounting review for minors' data and financial retention,
  the 200 RPS/p95/p99 target-environment test, and an isolated backup-restore
  exercise. No paid infrastructure, deployment, live message, or live payment
  was used in this execution.

### Verification update — 2026-10-28

- Fixed runtime DI composition for the worker's subscription dependency; the
  API had compiled but previously failed during host startup.
- Release build: passed, 0 warnings, 0 errors.
- PostgreSQL 17 disposable-container integration suite: 26 passed, 0 failed.
  Coverage includes file-retention deletion, legal-hold protection during
  queued deletion, platform legal-hold create/list/release auditing and RLS
  isolation, provider sandbox DI validation, and payment-report auditing.
- Added a read-only RLS pre-tenant policy for platform legal-hold lookup. Tenant
  writes and updates remain tenant-scoped; the integration test confirms that a
  different tenant cannot read the hold.
- Added provider-status reconciliation with a disposable provider test: pending
  leaves payment and invoice balances unchanged; a provider-reported paid state
  is applied once, and repeated reconciliation is idempotent.
- API runtime smoke: Development host started successfully; `/health/live`
  returned `Healthy`, and `/openapi/v1.json` returned an OpenAPI 3.1.1 document.
  Database readiness and authenticated tenant workflows were not exercised by
  this smoke run.
- Architecture source SHA-256 remains
  `07024b761a30572fdb37b72516796fdbd3e65c1bb4dcb57f8d257479c0a517e8`.

### Final verification update — 2026-10-28

- Re-ran the complete Release integration suite from the current project
  environment: 31 passed, 0 failed, 0 skipped. The Testcontainers PostgreSQL
  fixture and VSTest local socket both worked in this run; the earlier sandbox
  failures above are preserved as historical attempts and are superseded by
  this successful verification.
- Added per-test database reset for the shared PostgreSQL class fixture so
  queued jobs and payment attempts created by one test cannot affect another.
- Fixed the worker transaction to set its transaction-local worker flag while
  processing jobs, in addition to queue leasing. Operational cleanup now has
  the RLS worker context required for outbox and queue cleanup.
- Kept idempotency cleanup restricted to expired rows. Its bounded delete no
  longer uses `FOR UPDATE SKIP LOCKED`, which would require granting the worker
  an update-row policy; worker permissions remain limited to reading/deleting
  expired idempotency records.
- Release build re-run: passed, 0 warnings, 0 errors. Architecture source
  SHA-256 remains
  `07024b761a30572fdb37b72516796fdbd3e65c1bb4dcb57f8d257479c0a517e8`.

### Implementation and verification update — 2026-10-28

- Added a recurring worker reconciliation sweep and per-attempt tenant jobs.
  The scheduler uses a PostgreSQL advisory lock per 15-minute slot, the narrow
  pre-tenant payment-attempt lookup policy, and slot-based idempotency keys to
  avoid duplicate jobs across worker instances. Provider calls stay outside
  accounting transactions; pending responses do not change payment balances.
- Changed student and payment workbook generation to accepted export jobs, with
  tenant-scoped status endpoints, private object storage, audited short-lived
  signed URLs, and delayed deletion for 24-hour artifact expiry. Workbook values
  continue to use formula-injection protection. Cleanup defers while either
  export type remains queued or running.
- Added a daily, platform-scoped operational cleanup job. It deletes expired or
  revoked sessions, terminal jobs, and published/failed outbox rows past 30
  days in bounded batches with continuation jobs. It also removes expired
  idempotency records with worker RLS limited to expired rows. It leaves
  financial records, audit logs, active jobs, and pending outbox events
  untouched.
- Added integration coverage for scheduler enqueue/deduplication and
  pending-result safety, plus export enqueue, worker generation, private
  download ticket issuance, expiry cleanup scheduling, and the 30-day
  operational cleanup window, including preservation of unexpired idempotency
  records. These focused tests compile but could not be executed in this
  sandbox because VSTest failed to open its local communication socket; no test
  cases ran in this verification attempt.
- Release build commands:
  `DOTNET_ROOT=/home/youssef/.dotnet /home/youssef/.dotnet/dotnet restore EduCore.slnx -p:NuGetAudit=false -m:1 -nodeReuse:false`
  and
  `DOTNET_ROOT=/home/youssef/.dotnet /home/youssef/.dotnet/dotnet build EduCore.slnx -c Release --no-restore -m:1 -nodeReuse:false`
  — restore succeeded and the Release build passed with 0 warnings and 0
  errors. NuGet vulnerability data was unavailable from `api.nuget.org`, so
  vulnerability auditing was disabled for this offline build and is not
  claimed as verified.
- Rebuilt after the operational cleanup and idempotency RLS changes: passed,
  0 warnings, 0 errors. Retried the Release test command; VSTest again aborted
  before executing cases with `SocketException (13): Permission denied`, so
  this run had 0 passed and 0 failed tests (0 executed).
- Final review found and fixed export cleanup handling for long-running student
  exports and added a focused deferral assertion. The final Release build passed
  with 0 warnings and 0 errors; the final test attempt again failed before
  starting cases for the same sandbox socket restriction.
- Verification retry: Docker CLI is installed, but `/var/run/docker.sock` is
  owned by `nobody:nobody` with mode `0660`; the current `youssef` user is not in
  that group, and Docker reports permission denied. The test runner independently
  fails when creating its local TCP listener with `SocketException (13):
  Permission denied`. This sandbox has no effective Linux capabilities, so a
  disposable Testcontainers PostgreSQL run cannot be started here. The full
  Release test command was retried and executed 0 test cases (0 passed, 0
  failed); no test pass is claimed. Release build passed again with 0 warnings
  and 0 errors. Architecture SHA-256 remains
  `07024b761a30572fdb37b72516796fdbd3e65c1bb4dcb57f8d257479c0a517e8`.
- Test command:
  `DOTNET_ROOT=/home/youssef/.dotnet /home/youssef/.dotnet/dotnet test EduCore.slnx -c Release --no-build --no-restore -m:1 -nodeReuse:false`
  — aborted before tests started. The sandbox denied the TCP socket required
  by the VSTest host (`SocketException: Permission denied`); 0 tests passed and
  0 failed because no test cases executed. The new integration tests are not
  claimed as runtime-verified.
- Architecture source SHA-256 remains
  `07024b761a30572fdb37b72516796fdbd3e65c1bb4dcb57f8d257479c0a517e8`.

### Remediation verification record — 2026-10-31

This record covers the review findings F-01 through F-13 and coverage gap G-01.
All changes are in the current working tree. No commit, push, deployment,
persistent/shared database migration, cloud resource, live provider call,
payment, message, or external paid operation was performed. The checkout has no
usable Git repository (`.git` contains only `dotnet-projectdata`), so branch,
diff, commit, and PR provenance cannot be produced from this workspace.

#### Finding outcomes

| Finding | Outcome | Implementation and focused evidence |
|---|---|---|
| F-01 | Fixed | Dashboard, monthly finance, payment detail, and payment export derive net retained amounts from allocation reversal totals and expose gross and reversals. Tests: `Partially_reversed_payment_reports_net_amount_with_gross_and_reversals`, `Fully_reversed_payment_reports_zero_and_derived_reversed_status_without_rewriting_original_fields`. |
| F-02 | Fixed | `EnumValues.Parse`/`ParseRequired` reject undefined numeric enum values via `Enum.IsDefined`; payment creation rejects `"999"` and `"-1"` before any payment, allocation, attempt, invoice, or idempotency write. Test: `Undefined_payment_method_is_rejected_before_any_payment_side_effect`. |
| F-03 | Fixed | Whole finance transactions are wrapped in a three-attempt `40P01` retry with fresh transactions, jitter, and change-tracker clearing; external provider I/O is outside accounting transactions. Tests: `Deadlock_is_retried_with_a_fresh_transaction_and_succeeds_on_the_third_attempt`, `A_fourth_deadlock_is_not_retried`, `Non_deadlock_postgres_errors_are_not_retried`. Retry is fault-injected rather than forced with a live database deadlock. |
| F-04 | Fixed | Idempotency replay compares the request hash first, replays stored status/body for completed records, returns `409` for in-progress concurrent duplicates, and fails closed after expiry or cleanup. Tests: `Completed_payment_retry_returns_the_stored_outcome_and_keeps_the_seven_day_record`, `Reusing_a_completed_idempotency_key_for_a_different_request_is_rejected`, `Expired_idempotency_record_fails_closed_instead_of_replaying_the_payment`, `Missing_idempotency_record_for_an_existing_payment_fails_closed`. |
| F-05 | Fixed | A filtered unique index on `(tenant_id, normalized_email)` for pending invitations is the race guard; service capacity and duplicate checks share the invitation transaction. Tests: `Concurrent_invitations_for_the_same_email_create_one_pending_record`, `Concurrent_invitations_cannot_exceed_the_plan_staff_limit`. |
| F-06 | Fixed | Transaction-scoped PostgreSQL advisory locks enforce student, staff, group-enrollment, and monthly AI quotas; staff counting is distinct by user id/email. Tests: `Concurrent_student_creates_cannot_exceed_the_plan_limit`, `Concurrent_enrollments_cannot_exceed_group_capacity`, `Concurrent_ai_queue_requests_cannot_exceed_the_monthly_quota`, `Concurrent_invitations_cannot_exceed_the_plan_staff_limit`. |
| F-07 | Fixed | Online checkout claims and commits a payment attempt before provider I/O, then finalizes in a separate retryable transaction; delayed providers do not hold invoice or payment locks. Tests: `Provider_io_does_not_hold_accounting_row_locks`, `Provider_failure_is_recorded_and_a_retry_does_not_call_the_provider_again`. |
| F-08 | Fixed | Platform-operator identity no longer bypasses tenant `exams.approve` for direct exam approval or AI draft approval; tests use operators with active tenant memberships. Tests: `Platform_operator_status_does_not_bypass_tenant_exam_approval_permission`, `Platform_operator_status_does_not_bypass_ai_exam_approval_permission`. |
| F-09 | Fixed | Reversals are append-only through a database trigger; payment status/amount are not rewritten; effective amount/status and allocation net values are derived. Tests: `Reversal_rows_cannot_be_updated_or_deleted`, the two reporting tests above, plus existing webhook/overpayment/late-success tests. |
| F-10 | Fixed within deterministic scope | Email, separated/international/Egyptian phone, student-code, and labelled identifier patterns are rejected before AI job persistence or provider dispatch; errors and worker failures do not echo raw input. Tests: privacy theory, `Ai_queue_rejects_personal_data_before_persisting_a_job`, `Worker_rechecks_privacy_before_dispatch_and_never_sends_the_prompt`. Residual limit: free-form names and unlabelled identifiers cannot be detected reliably; provider-side DLP and legal/DPIA approval remain external gates. |
| F-11 | Fixed | Session `LastSeenAt`/`IdleExpiresAt` writes are conditional and atomic, throttled to one write per `Auth:SessionTouchSeconds` (default 60 seconds) while idle expiry remains 60 minutes; revoked sessions are never extended. Test: `Session_touch_is_throttled_and_cannot_extend_a_revoked_session` verifies no write at +10s, one write at +61s, and no extension after logout. |
| F-12 | Fixed | The contradictory `SUBSCRIPTION_PAST_DUE` mapping is removed; `SUBSCRIPTION_SUSPENDED` maps to HTTP 402. Test: `Suspended_subscription_maps_to_payment_required_and_has_no_past_due_alias`. |
| F-13 | Fixed; load gate unmeasured | Rate limiting is configuration-driven. Production defaults stay enabled at 600 requests/minute per client IP. A scoped load-generator allowlist can raise only the configured egress addresses; startup rejects an enabled empty/invalid allowlist or Production enablement without explicit override. Tests are startup smoke cases (three invalid configurations) plus the full API smoke below. The 30-minute 200 RPS gate was **not** run and is not claimed. |
| F-14/G-01 | Fixed | Focused tests were added for every finding plus AI queue/generation and print-token create/resolve/regenerate workflows using the existing .NET/xUnit/PostgreSQL fixture. |

#### Commands and results (Release, disposable PostgreSQL 17)

- `dotnet clean EduCore.slnx -c Release` then
  `dotnet build EduCore.slnx -c Release` — **passed, 0 warnings, 0 errors**.
- `dotnet test EduCore.slnx -c Release --no-build --no-restore` —
  **91 passed, 0 failed, 0 skipped** (Testcontainers `postgres:17-alpine`,
  fixture-created and disposed).
- Focused remediation classes:
  `dotnet test EduCore.slnx -c Release --no-build --no-restore --filter "FullyQualifiedName~SecurityAndFinanceRegressionTests|FullyQualifiedName~AuthAndConcurrencyTests|FullyQualifiedName~CapacityPrivacyAndAiTests|FullyQualifiedName~ReportingAndFinancialAuditTests|FullyQualifiedName~UnitOfWorkRetryTests|FullyQualifiedName~ApiExceptionMappingTests"`
  — **56 passed, 0 failed**.
- `dotnet list EduCore.slnx package --vulnerable --include-transitive` —
  **no vulnerable packages reported by `https://api.nuget.org/v3/index.json`**.
- API smoke on Release binary against a disposable PostgreSQL 17 container:
  `/health/live` → `200 Healthy`; `/health/ready` → `200 Healthy`;
  `/openapi/v1.json` → `200`, OpenAPI `3.1.1`, 64 paths.
- F-13 negative startup smoke (each exited before listening with the expected
  `InvalidOperationException`): Production enabled without override; enabled
  with an empty allowlist; enabled with `not-a-cidr`.
- `dotnet format EduCore.slnx --verify-no-changes` is **not clean**: the
  repository has pre-existing whitespace, import-order, and migration file
  encoding findings. Formatting is not a configured CI gate; no mass
  reformatting was applied. Compiler and analyzer build output is clean.

#### Migration artifact

`20261031210150_RemediationConstraints` adds:

- `i_x_invitations_tenant_id_normalized_email` — filtered unique index on
  `(tenant_id, normalized_email) WHERE status = 'Pending'`.
- `i_x_invitations_tenant_id_status` — supporting lookup index.
- `finance.reject_reversal_mutation()` and trigger
  `prevent_reversal_mutation` blocking `UPDATE`/`DELETE` on `finance.reversals`.

The migration was applied only to disposable Testcontainers databases. No
persistent environment was migrated. Data-dictionary approval is still required
before a real environment migration.

#### Document hashes

- Architecture before remediation and after this record:
  `07024b761a30572fdb37b72516796fdbd3e65c1bb4dcb57f8d257479c0a517e8`
  (unchanged).
- Owner addendum before remediation and after this record:
  `51fccf2e54c42f65e5c22fdc469c9779aab523bd4ecf4355ca7785ef1c871c1d`
  (unchanged).
- Implementation plan before this record:
  `2894bc9a98e8cbb91256d5665fc3625377722574ab5965ebee20da4a5a1a399b`.
  The recomputed post-record value is recorded in the final report; adding this
  section necessarily changes the file hash.

#### Remaining release gates

- No usable Git repository in the checkout: no branch, diff, commit, push, or
  PR provenance; release artifacts cannot be traced to a commit from here.
- Provider sandbox acceptance (Paymob, SES, SMS Misr, WhatsApp, S3, OpenAI) has
  not been run; provider tests use fakes.
- AWS cost authorization and infrastructure provisioning have not been run.
- Qualified legal/accounting review of minors' data, financial retention,
  audit redaction, AI privacy terms, and the data dictionary remains pending.
- The 30-minute 200 RPS / p95 < 300 ms / p99 < 800 ms staging gate is unmeasured.
- The isolated backup/PITR restore exercise and deployment authorization remain
  pending.
- F-04 expired-key HTTP status is currently `400`; the approved idempotency
  decision defines completed replay and in-progress `409` but does not define
  the expired-key status. This remains an owner decision, not a release claim.

### Final remediation verification record - 2026-11-01

This section supersedes the interim command counts, finding details, and
migration-artifact list above. The product changes remain uncommitted working
tree changes. No commit, push, deployment, persistent/shared database
migration, cloud resource, live provider call, payment, message, or other
external paid operation was performed. The only external effect was a
user-approved upgrade of the local gstack tooling; it is not product source
and is not part of the remediation.

#### Final finding outcomes

| Finding | Final outcome | Evidence |
|---|---|---|
| F-01 | Fixed | Dashboard, monthly finance, payment detail, and payment export use net retained amounts after reversals and expose gross and reversals separately. Reporting uses tenant-local day/month boundaries, completed or reversed payments with non-null `PaidAt`, excludes payments with zero allocations, and buckets reversals by reversal month. Focused reporting tests pass. |
| F-02 | Fixed | Undefined numeric enum values and comma-separated composite values such as `"Cash,Cash"` are rejected. `"999"` and `"-1"` payment methods create no payment, allocation, attempt, invoice, or idempotency side effect. |
| F-03 | Fixed | `EfUnitOfWork.ExecuteWithRetryAsync` owns transaction retry, retries PostgreSQL `40P01` up to three attempts with jitter, starts a fresh transaction, clears the change tracker, and unwraps `DbUpdateException`. EF `EnableRetryOnFailure` was removed to avoid competing retry owners. Tests inject `40P01`; no live forced deadlock is claimed. |
| F-04 | Fixed | Idempotency replay compares the request hash first, replays stored status and body for completed records, returns `409 IDEMPOTENCY_IN_PROGRESS` for in-progress duplicates, and fails closed with `IDEMPOTENCY_KEY_EXPIRED` after expiry or cleanup. Payment reversal now requires an explicit `Idempotency-Key`; the key is stored on the reversal so retries after idempotency-record cleanup still fail closed. Expired keys map to HTTP 400; that status remains an owner decision. |
| F-05 | Fixed | Filtered unique index `i_x_invitations_tenant_id_normalized_email` guards pending invitations by tenant and normalized email. Expired pending invitations are marked `Expired` before re-invitation. Capacity and duplicate checks share the invitation transaction. Concurrent duplicate and staff-limit tests pass. |
| F-06 | Fixed | Transaction-scoped advisory locks enforce student, staff, group-enrollment, and monthly AI quotas. Staff capacity counts distinct people. Concurrency tests cover each limit. |
| F-07 | Fixed | Online checkout is split into a retryable claim transaction, provider I/O outside accounting locks, and a retryable finalize transaction. A pending attempt is persisted before provider I/O. Pending online allocations reserve invoice balance for one hour so two keys cannot overbook one invoice. Delayed, failed, retried, and timed-out provider tests pass. |
| F-08 | Fixed | Platform-operator identity no longer bypasses tenant `exams.approve` for direct exam approval or AI draft approval. AI review re-reads the locked exam and rejects `AI_EXAM_ALREADY_APPROVED` if a concurrent direct approval won, preventing duplicate approval events. Tests use operators with active tenant memberships. |
| F-09 | Fixed | Reversals are append-only. `finance.reversals` and the new `finance.reversal_allocations` ledger block `UPDATE` and `DELETE` with database triggers and runtime-role revokes. Payment original amount/status are not rewritten; effective status and net amount are derived. Allocation lineage is recorded per reversal. A delayed success after full reversal records `ReversedLateSuccess`/`Mismatched` without accounting changes or invoice re-credit. |
| F-10 | Fixed within deterministic scope | Email, separated/international/Egyptian phone, `STU-###`, and labelled identifier patterns are rejected before AI job persistence or provider dispatch. Exam and AI generation also check the group subject. The worker rechecks before dispatch. Errors and worker failures do not echo raw input. Residual limit: free-form names and unlabelled identifiers cannot be detected reliably; provider-side DLP and legal/DPIA approval remain external gates. |
| F-11 | Fixed | Session `LastSeenAt` and `IdleExpiresAt` writes are conditional and atomic, throttled to one write per `Auth:SessionTouchSeconds` (default 60 seconds). Idle expiry remains 60 minutes. Revoked sessions are never extended. A test verifies no write at +10s, one write at +61s, and no extension after logout. |
| F-12 | Fixed | The dead `SUBSCRIPTION_PAST_DUE` mapping was removed and `SUBSCRIPTION_SUSPENDED` maps to HTTP 402. Middleware tests cover the mapping and the absence of the past-due alias. |
| F-13 | Fixed in code; load gate unmeasured | Rate limits are configuration-driven. Production defaults remain enabled. A scoped load-generator allowlist can raise limits only for configured client addresses. Startup rejects Production enablement without an explicit override, an enabled empty allowlist, and an invalid CIDR. The 30-minute 200 RPS / p95 < 300 ms / p99 < 800 ms gate was not run and is not claimed. |
| F-14/G-01 | Fixed | Focused regression tests cover every finding plus AI generation completion/draft replacement and print-token create/resolve/regenerate workflows using the existing .NET/xUnit/PostgreSQL fixture. |

Additional hardening completed during the same pass: disabled users cannot be
reactivated through invitation acceptance or password reset; login failed-attempt
accounting uses a per-account `FOR UPDATE` lock; the previously dead
`Auth:LoginPerIpPerMinute` and `Auth:ResetPerHour` settings now drive the login
and reset rate-limit policies. `Auth:LoginPerAccountPerMinute` and
`Auth:InvitationPerHourPerTenant` were removed because they were never enforced.
The per-account lockout remains the account-level protection.

#### Final commands and results (Release, disposable PostgreSQL 17)

- `dotnet clean EduCore.slnx -c Release` then
  `dotnet build EduCore.slnx -c Release` - **passed, 0 warnings, 0 errors**.
- `dotnet test EduCore.slnx -c Debug` - **116 passed, 0 failed, 0 skipped**.
- `dotnet test EduCore.slnx -c Release --no-build --no-restore` -
  **116 passed, 0 failed, 0 skipped** (Testcontainers `postgres:17-alpine`,
  fixture-created and disposed).
- Focused remediation filter over `SecurityAndFinanceRegressionTests`,
  `AuthAndConcurrencyTests`, `CapacityPrivacyAndAiTests`,
  `ReportingAndFinancialAuditTests`, `UnitOfWorkRetryTests`, and
  `ApiExceptionMappingTests` - **79 passed, 0 failed**.
- `dotnet ef migrations has-pending-model-changes` - **no model changes**.
- `dotnet list EduCore.slnx package --vulnerable --include-transitive` -
  **no vulnerable packages reported by `https://api.nuget.org/v3/index.json`**.
- API smoke on the Release binary against a disposable PostgreSQL 17 container:
  `/health/live` -> `200 Healthy`; `/health/ready` -> `200 Healthy`;
  `/openapi/v1.json` -> `200`, OpenAPI `3.1.1`, 64 paths.
- F-13 negative startup smoke: Production enabled without override, enabled with
  an empty allowlist, and enabled with `not-a-cidr` each exited before listening
  with the expected `InvalidOperationException`. A valid allowlist started
  normally in Development.
- `dotnet format EduCore.slnx --verify-no-changes` is **not clean** because of
  pre-existing whitespace, import-order, and migration file encoding findings.
  Formatting is not a configured CI gate. The test fixture file changed in this
  pass now passes its scoped whitespace check; no mass reformat was applied.
  Compiler and analyzer build output is clean.

#### Final migration artifacts

- `20261031210150_RemediationConstraints` - pending-invitation filtered unique
  index, supporting invitation lookup index, duplicate preflight, and the
  append-only trigger on `finance.reversals`.
- `20261031215607_ReversalIdempotencyKey` - reversal idempotency key and tenant
  lookup index.
- `20261101204205_ReversalAllocationLedger` - `finance.reversal_allocations`
  table, backfill from legacy allocation reversal ids, append-only triggers for
  the ledger and reversals, and removal of the legacy
  `finance.payment_allocations.reversal_id` column.
- Database scripts `db/rls.sql` and `db/roles.sql` enable forced row-level
  security and append-only runtime privileges for
  `finance.reversal_allocations`.
- Migrations were applied only to disposable Testcontainers databases and the
  disposable smoke database. No persistent environment was migrated. Data
  dictionary approval is still required before a real environment migration.

#### Document hashes

- Architecture before and after: `07024b761a30572fdb37b72516796fdbd3e65c1bb4dcb57f8d257479c0a517e8`
  (unchanged).
- Owner addendum before and after: `51fccf2e54c42f65e5c22fdc469c9779aab523bd4ecf4355ca7785ef1c871c1d`
  (unchanged).
- Implementation plan before this final record: `bd027db75e5acbabf569a5db101960187132da23bcfaedcd6f6b321120f19c28`.
  The hash of this file including this record is recorded in the final report;
  inserting that value here would change the file again.

#### Final release gates and limitations

- No usable Git repository: `git rev-parse --show-toplevel` exits 128 and `.git`
  contains only `dotnet-projectdata`. There is no branch, diff, commit, or PR
  provenance. `/ship` stopped at preflight because the workspace presents as a
  detached HEAD on the base branch, and `gstack-review-read` has no saved review
  record. No commit, push, PR, version bump, or CHANGELOG change was made.
- Provider sandbox acceptance (Paymob, SES, SMS Misr, WhatsApp, S3, OpenAI) was
  not run; provider tests use fakes.
- AWS cost authorization and infrastructure provisioning were not run.
- Qualified legal/accounting review of minors' data, financial retention, audit
  redaction, AI privacy terms, and the data dictionary remains pending.
- The 30-minute 200 RPS staging load gate is unmeasured.
- The isolated backup/PITR restore exercise and deployment authorization remain
  pending.
- `IDEMPOTENCY_KEY_EXPIRED` currently maps to HTTP 400; the owner decision has
  not fixed that status.
- The owner addendum requires invitation rate limiting. The application has
  global, login, password-reset, webhook, and print-token partitions, but no
  dedicated invitation policy. The dead `Auth:InvitationPerHourPerTenant`
  setting was removed instead of being left misleading. Global per-client
  throttling still applies, but a dedicated invitation limit remains a gap.
- Per-account login throttling was not implemented as a separate policy. The
  dead `Auth:LoginPerAccountPerMinute` setting was removed; the per-account
  failed-login lockout remains the account-level protection.
- Browser QA was not applicable to this backend-only change. Functional QA used
  the integration suite and API smoke; no browser or load surface is claimed.

### Re-audit verification record - 2026-11-02

This section supersedes the command counts and the invitation/per-account
rate-limit limitations in the 2026-11-01 record. It records a fresh read-only
audit of the current working tree, a second remediation batch, and final
verification. All product changes remain uncommitted working-tree changes. No
commit, push, deployment, persistent/shared database migration, cloud resource,
live provider call, payment, message, or other external paid operation was
performed. The gstack native skill invocation is permission-denied in this
harness; the installed `SKILL.md` files were read and the six stages were
followed only as far as the missing Git repository permits.

#### Re-audit finding outcomes

| Area | Outcome | Evidence |
|---|---|---|
| Monetary precision and allocation normalization (D-01, D-14, D-15) | Fixed | `Money.RequireScale` rejects sub-cent inputs before persistence. Allocation totals are normalized once and the normalized values drive validation, storage, crediting, reversal, and responses. |
| Reversal idempotency and ledger (D-03, D-04) | Fixed | Reversal creation takes a transaction-scoped advisory lock on the tenant/key, rechecks under the payment lock, translates unique conflicts, and records per-allocation lineage in `finance.reversal_allocations`. |
| `paid_amount` cache drift (D-02, partial) | Mitigated | Reversal and webhook completion recompute `paid_amount` from authoritative allocations and audit corrected drift. A scheduled global repair pass is still not implemented. |
| Receipt after reversal (D-06) | Fixed | Receipt creation rejects fully reversed payments and snapshots gross, reversed, and net amounts for partial reversals. |
| Report bounds, defaults, and DST (D-07, D-08, D-12) | Fixed | Reports reject oversized windows and the maximum date, use tenant-local default dates, and resolve local-midnight boundaries without DST gaps. |
| Export type binding (D-05) | Fixed | Export polling requires the expected job type and audits the correct entity type. |
| Provider failure mapping (D-10) | Fixed | Provider timeouts and failures return and replay 504 and 502 respectively instead of a generic 400. |
| Webhook classification (Paymob D1-D4) | Fixed | Terminal statuses, pending no-op, refund/void review, and state-aware canonical event ids are implemented. Pending events no longer suppress a later terminal event. |
| Webhook validation (Paymob D6-D13) | Fixed | Body-size limit, malformed JSON handling, order identity, amount, currency, reference checks, duplicate-charge detection, and durable unknown-order quarantine are implemented. |
| Checkout expiry (D-06/Paymob) | Fixed | Pending online checkout reserves the invoice balance for one hour; expired attempts are not replayed as live checkout URLs. |
| Auth lockout and rate limits (AUTH-01..03) | Fixed | Locked accounts receive the same generic error as invalid credentials. In-process limits cover login, password reset, invitation acceptance, and invitations per tenant; global client throttling remains. |
| Auth serialization and expiry (AUTH-04..07) | Fixed | Reset and invitation acceptance lock token/user rows; tenant switching preserves the absolute expiry. |
| Authorization (authz-3, authz-4, AUTH-10) | Fixed | Platform operators no longer bypass tenant exam approval, explicit permission lists reject unknown names, and operator audit actors are typed correctly. |
| Worker lease fencing (ops-1/2) | Fixed | Completion and failure writes require the current lease owner. The dedicated heartbeat connection sets `app.worker` before the renewal update, so RLS cannot hide the row and cancel every job after 90 seconds. |
| Outbox dead-letter (ops-12, authz-B) | Fixed | The publisher uses a transaction-local worker flag, retries with backoff, and dead-letters exhausted events. |
| Report/reconciliation indexes (D-11) | Fixed | `20261102203600_ReportAndReconciliationIndexes` adds the report and scheduler indexes; `Report_and_reconciliation_indexes_are_present` fails if any index is missing. |

#### Final commands and results (Release, disposable PostgreSQL 17)

- `dotnet clean EduCore.slnx -c Release` then
  `dotnet build EduCore.slnx -c Release` - **passed, 0 warnings, 0 errors**.
- `dotnet test EduCore.slnx -c Release --no-build` -
  **136 passed, 0 failed, 0 skipped** (Testcontainers `postgres:17-alpine`,
  fixture-created and disposed).
- Heartbeat red-green check: with `set_config('app.worker','true',false)` removed
  from `BackgroundJobProcessor.TryRenewLeaseAsync`, the focused test failed with
  `Assert.True() Failure`; after restoring it, the focused test passed. The full
  suite then passed at 136.
- `dotnet ef migrations has-pending-model-changes` - **no model changes**.
- `dotnet list EduCore.slnx package --vulnerable --include-transitive` -
  **no vulnerable packages reported by `https://api.nuget.org/v3/index.json`**.
- API smoke on the final Release binary against a disposable PostgreSQL 17
  container: `/health/live` -> `200 Healthy`; `/health/ready` -> `200 Healthy`;
  `/openapi/v1.json` -> `200`, OpenAPI `3.1.1`, 64 paths.
- `dotnet format EduCore.slnx --verify-no-changes` remains **not clean**: 15
  pre-existing findings (9 import-order, 6 migration charset). There are no
  whitespace findings. Formatting is not a configured CI gate; compiler and
  analyzer build output is clean.
- Gstack gates: `gstack-checks detect` and `status` exit 3 with "not inside a
  git repository"; `gstack-review-read` returns `NO_REVIEWS`; and
  `gstack-ship-preflight --base main` stops with "on the base branch (detached
  HEAD): ship from a feature branch". No review record, branch, diff, commit,
  push, or PR can be produced from this workspace.

#### Final migration artifacts

- `20261031210150_RemediationConstraints` - pending-invitation filtered unique
  index, supporting invitation lookup index, duplicate preflight, and the
  append-only trigger on `finance.reversals`.
- `20261031215607_ReversalIdempotencyKey` - reversal idempotency key and tenant
  lookup index.
- `20261101204205_ReversalAllocationLedger` - `finance.reversal_allocations`
  table, backfill from legacy allocation reversal ids, append-only triggers for
  the ledger and reversals, and removal of the legacy
  `finance.payment_allocations.reversal_id` column.
- `20261102203600_ReportAndReconciliationIndexes` - payment `(tenant, paid_at)`,
  reversal `(tenant, created_at)`, invoice `(tenant, issue_date)` and
  `(tenant, status, due_date)`, payment-attempt
  `(provider, status, updated_at)`, and background-job
  `(tenant, idempotency_key)` indexes.
- Database scripts `db/rls.sql` and `db/roles.sql` enable forced row-level
  security and append-only runtime privileges for
  `finance.reversal_allocations`.
- Migrations were applied only to disposable Testcontainers databases and the
  disposable smoke database. No persistent environment was migrated. Data
  dictionary approval is still required before a real environment migration.

#### Document hashes

- Architecture before and after: `07024b761a30572fdb37b72516796fdbd3e65c1bb4dcb57f8d257479c0a517e8`
  (unchanged).
- Owner addendum before and after: `51fccf2e54c42f65e5c22fdc469c9779aab523bd4ecf4355ca7785ef1c871c1d`
  (unchanged).
- Implementation plan before this re-audit record: `f4135e734c90e2cd996309cbb480403a0ce83afdd954cef2106046d925695c14`.
  The hash including this record is recomputed in the final report.

#### Remaining gaps and release gates

- No usable Git repository: no branch, diff, commit, push, or PR provenance.
- `paid_amount` drift is repaired opportunistically on reversal/webhook paths,
  not by a scheduled global reconciliation/repair pass.
- Deferred from the re-audit: bounded worker queue drain; retention option
  wiring, AI raw-payload TTL boundary, and platform-scoped audit retention;
  readiness checks for migrations and RLS; scoped platform permission taxonomy;
  file-object authorization; print-token TTL; audit PII redaction; tenant-slug
  race; reconciliation operator workflow; provider refund execution; legacy
  reversal-ledger backfill attribution; invitation resend/failure recovery.
- External gates remain unrun: Paymob sandbox and merchant-region acceptance,
  provider sandbox acceptance (SES, SMS Misr, WhatsApp, S3, OpenAI), legal and
  accounting approval, data-dictionary approval, AWS cost authorization, the
  30-minute 200 RPS staging load gate, backup/PITR restore, and deployment
  authorization.
- `IDEMPOTENCY_KEY_EXPIRED` still maps to HTTP 400; the owner decision has not
  fixed that status.
- Browser QA was not applicable. Functional QA used the integration suite and
  API smoke; no browser or load surface is claimed.

