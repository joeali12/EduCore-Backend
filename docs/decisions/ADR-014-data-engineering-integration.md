# ADR-014 - Data engineering integration

- **Status:** Accepted for implementation (owner-approved 2026-10-27; production prerequisites in section 9.4)
- **Date:** 2026-10-27
- **Decision owner:** Project Owner (legal name not recorded in the repository)
- **Source authority:** Baseline sections 9.3, 17 Phase 6; open item 8
- **Traceability:** lines 708-755, 1248-1257, 1403, 1319-1342

## 1. Context

EduCore's operational PostgreSQL database is the source of truth. Data
Engineering needs analytics, reporting, and pipelines without unrestricted access
to production or uncontrolled writes to operational schemas. The source defines
ownership, a preferred data-sharing order, an event envelope, and consumer
obligations. The MVP sharing mode is not selected.

## 2. Decision

### Baseline (pending ADR approval)

**Ownership** (lines 710-721):

- **Data Engineering owns:** analytics warehouse/lakehouse and ingestion
  pipelines; transformations, analytics models, data quality checks, BI datasets;
  analytical definitions agreed with product (for example "active student",
  "collected revenue"); pipeline monitoring and freshness reporting.
- **Backend owns:** operational source-of-truth schemas and ACID correctness;
  event schema and publication guarantees via `platform.outbox_events`; tenant
  authorization and privacy controls for exports; stable UUIDv7 IDs, UTC
  timestamps, event versions, and documented business semantics; avoiding
  unannounced schema changes.

**Preferred data-sharing order** (lines 723-727):

1. Versioned domain/integration events written atomically to
   `platform.outbox_events` and published via durable transport when required.
2. Scheduled, access-controlled exports for early MVP analytics.
3. Approved read-only views/projections in the `reporting` schema or a
   read-replica for operational dashboards.
4. Direct production primary database reads only as a deliberate, reviewed
   exception.

**No pipeline writes:** data pipelines must not update operational business
schemas directly; corrections go through the owning application or a governed
repair process (line 729).

**Event envelope** (lines 731-745): `eventId`, `eventType`, `schemaVersion`,
`occurredAt`, `tenantId`, `correlationId`, `data`.

**Data team agreement** (lines 747-755):

- Publish schemas and a compatibility policy.
- Idempotent ingestion keyed by `eventId` or a stable business key.
- Expect retries and duplicates.
- Track late and out-of-order events.
- Provide a dead-letter/replay process.
- Establish freshness SLAs and data quality checks.
- Define how deletion/correction propagates to analytical stores.
- Do not assume exactly-once end-to-end; consumers must be idempotent.

**Phase 6 deliverable:** an approved data export or outbox event contract
(line 1255).

### Proposed recommendation (NOT approved)

None. The MVP sharing mode is explicitly open (Section 21 item 8, line 1403).

## 3. Consequences

- Event-driven integration gives near-real-time analytics but adds outbox
  publication, versioning, and consumer-idempotency work.
- Scheduled exports are simpler but introduce latency and file-access security
  requirements.
- Reporting views/read replicas reduce production impact but require
  tenant-isolation and refresh design.
- Direct production reads create coupling and security risk; they are an
  exception, not the default.
- Deletion/correction propagation to analytical stores is required but not yet
  designed; this is a privacy risk.

## 4. Alternatives considered

- **Outbox events:** preferred option (line 724).
- **Scheduled access-controlled exports:** preferred early-MVP option (line 725).
- **Reporting views/read replica:** approved option (line 726).
- **Direct production primary reads:** only as a deliberate reviewed exception
  (line 727).
- **Pipeline writes to operational schemas:** explicitly prohibited (line 729).
- **Exactly-once end-to-end delivery:** explicitly not assumed (line 755).

**TBD:** the source does not select which option the MVP uses.

## 5. Open decisions / TBD (blocking)

| ID | Open item | Exact clarification needed |
|---|---|---|
| 014-A | MVP sharing mode | Does the MVP use outbox events, scheduled exports, reporting views/read replica, or a combination? Section 21 item 8 is open (line 1403). |
| 014-B | Event schema registry | Where are event schemas published, how are they versioned, and what compatibility policy applies? |
| 014-C | Freshness SLA | What freshness is required for each analytics dataset, and who monitors it? |
| 014-D | Export contract | What file format, partitioning, delivery method, access control, audit, and expiry apply to exports? |
| 014-E | Deletion/correction propagation | How are tenant termination, user deletion/anonymization, and retention deletions propagated to warehouse/lakehouse/BI copies? |
| 014-F | Read replica | Is a PostgreSQL read replica approved for the MVP or later? What topology and lag tolerance? |
| 014-G | Direct-primary exception | What is the approval process, access control, and audit for the exception path? |
| 014-H | Event publication | Are outbox events actually published in the MVP, and through what transport? See ADR-009. |
| 014-I | Event retention | How long are outbox events and analytical copies retained? |
| 014-J | Idempotency keys | Which key does each consumer use (`eventId` vs stable business key), and how are duplicates detected? |
| 014-K | Late/out-of-order events | What watermark, lateness tolerance, and correction policy apply? |
| 014-L | DLQ/replay | Who owns the dead-letter queue and replay process, and how is replay authorized? |
| 014-M | Data quality checks | Which checks are required, and what happens when they fail? |
| 014-N | Analytical definitions | Who approves definitions such as "active student" and "collected revenue", and how are they versioned? |
| 014-O | PII/minimization | Which fields may leave the operational database, and how are they masked/aggregated? |
| 014-P | Data residency | Do analytics stores have the same residency constraints as the operational database? Hosting is open. |
| 014-Q | Backfill/replay | How are historical backfills performed without double-counting or violating tenant isolation? |
| 014-R | Finance reconciliation | How do analytical finance totals reconcile exactly to `finance` source records (line 801)? |

