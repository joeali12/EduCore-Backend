# ADR-003 - Modular monolith and schema isolation

- **Status:** Accepted for implementation (owner-approved 2026-10-27; production prerequisites in section 9.4)
- **Date:** 2026-10-27
- **Decision owner:** Project Owner (legal name not recorded in the repository)
- **Source authority:** Baseline section 4; section 19 requires this ADR
- **Traceability:** lines 215-335, 1429-1434

## 1. Context

EduCore must keep business rules testable, enforce module and tenant boundaries,
support native ACID transactions, and remain deployable by a small team. The
source chooses a modular monolith with one PostgreSQL database, schema-per-module
isolation, and module-scoped `DbContext`s.

## 2. Decision

### Baseline (pending ADR approval)

- **Deployment style:** one main ASP.NET Core API application initially; a
  separate worker process may be introduced when background work needs
  independent scaling (lines 217-219, 34).
- **Dependency direction** (lines 227-241):
  - `EduCore.Api` depends on `EduCore.Application` and
    `EduCore.Infrastructure`.
  - `EduCore.Application` depends on `EduCore.Domain`.
  - `EduCore.Domain` must not depend on API, EF Core, Npgsql, or external
    providers.
  - `EduCore.Application` must not depend directly on PostgreSQL/EF Core
    implementation details.
  - `EduCore.Infrastructure` implements interfaces and owns `DbContext`s.
  - API maps HTTP contracts to application requests and results to HTTP
    responses.
- **Module ownership:** each module owns a PostgreSQL schema and a
  module-scoped `DbContext` (lines 316-331). The source assigns:

  | Module | Schema | Owns | Must not own |
  |---|---|---|---|
  | Identity | `identity` | Accounts, login lifecycle, sessions, recovery | Center-specific student business data |
  | Tenancy | `tenancy` | Tenants, memberships, roles/permissions, status/context | Financial transactions |
  | Academic | `academic` | Students, groups, enrollments, teachers, sessions | Payment settlement logic |
  | Attendance | `attendance` | Attendance records and rules | Identity credentials |
  | Finance | `finance` | Invoices, payments, allocations, expenses, reversals | Login/session implementation |
  | Subscriptions | `subscriptions` | Plans, entitlements, tenant subscription state | Center tuition ledger |
  | Notifications | `notifications` | Delivery attempts and preferences | Source-of-truth academic data |
  | Learning/AI | `learning` | Learning objects, AI job metadata/contracts (`JSONB`) | Unrestricted tenant data access |
  | Reporting | `reporting` | Read models and Materialized Views | Independent edits to source data |
  | Platform Core | `platform` | Audit logs, idempotency, outbox, background jobs | Domain business logic |

- **Cross-module writes:** modules must not inject or query another module's
  `DbContext` for write operations (line 334).
- **Cross-module composite screens:** use in-process domain events to maintain
  read projections, or PostgreSQL Materialized Views in the `reporting` schema
  (line 335).
- **Boundary enforcement:** `NetArchTest` rules run in
  `EduCore.ArchitectureTests` (lines 180, 298, 334).
- **Suggested solution layout:** `src/EduCore.Api`,
  `src/EduCore.Application`, `src/EduCore.Domain`,
  `src/EduCore.Infrastructure`, `src/EduCore.Contracts`;
  `workers/EduCore.Worker` only when needed; `tests/...` (lines 243-312).

### Proposed recommendation (NOT approved)

None. The source selects the architecture style. The following are clarification
items, not recommendations.

## 3. Consequences

- One deployable and one database keep local development, deployment, and
  cross-module ACID transactions simple.
- Schema and `DbContext` boundaries prepare for future service extraction, but a
  shared database still permits accidental coupling if boundaries are not
  enforced.
- In-process domain events and Materialized Views introduce eventual consistency
  between source modules and reporting.
- The shared `EduCore.Contracts` project can become a coupling point; the source
  warns to split or localise contracts if that happens (line 314).
- `NetArchTest` can enforce project dependencies but cannot prove semantic module
  ownership; code review remains necessary.

## 4. Alternatives considered

- **Microservices:** explicitly rejected for the MVP (lines 34, 108-110, 211).
- **Kubernetes:** explicitly excluded in phase 1 (line 34).
- **Kafka / large event platform:** explicitly not a default (lines 110, 211).
- **Service extraction:** deferred until a module has a demonstrated independent
  scaling or deployment need (lines 1285-1292).

**TBD:** the source does not record alternatives such as a layered monolith
without module boundaries, or schema-per-tenant. This ADR does not invent them.

## 5. Open decisions / TBD

