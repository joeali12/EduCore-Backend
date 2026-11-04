# ADR-006 - Relational + JSONB modeling and indexes

- **Status:** Accepted for implementation (owner-approved 2026-10-27; production prerequisites in section 9.4)
- **Date:** 2026-10-27
- **Decision owner:** Project Owner (legal name not recorded in the repository)
- **Source authority:** Baseline section 5; section 19 requires this ADR
- **Traceability:** lines 339-423, 1319-1342

## 1. Context

EduCore needs relational integrity for academic and financial records, flexible
payloads for AI jobs and audit snapshots, predictable tenant-scoped query
performance, and a migration path that does not require a document database. The
source proposes a relational-first PostgreSQL model with targeted JSONB.

## 2. Decision

### Baseline (pending ADR approval)

- **Primary keys:** UUIDv7 generated with .NET 10
  `Guid.CreateVersion7()`; time-ordered for index locality and non-enumerable
  (line 369).
- **Relational integrity:** foreign keys and `CHECK` constraints for invariants;
  `ON DELETE RESTRICT` for academic and financial records (line 370).
- **Cross-schema references:** logical FKs via application validation and
  database triggers/constraints "where appropriate", preserving module
  `DbContext` boundaries (line 371).
- **Tenant scoping:** `tenant_id UUID NOT NULL` on every tenant-owned table, as
  the leading column of composite indexes (line 372).
- **Timestamps:** `TIMESTAMPTZ`, stored in UTC and serialised as ISO-8601 UTC
  (line 373).
- **Money:** `NUMERIC(18, 2)`, never `REAL`/`DOUBLE PRECISION` (line 374);
  finance-specific constraints are in ADR-007.
- **JSONB:** only for deliberately schema-versioned or flexible structures:
  AI job payloads, audit old/new value snapshots, and future polymorphic
  learning content (lines 375-378). Relational columns are required for keys,
  financial arithmetic, and standard filters.
- **Optimistic concurrency:** map PostgreSQL `xmin` as an EF Core concurrency
  token on the listed mutable aggregates (lines 379, 799).
- **Indexes:** tenant-leading composite indexes and partial indexes for the
  documented query shapes (lines 402-415). Add JSONB GIN indexes only when
  specific attributes are queried in production filters (line 415).
- **Query verification:** use `EXPLAIN (ANALYZE, BUFFERS)` against
  production-like data; the source warns that `ANALYZE` executes the statement
  (line 404).
- **Pagination:** bounded page sizes and composite keyset cursors based on
  `(sort_column, id)` (lines 417-422, 596-606). The example defaults (25/100) are
  examples, not approved values (line 419).
- **Read optimization:** `AsNoTracking()` and explicit projections, or Dapper
  for complex reporting (line 421).

### Example table

The source provides one full DDL example, `academic.students` (lines 383-399):
`id`, `tenant_id`, `student_code`, `full_name`, `status`, `created_at`,
`updated_at`; primary key; FK to `tenancy.tenants`; unique
`(tenant_id, student_code)`; status check for `Active`, `Inactive`, `Archived`.

### Technical correction requiring approval (NOT applied)

The example DDL uses:

```sql
created_at TIMESTAMPTZ NOT NULL DEFAULT (NOW() AT TIME ZONE 'utc')
```

`NOW()` already returns `timestamptz`. `AT TIME ZONE 'utc'` converts it to a
`timestamp without time zone`; assigning that back to a `TIMESTAMPTZ` column
interprets it in the **current session time zone**. If the session time zone is
not UTC, the stored instant is shifted. This conflicts with the UTC requirement
at line 373.

**Recommended correction (pending owner approval):** use `DEFAULT NOW()` or
`CURRENT_TIMESTAMP` for `TIMESTAMPTZ` columns, and separately enforce a UTC
session/display policy. This review did not modify the architecture document.

### Proposed recommendation (NOT approved)

None beyond the technical correction above. The source selects the modeling
principles; the remaining items are clarifications.

## 3. Consequences

- Relational constraints protect financial and academic invariants; JSONB
  absorbs genuinely variable payloads without a second database.
- UUIDv7 improves insert locality but does not eliminate every index-fragmentation
  source (line 369).
- JSONB requires application-level schema validation and versioning; PostgreSQL
  will not enforce the shape.