## 6. Security and operational impact

- Analytical copies are derived tenant data and need equivalent access control;
  a warehouse without tenant isolation can expose all tenants.
- Exports must be access-controlled, audited, and expiring; signed URLs are
  subject to the object-storage rules (D4).
- Deletion propagation is a privacy/retention obligation, not just a pipeline
  concern.
- Event payloads must minimize PII and never include secrets.
- Direct production access must not use the application role or bypass RLS.
- Freshness failures and data-quality errors need alerting.

## 7. Review trigger

Revisit this ADR if:

- The MVP analytics mode is selected.
- Event volume/transport changes.
- A read replica is introduced.
- Privacy/retention obligations change.
- A data-quality or deletion-propagation incident occurs.
- Analytical definitions change.

## 8. Traceability

- Data engineering integration: lines 708-755.
- Phase 6 deliverables: lines 1248-1257.
- Open analytics freshness item: line 1403.
- Finance reporting reconciliation: line 801.
- ADR requirement: lines 1319-1342.
## 9. Owner acceptance record — 2026-10-27

**Status:** Accepted for implementation by the Project Owner on 2026-10-27.
**Approval record:** `OWNER-DECISION-ADDENDUM-2026-10-27.md` sections 2 and 8.
Sections 1-8 above are preserved.

### 9.1 Existing architecture text

Data engineering must not compromise tenant isolation or finance reconciliation.
The source leaves the MVP sharing mode open. Reporting, exports, events, and
analytics must have explicit access control, retention, and deletion propagation.
Direct primary-database access for analytics is an exception, not the default.
Section 2 above is unchanged.

### 9.2 Owner-approved clarifications

- Analytics/data-warehouse integration is deferred for the first release.
- Dashboards, reports, and access-controlled exports are in scope.
- Outbox events are included, but no external broker/warehouse is connected.
- Tenant isolation and finance reconciliation remain mandatory.

### 9.3 Implementation details

| Open item | Disposition |
|---|---|
| 014-A | Outbox events plus access-controlled in-app reports/exports; no warehouse/lakehouse in the MVP. |
| 014-B | Event types and schema versions are documented in code/data dictionary; compatibility is additive. |
| 014-C | Dashboards read current operational data; no external freshness SLA is claimed. |
| 014-D | `.xlsx`/`.csv` exports with tenant-scoped queries, authorization, audit, short-lived download, and expiry. |
| 014-E | No external copies in the MVP; exports are transient and audited. Deletion propagation to future stores is a documented requirement. |
| 014-F | No read replica in the first release. |
| 014-G | Any future direct-primary exception requires platform approval and audit; none is implemented. |
| 014-H | Outbox events are processed internally; no external transport. |
| 014-I | Outbox rows retained 30 days; report/export artifacts expire. |
| 014-J | Consumers use event IDs plus stable business keys; handlers are idempotent. |
| 014-K | Late/out-of-order events are tolerated; no ordering guarantee; corrections are explicit. |
| 014-L | DLQ/replay is platform-only and audited. |
| 014-M | Report queries validate tenant scope and finance totals; no automated data-quality suite is added. |
| 014-N | Report definitions are documented; material changes require owner approval. |
| 014-O | Exports contain only the fields required for the report; PII is minimized and access-controlled. |
| 014-P | Data remains in AWS `me-central-1` for the MVP. |
| 014-Q | Backfills must be tenant-scoped and idempotent; none are implemented. |
| 014-R | Finance reports reconcile to allocation/payment source records; no external warehouse totals are claimed. |

### 9.4 Remaining TBD / external prerequisites

- No external data warehouse, BI tool, or analytics consumer is authorized.
- Report definition approval, freshness requirements, and analytical storage
  remain future decisions.
- No export delivery or reconciliation evidence has been produced.

### 9.5 Acceptance effect

Accepted for implementation of in-app reporting/exports. External analytics is
deferred.