| ID | Open item | Exact clarification needed |
|---|---|---|
| 003-A | Cross-module reads | Line 334 prohibits injecting/querying another module's `DbContext` **for write operations**. Does that permit direct cross-module reads, or are all cross-module reads required to go through read models/events? The later example recommends read models but does not state a hard rule. |
| 003-B | Cross-schema foreign keys | Line 371 says enforce FKs within the same schema and use application validation/triggers "where appropriate" across schemas, but the example `academic.students` has an FK to `tenancy.tenants` (lines 395-396). Which cross-schema FKs are permitted, and who owns their migrations? |
| 003-C | Module project granularity | The structure shows module folders inside shared Application/Domain/Infrastructure projects, not one project per module. Is that the approved structure, or are separate module assemblies required for `NetArchTest` enforcement? |
| 003-D | `EduCore.Contracts` scope | Which contracts genuinely need to be shared, and when must a contract be split or localised (line 314)? |
| 003-E | Worker project timing | The structure says `EduCore.Worker` is added "when needed" (line 294), but Phase 1 includes a retention job skeleton and Phase 7 requires worker polling. Which phase creates the worker host? |
| 003-F | Architecture-test rule set | Which exact dependency and naming rules must `NetArchTest` enforce? The source states principles but not the rule catalogue. |
| 003-G | Domain event mechanism | Which in-process event dispatcher, transaction boundary, and idempotency behaviour are approved? The source names the pattern but not the implementation. |
| 003-H | Reporting ownership | Which module owns reporting projections, who approves their definitions, and how are refreshes coordinated? See ADR-004 and ADR-010. |
| 003-I | Module-level authorization | Module boundaries are not authorization boundaries. Confirm that every module still enforces tenant and permission checks independently (lines 985-987). |
| 003-J | Platform writes inside module transactions | Line 318 gives each module a dedicated `DbContext`; line 334 forbids writing through another module's `DbContext`; line 810 requires audit/outbox rows in `platform` within the **same transaction**, and line 675 requires `platform.background_jobs` in the ACID transaction. Is `platform` a shared kernel with an approved write interface, or does each module own its audit/outbox/job rows? How is one physical transaction preserved? See report P1-16. |

## 6. Security and operational impact

- Schema isolation is not a substitute for RLS; the defense-in-depth model still
  applies to every tenant-owned table (ADR-004).
- Cross-module read models and Materialized Views must apply the same tenant and
  authorization filters as normal endpoints (lines 481-482, 987).
- A shared `DbContext` or shared table access would undermine module ownership
  and future extraction.
- Operational coupling remains: one database, one migration pipeline, one
  deployment unit until extraction is justified.

## 7. Review trigger

Revisit this ADR if:

- A module needs independent scaling or deployment.
- Module coupling causes repeated cross-module queries or transactional
  contention.
- The team size or ownership model changes.
- `NetArchTest` cannot express a required boundary.
- A future service extraction is proposed.

## 8. Traceability

- Architecture style: lines 215-241.
- Suggested structure: lines 243-314.
- Module/schema ownership: lines 316-335.
- Microservice/Kubernetes exclusions: lines 34, 106-115, 209-211.
- Scale/extraction criteria: lines 1285-1292.
- ADR requirement: lines 1319-1342.
## 9. Owner acceptance record — 2026-10-27

**Status:** Accepted for implementation by the Project Owner on 2026-10-27.
**Approval record:** `OWNER-DECISION-ADDENDUM-2026-10-27.md` sections 2 and 4.
Sections 1-8 above are preserved.

### 9.1 Existing architecture text

The first release is a modular monolith in one repository. Modules own their
schema and application behavior. Cross-module writes go through module
interfaces, not another module's persistence internals. Background work uses the
PostgreSQL outbox/job queue. No Redis, Kafka, RabbitMQ, service mesh, or
microservices are introduced without measured need. Section 2 above is
unchanged.

### 9.2 Owner-approved clarifications

- One deployable API and one worker are sufficient for launch.
- The platform team provisions tenants; there is no unrestricted self-service
  tenant signup.
- A real production release includes real provider adapters, subject to
  credential prerequisites.
- No tests are added or run in this implementation task.

### 9.3 Implementation details

| Open item | Disposition |
|---|---|
| 003-A | Cross-module reads use module query services/read models; direct use of another module's persistence internals is prohibited. |
| 003-B | Permitted cross-schema FKs: tenant-owned roots to `tenancy.tenants`; attendance/exams/finance to academic entities; migration order follows the owning schema. |
| 003-C | Shared `Domain`, `Application`, `Infrastructure`, and `Contracts` assemblies with module folders; one physical `EduCoreDbContext` for transactional consistency. |
| 003-D | `EduCore.Contracts` contains transport DTOs and enums only; domain entities are not exposed across the API boundary. |
| 003-E | `EduCore.Worker` exists from the foundation phase and hosts outbox/job processing. |
| 003-F | Architecture-test rules are documented as future gates; they are not implemented because tests were not authorized. |
| 003-G | Domain events are persisted through the transactional outbox; no in-memory dispatcher is the source of truth. |
| 003-H | A reporting module owns read models and report definitions; no materialized views are exposed. |
| 003-I | Module boundaries are not authorization boundaries; every module enforces tenant and permission checks. |
| 003-J | `platform` audit/outbox/job tables are a shared transactional kernel written through internal interfaces in the same physical transaction. |

### 9.4 Remaining TBD / external prerequisites

- Architecture-test enforcement and a formal module dependency catalogue remain
  future work because tests were not authorized.
- Reporting definitions and materialized-view policy require later owner
  approval if reporting expands beyond the implemented read models.
- No microservice split or external broker is approved.

### 9.5 Acceptance effect

Accepted for implementation of the modular monolith. Scale-driven decomposition
remains deferred.
