# ADR-002 - PostgreSQL 17 and EF Core 10 + Dapper data access

- **Status:** Accepted for implementation (owner-approved 2026-10-27; production prerequisites in section 9.4)
- **Date:** 2026-10-27
- **Decision owner:** Project Owner (legal name not recorded in the repository)
- **Source authority:** Baseline sections 3.1, 5, 10, 11; section 19 requires this ADR
- **Traceability:** lines 169-193, 339-423, 774-813, 846-862, 1319-1342

## 1. Context

EduCore needs relational integrity, multi-tenant isolation, native ACID
transactions for finance, targeted flexible payloads, and reporting queries that
can meet a measured 200 RPS target. The source proposes PostgreSQL 17 with
EF Core 10 (Npgsql) plus Dapper, rather than a document database.

## 2. Decision

### Baseline (pending ADR approval)

- **Primary database:** PostgreSQL 17 (line 176).
- **Command/domain persistence:** EF Core 10 with Npgsql, including migrations
  and Global Query Filters (line 177).
- **Read/reporting queries:** `AsNoTracking()` plus explicit `Select()`
  projections; Dapper for high-throughput or complex multi-join reporting
  queries (lines 421, 851).
- **Primary keys:** UUIDv7 generated through .NET 10
  `Guid.CreateVersion7()` (line 369).
- **Timestamps:** `TIMESTAMPTZ`, stored as UTC and serialised as ISO-8601 UTC
  (line 373).
- **Money:** `NUMERIC(18, 2)`, never floating point (lines 374, 789); finance
  rules are in ADR-007.
- **Flexible data:** targeted `JSONB` only for schema-versioned or
  non-relational payloads; relational columns for keys, financial arithmetic,
  and standard filters (lines 375-378).
- **Concurrency:** map PostgreSQL `xmin` as an EF Core concurrency token
  (`.IsRowVersion()`) on the listed mutable aggregates (lines 379, 799).
- **Pagination:** composite keyset/cursor pagination using
  `(sort_column, id)` (lines 420, 596-606).
- **Indexes:** tenant-leading composite indexes and partial indexes for the
  documented query shapes (lines 402-415); verify with
  `EXPLAIN (ANALYZE, BUFFERS)` (line 404).
- **Connection pooling:** register `NpgsqlDataSource` as a singleton **or** use
  `AddDbContextPool<TContext>`; size explicitly against PostgreSQL capacity and
  `PgBouncer` settings (line 850). The source allows either pattern.
- **Reporting:** PostgreSQL Materialized Views or event-driven summary tables in
  the `reporting` schema for expensive dashboards (line 853).
- **No default cache or read replica:** Redis and read replicas are conditional
  and require measured justification (lines 187, 211, 862, 1291).

### Proposed recommendation (NOT approved)

None. The source already selects the data store and access technologies. The
remaining choices are implementation decisions listed in section 5.

## 3. Consequences

- Relational constraints and native ACID transactions support financial
  correctness across invoices, payments, and allocations.
- JSONB provides flexibility without abandoning relational integrity, at the
  cost of schema validation and indexing discipline.
- Maintaining both EF Core and Dapper increases the number of query paths that
  must be reviewed for tenant isolation, parameterisation, and performance.
- `xmin` provides optimistic concurrency without an explicit row-version column,
  but its behaviour and limitations must be verified against the selected
  Npgsql/EF Core versions (see 002-B).
- Materialized views improve dashboard latency but introduce refresh,
  permission, and tenant-isolation design work (see ADR-004 and ADR-010).
- Connection-pool sizing becomes a deployment-specific operational parameter.

## 4. Alternatives considered

- **MongoDB or a document-only store:** the source explicitly says this ADR
  should document why PostgreSQL + JSONB was chosen over MongoDB (line 1339).
  The source does **not** record the rationale. It is marked TBD below; this ADR
  does not invent it.
- **EF Core only, without Dapper:** not addressed by the source.
- **Dapper only, without EF Core:** not addressed by the source.
- **PostgreSQL read replicas:** explicitly deferred until measurement justifies
  them (line 1291).
- **Redis caching:** explicitly not a default (lines 187, 211, 862).

**TBD:** record the actual alternatives and rationale before acceptance,
especially the PostgreSQL-versus-MongoDB comparison required by line 1339.

## 5. Open decisions / TBD

