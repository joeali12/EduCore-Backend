# EduCore --- Backend Architecture & Engineering Blueprint

**Document type:** Engineering Architecture Specification\
**Version:** 2.1 (v2.0 + technical corrections)\
**Status:** Proposed baseline --- updated for PostgreSQL relational + JSONB architecture\
**Product:** EduCore Education SaaS\
**Backend owner:** Backend Lead / Backend Owner\
**Primary stack:** C# · ASP.NET Core · .NET 10 LTS · PostgreSQL 17 · EF Core 10\
**Initial architecture:** Modular Monolith · REST API · Multi-Tenant SaaS\
**Performance objective:** Design and validate for 200+ HTTP requests/second under a defined workload; this is a test target, not a guarantee until benchmarked in the target environment.

------------------------------------------------------------------------

## 0. How to use this document

This document is the starting source of truth for the backend architecture. The team should review it together and turn its proposed decisions into approved Architecture Decision Records (ADRs).

Labels used throughout:

-   **Baseline:** Recommended default for the MVP.
-   **Conditional:** Add only when a demonstrated requirement justifies it.
-   **TBD:** The product/team must decide before the related feature is implemented.
-   **Acceptance gate:** A condition that must be met before a phase can be considered complete.

Do not implement every technology listed simply because it appears here. Keep the initial system small, measurable, secure, and deployable. Add infrastructure only when there is a specific operational or product need.

### 0.1 Approved decisions (binding for implementation)

These decisions are final for the MVP. **If any statement elsewhere in this document conflicts with this section, this section wins.** An implementer (human or AI) must not reopen these decisions and must not invent choices beyond them; where a decision says "interface + mock", build the abstraction and the mock only.

| ID | Topic | Decision |
|---|---|---|
| D1 | Authentication | Web BFF with secure cookies for the MVP: `HttpOnly`, `Secure`, `SameSite` cookies; CSRF protection where needed; never store access tokens in Local Storage. Sessions are server-side (see section 7.1); tenant context and `permissionsVersion` are verified against active membership on each request. OAuth/OIDC or short-lived JWT + refresh-token rotation is added **only** when a mobile app or standalone API clients are required (not in MVP). |
| D2 | Hosting and deployment | Modular monolith (no microservices), Docker for dev/test/prod, managed PostgreSQL (backups, restore, monitoring, HA per budget), no Kubernetes in phase 1. API and background worker are logically separate and may run as two managed services when needed. Hosting provider and region are **not selected**: build provider-agnostic (containers + environment-based configuration only). |
| D3 | Payments, email, SMS | No real provider in the MVP. Define `IPaymentProvider`, `IEmailProvider`, `ISmsProvider` and implement **mock adapters** only. Payment requirements: idempotency, webhook signature verification, persisted payment-attempt and reconciliation records, no storage of sensitive card data, mock adapter in tests, provider sandbox before launch. |
| D4 | Object storage | S3-compatible storage. Never store files as BLOB or in JSONB. Store metadata in PostgreSQL (object key, size, type, owner, tenant). Use short-lived signed URLs where suitable, validate file type and size, enforce access control, and define deletion/retention behavior. Concrete provider is not selected: code against an S3-compatible abstraction. |
| D5 | Parent accounts | **Not in the MVP.** Design roles/permissions so a parent role can be added later without rebuilding identity. MVP tenant types are private teachers and education centers only; schools are a possible future target, so build no school-specific entities or features now. |
| D6 | Finance scope | Operational finance, not a full accounting system. Tables: `finance.invoices`, `finance.payments`, `finance.payment_allocations`, `finance.expenses`. Requirements: PostgreSQL transactions for related writes, `NUMERIC(18,2)` with an explicit `currency` column on every monetary record (`CHAR(3)`, ISO 4217). **The MVP currency is the Egyptian pound (EGP)**: single currency per system, no mixed-currency logic, and a `CHECK (currency = 'EGP')` that a future migration can relax, database constraints for amounts and relationships, idempotency for payment recording, audit trail for sensitive operations, no direct deletion of approved financial records (documented reversal/cancellation instead), optimistic concurrency where needed. **No double-entry ledger in the MVP.** |
| D7 | Performance target | 200 HTTP requests/second validated by load test: 80% reads / 20% writes; at least 30 minutes; p95 < 300 ms for ordinary API endpoints (excluding external-service and heavy-job paths); technical error rate < 1%; initial dataset 50,000 students across several tenants of different sizes; test student, attendance, invoice, payment, dashboard, and background-job paths, not just simple reads. Initial test sizing (a starting point, not a production spec): 2 API instances at 2 vCPU / 4 GB each, test database 4 vCPU / 16 GB. Record environment, dataset, request mix, p95/p99, error rate, and resource usage. Do not claim 200 RPS before the test passes. |
| D8 | Retention and deletion | Data-type-specific policy; **no final legal durations are set yet** (provisional defaults are in section 0.2). Implement retention as configurable policy (per data type), not hard-coded numbers. Covers: user accounts (disable/delete per lifecycle), student and academic records, financial records (legal/accounting requirements), audit logs (fixed period set from security/audit needs), AI inputs/outputs (minimum necessary, shortest practical), uploaded files (delete when no longer needed unless a retention duty applies), backups (clear expiry plus periodic restore tests). Deletion must cover files and derived copies where applicable. |

Anything still unresolved (hosting provider and region, real payment/email/SMS providers, storage provider, final legal retention periods, production load) is a **documented open decision**: implement behind configuration or an interface, and do not choose a value.

### 0.2 Retention and deletion: provisional defaults

These values are **provisional engineering defaults, not legal advice**. They must be reviewed against applicable Egyptian data-protection, tax/accounting, and contractual obligations before production. Implementation rules:

-   Every value below is **configuration** (for example a `Retention` options section), never a hard-coded constant, and can be changed without a code release.
-   Retention runs as a background job (`platform.background_jobs`) that supports a **dry-run mode**, processes in bounded batches, is idempotent, is tenant-scoped, and writes an audit record for each run.
-   Deletion covers the primary record and its derived copies (files in object storage, read models, exports, search/report projections). Backups expire by their own schedule.
-   Anything under a legal hold or financial retention duty is excluded from automatic deletion.