- Tenant-leading composite indexes increase write cost and must be justified by
  actual query shapes.
- `xmin` avoids an explicit row-version column but has technical limitations to
  validate (ADR-002, item 002-B).
- Cross-schema logical FKs shift integrity enforcement into application code and
  triggers, which must be tested.

## 4. Alternatives considered

- **MongoDB or document-only:** the source says ADR-002 should document why
  PostgreSQL + JSONB was chosen over MongoDB (line 1339). The rationale is not
  recorded; it is TBD in ADR-002.
- **Relational-only, no JSONB:** not addressed by the source.
- **JSONB-first modeling:** implicitly rejected by the rule that keys, financial
  arithmetic, and standard filters use relational columns (line 375).

**TBD:** record the actual alternatives and rationale before acceptance.

## 5. Open decisions / TBD

| ID | Open item | Exact clarification needed |
|---|---|---|
| 006-A | Full data dictionary | The source provides only a starting table map (lines 343-364) and one DDL example. Approve columns, types, nullability, defaults, status enums, FKs, unique constraints, and indexes for every MVP table before migrations are written. |
| 006-B | Status values and transitions | Student statuses are defined; invoice, payment, allocation, expense, group, enrollment, session, attendance, membership, tenant, and job statuses are not. Approve the enums and allowed transitions. "Overdue" (line 411) is time-derived and needs a storage/derivation rule. |
| 006-C | `student_code` generation | The column is `NOT NULL` and unique per tenant (lines 389, 397), but no generation or manual-entry rule is defined. |
| 006-D | Cross-schema FKs | See ADR-003 item 003-B. The example FK to `tenancy.tenants` contradicts the "within same schema" guidance. |
| 006-E | Tenant-root and platform tables | `tenancy.tenants` uses `id` as the tenant root, not `tenant_id`; `platform.audit_logs` is "tenant and/or platform scope" (line 360). The generic `tenant_id NOT NULL`/RLS rule does not fit these tables. See ADR-004. |
| 006-F | UTC enforcement | Besides the DDL correction, confirm whether the database session time zone, application serialization, and reporting layer all enforce UTC. |
| 006-G | Tenant timezone | If tenants schedule sessions in local time, a tenant timezone field and conversion rules are required; neither is defined. |
| 006-H | Soft delete / anonymization | Retention requires deletion/anonymization, while academic/financial FKs use `ON DELETE RESTRICT`. Approve the mechanism (soft delete, anonymization, retention fields, FK behaviour). |
| 006-I | `updated_at` maintenance | The example has `updated_at` but no trigger or interceptor rule. Approve how it is maintained. |
| 006-J | JSONB validation/versioning | Which JSON schemas, version fields, and validation library are approved for `learning.ai_jobs` and `platform.audit_logs`? |
| 006-K | Page-size defaults | Lines 419-420 give "e.g., 25" and "e.g., 100"; these are not approved values. |
| 006-L | Index catalogue | Confirm the final index names, included columns, partial predicates, and ownership per module; line 411 depends on undefined invoice statuses. |
| 006-M | GIN indexes | Confirm which JSONB attributes will actually be filtered before adding GIN indexes. |
| 006-N | Audit snapshot retention | `old_values`/`new_values` may contain PII; define redaction/retention. See ADR-004 and ADR-012. |
| 006-O | Composite FK target uniqueness | Lines 450/794 use `(tenant_id, id)` composite FKs, but PostgreSQL requires a unique/PK constraint on exactly that column set. The example `academic.students` defines only `PRIMARY KEY (id)` and `UNIQUE (tenant_id, student_code)` (lines 394, 397). Approve the required unique constraints for every composite-FK target, or drop the composite FK. See report P1-01. |

## 6. Security and operational impact

- Tenant-leading indexes and RLS policies must agree on the same columns; a
  missing `tenant_id` predicate can cause a sequential scan even when RLS
  filters rows.
- JSONB can hide sensitive data from column-level controls; validation and
  redaction are required.
- `EXPLAIN (ANALYZE, BUFFERS)` executes statements; the source warns against
  casual production use. Use a production-like dataset or a safe replica.
- `ON DELETE RESTRICT` protects financial history but complicates account
  deletion; see ADR-004 and ADR-012.