| ID | Open item | Exact clarification needed |
|---|---|---|
| 002-A | Isolation levels | Which PostgreSQL isolation level is required for finance transactions, and for ordinary reads/writes? The source requires ACID and row locking but does not state an isolation level. |
| 002-B | `xmin` concurrency token | Confirm the supported Npgsql/EF Core mapping and accept its documented limitations (for example 32-bit transaction-ID behaviour and row rewrites). The source prescribes `xmin`; this review flags it for technical validation, not replacement. |
| 002-C | `NpgsqlDataSource` vs `AddDbContextPool` | Which pattern is approved for the API and worker, and what pool sizes are initial values? The source allows either (line 850). |
| 002-D | EF Core/Dapper boundary | Which query classes must use Dapper, and which must stay in EF Core? The source gives principles, not a boundary. |
| 002-E | Migration ownership | Which project/module owns migrations, and how are cross-schema dependencies ordered? See ADR-003 and ADR-011. |
| 002-F | JSONB validation | How are JSONB payloads validated and schema-versioned? The source requires deliberate use but not a validation mechanism. |
| 002-G | Materialized view refresh | Refresh frequency, unique indexes for `REFRESH ... CONCURRENTLY`, and ownership are not defined. |
| 002-H | PostgreSQL TLS | `SslMode=VerifyFull` is required "where supported" (line 990); the hosting provider is open, so the enforceable mode is TBD. |
| 002-I | Query/command timeouts | The source requires strict timeouts (line 856) but provides no values. |
| 002-J | PostgreSQL/MongoDB rationale | Supply the alternatives analysis required by line 1339. |

## 6. Security and operational impact

- All SQL must be parameterised in EF Core and Dapper; string concatenation is
  prohibited (line 988).
- RLS applies to raw Dapper queries as well as EF Core; the tenant context must
  be set on the same connection/transaction (ADR-004).
- Database roles must separate the application from migrations and must not use
  `BYPASSRLS` (line 439; ADR-004).
- Backups, PITR, and restore tests are required (ADR-012).
- Connection-pool exhaustion and `pg_stat_statements` are required operational
  signals (lines 1017-1019).

## 7. Review trigger

Revisit this ADR if:

- The 200 RPS load test identifies PostgreSQL or the data-access layer as the
  bottleneck.
- `xmin` proves unsuitable for a required concurrency case.
- A module requires a query shape that EF Core cannot serve safely or
  efficiently.
- JSONB usage grows beyond the documented cases.
- A read replica or cache is proposed.
- Npgsql/EF Core support policy changes.

## 8. Traceability

- Baseline stack: lines 169-193.
- Relational/JSONB model: lines 367-423.
- Finance invariants: lines 787-813.
- Performance practices: lines 846-862.
- Load-test target: lines 816-977 (binding input D7 at line 39).
- ADR requirement: lines 1319-1342.
## 9. Owner acceptance record — 2026-10-27

**Status:** Accepted for implementation by the Project Owner on 2026-10-27.
**Approval record:** `OWNER-DECISION-ADDENDUM-2026-10-27.md` sections 4 and 5.
Sections 1-8 above are preserved.

### 9.1 Existing architecture text

PostgreSQL is the relational source of truth. EF Core 10 + Npgsql owns commands,
domain persistence, and migrations; Dapper serves high-throughput reporting
reads. The source requires ACID transactions, explicit row locking, `xmin` or
equivalent optimistic concurrency, strict timeouts, and no automatic production
migration on startup. Section 2 above is unchanged.

### 9.2 Owner-approved clarifications

- English-only identifier conventions and PostgreSQL schemas are used.
- Finance correctness is protected by explicit row locks, not by an assumption
  that a higher isolation level replaces locks.
- The data dictionary must be approved by the Project Owner before the first
  migration is applied. Migration files may be generated for review; they are
  not applied in this task.

### 9.3 Implementation details

| Open item | Disposition |
|---|---|
| 002-A | `READ COMMITTED` is the default and the finance transaction isolation level; finance uses explicit `SELECT ... FOR UPDATE`. Reporting reads may use a read-only transaction. |
| 002-B | Npgsql `UseXminAsConcurrencyToken()` is used; runtime behavior against PostgreSQL remains a pre-production verification item. |
| 002-C | API uses `AddDbContext` over a shared `NpgsqlDataSource`; initial pool max 50 for the API and 10 for the worker. |
| 002-D | EF Core for writes and transactional reads; Dapper for dashboard/report projections and keyset queries. |
| 002-E | `EduCore.Infrastructure` owns the migration assembly; schema order is tenancy, identity, academic, attendance, exams, finance, subscriptions, notifications, learning, platform. |
| 002-F | JSONB is written from typed objects with an explicit `schema_version`; oversized or unknown versions are rejected. |
| 002-G | Materialized views are not used in the MVP. If added, a unique index and `REFRESH ... CONCURRENTLY` are required. |
| 002-H | Production connection strings require `SSL Mode=VerifyFull`; local development may use `Require`. |
| 002-I | Command timeout 30 seconds; report timeout 120 seconds; request cancellation is propagated. |
| 002-J | The PostgreSQL/MongoDB alternatives analysis remains the source baseline in section 4; no new database is introduced. |

### 9.4 Remaining TBD / external prerequisites

- No PostgreSQL instance was started or migration applied. Runtime validation of
  `xmin`, pool sizing, lock behavior, and the migration bundle requires an
  approved data dictionary and a local/staging database.
- PgBouncer is not used initially. If introduced, only transaction-local
  settings may be used and the tenant-context lifecycle must be re-verified.
- No benchmark or query-plan evidence is claimed.

### 9.5 Acceptance effect

Accepted for implementation. Database operational evidence remains a release
gate.