| Data type | Provisional default |
|---|---|
| Financial records (invoices, payments, allocations, expenses, receipts) | **No automatic deletion.** Retain and archive until legal review sets a period. |
| User accounts | Disable immediately on request; anonymize or delete 30 days after a verified deletion request, except data covered by a retention duty (kept with minimal identifiers). |
| Student and academic records | Retained while the tenant is active. After tenant termination: 90-day export window, then delete or anonymize. |
| Audit logs | 24 months. Audit entries about financial records follow the financial retention rule. |
| AI inputs and outputs | Raw inputs/outputs 30 days; keep only job metadata (status, cost, timestamps) afterward. |
| Uploaded files | Delete from object storage 30 days after removal or detachment, plus a periodic orphan-file cleanup. |
| Sessions | Delete expired or revoked sessions after 30 days. |
| Idempotency records | 7 days after completion (longer if a payment provider's replay window requires it). |
| Backups | 35-day retention with automated expiry; a restore test at least quarterly. |

### 0.3 Provider-agnostic implementation rules

Hosting provider and region, payment/email/SMS providers, and the storage vendor are intentionally **not selected**. Implement so any of them can be plugged in later by configuration only:

-   **Configuration:** All environment-specific values (connection strings, bucket names, endpoints, provider keys, webhook secrets) come from environment variables or the platform secret manager. No provider names or URLs in code. Secrets never in source control.
-   **Containers:** One Dockerfile for the API and the worker (same image, different entry command). `docker-compose` for local development includes PostgreSQL 17 and an S3-compatible service (MinIO) so storage code runs against the real S3 API locally. Health endpoints (`/health/live`, `/health/ready`) work on any container platform.
-   **Interfaces and mocks:** Define `IPaymentProvider` (create payment/intent, verify webhook signature, query status), `IEmailProvider` (send message), `ISmsProvider` (send message), and `IObjectStorage` (put, get, delete, create time-limited signed URL). Provide a deterministic **mock/in-memory adapter** for each, selected by configuration. Provider-specific code lives only in Infrastructure adapters. Application and Domain depend on the interfaces.
-   **Webhooks:** The payment webhook endpoint is built and tested against the mock (signature verification, idempotency, replay protection) even before a real provider exists.
-   **Contract tests:** Each interface has a shared contract-test suite that every adapter (mock now, real later) must pass.
-   **Readiness rule:** Production deployment is blocked until a real adapter has passed its contract tests in the provider's sandbox.

## 1. Product and system context

EduCore is a multi-tenant education SaaS platform for private teachers, education centers, their staff, and eventually students and parents. Each tenant must manage its own users, students, groups, sessions, attendance, financial records, learning content, and reports without exposing data to other tenants.

### 1.1 Product modules

1.  Identity, authentication, and tenant management.
2.  Staff membership, roles, and permissions.
3.  Academic management: students, groups, enrollments, teachers, schedules, sessions.
4.  Attendance and absence.
5.  Finance: fees, invoices/dues, payments, allocations, expenses, receipts, reversals, and audit.
6.  Dashboard and operational reporting.
7.  SaaS subscription plans, tenant entitlements, and usage limits.
8.  Notifications and background processing.
9.  Learning: exams, assignments, content, and media --- staged after the core MVP.
10. AI-assisted workflows --- behind explicit interfaces and policy controls.
11. Data/analytics integration --- through approved events, exports, or read models rather than uncontrolled database access.

### 1.2 Primary architecture goals

-   Enforce tenant isolation at the application and database boundaries (Defense-in-Depth).
-   Keep business rules testable and independent from framework details.
-   Give Frontend, AI, and Data Engineering teams stable, versioned contracts.
-   Support horizontal scaling by keeping API instances stateless.
-   Handle bursts and slow external dependencies without blocking all API workers.
-   Preserve strict relational and ACID financial integrity and auditability.
-   Measure performance instead of assuming that a technology choice guarantees speed.
-   Deploy and recover the application reliably.
-   Start as a modular monolith with schema-level database isolation and split services only when evidence justifies it.

### 1.3 Non-goals for the first MVP

-   Microservices for every module.
-   Kubernetes before operational complexity requires it.
-   Kafka or a large event platform without a real event-volume or integration need.
-   A distributed cache on day one unless measurements show it is needed.
-   A custom authentication protocol.
-   A real-time streaming platform for ordinary CRUD.
-   Storing videos or large files directly in PostgreSQL `BYTEA` or `JSONB` columns.
-   Giving AI or analytics clients unrestricted production database credentials.

------------------------------------------------------------------------

## 2. System architecture at a glance

``` text
Browser / Mobile Clients
        |
        | HTTPS
        v
CDN / WAF / Load Balancer / Reverse Proxy (deployment-dependent)
        |
        v
ASP.NET Core Web API (stateless replicas)
  - API versioning and OpenAPI
  - Authentication (BFF cookie sessions, server-side session store)
  - Authorization / verified tenant context
  - Request validation and rate limits
  - Application use cases
  - Structured logs / metrics / tracing
        |
        +---------------------+----------------------+
        |                     |                      |
        v                     v                      v
  PostgreSQL 17         Object Storage          External Providers
  - Schema-per-module   files/media             email/SMS/payment/AI
  - ACID + JSONB
  - Global Filters + RLS
        |
        +---- Outbox / Background Job tables (FOR UPDATE SKIP LOCKED)
                         |
                         v
                  Background Worker
                  - claim via SKIP LOCKED + lease
                  - retries / idempotency
                  - notifications
                  - AI job orchestration
                  - exports / reports
                         |
                         v
                   Queue (conditional)

Frontend team <---- versioned REST API / OpenAPI ----> Backend team
AI team        <---- internal AI contracts/jobs -----> Backend team
Data team      <---- approved events/exports/read model ----> Backend team
```

The API should not call an LLM synchronously for a long-running generation task. Create a job, return `202 Accepted` with a job ID, process it in a worker, and let the client poll or receive a notification. Synchronous AI calls are acceptable only for short, bounded operations with strict timeouts and limits.

------------------------------------------------------------------------

## 3. Technology decisions

### 3.1 Baseline stack

| Concern | Baseline choice | Purpose / notes |
| :--- | :--- | :--- |
| Language | C# | Main backend language |
| Runtime | .NET 10 LTS | Use the supported LTS release and keep patch versions current |
| HTTP API | ASP.NET Core Web API | REST endpoints, middleware, dependency injection |
| Data store | PostgreSQL 17 | Relational integrity, native ACID transactions, schema isolation, and indexed `JSONB` for flexible payloads |
| Data access | EF Core 10 (`Npgsql`) + Dapper | EF Core 10 for command/domain persistence, migrations, and Global Query Filters; `AsNoTracking()` or Dapper for high-throughput read/reporting queries |
| API contract | OpenAPI | Generated/maintained API specification for frontend integration |
| Validation | FluentValidation or a consistent built-in validation strategy | Avoid duplicate/conflicting validation rules |
| Unit tests | xUnit | Domain, application, and architecture boundary tests (`NetArchTest`) |
| Integration tests | xUnit + Testcontainers for PostgreSQL | Test actual PostgreSQL 17 constraints, migrations, RLS policies, and concurrency |
| Logs | `ILogger<T>` with structured logging; Serilog if its sinks/features are needed | Searchable logs without secrets |
| Telemetry | OpenTelemetry | Metrics, traces (including `Npgsql` instrumentation), and export to observability backend |
| Local containers | Docker Compose | Reproducible local PostgreSQL and supporting dependencies |
| CI/CD | GitHub Actions or organization-standard CI | Build, tests, EF Core migration bundle generation, scans, image build, deployment |
| File storage | S3-compatible object storage or managed equivalent | Files, exports, images, media |
| Cache | Redis, conditional | Shared cache only for measured use cases |
| Background jobs | Hosted Service + PostgreSQL (`FOR UPDATE SKIP LOCKED`) initially; dedicated worker process when needed | Reliable async work without introducing an external broker on day one |
| Queue | Managed queue or RabbitMQ, conditional | Add when cross-service decoupling or volume exceeds PostgreSQL queue table targets |
| Secrets | Deployment platform secret manager / vault | Never commit secrets |
| Load testing | k6 or an equivalent repeatable load-test tool | Validate the 200+ RPS objective |
| Containers in production | Managed container platform or VM-based deployment initially | Kubernetes is not a prerequisite |
| API security | TLS, secure authentication, authorization, rate limits, request limits | Configure based on actual deployment |

### 3.2 Decisions requiring explicit approval

> Items below that are covered by section 0.1 (D1 to D8) are resolved there; section 0.1 takes precedence. Remaining items stay open and must be implemented behind configuration or an interface.

-   **Authentication mode (resolved, see D1):** cookie-based server-side sessions for the same-site web app (BFF). JWT + refresh-token rotation is a future extension for mobile or standalone API clients only; it is not part of the MVP.
-   Hosting provider, region, managed PostgreSQL hosting (including `PgBouncer` pooling and HA failover), backups, and data residency requirements.
-   Email/SMS provider.
-   Payment provider and its webhook/idempotency contract.
-   Object storage provider.
-   Whether the product needs parent accounts in the MVP.
-   Whether finance requires double-entry accounting-grade ledger behavior or operational dues/payments/allocations (both are natively supported by PostgreSQL ACID transactions).
-   The definition of "200 requests/second": request mix, payload sizes, read/write ratio, latency target, test duration, and deployment size.
-   Data retention and privacy obligations for the markets in which EduCore operates.

### 3.3 Do not add by default

Do not add Redis, RabbitMQ, Kafka, Elasticsearch, a service mesh, Kubernetes, complex CQRS event-sourcing infrastructure, or microservices simply because they are common in large systems. Add each only when a documented requirement and measurement justify the cost.

------------------------------------------------------------------------

## 4. Architecture style and dependency rules

### 4.1 Modular monolith

Deploy one main API application initially, organized into modules with explicit ownership, isolated PostgreSQL schemas, and limited cross-module dependencies. A separate worker process may be introduced when background work requires independent scaling.

Benefits:
-   Simpler development, local debugging, deployment, and native ACID transactions.
-   Easier early product iteration.
-   Clear module and database schema boundaries make future service extraction straightforward.
-   Avoids premature distributed-system failure modes.

### 4.2 Practical Clean Architecture

``` text
EduCore.Api
    -> EduCore.Application
        -> EduCore.Domain
    -> EduCore.Infrastructure (composition root wires implementations)

EduCore.Domain must not depend on API, EF Core, Npgsql, or external providers.
Application must not directly depend on PostgreSQL/EF Core implementation details.
Infrastructure implements interfaces and DbContexts required by Application.
API maps HTTP contracts to application requests and maps results to HTTP responses.
```

Do not create interfaces for every class without a reason. Use abstractions where they protect a boundary, enable testing, or allow a provider to be replaced.

### 4.3 Suggested repository structure

``` text
EduCore/
├── src/
│   ├── EduCore.Api/
│   │   ├── Controllers/ or Endpoints/
│   │   ├── Middleware/
│   │   ├── Authorization/
│   │   ├── OpenApi/
│   │   ├── Configuration/
│   │   └── Program.cs
│   ├── EduCore.Application/
│   │   ├── Abstractions/
│   │   ├── Common/
│   │   └── Modules/
│   │       ├── Identity/
│   │       ├── Tenancy/
│   │       ├── Academic/
│   │       ├── Attendance/
│   │       ├── Finance/
│   │       ├── Subscriptions/
│   │       ├── Notifications/
│   │       ├── Learning/
│   │       └── Reporting/
│   ├── EduCore.Domain/
│   │   ├── Common/
│   │   └── Modules/
│   │       ├── Identity/
│   │       ├── Tenancy/
│   │       ├── Academic/
│   │       ├── Attendance/
│   │       └── Finance/
│   ├── EduCore.Infrastructure/
│   │   ├── Persistence/PostgreSQL/
│   │   │   ├── Contexts/ (Module-scoped DbContexts)
│   │   │   ├── Configurations/ (IEntityTypeConfiguration per module)
│   │   │   ├── Interceptors/ (Tenant stamping, auditing, outbox)
│   │   │   ├── Migrations/
│   │   │   └── ReadModels/ (Dapper / Materialized View queries)
│   │   ├── Authentication/
│   │   ├── Email/
│   │   ├── ObjectStorage/
│   │   ├── BackgroundJobs/
│   │   ├── Integrations/
│   │   └── Observability/
│   └── EduCore.Contracts/
│       ├── Requests/
│       ├── Responses/
│       └── Events/
├── workers/
│   └── EduCore.Worker/ (add when needed)
├── tests/
│   ├── EduCore.UnitTests/
│   ├── EduCore.IntegrationTests/ (Testcontainers for PostgreSQL)
│   ├── EduCore.ArchitectureTests/ (NetArchTest boundary rules)
│   └── EduCore.ContractTests/
├── docs/
│   ├── architecture/
│   ├── decisions/
│   ├── api/
│   ├── runbooks/
│   └── diagrams/
├── docker-compose.yml
├── Directory.Build.props
├── Directory.Packages.props
├── .editorconfig
├── .gitignore
└── EduCore.sln
```

`Contracts` should contain only contracts that genuinely need to be shared. Do not make the domain entities identical to HTTP DTOs or persistence configurations. If a shared contract project starts coupling every module together, split contracts by boundary or keep them local.

### 4.4 Module ownership and database schema isolation

Each module owns a dedicated PostgreSQL schema and a dedicated module-scoped `DbContext` (e.g., `AcademicDbContext` maps exclusively to the `academic` schema, `FinanceDbContext` maps exclusively to the `finance` schema).

| Module | PostgreSQL Schema | Owns | Must not own |
| :--- | :--- | :--- | :--- |
| Identity | `identity` | User accounts, login lifecycle, server-side sessions, account recovery | Center-specific student business data |
| Tenancy | `tenancy` | Tenants, memberships, roles/permissions, tenant status and context | Financial transactions |
| Academic | `academic` | Students, groups, enrollments, teachers, sessions | Payment settlement logic |
| Attendance | `attendance` | Attendance records and attendance rules | Identity credentials |
| Finance | `finance` | Dues/invoices, payments, allocations, expenses, reversals | Login/session implementation |
| Subscriptions | `subscriptions` | EduCore plans, entitlements, tenant subscription state | A center's student tuition ledger |
| Notifications | `notifications` | Delivery attempts and notification preferences | Source-of-truth academic data |
| Learning/AI | `learning` | Learning objects and AI job metadata/contracts (`JSONB`) | Unrestricted control over all tenant data |
| Reporting | `reporting` | Read models and Materialized Views for cross-module dashboards/reports | Independent edits to source-of-truth records |
| Platform Core | `platform` | Audit logs, idempotency records, transactional outbox, background jobs | Domain-specific business logic |

**Cross-module communication and querying rules:**
-   Modules must not inject or query another module's `DbContext` for write operations. Enforce this rule automatically in CI using `NetArchTest` inside `EduCore.ArchitectureTests`.
-   To prevent slow in-memory joins or N+1 queries on composite UI screens (e.g., displaying a student's name [`academic`], attendance rate [`attendance`], and outstanding balance [`finance`] in one grid), use **In-Process Domain Events** to maintain denormalized read projections or **PostgreSQL Materialized Views** inside the `reporting` schema.

------------------------------------------------------------------------

## 5. Domain model and PostgreSQL design

### 5.1 Initial schemas and tables

| Schema.Table | Purpose | Tenant scoped? |
| :--- | :--- | :--- |
| `identity.users` | Global account identity, password hashes, and account status | No; global account |
| `identity.sessions` | Server-side web sessions (hashed session id, active tenant, `permissions_version`, expiry, revocation) | Stores the active `tenant_id`; access only through the identity module |
| `tenancy.tenants` | Teacher/center workspace root | Tenant root (`id` is the `tenant_id`) |
| `tenancy.memberships` | User-to-tenant membership, roles, and `permissions_version` | Yes (`tenant_id`) |
| `academic.students` | Student profiles and status | Yes (`tenant_id`) |
| `academic.groups` | Teaching groups and capacity rules | Yes (`tenant_id`) |
| `academic.enrollments` | Student membership in a group, status, dates | Yes (`tenant_id`) |
| `academic.sessions` | Scheduled lessons/classes | Yes (`tenant_id`) |
| `attendance.attendance_records` | Student attendance per session | Yes (`tenant_id`) |
| `finance.invoices` | Amount owed (dues), due dates, and settlement status | Yes (`tenant_id`) |
| `finance.payments` | Payment record / receipt | Yes (`tenant_id`) |
| `finance.payment_allocations` | Allocation of a payment against one or more invoices | Yes (`tenant_id`) |
| `finance.expenses` | Center operational expenses | Yes (`tenant_id`) |
| `subscriptions.subscriptions` | EduCore SaaS plan, entitlements, and billing state | Yes (`tenant_id`) |
| `learning.ai_jobs` | AI job metadata, status, cost, and `JSONB` input/output payloads | Yes (`tenant_id`); never store secrets |
| `platform.audit_logs` | Security, financial, and admin actions with `JSONB` change diffs | Tenant and/or platform scope |
| `platform.idempotency_records` | Idempotency keys and response snapshots for write endpoints | Yes (`tenant_id`) |
| `platform.outbox_events` | Durable domain/integration events written in the same ACID transaction | Scope according to event |
| `platform.background_jobs` | Durable async job queue polled via `FOR UPDATE SKIP LOCKED` | Usually tenant scoped |

This is a starting relational map, not a mandate to migrate every table in Sprint 1.

### 5.2 Relational and hybrid (`JSONB`) modeling principles

-   **Primary keys (`UUIDv7`):** Use `uuid` columns generated via .NET 10 `Guid.CreateVersion7()` for all primary keys (`id`) and `tenant_id`. Time-ordered `UUIDv7` values improve B-Tree index locality on high-rate inserts compared with random `UUIDv4` (they do not eliminate every source of index fragmentation) while avoiding sequential integer enumeration vulnerabilities.
-   **Strict relational integrity:** Enforce Foreign Keys (`ON DELETE RESTRICT` for academic and financial records) within the same schema, and `CHECK` constraints for invariants (e.g., `CHECK (amount > 0)`).
-   **Cross-schema references:** Enforce logical foreign keys across module schemas via application validation and database triggers/constraints where appropriate, keeping module `DbContext` boundaries clean.
-   **Mandatory tenant scoping:** Include a `tenant_id UUID NOT NULL` column on every tenant-owned table, indexed as the leading column in composite indexes.
-   **Timestamps:** Store all timestamps as `TIMESTAMPTZ` (`timestamp with time zone`) in UTC and serialize as ISO-8601 UTC strings.
-   **Monetary values:** Use `NUMERIC(18, 2)` for all financial amounts (EGP uses 2 decimal places) with a `currency CHAR(3) NOT NULL DEFAULT 'EGP' CHECK (currency = 'EGP')` column on every monetary table; never use `REAL` or `DOUBLE PRECISION`.
-   **Strategic `JSONB` usage:** Use relational columns for anything participating in foreign keys, financial arithmetic, or standard filtering. Use `JSONB` columns deliberately for flexible, schema-versioned structures:
    -   `learning.ai_jobs`: prompt parameters, structured model outputs, and token usage breakdown.
    -   `platform.audit_logs`: `old_values` and `new_values` snapshots.
    -   Future `learning` module tables: polymorphic exam question bodies and rubric metadata.
-   **Optimistic concurrency:** Map PostgreSQL's system column `xmin` as an EF Core concurrency token (`.IsRowVersion()`) on mutable aggregates (`invoices`, `payments`, `students`, `enrollments`, `attendance_records`).

### 5.3 Example table definition (`academic.students`)

``` sql
CREATE SCHEMA IF NOT EXISTS academic;

CREATE TABLE academic.students (
    id UUID NOT NULL,
    tenant_id UUID NOT NULL,
    student_code VARCHAR(32) NOT NULL,
    full_name VARCHAR(200) NOT NULL,
    status VARCHAR(20) NOT NULL,
    created_at TIMESTAMPTZ NOT NULL DEFAULT (NOW() AT TIME ZONE 'utc'),
    updated_at TIMESTAMPTZ NOT NULL DEFAULT (NOW() AT TIME ZONE 'utc'),
    CONSTRAINT pk_students PRIMARY KEY (id),
    CONSTRAINT fk_students_tenant FOREIGN KEY (tenant_id)
        REFERENCES tenancy.tenants (id) ON DELETE RESTRICT,
    CONSTRAINT uq_students_tenant_code UNIQUE (tenant_id, student_code),
    CONSTRAINT ck_students_status CHECK (status IN ('Active', 'Inactive', 'Archived'))
);
```

### 5.4 Index strategy

Indexes must follow real query shapes and always lead with `tenant_id` for tenant-scoped queries. Document each critical query and verify execution plans using `EXPLAIN (ANALYZE, BUFFERS)` against production-like data (`ANALYZE` actually executes the statement, so be careful with expensive or mutating statements and never run it casually on production):

-   **Student list & keyset pagination:** `CREATE INDEX ix_students_tenant_status_created ON academic.students (tenant_id, status, created_at DESC, id DESC);`
-   **Tenant-local student code uniqueness:** `UNIQUE (tenant_id, student_code)`
-   **Attendance uniqueness & lookup:** `CREATE UNIQUE INDEX uq_attendance_session_student ON attendance.attendance_records (tenant_id, session_id, student_id);`
-   **Enrollment lookup:** `CREATE INDEX ix_enrollments_tenant_group_status ON academic.enrollments (tenant_id, group_id, status);`
-   **Session calendar:** `CREATE INDEX ix_sessions_tenant_starts_at ON academic.sessions (tenant_id, starts_at);`
-   **Unpaid invoice partial index:** `CREATE INDEX ix_invoices_tenant_unpaid_due ON finance.invoices (tenant_id, due_date) WHERE status IN ('Issued', 'PartiallyPaid', 'Overdue');`
-   **Payment history:** `CREATE INDEX ix_payments_tenant_student_created ON finance.payments (tenant_id, student_id, created_at DESC);`
-   **Idempotency uniqueness:** `CREATE UNIQUE INDEX uq_idempotency_tenant_op_key ON platform.idempotency_records (tenant_id, operation, idempotency_key);`
-   **Outbox & background job polling:** Partial index on pending rows: `CREATE INDEX ix_outbox_pending ON platform.outbox_events (occurred_at) WHERE processed_at IS NULL;`
-   **`JSONB` indexing:** Add `GIN` indexes (`jsonb_path_ops`) only when specific `JSONB` attributes are queried in production filters.

### 5.5 Pagination and query limits

-   **Bounded page sizes:** Define a default (e.g., 25) and a hard server-side maximum (e.g., 100).
-   **Composite Keyset/Cursor Pagination:** For large or frequently changing grids with user-selectable sorting (e.g., sorting students by `full_name` or invoices by `due_date`), encode both the sort column value and the unique `id` into the cursor token: `(sort_column, id) > (@lastSortValue, @lastId)`. This guarantees deterministic ordering without skipping or duplicating rows that share identical sort values.
-   **Read optimization:** Always use `.AsNoTracking()` and explicit `.Select()` DTO projections in EF Core read queries, or Dapper for complex multi-join reporting queries.
-   **Guardrails:** Avoid unbounded `.ToListAsync()` calls, restrict user-selectable sort fields to indexed columns, apply query timeouts, and prevent N+1 query patterns.

------------------------------------------------------------------------

## 6. Multi-tenancy and authorization model

### 6.1 Defense-in-depth multi-tenancy model

Shared PostgreSQL database with module-specific schemas and `tenant_id` on all tenant-owned tables. Because tenant scoping is the most critical security boundary in EduCore, enforce a **two-layer Defense-in-Depth strategy**:

1.  **Application Layer (EF Core Global Query Filters + SaveChanges Interceptor):**
    -   Every entity implementing `ITenantScoped` automatically receives an EF Core Global Query Filter: `builder.HasQueryFilter(e => e.TenantId == _tenantContext.TenantId)`.
    -   A mandatory `TenantSaveChangesInterceptor` stamps `TenantId` from the verified `ITenantContext` on `Added` entities and blocks any attempt to mutate `TenantId` or save entities with a mismatched `TenantId`.
2.  **Database Layer (PostgreSQL Row-Level Security - RLS):**
    -   Enable PostgreSQL Row-Level Security (`ENABLE ROW LEVEL SECURITY` and `FORCE ROW LEVEL SECURITY`) on tenant-owned tables.
    -   When opening a database connection or transaction from `Npgsql`, set the session context variable `SELECT set_config('app.current_tenant_id', @tenantId, true);`.
    -   Define an RLS policy with both `USING` and `WITH CHECK` (`tenant_id = current_setting('app.current_tenant_id', true)::uuid`) so that even raw SQL or Dapper queries cannot accidentally read or mutate another tenant's rows.
    -   The application database role must **not** own the tables and must **not** have `BYPASSRLS` (nor be a superuser). Use a separate role for migrations, and a separate, tightly controlled path for platform-level operations.
    -   The tenant setting must be **transaction-local** (`SET LOCAL` or `set_config(..., true)`) and applied inside the same transaction/connection scope as the queries, so tenant context never leaks through pooled connections or `PgBouncer`.
    -   A missing tenant context must **fail closed** (deny access), never silently disable isolation.

### 6.2 Trusted tenant context

1.  Authenticate the user.
2.  Resolve the tenant from the authenticated server-side session plus a server-validated membership lookup.
3.  Check that the membership is active and that the session's `permissionsVersion` equals the membership's current `permissions_version`; on mismatch, reject with `401`/`403` or re-establish the session context according to the revocation policy.
4.  Populate a strongly typed scoped `ITenantContext` for the HTTP request or background job scope.
5.  Automatically apply EF Core Global Query Filters and PostgreSQL `app.current_tenant_id` session configuration.
6.  Verify ownership of referenced foreign-key IDs within the same tenant (enforced via composite foreign keys `(tenant_id, id)` where critical).
7.  Test cross-tenant read, update, delete, and action attempts in integration tests.

Do not trust a client-provided `tenantId` header or body field by itself. A tenant selector may be supplied by the client, but the server must verify active membership before establishing the tenant context.

### 6.3 Authorization

Use roles as convenient groupings of permissions, not as the only authorization mechanism. Example permissions:

-   `students.read`, `students.create`, `students.update`, `students.archive`
-   `groups.manage`
-   `attendance.read`, `attendance.record`, `attendance.correct`
-   `finance.read`, `invoices.create`, `payments.record`, `payments.reverse`
-   `staff.invite`, `staff.manage`
-   `reports.read`
-   `subscription.manage`

Authorization should account for:
-   Tenant membership.
-   Role/permission.
-   Resource ownership and state.
-   Separation of duties for sensitive finance operations where required.
-   Platform-admin privileges distinct from tenant-admin privileges.

### 6.4 Mandatory isolation tests

-   Tenant A cannot list or fetch Tenant B's student (verified across both EF Core and Dapper queries).
-   Tenant A cannot update or delete Tenant B's student by guessing a `UUID`.
-   Tenant A cannot register a payment or allocation against Tenant B's invoice.
-   A staff member cannot perform owner-only operations.
-   A disabled membership or revoked permission loses access on the next request, via session revocation or a `permissionsVersion` mismatch.
-   Background jobs carry an explicit tenant scope and configure `ITenantContext` and RLS before executing.
-   Reports and exports apply the exact same tenant filters as normal endpoints.
-   Cache keys include `tenantId` and relevant authorization scope.

------------------------------------------------------------------------

## 7. Authentication and account security

### 7.1 Authentication architecture (BFF cookie sessions)

The MVP serves a same-site web application, so the backend uses **server-side sessions identified by a secure cookie**. No access tokens are exposed to browser JavaScript. Frontend and API must be deployed on the same site (for example `app.example.com` and `api.example.com`, or the same origin behind a reverse proxy) so `SameSite` cookies work. If the frontend has its own server tier acting as the BFF, it forwards the cookie unchanged and the rules below still apply.

-   **Session store:** Persist sessions in PostgreSQL (`identity.sessions`: hashed session identifier, `user_id`, active `tenant_id`, `permissions_version`, `created_at`, `last_seen_at`, `idle_expires_at`, `absolute_expires_at`, `revoked_at`, coarse device/IP metadata). Store only a **hash** of the session identifier. Do not introduce Redis for sessions.
-   **Cookie:** `HttpOnly`, `Secure`, `SameSite=Lax` (use `Strict` where the UX allows), `__Host-` prefix, `Path=/`, no `Domain` attribute, opaque random value with at least 128 bits of entropy from a cryptographic RNG.
-   **Lifetime:** Sliding idle timeout and a fixed absolute timeout, both configurable (starting defaults: 60 minutes idle, 12 hours absolute). Issue a **new session identifier on login and on any privilege or tenant-context change** to prevent session fixation.
-   **CSRF:** Require an anti-forgery token (or a custom request header that browsers cannot send cross-site without CORS preflight) on every state-changing request (`POST`, `PUT`, `PATCH`, `DELETE`), in addition to `SameSite`. Configure CORS with an explicit origin allow-list and `Access-Control-Allow-Credentials` only for approved origins. Never use wildcard origins with credentials.
-   **Authorization on every request:** Load the session, check it is not expired or revoked, verify the membership is active, and compare the session's `permissions_version` with the membership's current value. Any role or permission change increments `permissions_version`, so the change takes effect on the next request without waiting for a token to expire.
-   **Revocation:** Logout, password change, account disablement, and membership removal revoke the relevant sessions (`revoked_at`). Provide "revoke all my sessions".
-   **Password security:** Hash passwords using ASP.NET Core `IPasswordHasher<T>` (PBKDF2 with high iteration count) or `Argon2id`. Never store plaintext or reversibly encrypted passwords. Apply login rate limiting and lockout/back-off per account and per IP.
-   **Do not** store tokens in Local Storage or Session Storage, put session identifiers in URLs, or log cookies.
-   **Future extension (not in the MVP):** If a mobile app or standalone API clients are approved, add OAuth2/OIDC or short-lived access JWTs (5 to 10 minutes) with refresh-token rotation, family tracking, and reuse detection, recorded in a new ADR. Keep the authorization logic (membership check plus `permissions_version`) shared between both mechanisms.

### 7.2 Required flows

-   Sign up / account creation policy.
-   Login, tenant context switching, and logout.
-   Email or phone verification if required.
-   Password reset using expiring, single-use hashed tokens.
-   Invitation and acceptance for staff.
-   Session revocation (a single session, and all sessions of a user), including on password change and account disablement.
-   Account disablement.
-   Rate limiting and monitoring for brute-force attempts.
-   Optional MFA for platform administrators and high-risk roles.
-   Audit logging in `platform.audit_logs` for privileged account and permission changes.

### 7.3 Avoid

-   Storing secrets or tokens in application logs.
-   Returning whether an account exists in a way that enables easy enumeration.
-   Trusting role names or `tenantId` values sent by the frontend without server verification.
-   Using one long-lived bearer token as a substitute for session lifecycle design.
-   Giving platform administrators implicit access without auditing and policy.

------------------------------------------------------------------------

## 8. REST API contract standards

### 8.1 Versioning and naming

Base path: `/api/v1`.

Use plural resource names and consistent JSON camelCase. Use `PATCH` for partial changes only when semantics are clear. Use action endpoints for commands that are not simple resource updates, such as reversing a payment.

Examples:

| Method | Endpoint | Purpose |
| :--- | :--- | :--- |
| `POST` | `/api/v1/tenants` | Create tenant/workspace |
| `GET` | `/api/v1/tenants/current` | Get current tenant |
| `POST` | `/api/v1/staff/invitations` | Invite staff |
| `GET` | `/api/v1/students` | List students |
| `POST` | `/api/v1/students` | Create student |
| `GET` | `/api/v1/students/{studentId}` | Get student |
| `PATCH` | `/api/v1/students/{studentId}` | Update allowed student fields |
| `POST` | `/api/v1/groups` | Create group |
| `POST` | `/api/v1/groups/{groupId}/enrollments` | Enroll student |
| `POST` | `/api/v1/groups/{groupId}/sessions` | Schedule session |
| `POST` | `/api/v1/sessions/{sessionId}/attendance` | Record attendance |
| `POST` | `/api/v1/invoices` | Create due/invoice |
| `POST` | `/api/v1/payments` | Record payment |
| `POST` | `/api/v1/payments/{paymentId}/reversals` | Reverse/correct payment via audited operation |
| `GET` | `/api/v1/reports/finance` | Finance summary |
| `POST` | `/api/v1/ai/jobs` | Submit AI task asynchronously |
| `GET` | `/api/v1/ai/jobs/{jobId}` | Get AI job status/result |

The final contract must be reviewed with frontend before implementation.

### 8.2 HTTP status conventions

-   `200 OK`: successful read/update with a response.
-   `201 Created`: resource created; include `Location` where appropriate.
-   `202 Accepted`: asynchronous job accepted.
-   `204 No Content`: successful operation with no response body.
-   `400 Bad Request`: malformed or invalid request.
-   `401 Unauthorized`: unauthenticated.
-   `403 Forbidden`: authenticated but not authorized.
-   `404 Not Found`: resource unavailable or not visible under the product's disclosure policy.
-   `409 Conflict`: duplicate, optimistic concurrency conflict (`xmin`), conflicting state, or idempotency conflict.
-   `413 Payload Too Large`: request exceeds limits.
-   `422 Unprocessable Content`: optionally use consistently for semantically invalid requests; do not mix conventions arbitrarily.
-   `429 Too Many Requests`: rate limit exceeded.
-   `500 Internal Server Error`: unexpected failure; no stack trace to client.
-   `503 Service Unavailable`: temporary dependency/service unavailability.

### 8.3 Standard error shape

Use a consistent RFC 9457 Problem Details error response:

``` json
{
  "type": "https://api.educore.example/errors/validation",
  "title": "Validation failed",
  "status": 400,
  "code": "VALIDATION_ERROR",
  "traceId": "server-generated-trace-id",
  "errors": {
    "fullName": ["Full name is required."]
  }
}
```

Do not expose stack traces, PostgreSQL constraint names, SQL syntax errors, secrets, or internal implementation details.

### 8.4 List response and pagination

Define one standard approach using Composite Keyset Cursors:

``` json
{
  "items": [],
  "nextCursor": null,
  "hasMore": false
}
```

Use composite cursor pagination `(sort_column, id)` for large collections. Document filtering and sorting parameters and their allowed values. Enforce page-size caps server-side.

### 8.5 API contract ownership

-   Backend owns the OpenAPI specification and guarantees behavior within a released API version.
-   Frontend reviews endpoint names, request/response fields, errors, pagination, and auth assumptions before implementation.
-   Breaking changes require a versioning or migration plan.
-   Generated clients may be used if the frontend team agrees on the generator and language conventions.
-   API contract changes must be visible in PRs and communicated before merge.

------------------------------------------------------------------------

## 9. Cross-team integration model

### 9.1 Frontend team ↔ Backend team

**Backend provides:**
-   OpenAPI document and API base URL per environment.
-   Request/response examples and typed error conventions.
-   Authentication and session/token rules.
-   Pagination, filtering, sorting, and file-upload rules.
-   Stable mock responses or a mock server when endpoints are not ready.
-   Change log and deprecation notices.

**Frontend provides:**
-   User journeys and screen-level data requirements.
-   Loading, empty, error, retry, and permission-denied states.
-   Expected pagination and filtering behavior.
-   Exact file upload/download requirements.
-   A list of fields needed by each screen to avoid over-fetching.
-   Contract feedback before implementation.

**Working agreement:**
1.  Agree on user story and acceptance criteria.
2.  Agree on OpenAPI request/response examples.
3.  Backend publishes contract and mock examples.
4.  Frontend can implement against the contract without waiting for database implementation.
5.  Backend deploys to integration/staging.
6.  Both teams run a contract smoke test.
7.  Changes are announced before the contract changes.

Avoid a situation where frontend relies on internal database table columns or backend returns EF Core entities directly.

### 9.2 Backend team ↔ AI team

AI must not receive unrestricted production PostgreSQL credentials or bypass tenant authorization.

**Backend owns:**
-   User/tenant authorization and permission checks.
-   AI job creation, job state in `learning.ai_jobs`, cancellation policy, rate limits, and usage quotas.
-   Selecting the allowed input data and removing unnecessary personal data.
-   Provider secrets and provider configuration.
-   Timeouts, retries, concurrency limits, audit trail, and cost tracking.
-   Persistence and authorization of generated results (stored in validated `JSONB` columns).

**AI team owns:**
-   Model/provider selection and evaluation.
-   Prompt/model versions and inference logic.
-   Input/output JSON schemas for each AI capability.
-   Quality evaluation, safety tests, and latency/cost benchmarks.
-   Clear indication of which outputs are generated and may require teacher review.

**Recommended AI integration contract:**

``` text
Backend API
  -> Authorize tenant/user and feature entitlement
  -> Validate request and quotas
  -> Create AI job in learning.ai_jobs with correlation ID
  -> Enqueue job in platform.background_jobs within ACID transaction
  -> Worker claims job via FOR UPDATE SKIP LOCKED
  -> AI adapter sends minimum required context to provider/model
  -> Validate model output against JSON schema and policy
  -> Persist result and usage/cost metadata in learning.ai_jobs (JSONB)
  -> Mark job Succeeded/Failed
  -> Frontend polls status or receives notification
```

Suggested job states: `Queued`, `Running`, `Succeeded`, `Failed`, `Cancelled` (only if cancellation is supported). Define allowed transitions.

**AI contract example:**

``` json
{
  "jobId": "0192c8b0-7e4a-7000-8000-000000000123",
  "type": "exam-question-generation",
  "status": "Queued",
  "createdAt": "2026-10-26T12:00:00Z"
}
```

**AI safeguards:**
-   Never treat model output as trusted code or SQL.
-   Validate structured output against a strict JSON schema before persisting to `JSONB`.
-   Protect against prompt injection from uploaded or retrieved content.
-   Do not expose secrets, internal prompts, or other tenants' data.
-   Apply per-tenant rate/cost quotas.
-   Log provider, model/version, duration, token/usage estimate, status, and correlation ID, while avoiding sensitive prompt logging by default.
-   Set hard timeouts, retry only appropriate transient failures, and avoid duplicate paid calls through job/idempotency controls.
-   Human review is required where generated content has meaningful educational consequences.
-   AI provider outages must not take down core student/attendance/finance endpoints.

### 9.3 Backend team ↔ Data Engineering team

**Data Engineering owns:**
-   Analytics warehouse/lakehouse and ingestion pipelines.
-   Data transformations, analytics models, data quality checks, and BI datasets.
-   Analytical definitions agreed with product (e.g., "active student," "collected revenue").
-   Pipeline monitoring and data freshness reporting.

**Backend owns:**
-   Operational source-of-truth PostgreSQL schemas and ACID transaction correctness.
-   Event schema and publication guarantees via `platform.outbox_events`.
-   Tenant authorization and privacy controls for exports.
-   Stable `UUIDv7` IDs, UTC timestamps, event versions, and documented business semantics.
-   Avoiding unannounced schema changes.

**Preferred data-sharing order:**
1.  Versioned domain/integration events written atomically to `platform.outbox_events` and published via durable transport when required.
2.  Scheduled, access-controlled exports for early MVP analytics.
3.  Approved read-only views/projections inside the `reporting` schema or a read-replica for operational dashboards.
4.  Direct production primary database reads only as a deliberate, reviewed exception.

Do not allow a data pipeline to update operational business schemas directly. If analytics needs corrections, make them through the owning application or a governed repair process.

**Example event envelope:**

``` json
{
  "eventId": "0192c8b1-1234-7000-8000-000000000456",
  "eventType": "StudentCreated",
  "schemaVersion": 1,
  "occurredAt": "2026-10-26T12:00:00Z",
  "tenantId": "0192c8a0-0000-7000-8000-000000000001",
  "correlationId": "corr_123",
  "data": {
    "studentId": "0192c8b1-0000-7000-8000-000000000789"
  }
}
```

**Data team agreement:**
-   Publish schemas and compatibility policy.
-   Use idempotent ingestion keyed by `eventId` or stable business key.
-   Expect retries and duplicates.
-   Track late and out-of-order events.
-   Provide a dead-letter/replay process.
-   Establish freshness SLAs and data quality checks.
-   Define how data deletion/correction propagates to analytical stores.
-   Do not assume event delivery is exactly-once end-to-end; design consumers to be idempotent.

### 9.4 Responsibility matrix (RACI-style)

| Work item | Backend | Frontend | AI | Data Eng | Product/QA |
| :--- | :--- | :--- | :--- | :--- | :--- |
| Business requirements | Consulted | Consulted | Consulted | Consulted | Accountable |
| API contract | Accountable | Consulted | Consulted for AI APIs | Consulted for events | Approves behavior |
| Operational data model | Accountable | Informed | Consulted | Consulted | Informed |
| UI behavior | Consulted | Accountable | Consulted | Informed | Approves |
| AI model quality | Integrates/guards | Displays result | Accountable | Informed | Approves acceptance |
| Event schema | Accountable for producer | Informed | Consulted | Consulted/consumer | Informed |
| Analytics pipelines | Consulted | Informed | Informed | Accountable | Defines metrics |
| Tenant authorization | Accountable | Must not bypass | Must use backend contract | Must respect data policy | Reviews risk |
| Load testing API | Accountable | Provides realistic journeys | Supplies AI load assumptions | Supplies pipeline impact | Approves targets |
| Release readiness | Backend owns API readiness | Frontend owns UI readiness | AI owns model readiness | Data owns pipeline readiness | Coordinates go/no-go |

------------------------------------------------------------------------

## 10. Financial correctness

Finance needs explicit business rules before coding. "Payment recorded" must have one agreed meaning.

### 10.1 Core concepts

-   **Due/invoice (`finance.invoices`):** amount charged or owed.
-   **Payment (`finance.payments`):** money received.
-   **Payment allocation (`finance.payment_allocations`):** amount of a payment applied to a particular due/invoice.
-   **Refund/reversal/correction:** a separately recorded, auditable immutable event according to policy.
-   **Expense (`finance.expenses`):** a cost recorded by the tenant.
-   **Receipt:** a representation of a payment, not a substitute for the underlying payment record.

### 10.2 Required rules and database invariants

-   Use exact decimal monetary representations (`decimal` in C# mapped to `NUMERIC(18, 2)` in PostgreSQL); never use binary floating-point (`float`/`double`) for money.
-   Enforce database-level `CHECK` constraints on monetary columns:
    -   `CHECK (total_amount > 0 AND paid_amount >= 0 AND paid_amount <= total_amount)` on `finance.invoices`.
    -   `CHECK (amount > 0)` on `finance.payments` and `finance.payment_allocations`.
-   Currency is **EGP** (Egyptian pound) with 2 decimal places. Mixed currencies are **not** allowed in the MVP. Rounding uses `MidpointRounding.AwayFromZero` and is applied only at explicitly defined computation points (for example, a percentage discount or a proration), never implicitly during storage or summation. Totals are sums of already-rounded line amounts.
-   Validate that payments, invoices, and allocations belong to the exact same `tenant_id` via composite foreign keys: `FOREIGN KEY (tenant_id, invoice_id) REFERENCES finance.invoices (tenant_id, id)`.
-   Enforce idempotency (`platform.idempotency_records`) for payment creation and external payment webhooks.
-   Define overpayment, partial payment, allocation order, refund, cancellation, and correction behavior.
-   Do not silently mutate or delete a historical payment; use append-only reversal records.
-   Keep a traceable audit history in `platform.audit_logs`.
-   Use PostgreSQL's `xmin` system column mapped as an EF Core concurrency token (`.IsRowVersion()`) on `finance.invoices` and `finance.payments` (or explicit `SELECT ... FOR UPDATE` row locking within a transaction) so simultaneous payment allocations cannot corrupt invoice balances.
-   Reconcile external payment provider status with internal state.
-   Ensure dashboard totals in `reporting` can always be recomputed exactly from `finance` source records.

### 10.3 Native ACID transactions and transactional outbox

PostgreSQL provides low-overhead, native multi-table ACID transactions out of the box across local Docker containers, CI Testcontainers, and production clusters.

When recording a payment, allocating it to one or more invoices, writing an audit entry, and emitting a `PaymentRecorded` event:
1.  Open a single PostgreSQL database transaction (`BeginTransactionAsync`).
2.  Insert the payment, insert the payment allocations, and update the target invoice balances (verifying `xmin` / row locks and `CHECK` constraints).
3.  Insert the audit record into `platform.audit_logs` and the integration event into `platform.outbox_events` within the **same transaction**.
4.  Commit the transaction atomically.
5.  Never hold a database transaction open while calling an external HTTP provider (payment gateway, email, or LLM).

------------------------------------------------------------------------

## 11. Performance objective: 200+ requests per second

### 11.1 Define the target first

"200 RPS" is not a complete performance specification. Before benchmarking, agree on:

-   Is 200 RPS a sustained average, a short peak, or a burst?
-   Request mix: reads vs writes vs reports vs uploads vs AI jobs.
-   Number of concurrent virtual users.
-   Payload sizes and response sizes.
-   Data volume and tenant distribution.
-   Authentication/session behavior.
-   Database topology and network location.
-   Latency targets, error-rate target, and test duration.
-   Whether external providers are included in the measurement.

**Recommended initial acceptance target (proposed, must be approved):**
-   Sustain 200 HTTP requests/second for at least 30 minutes on a documented test environment and realistic request mix.
-   API error rate below $1\%$ for expected valid traffic; expected business validation errors are reported separately.
-   For ordinary non-report API endpoints, $p95$ latency below $300\text{ ms}$ and $p99$ below $800\text{ ms}$ under the defined test.
-   No cross-tenant leakage, duplicate financial operations, unbounded memory growth, or queue backlog that grows continuously.
-   PostgreSQL CPU, active connections, buffer cache hit ratio, and disk IOPS remain within agreed safe operating limits.
-   Record hardware/instance sizes, database topology, dataset size, test scripts, and results so the benchmark is repeatable.

### 11.2 Important capacity reality

200 RPS is not necessarily 200 users. One user may generate several requests; one request may be cheap or expensive. A dashboard aggregation, file upload, AI inference request, and simple indexed lookup have very different resource costs.

Do not claim "the system supports 200 RPS" until a repeatable load test proves it on the target deployment configuration.

### 11.3 API and PostgreSQL performance practices

-   Keep API instances stateless so replicas can be added horizontally.
-   Use async I/O (`async`/`await`) for all database and network calls; never block threads on async operations.
-   Register `NpgsqlDataSource` as a singleton (or use `AddDbContextPool<TContext>`) and configure connection-pool sizing explicitly based on PostgreSQL server capacity and `PgBouncer` settings.
-   Use `.AsNoTracking()` and `.Select()` projections for all EF Core read queries; use **Dapper** for performance-critical reporting queries.
-   Design and verify composite B-Tree indexes and partial indexes with `EXPLAIN (ANALYZE, BUFFERS)`.
-   Use **PostgreSQL Materialized Views** (`REFRESH MATERIALIZED VIEW CONCURRENTLY`) or event-driven summary tables in the `reporting` schema to avoid expensive real-time aggregations across millions of attendance or invoice rows on every dashboard load.
-   Bound request bodies, page sizes, concurrency, and expensive filters.
-   Use cancellation tokens (`CancellationToken`) for request-bound operations.
-   Set strict timeouts for external services and database commands.
-   Move long-running AI, export, report, and notification work to background processing.
-   Use rate limits and per-tenant quotas to prevent a noisy tenant from exhausting shared capacity.

### 11.4 Caching policy

Start without Redis unless an identified use case needs shared caching. First optimize queries and indexes; well-indexed queries and maintained read models are expected to help meet the 200+ RPS target, but this must be proven by the load test in section 11.2, not assumed.

Potential cache candidates:
-   Tenant settings with clear invalidation.
-   Plan/feature entitlement data with a short TTL and safe revocation behavior.
-   Repeated read-only reference data.
-   Expensive dashboard summaries after measurement.

Do not casually cache:
-   Authorization decisions without a clear invalidation policy.
-   Financial balances as the only source of truth.
-   Sensitive user data under keys that omit `tenantId` and authorization context.
-   AI results that depend on private context without explicit privacy and cache rules.

### 11.5 Background work, Outbox, and SKIP LOCKED claiming

For long or variable-duration work and outbox event publishing:
-   Return `202 Accepted` and a job identifier for async API endpoints.
-   Store jobs in `platform.background_jobs` and events in `platform.outbox_events`.
-   **Multi-Replica Claiming:** Use PostgreSQL's native **`SELECT ... FOR UPDATE SKIP LOCKED`** inside a short transaction when workers poll for pending jobs or outbox messages:
    ``` sql
    WITH next_jobs AS (
        SELECT id
        FROM platform.background_jobs
        WHERE status = 'Queued' AND scheduled_at <= NOW()
        ORDER BY scheduled_at ASC
        LIMIT @batchSize
        FOR UPDATE SKIP LOCKED
    )
    UPDATE platform.background_jobs j
    SET status = 'Running', locked_by = @workerId, started_at = NOW(),
        lease_expires_at = NOW() + @leaseDuration, attempt_count = attempt_count + 1
    FROM next_jobs
    WHERE j.id = next_jobs.id
    RETURNING j.*;
    ```
-   `SKIP LOCKED` lets replicas claim different rows without waiting on rows another replica has locked, and avoids duplicate *simultaneous* claims. It does **not** remove the need for lease expiry, crash recovery (re-queue rows whose `lease_expires_at` has passed), retry policy, and idempotent handlers. This pattern allows deferring RabbitMQ in the initial MVP; introduce a broker only when measured throughput, fan-out, retention, or operational needs justify it.
-   Perform external calls (payment, email, LLM) **outside** the row-locking transaction: claim and lease in a short transaction, commit, then do the work.
-   Delivery is **at-least-once**. Consumers must be idempotent, retry/dead-letter behavior must be observable, and the system must not promise exactly-once side effects across external systems.
-   Retry transient failures with exponential backoff and jitter (`attempt_count`, `next_retry_at`).
-   Move permanently failed jobs to a `Failed` / dead-letter state with an operator replay endpoint.
-   Make all job handlers and event consumers strictly idempotent.

### 11.6 Load-test plan

Use k6 or an equivalent tool. Run tests against a staging environment that resembles production.

Test profiles:
1.  Smoke: 1--5 RPS for a few minutes to validate the script and environment.
2.  Ramp-up: increase gradually to 50, 100, 150, 200, then 250 RPS.
3.  Sustained: hold 200 RPS for 30 minutes.
4.  Spike: briefly jump above the expected peak to observe recovery.
5.  Soak: longer run to detect memory leaks, `Npgsql` connection pool exhaustion, and outbox buildup.
6.  Stress: continue increasing load until a defined limit is reached, then record the failure mode.
7.  Mixed workload: student list/read, student creation, attendance recording, financial allocations, dashboard reads, and AI job submission.
8.  Tenant skew: simulate a few large tenants and many small tenants.
9.  Dependency degradation: slow/fail email or AI provider and verify core endpoints remain healthy.
10. Recovery: stop the load and verify latency and backlog return to normal.

### 11.7 Example k6 script

``` javascript
import http from 'k6/http';
import { check, sleep } from 'k6';

export const options = {
  scenarios: {
    api_load: {
      executor: 'ramping-arrival-rate',
      startRate: 20,
      timeUnit: '1s',
      preAllocatedVUs: 50,
      maxVUs: 500,
      stages: [
        { target: 50, duration: '2m' },
        { target: 100, duration: '3m' },
        { target: 150, duration: '3m' },
        { target: 200, duration: '5m' },
      ],
    },
  },
  thresholds: {
    http_req_failed: ['rate<0.01'],
    http_req_duration: ['p(95)<300', 'p(99)<800'],
  },
};

const baseUrl = __ENV.BASE_URL;
const token = __ENV.ACCESS_TOKEN;

export default function () {
  const response = http.get(`${baseUrl}/api/v1/students?limit=25`, {
    headers: { Authorization: `Bearer ${token}` },
  });

  check(response, {
    'status is 200': (r) => r.status === 200,
  });

  sleep(0.1);
}
```

### 11.8 Capacity investigation order

When performance fails, investigate in this order:
1.  Confirm the test script and environment are valid.
2.  Find whether latency is in API, PostgreSQL, network, or external provider.
3.  Inspect OpenTelemetry traces and PostgreSQL `pg_stat_statements` slow query metrics.
4.  Review `EXPLAIN (ANALYZE, BUFFERS)` output, index selectivity, and sequential scans.
5.  Check `Npgsql` connection pool wait time, PostgreSQL lock waits (`pg_locks`), CPU, memory, GC, and thread-pool starvation.
6.  Check payload sizes and JSON serialization costs.
7.  Check Materialized View refresh frequency or cache hit/miss behavior.
8.  Check `platform.background_jobs` and `platform.outbox_events` backlog.
9.  Change one variable at a time and rerun the same test.
10. Scale API or PostgreSQL resources only after identifying the bottleneck.

------------------------------------------------------------------------

## 12. Security baseline

Use OWASP API Security risks as a threat-model checklist. At minimum:

-   Enforce object-level authorization for every resource `UUID`.
-   Enforce function-level authorization for privileged actions.
-   Apply Defense-in-Depth tenant isolation (EF Core Global Query Filters + PostgreSQL RLS) to APIs, reports, exports, background jobs, caches, and AI context.
-   Validate all input; use parameterized queries exclusively in EF Core and Dapper—never concatenate user input into raw SQL strings.
-   Restrict request sizes and expensive query options.
-   Use TLS for both HTTP traffic and PostgreSQL connections (`SslMode=VerifyFull` where supported).
-   Apply rate limits by IP, user, and tenant where appropriate.
-   Protect against brute-force login attempts and credential stuffing.
-   Configure CORS narrowly; CORS is not authorization.
-   Use CSRF protection when cookie authentication and browser request patterns require it.
-   Verify webhook signatures and make webhook handlers idempotent via `platform.idempotency_records`.
-   Scan dependencies and container images.
-   Avoid sensitive information in logs and error messages.
-   Keep `platform.audit_logs` access-controlled and append-oriented.
-   Encrypt backups and test restore.
-   Review file upload validation, malware scanning where appropriate, and signed download URLs.
-   Treat AI output and imported documents as untrusted input.
-   Document incident response, credential rotation, and account disablement procedures.

------------------------------------------------------------------------

## 13. Observability and operations

### 13.1 Required telemetry

**Logs**
-   Timestamp, severity, service/version, environment, trace ID, request ID, endpoint, status code, duration, and safe tenant/user identifiers where appropriate.
-   No passwords, access tokens, refresh tokens, payment secrets, or unnecessary personal data.

**Metrics**
-   Requests/sec and request count.
-   Error rate by endpoint/status.
-   $p50$/$p95$/$p99$ HTTP and database query latency.
-   `Npgsql` connection pool metrics (active, idle, waiting requests) and command failure count.
-   PostgreSQL `pg_stat_statements` top queries by total execution time, mean time, and shared buffer usage.
-   CPU, memory, GC, and restarts.
-   Outbox and background job queue depth, oldest-job age, retry count, and failed job count.
-   AI provider latency, job failure rate, and cost/usage metrics.

**Tracing**
-   Trace an incoming request through application use cases, `Npgsql` database commands, and external HTTP calls.
-   Propagate correlation IDs to `platform.background_jobs` and `platform.outbox_events`.
-   Avoid placing sensitive data or raw SQL parameter values containing PII in span attributes.

### 13.2 Health checks

Provide distinct checks for:
-   Liveness (`/health/live`): process is running.
-   Readiness (`/health/ready`): instance can serve requests safely and connect to PostgreSQL (`SELECT 1;`).
-   Dependency health: PostgreSQL and critical storage dependencies.

Do not make liveness depend on every external provider; an email outage should not restart all API instances. Health endpoints must not expose secrets or internal connection strings.

### 13.3 Runbooks to create

-   API high latency / elevated 5xx.
-   PostgreSQL unavailable, failover, or high lock contention (`pg_stat_activity` / `pg_locks`).
-   `Npgsql` / `PgBouncer` connection pool exhaustion.
-   Background job / outbox backlog growth.
-   AI provider outage or unexpected cost spike.
-   Failed payment webhook/reconciliation.
-   Suspected cross-tenant data exposure.
-   Point-in-time restore (PITR) from PostgreSQL backup.
-   Roll back a release and handle database schema compatibility.
-   Rotate compromised secrets.
-   Disable a tenant or user safely.

------------------------------------------------------------------------

## 14. Environments, deployment, and CI/CD

### 14.1 Environments

-   **Local:** Docker Compose running PostgreSQL 17, synthetic seed data, local secrets via `.NET User Secrets` excluded from Git.
-   **CI:** build and test on each pull request using **Testcontainers for PostgreSQL** for realistic integration tests.
-   **Staging:** production-like managed PostgreSQL configuration and isolated non-production data.
-   **Production:** restricted access, managed secrets, automated WAL backups (PITR), monitoring, and release approvals.

Never copy production personal data into development or staging without a documented and approved masking process.

### 14.2 CI pipeline

1.  Restore dependencies.
2.  Compile/build in Release configuration.
3.  Run unit tests and `NetArchTest` architecture boundary tests.
4.  Run integration tests against ephemeral PostgreSQL 17 containers via Testcontainers.
5.  Build self-contained **EF Core Migration Bundles** (`dotnet ef migrations bundle`) and validate migration scripts.
6.  Run format/style and static analysis checks.
7.  Run dependency and secret scanning.
8.  Build container image.
9.  Generate/publish OpenAPI artifact.
10. Apply migration bundle and deploy to staging.
11. Run smoke and contract tests.
12. Approve, run migration step, and deploy to production.
13. Run post-deployment checks and monitor.

### 14.3 Database migration policy (Expand-and-Contract)

PostgreSQL schema changes require disciplined zero-downtime migration practices:
-   **Never run `Database.MigrateAsync()` automatically inside `Program.cs` on application startup** in production (to prevent race conditions across starting replicas and coupling app boot to schema locks). Execute **EF Core Migration Bundles** as an explicit, gated step in the CI/CD pipeline before rolling out new API containers.
-   Follow the **Expand-and-Contract** pattern for breaking changes:
    1.  *Expand:* Add nullable columns or new tables in Release N while keeping compatibility with Release N-1 code.
    2.  *Backfill:* Populate data in bounded batches.
    3.  *Contract:* Enforce `NOT NULL` constraints or drop deprecated columns in a subsequent release once no running code references them.
-   Create new indexes on large production tables using `CREATE INDEX CONCURRENTLY` to avoid locking writes. This command cannot run inside a transaction block, so the migration pipeline must execute it explicitly outside the normal transactional migration batch (in EF Core, use `migrationBuilder.Sql(..., suppressTransaction: true)`).
-   Set a strict `lock_timeout` (e.g., `SET lock_timeout = '5s';`) in migration scripts so a migration fails fast rather than queueing behind a long-running query and blocking all traffic.
-   Version integration events (`platform.outbox_events`) independently from internal database table shapes.

### 14.4 Production topology

Initial topology depends on budget and managed services. A solid baseline pattern is:
-   HTTPS ingress/load balancer.
-   Two or more stateless API replicas when availability requirements justify them.
-   **Managed PostgreSQL 17** with High Availability (synchronous standby / automated failover), automated backups, and **`PgBouncer`** connection pooling enabled.
-   Object storage for files.
-   Managed secret storage.
-   Centralized logs/metrics/traces.
-   A separate worker deployment when async processing needs independent scaling.

------------------------------------------------------------------------

## 15. Backup, recovery, and reliability

Before production, define and approve:
-   **RPO:** maximum acceptable data loss measured in time (supported via PostgreSQL continuous WAL archiving / Point-in-Time Recovery - PITR).
-   **RTO:** maximum acceptable time to restore service.
-   Automated daily base backups + continuous WAL archiving retention schedule.
-   Encryption and access control for backups.
-   Restore test frequency (automatically or manually restoring into an isolated environment to verify data integrity).
-   Who can initiate a restore.
-   How external payment records are reconciled after restoration.
-   How `platform.outbox_events` and `platform.background_jobs` are handled after PITR without duplicate external effects.
-   Incident communication and escalation.

A backup is not proven until restoration has been tested. Keep backup access separate from routine application credentials.

------------------------------------------------------------------------

## 16. Development workflow and Git conventions

### 16.1 Branching

Choose one simple team-wide model. For a small team, trunk-based development with short-lived feature branches is recommended:

-   `main` is always releasable.
-   Feature branches are short-lived.
-   Pull requests require automated checks and peer review.
-   Avoid long-lived integration branches.
-   Use release tags and changelog notes.

### 16.2 Commit and PR expectations

A PR should contain:
-   What problem it solves.
-   Which module/API contract changes.
-   Any EF Core migration, SQL DDL, or index changes (along with `EXPLAIN` output for new queries).
-   Security/tenant-isolation impact.
-   Tests added and results.
-   Configuration changes.
-   Deployment or rollback notes.

### 16.3 Definition of Done

A feature is done only when:
-   Acceptance criteria are met.
-   API contract is reviewed and documented.
-   Authentication/authorization and tenant isolation (Global Query Filters + RLS) are verified.
-   Validation and error handling are consistent.
-   Tests cover success, failure, and security boundaries (including Testcontainers integration tests).
-   Queries, migrations, and indexes are reviewed.
-   Logs and audit behavior (`platform.audit_logs`) are appropriate.
-   No secrets or unnecessary personal data are logged.
-   Build, architecture tests, and CI pass.
-   Documentation is updated.
-   Staging verification is complete where applicable.

------------------------------------------------------------------------

## 17. Sprint plan: zero to production

The durations below are placeholders. Estimate after the team confirms availability, scope, and experience.

### Phase 0 --- Discovery and architecture approval

Deliverables:
-   MVP scope and explicit exclusions.
-   User roles and permission matrix.
-   Key user journeys.
-   Finance rules, constraints, and edge cases.
-   Approved architecture diagrams and PostgreSQL schema boundaries.
-   ADRs for stack, tenancy, auth, PostgreSQL/EF Core, finance, integrations, and deployment.
-   API collaboration process with frontend, AI, and data teams.

Exit gate: the team agrees on what the first pilot must do and what is intentionally deferred.

### Phase 1 --- Engineering foundation

Deliverables:
-   Solution/repository structure with `NetArchTest` rules.
-   Dependency rules and code style.
-   Local Docker Compose setup with PostgreSQL 17.
-   Base `DbContext` infrastructure, `TenantSaveChangesInterceptor`, and EF Core migration bundle setup.
-   Configuration and secret-handling policy.
-   OpenAPI and consistent Problem Details error responses.
-   Unit and Testcontainers integration test projects.
-   CI build and test pipeline.
-   Logging, trace IDs, health checks.
-   Provider interfaces with mock adapters (`IPaymentProvider`, `IEmailProvider`, `ISmsProvider`, `IObjectStorage`) and their contract tests (section 0.3).
-   Retention options model and dry-run retention job skeleton (section 0.2).

Exit gate: clean checkout builds, applies migrations, and runs integration tests against PostgreSQL reproducibly.

### Phase 2 --- Identity and tenancy

Deliverables:
-   `identity` and `tenancy` schemas and migrations.
-   Authentication flow (BFF cookie sessions with server-side session store).
-   Tenant creation and owner membership.
-   Staff invitation/membership lifecycle and `permissionsVersion` enforcement.
-   EF Core Global Query Filters + PostgreSQL RLS policy enforcement.
-   Cross-tenant integration tests.
-   Audit logging in `platform.audit_logs` for privileged changes.

Exit gate: no tested cross-tenant access path succeeds at either the application or database level.

### Phase 3 --- Academic core

Deliverables:
-   `academic` schema (`students`, `groups`, `enrollments`, `sessions`).
-   Student create/read/update/archive.
-   Group management and enrollment lifecycle.
-   Session scheduling.
-   Composite keyset pagination and search/filtering.
-   Index review and `EXPLAIN (ANALYZE, BUFFERS)` query plans.
-   Frontend integration contract.

Exit gate: core teacher/secretary flows work end-to-end.

### Phase 4 --- Attendance

Deliverables:
-   `attendance.attendance_records` table and unique constraints.
-   Session attendance recording and bulk upsert.
-   Duplicate prevention via `UNIQUE (tenant_id, session_id, student_id)`.
-   Correction policy and audit trail.
-   Attendance summaries in `reporting`.
-   Concurrent-write tests.

Exit gate: repeated and concurrent requests cannot create invalid duplicate attendance state.

### Phase 5 --- Finance core

Deliverables:
-   `finance` schema (`invoices`, `payments`, `payment_allocations`, `expenses`).
-   ACID payment recording and allocation workflows with `xmin` concurrency tokens and `CHECK` constraints.
-   Receipts and immutable reversal/correction workflow.
-   Idempotency (`platform.idempotency_records`) and audit logging.
-   Transactional outbox (`platform.outbox_events`) integration.
-   Reconciliation and high-concurrency tests.
-   Dashboard totals in `reporting` reconciled against `finance` source records.

Exit gate: finance invariants hold under retry, concurrency, and simulated failures.

### Phase 6 --- SaaS operations and reporting

Deliverables:
-   `subscriptions` schema, plan, and entitlement model.
-   Subscription state and tenant usage quotas.
-   `reporting` Materialized Views / read models for fast dashboard queries.
-   Operational metrics and alerts.
-   Approved data export or outbox event contract.

Exit gate: entitlements are enforced by backend, and reports meet latency targets with agreed definitions.

### Phase 7 --- AI integration

Deliverables:
-   `learning.ai_jobs` table (`JSONB` metadata/payloads) and `platform.background_jobs` worker polling (`FOR UPDATE SKIP LOCKED`).
-   Provider adapter, quotas, and cost controls.
-   JSON schema output validation.
-   Privacy minimization and prompt-injection defenses.
-   Retry/dead-letter behavior.
-   Frontend job-status experience.
-   AI evaluation and latency/cost baseline.

Exit gate: AI provider failure does not break core operations; jobs are authorized and idempotently handled.

### Phase 8 --- Performance and production readiness

Deliverables:
-   Realistic k6 test suite.
-   200 RPS benchmark report and PostgreSQL `pg_stat_statements` bottleneck analysis.
-   Security and RLS penetration test results.
-   PostgreSQL PITR backup/restore exercise.
-   Runbooks and alerts.
-   EF Core migration bundle deployment and rollback rehearsal.
-   Pilot feedback and prioritized fixes.

Exit gate: approved SLOs are met in the documented environment and all critical security/data-integrity defects are closed.

### Phase 9 --- Scale and evolve

Only after measuring real usage:
-   Optimize hot queries and Materialized View refresh strategies.
-   Add Redis if it solves a measured problem.
-   Scale out worker replicas or introduce a dedicated message broker if volume justifies it.
-   Add PostgreSQL read-replicas for heavy analytical/reporting workloads.
-   Consider service extraction only for a module with a real independent scaling or deployment need.

------------------------------------------------------------------------

## 18. First vertical slice

Do not build every module skeleton before proving the architecture. Build one end-to-end path:

1.  Create a tenant in `tenancy.tenants`.
2.  Create/link the owner account in `identity.users` and `tenancy.memberships`.
3.  Authenticate the owner and establish the verified `ITenantContext`.
4.  Create a student in `academic.students` with a `UUIDv7` ID.
5.  List students with bounded composite keyset pagination.
6.  Verify Tenant A cannot fetch or mutate Tenant B's student (testing both EF Core Global Query Filters and PostgreSQL RLS).
7.  Verify validation errors and Problem Details error responses.
8.  Run automated integration tests against PostgreSQL 17 using Testcontainers.
9.  Publish the OpenAPI contract.
10. Apply the EF Core migration bundle, deploy to staging, and run a smoke test.

This validates the real seams between HTTP, application logic, tenancy, PostgreSQL schemas, migrations, tests, and deployment.

------------------------------------------------------------------------

## 19. Architecture decision records (ADRs)

Create one file per decision in `docs/decisions/`.

Suggested list:
-   `ADR-001-dotnet-runtime.md`
-   `ADR-002-postgresql-and-efcore-data-access.md`
-   `ADR-003-modular-monolith-and-schema-isolation.md`
-   `ADR-004-multi-tenancy-defense-in-depth.md`
-   `ADR-005-authentication-authorization.md`
-   `ADR-006-relational-jsonb-modeling-and-indexes.md`
-   `ADR-007-financial-acid-consistency.md`
-   `ADR-008-api-contract-versioning.md`
-   `ADR-009-async-jobs-and-outbox-skip-locked.md`
-   `ADR-010-observability.md`
-   `ADR-011-deployment-migrations-and-secrets.md`
-   `ADR-012-backup-pitr-recovery.md`
-   `ADR-013-ai-integration-boundary.md`
-   `ADR-014-data-engineering-integration.md`
-   `ADR-015-performance-targets.md`

Each ADR should state:
1.  Context and problem.
2.  Decision.
3.  Alternatives considered (e.g., documenting why PostgreSQL + `JSONB` was chosen over MongoDB in `ADR-002`).
4.  Consequences and trade-offs.
5.  Security and operational impact.
6.  Review trigger --- what evidence could cause the decision to change.

------------------------------------------------------------------------

## 20. Release checklist

### Product and contracts

-   [ ] Scope and acceptance criteria approved.
-   [ ] Frontend API contract reviewed.
-   [ ] AI contract reviewed if applicable.
-   [ ] Data event/export contract reviewed if applicable.
-   [ ] Breaking changes and Expand-and-Contract database migrations documented.

### Security

-   [ ] Tenant isolation tests (Global Query Filters + PostgreSQL RLS) pass.
-   [ ] Authorization matrix, session revocation, CSRF, and `permissionsVersion` mismatch tests pass.
-   [ ] Secrets are outside source control.
-   [ ] Rate limits and request-size limits are configured.
-   [ ] Logs contain no secrets or unnecessary sensitive data.
-   [ ] Webhooks are authenticated and idempotent.
-   [ ] File access and upload rules are reviewed.

### Data and correctness

-   [ ] Composite indexes reviewed against actual `EXPLAIN (ANALYZE, BUFFERS)` query plans.
-   [ ] Financial ACID invariants, `CHECK` constraints, and `xmin` concurrency tested.
-   [ ] Duplicate/retry and idempotency behavior tested.
-   [ ] PostgreSQL PITR backup and restore tested.
-   [ ] EF Core migration bundle and rollback/forward-fix plan reviewed.

### Reliability and performance

-   [ ] Health checks and alerts are active.
-   [ ] Load test completed on a documented staging environment.
-   [ ] 200+ RPS acceptance target met or explicitly re-scoped.
-   [ ] $p95$/$p99$ latency and error rate are within approved targets.
-   [ ] `FOR UPDATE SKIP LOCKED` queue/backpressure behavior tested.
-   [ ] Deployment rollback rehearsed.

### Operations

-   [ ] Runbooks exist for major failure modes.
-   [ ] On-call/escalation ownership is defined.
-   [ ] Release notes and known limitations are recorded.
-   [ ] Pilot feedback path is ready.

------------------------------------------------------------------------

## 21. Risks and open questions

The following must be resolved before the related functionality is considered production-ready:

1.  **Financial business rules:** confirm exact overpayment, partial allocation, refund, and discount rules so PostgreSQL constraints and domain invariants match product expectations.
2.  **Client authentication topology (resolved, D1):** BFF cookie sessions for the web app. Re-open only when a mobile app or standalone API clients are approved; then add OAuth/OIDC or short-lived JWT + refresh-token rotation as a separate ADR.
3.  **Hosting and managed PostgreSQL:** provider and region remain open (section 0.3); decide provider, region, `PgBouncer` configuration, HA topology, and data-residency obligations before production.
4.  **200 RPS workload definition:** define workload mix, latency/error SLOs, dataset size, and hardware before declaring success.
5.  **Subscriptions and payment provider:** the real provider remains open (D3, section 0.3); define source of truth, webhook verification, retries, refunds, and reconciliation, then run the adapter contract tests in the provider sandbox.
6.  **Student data/privacy:** provisional retention defaults are in section 0.2; legal review must confirm or replace them, and define consent, export, and access policies, before production.
7.  **AI privacy/cost:** define provider approval, data minimization, job quotas, logging, and human review.
8.  **Analytics freshness:** decide whether the MVP needs scheduled exports, outbox events, or read-replica access.
9.  **Availability targets:** decide expected uptime and acceptable RPO/RTO for PostgreSQL PITR.
10. **Team ownership:** name owners for API, frontend, AI, data pipeline, deployment, and incident response.

------------------------------------------------------------------------

## 22. Official references

Use official documentation as the authoritative source for version-specific behavior and configuration:

-   .NET support policy: https://dotnet.microsoft.com/en-us/platform/support/policy
-   ASP.NET Core documentation: https://learn.microsoft.com/en-us/aspnet/core/
-   ASP.NET Core security: https://learn.microsoft.com/en-us/aspnet/core/security/
-   ASP.NET Core rate limiting: https://learn.microsoft.com/en-us/aspnet/core/performance/rate-limit
-   Entity Framework Core documentation: https://learn.microsoft.com/en-us/ef/core/
-   Npgsql (.NET Data Provider for PostgreSQL): https://www.npgsql.org/doc/index.html
-   PostgreSQL 17 documentation: https://www.postgresql.org/docs/17/index.html
-   PostgreSQL Row Security Policies (RLS): https://www.postgresql.org/docs/17/ddl-rowsecurity.html
-   PostgreSQL JSON Types (`JSONB`): https://www.postgresql.org/docs/17/datatype-json.html
-   OpenAPI specification: https://spec.openapis.org/oas/latest.html
-   OpenTelemetry documentation: https://opentelemetry.io/docs/
-   Testcontainers for .NET: https://dotnet.testcontainers.org/
-   Docker documentation: https://docs.docker.com/
-   k6 documentation: https://grafana.com/docs/k6/latest/
-   OWASP API Security: https://owasp.org/www-project-api-security/

------------------------------------------------------------------------

## Final recommendation

Build EduCore as a **stateless ASP.NET Core (.NET 10) modular monolith backed by PostgreSQL 17 (using schema-per-module isolation, relational ACID integrity, and targeted `JSONB`), Defense-in-Depth tenant isolation (EF Core Global Query Filters + PostgreSQL RLS), explicit OpenAPI contracts, and automated Testcontainers integration tests**. Keep AI and analytics behind stable integration boundaries. Use PostgreSQL `FOR UPDATE SKIP LOCKED` to move long-running work and outbox publishing out of HTTP request handlers without premature broker complexity. Use metrics and repeatable load tests to prove the 200+ RPS objective.

The backend owner's highest-value work is to make business rules, schema boundaries, authorization, contracts, tests, and operational behavior explicit. Those decisions—not the number of frameworks or distributed services—will determine whether EduCore remains safe, fast, and maintainable as the product grows.