- Migration ordering across schemas must be defined before the first migration.

## 7. Review trigger

Revisit this ADR if:

- JSONB payloads require frequent filtering or joins.
- A table's query shape cannot use the tenant-leading index.
- UUIDv7 index locality proves insufficient.
- Retention/anonymization rules require schema changes.
- A new module introduces cross-schema references.
- `xmin` or `TIMESTAMPTZ` handling causes correctness issues.

## 8. Traceability

- Domain model/schema map: lines 339-365.
- Modeling principles: lines 367-379.
- Example DDL: lines 381-400.
- Index strategy: lines 402-415.
- Pagination/query limits: lines 417-423.
- ADR requirement: lines 1319-1342.
## 9. Owner acceptance record — 2026-10-27

**Status:** Accepted for implementation by the Project Owner on 2026-10-27.
**Approval record:** `OWNER-DECISION-ADDENDUM-2026-10-27.md` sections 5 and 8.
Sections 1-8 above are preserved.

### 9.1 Existing architecture text

Relational columns are used for queryable, constrained data; JSONB is deliberate
and limited. Tenant-owned tables use `tenant_id`, tenant-scoped uniqueness and
foreign keys, explicit timestamps, indexes for actual access paths, and no
undisciplined JSONB. The source's illustrative DDL is not a complete schema.
Section 2 above is unchanged.

### 9.2 Owner-approved clarifications

- The backend lead drafts the data dictionary; the Project Owner approves it
  before the first migration is applied.
- Financial records are never deleted. Ordinary educational data follows the
  academic-year-plus-two-months retention rule; financial/accounting records use
  a distinct class and are blocked from automatic deletion pending legal review.
- Tenant-owned composite FK targets carry `UNIQUE (tenant_id, id)`.
- EGP is the only MVP currency.

### 9.3 Implementation details

| Open item | Disposition |
|---|---|
| 006-A | A complete draft data dictionary is recorded in `docs/data-dictionary-draft.md`; it gates the first applied migration. |
| 006-B | Explicit status enums are defined for students, groups, enrollments, sessions, attendance, invoices, payments, allocations, expenses, memberships, tenants, subscriptions, AI jobs, and jobs. Overdue is derived. |
| 006-C | Student codes are generated per tenant as `STU-` plus a zero-padded tenant sequence; manual override is validated for tenant uniqueness. |
| 006-D | Cross-schema FKs are limited to the approved paths in ADR-003. |
| 006-E | Tenant root uses `id`; platform tables use nullable `tenant_id` and role-specific policies. |
| 006-F | All instants are UTC `timestamptz`; API serialization is UTC ISO-8601; display conversion uses the tenant timezone. |
| 006-G | `tenancy.tenants` stores an IANA timezone (default `Africa/Cairo`) and academic-year start month/day; sessions are stored in UTC. |
| 006-H | Ordinary-data deletion uses anonymization/soft archival where FKs require retention; financial rows are never deleted. `ON DELETE RESTRICT` is retained for financial references. |
| 006-I | `updated_at` is maintained by a `SaveChanges` interceptor. |
| 006-J | AI job JSONB is versioned and validated by typed serialization; audit snapshots are redacted before storage. |
| 006-K | Page size default 25, maximum 100. |
| 006-L | Indexes are defined for tenant/status/date access paths and composite tenant keys; the data dictionary is the catalogue. |
| 006-M | No GIN indexes are added until a concrete JSONB filter is measured. |
| 006-N | Audit `old_values`/`new_values` are minimized/redacted for secrets, tokens, and unnecessary PII; access is restricted. |
| 006-O | Every composite-FK target gets `UNIQUE (tenant_id, id)` where the relationship is tenant-scoped. |
| 006-P | `timestamptz` defaults use `NOW()`; the source's shifted-interval example is superseded as a technical correction. |

### 9.4 Remaining TBD / external prerequisites

- The data dictionary is a draft. Project Owner approval is required before
  applying the initial migration.
- Egyptian financial/accounting retention duration and minors' data processing
  require qualified local review.
- The migration is generated but not applied; schema/index behavior is not
  runtime-verified.

### 9.5 Acceptance effect

Accepted for implementation. This is not approval of the data dictionary or of a
production migration.
