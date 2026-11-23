# EduCore Decision Package --- 2026-10-27

**Status:** RESOLVED — owner-approved 2026-10-27. The controlling record is
[`OWNER-DECISION-ADDENDUM-2026-10-27.md`](OWNER-DECISION-ADDENDUM-2026-10-27.md).
This package retains the pre-approval analysis for traceability. The resolution
of every decision point is recorded in section 12. No item remains silently
unanswered: each is either answered by the owner addendum or listed as an
explicit external prerequisite in the addendum, section 8.

**Source:** `EduCore_Backend_Architecture_v2_1_merged.md` (v2.1, 1,434 lines).

**Source SHA-256:**
`07024b761a30572fdb37b72516796fdbd3e65c1bb4dcb57f8d257479c0a517e8`.

**Review inputs:** `docs/decisions/REVIEW-2026-10-27.md` and ADR-001 through
ADR-015.

**Scope:** Decision preparation only. No feature implementation, no architecture
document modification, and no ADR approval.

---

## 1. How to read this package

### 1.1 Status labels

| Label | Meaning in this package |
|---|---|
| **BINDING** | Section 0.1 (D1-D8), treated as binding per L29 and preserved without reopening. The document-level approval conflict is itself AS-01. |
| **BASELINE** | Content outside Section 0.1. The source labels it recommended/proposed; it is not treated as approved here. |
| **PROVISIONAL** | The retention defaults in Section 0.2. The source says they are not legal advice and must be reviewed before production. |
| **TBD** | No decision has been made. This package does not fill it by inference. |
| **PROPOSED — NOT APPROVED** | A wording option, classification, or recommendation for the decision-maker to consider. It is not a requirement and has no authority. |

### 1.2 Decision point inventory

| Area | IDs | Count |
|---|---|---:|
| Approval scope | AS-01 to AS-03 | 3 |
| Production boundary | PB-01 to PB-06 | 6 |
| Identity, tenancy, and RLS | IT-01 to IT-12 | 12 |
| Data dictionary | DD-01 to DD-17 | 17 |
| Finance business rules | FR-01 to FR-13 | 13 |
| Performance | PF-01 to PF-14 | 14 |
| Security and operations | SO-01 to SO-18 | 18 |
| Phasing | PH-01 to PH-07 | 7 |

Every decision point is unresolved (`TBD`) until the decision-maker records an
answer. The "Existing approved requirement" column records only binding Section
0.1 input, or a baseline statement explicitly labeled as baseline; it does not
decide the open item.

The decision points are not all independent. Cross-references are recorded in
the ADR column and in the final question list.

### 1.3 Non-negotiable review rules

1. Section 0.1 is treated as the binding baseline for D1-D8. This package does
   not reopen D1-D8.
2. No statement outside Section 0.1 is promoted to an approved requirement.
3. No provider, role, finance rule, schema column, retention period, or security
   value is selected here.
4. Conflicting statements are reported, not silently reconciled.
5. Every unresolved item remains `TBD`.

---

## 2. Approval scope

### 2.1 Exact wording conflict

The source does not have one consistent approval status:

| Location | Exact wording | Effect |
|---|---|---|
| L5 | "**Status:** Proposed baseline --- updated for PostgreSQL relational + JSONB architecture" | The document describes itself as proposed, not approved. |
| L16 | "This document is the starting source of truth for the backend architecture. The team should review it together and turn its proposed decisions into approved Architecture Decision Records (ADRs)." | The document's proposed decisions are to become approved through ADRs, which conflicts with L29 for Section 0.1. |
| L29 | "These decisions are final for the MVP. **If any statement elsewhere in this document conflicts with this section, this section wins.** An implementer (human or AI) must not reopen these decisions..." | Section 0.1 is binding and takes precedence. |
| L42 | "Anything still unresolved (hosting provider and region, real payment/email/SMS providers, storage provider, final legal retention periods, production load) is a **documented open decision**..." | Some production decisions remain open even if 0.1 is binding. |
| L197 | "Items below that are covered by section 0.1 (D1 to D8) are resolved there; section 0.1 takes precedence. Remaining items stay open..." | Section 0.1 resolves some, but not all, decisions. |
| L204-206 | Parent accounts, double-entry finance, and the 200 RPS definition are still listed as items requiring explicit approval. | These conflict with D5, D6, and D7. |
| L1397 | "**Client authentication topology (resolved, D1):** BFF cookie sessions for the web app." | Confirms D1 is treated as resolved. |
| L1399 | "**200 RPS workload definition:** define workload mix, latency/error SLOs, dataset size, and hardware before declaring success." | Reopens performance fields that D7 already defines. |
| L1400 | "**Subscriptions and payment provider:** the real provider remains open (D3, section 0.3)..." | Confirms provider selection remains open. |

**Source-based conclusion:** Section 0.1 is internally declared final, but the
document as a whole is declared a proposed baseline. The approval record must
state which statement governs. This package does not resolve that conflict.

### 2.2 Approval-scope decision points

| ID | Source | Existing approved requirement | Missing decision or conflict | Consequence if unresolved | Smallest clarification question | ADR affected |
|---|---|---|---|---|---|---|
| AS-01 | L5, L16, L29, L42, L197 | D1-D8 are binding per L29; no external approval record is present in the source. | The source simultaneously says "Proposed baseline" (L5) and "decisions are final" (L29). The approved scope is not recorded. | No ADR can be marked accepted; implementers cannot tell whether Sections 3-18 are requirements or recommendations; Phase 0 exit gate cannot be evidenced. | Which statement is approved: Section 0.1 only, the whole v2.1 document, or a named subset? | README; all ADRs |
| AS-02 | L16, L29, L1175, README L88-94 | No ADR is accepted; all 15 ADRs are `Draft`. | Whether ADRs must be accepted individually or as a package, who accepts them, and which ADRs are prerequisites for Phase 1/2 are unstated. | Implementation authority remains ambiguous; an ADR could be cited as approval without a recorded decision. | Will the decision-maker accept ADRs individually or as a package, and which ADRs are required before Phase 1/2? | All ADRs |
| AS-03 | L29, L197, L204-206, L1399 | D5 excludes parent accounts in the MVP and defers schools; D6 excludes a double-entry ledger; D7 sets the performance target. | Later text still lists parent accounts (L204), double-entry finance (L205), and the 200 RPS definition (L206, L1399) as open. | Readers may reopen D5-D7; scope disputes will recur in planning and implementation. | Are D5, D6, and D7 final for the MVP, and should L204-L206 and L1399 be treated as stale open items? | README; ADR-015 |

### 2.3 Proposed approval wording options --- PROPOSED — NOT APPROVED

These are wording options only. The reviewer does not choose among them.

**Option A --- Section 0.1 only**

> "Section 0.1 (D1-D8) of EduCore Backend Architecture v2.1, source SHA-256
> `07024b...`, is approved and binding. All content outside Section 0.1 remains
> a baseline pending separate approval. No ADR is approved by this record."

**Option B --- Whole document, Section 0.1 prevails**

> "EduCore Backend Architecture v2.1, source SHA-256 `07024b...`, is approved as
> the architecture baseline. Section 0.1 prevails over any conflicting statement
> outside Section 0.1. All TBD items in the decision package remain open and are
> not approved by this record."

**Option C --- Named subset**

> "Section 0.1 and the following named sections are approved: [list sections].
> All other sections remain a baseline pending separate approval. No ADR is
> approved by this record."

**Option D --- No approval**

> "The document remains a proposed baseline. No implementation may rely on it as
> approved authority until a separate approval record is issued."

### 2.4 Proposed approval-record fields --- PROPOSED — NOT APPROVED

A future approval record would need, at minimum:

| Field | Required content |
|---|---|
| Document | Exact filename and version |
| Integrity | SHA-256 of the approved file |
| Approval owner | Named authorized human |
| Approval date | Date and time zone |
| Approved scope | Section 0.1 only / whole document / named sections |
| Exclusions | Named sections, decisions, or ADRs excluded |
| Conflict rule | Whether Section 0.1 prevails and how later conflicts are handled |
| ADR treatment | Which ADRs are accepted, deferred, or still blocked |
| Open items | Reference to this decision package and all remaining TBDs |

---

## 3. Production boundary

### 3.1 Source conflict

| Location | Exact wording | Effect |
|---|---|---|
| L35 (D3) | "No real provider in the MVP. Define `IPaymentProvider`, `IEmailProvider`, `ISmsProvider` and implement **mock adapters** only. Payment requirements: ... provider sandbox before launch." | Mock-only MVP, but the same decision mentions a provider sandbox before launch. |
| L71 | "Provide a deterministic **mock/in-memory adapter** for each, selected by configuration." | The baseline directs mock adapters for MVP work; it does not approve them as production adapters. |
| L72 | "The payment webhook endpoint is built and tested against the mock ... even before a real provider exists." | Webhooks may be exercised without a real provider. |
| L74 | "**Readiness rule:** Production deployment is blocked until a real adapter has passed its contract tests in the provider's sandbox." | Production is gated on a real adapter passing sandbox contract tests; L73 applies the contract suite to each interface named in L71. |
| L200-203 | Hosting, email/SMS provider, payment provider, and object storage provider remain open. | No provider is selected. |
| L1400 | "the real provider remains open (D3, section 0.3)" | Production provider selection is still open. |

**Source-based conclusion:** L74 gates production on a real adapter having passed
contract tests in the provider sandbox, and L73 applies a shared contract-test
suite to each interface named at L71: payment, email, SMS, and object storage.
Whether every interface must use a real adapter before launch is not stated. D3
binds the MVP to mock payment, email, and SMS adapters, and L71 also provides an
in-memory object-storage mock. The source does not define whether the MVP is the
production launch. Therefore the production-required set is `TBD`; no capability
is approved for production on a mock adapter. AI is not covered by the L71/L74
interface list.

### 3.2 Production-boundary decision points

| ID | Capability | Source | Existing approved requirement | Missing decision or conflict | Consequence if unresolved | Smallest clarification question | ADR affected |
|---|---|---|---|---|---|---|---|
| PB-01 | Payments | L35, L71-74, L795, L800, L1115 | D3: mock adapter only in MVP; idempotency, webhook signature verification, persisted payment attempts and reconciliation, no card data, provider sandbox before launch. | D3 prohibits a real provider in the MVP but also requires a provider sandbox before launch; L74 blocks production until a real adapter passes. Whether payment is in the launch scope is unstated. | Payment recording, webhooks, and reconciliation cannot be declared production-ready; real money cannot be reconciled against a mock. | Does the production launch require a real payment adapter, or is payment excluded from launch? | ADR-007, ADR-011 |
| PB-02 | Email | L35, L71, L74, L507-509 | D3: mock adapter only in MVP. Baseline flows require password reset and staff invitations. | Production delivery of reset and invitation messages is impossible with a mock; L74 gates production on a real adapter; L507 says verification "if required". | Password reset and invitation flows cannot work for real users; production readiness cannot be evidenced. | At production launch, must email be a real adapter for password reset and invitations, or are those flows out of scope? | ADR-005, ADR-011 |
| PB-03 | SMS | L35, L71, L74, L507, L513 | D3: mock adapter only in MVP. SMS is named in the interface list. | Whether SMS is used in launch (verification or MFA) and whether a real adapter is required is unstated. | SMS-dependent verification or MFA cannot work; the production gate cannot be satisfied. | Is SMS in the launch scope, and if so, does it require a real adapter? | ADR-005, ADR-011 |
| PB-04 | Object storage | L36 (D4), L60, L71, L74, L1000 | D4: S3-compatible storage; metadata in PostgreSQL; signed URLs; validation; access control; deletion/retention; provider not selected. | L71 provides an in-memory mock; L74 gates production on a real adapter. In-memory storage is not durable and cannot provide real signed URLs. Whether file features are in launch scope is unstated. | Uploaded files and attachments cannot be durable in production; deletion and signed-URL behavior cannot be validated against a real provider. | Must production use a real S3-compatible adapter, or is file storage excluded from launch? | ADR-011 |
| PB-05 | AI provider | L649-706, L1259-1270, L1402 | No Section 0.1 decision; AI is Phase 7. Section 0.3 defines no `IAiProvider`. | Whether AI is in the MVP, which provider contract applies, and whether L74's production gate covers AI are unstated. | Phase 7 cannot be implemented deterministically; AI cost, privacy, and failure behavior remain unapproved. | Is AI excluded from launch, and if not, which real provider and contract gate apply? | ADR-013 |
| PB-06 | Payment webhooks and reconciliation | L35, L72, L74, L795, L800, L1115 | D3 requires webhook signature verification, idempotency, persisted payment attempts and reconciliation. Baseline tests webhooks against the mock. | No production webhook endpoint is listed in Section 8.1; tenant resolution before idempotency/RLS is undefined; reconciliation table and schedule are missing; sandbox acceptance criteria are undefined. | Webhooks cannot safely authenticate, resolve a tenant, deduplicate, or reconcile after restore; persistent payment attempts have no storage. | Which production webhook and reconciliation contract must be approved, and is it required before launch? | ADR-004, ADR-007, ADR-011 |

### 3.3 Proposed production-boundary options --- PROPOSED — NOT APPROVED

These options are for decision framing only.

| Option | Description | Effect |
|---|---|---|
| P1 | All four interfaces named at L71 (payment, email, SMS, storage) use real adapters before production; AI deferred. | Satisfies L74 but conflicts with D3 if the MVP is the production launch. |
| P2 | The MVP is a closed pilot that may use mocks; production general availability requires real adapters. | Separates pilot from production; requires an explicit pilot risk acceptance. |
| P3 | Capability-by-capability exceptions; each mock in production requires a named risk acceptance and compensating control. | Allows a narrower launch but requires per-capability approval and evidence. |

**No option is selected.** Provider names, regions, and vendors are out of scope.

---

## 4. Identity, tenancy, and RLS

### 4.1 What Section 0.1 establishes

D1 (L33) is binding for authentication and tenant context:

- Web BFF with secure cookies.
- Server-side sessions.
- Tenant context and `permissionsVersion` verified against active membership on
  each request.
- No access tokens in Local Storage.
- JWT/OIDC only for a future mobile or standalone API client, not the MVP.

D5 (L37) is binding for tenant types: private teachers and education centers
only; schools are future; parent accounts are not in the MVP.

The RLS mechanics in Section 6.1 (L436-441) are **baseline**, not Section 0.1.

### 4.2 Identity and tenancy decision points

| ID | Source | Existing approved requirement | Missing decision or conflict | Consequence if unresolved | Smallest clarification question | ADR affected |
|---|---|---|---|---|---|---|
| IT-01 | L538, L1202, L1300, D5 L37 | D5: private teachers and centers only; schools deferred; no parents. D1: authenticated tenant context. | Who may create a tenant; self-service versus platform-admin creation; required tenant fields, status, type, and uniqueness; whether owner membership is created atomically with the tenant. | Phase 2 and the first vertical slice cannot start without inventing tenant creation policy and schema. | Who is authorized to create a tenant, what tenant type is required, and is owner membership created atomically with the tenant? | ADR-004, ADR-005, ADR-006 |
| IT-02 | L505, L509, L1202-1203, L1300-1302 | D1: authenticated server-side session. D5: no parent accounts. | First-owner bootstrap is undefined: new account versus existing account, invitation/verification, atomic link to tenant, and behavior when a user has no membership. | The first vertical slice cannot create a usable owner; identity and tenancy may be linked inconsistently. | What is the exact first-owner bootstrap sequence, including whether the owner is created, invited, or linked, and what happens when no membership exists? | ADR-005 |
| IT-03 | L346, L446, L493, L436-441 | D1: server-side session and verified tenant context. | `identity.sessions` stores the active `tenant_id` but must be read before tenant context exists. The bootstrap RLS policy, session lookup key, and login tenant selection are undefined. | Login and session validation may fail closed or require an unapproved bypass; cross-tenant session leakage is possible if implemented ad hoc. | How does the server read `identity.sessions` and validate a membership before tenant context exists, and which RLS policy permits that lookup? | ADR-004, ADR-005 |
| IT-04 | L453, L495, L506, Section 8.1 | D1: tenant context verified; baseline requires a new session identifier on tenant-context change. | No tenant-switch endpoint or flow; no rule for users with multiple memberships; no behavior for a disabled or missing membership during switching. | Users with multiple tenants cannot switch safely; session fixation or wrong-tenant access may occur. | What is the tenant-switching flow, including authorization, session rotation, and behavior when the user has no active membership? | ADR-005 |
| IT-05 | L437-441, L850, L1098 | D1: verified tenant context. RLS implementation is baseline. | `set_config(..., true)` is transaction-local, but L437 says "when opening a database connection or transaction." Reads without an explicit transaction, pooled connections, and PgBouncer transaction pooling are not resolved. | Tenant context may fail closed on ordinary reads, leak through a session-level setting, or silently disable isolation. | Does every tenant-scoped command run inside an explicit transaction with the setting applied, or will an approved interceptor apply it per command? | ADR-004 |
| IT-06 | L439, L472, L522 | None in Section 0.1; baseline permits a separate platform path and requires audited platform administration. | The platform-level role, connection, authorization, audit, and `BYPASSRLS` avoidance path are undefined. | Platform operations cannot run under tenant-only RLS without an ad hoc bypass, which would weaken the isolation model. | What role and connection may perform platform-level operations, who authorizes each operation, and how is it audited? | ADR-004 |
| IT-07 | L347, L438, L450 | D1: tenant context. | The generic RLS policy uses `tenant_id`, but `tenancy.tenants` uses `id` as the tenant root. The policy for the tenant root is undefined. | Tenant creation and tenant lookup cannot use the generic policy; a special policy or schema change would be invented. | What RLS policy and EF filter govern `tenancy.tenants`? | ADR-004 |
| IT-08 | L345-346, L360-363, L372, L441 | D1: tenant context; Sessions are server-side. | `identity.users` is global; `identity.sessions` is pre-tenant; `platform.audit_logs`, `outbox_events`, and `background_jobs` have mixed/global scope; L372 requires `tenant_id NOT NULL` on tenant-owned tables. Which tables are exempt or specially scoped is undefined. | The RLS rollout cannot cover global and mixed-scope tables consistently; fail-closed behavior may block platform work or expose global rows. | Which tables are RLS-exempt or have bootstrap/platform policies, and how is nullable or separate scope represented? | ADR-004, ADR-006 |
| IT-09 | L472, L513, L522, L1050 | D5: no parent accounts; roles must be extensible. | Whether platform administrators exist in the MVP; how they are provisioned, authenticated, authorized, audited, and separated from tenant admins. | Platform administration may be conflated with tenant ownership; privileged access may be unaudited. | Does the MVP include platform administrators, and if yes, how are they provisioned and separated from tenant admins? | ADR-005 |
| IT-10 | L457-465, L471, L479, L1171 | D5: roles/permissions must allow a future parent role without rebuilding identity. | No role/permission matrix; only example permissions. Owner-only operations, secretary/teacher scopes, and separation of duties are undefined. | Authorization tests cannot be written; the first vertical slice cannot prove owner/teacher/secretary behavior. | What exact roles and permissions apply to private teachers and centers, including owner-only and finance separation rules? | ADR-005 |
| IT-11 | L481-482, L853, L987, L1358 | D1: tenant context on every request. | RLS access paths for background jobs, reports, exports, and materialized views are undefined; `platform.background_jobs` is "usually tenant scoped"; MVs aggregate across modules. | Jobs and reports may bypass RLS or fail when no tenant context exists; the release-gate tenant isolation test cannot cover report output. | How do workers, reports, exports, and materialized views obtain and enforce tenant context? | ADR-004, ADR-009 |
| IT-12 | L361, L413, L441, L795 | D3: webhook signature verification and idempotency. | A payment webhook arrives before tenant context; `platform.idempotency_records` is tenant-scoped and keyed by `tenant_id`; no endpoint or tenant-resolution rule is defined. | Webhook retries cannot be deduplicated without a pre-tenant path; a naive bypass would violate RLS. | How is the tenant resolved from a verified provider event before the idempotency record and RLS context are used? | ADR-004, ADR-007 |

### 4.3 Proposed smallest set of tenancy/RLS questions --- PROPOSED — NOT APPROVED

If the decision-maker answers only six questions, they are:

1. Who creates tenants and the first owner? (IT-01, IT-02)
2. How is a session read before tenant context exists? (IT-03)
3. How does tenant switching work? (IT-04)
4. Is tenant context applied per transaction or per command? (IT-05)
5. Which tables are RLS-exempt or platform-scoped, and through which role? (IT-06, IT-07, IT-08)
6. What is the role/permission matrix? (IT-10)

---

## 5. Data dictionary and finance

### 5.1 What the source provides

The source provides a starting table map (L343-365) and one full DDL example
(`academic.students`, L386-399). It explicitly says the map is "not a mandate to
migrate every table in Sprint 1" (L365). It does **not** provide a complete data
dictionary.

Tables named by the source:

`identity.users`, `identity.sessions`, `tenancy.tenants`,
`tenancy.memberships`, `academic.students`, `academic.groups`,
`academic.enrollments`, `academic.sessions`,
`attendance.attendance_records`, `finance.invoices`, `finance.payments`,
`finance.payment_allocations`, `finance.expenses`,
`subscriptions.subscriptions`, `learning.ai_jobs`, `platform.audit_logs`,
`platform.idempotency_records`, `platform.outbox_events`,
`platform.background_jobs`.

Tables or fields required or referenced but **not named** in the table map:

- Payment attempts and reconciliation records (D3, L35; L800; L1115).
- Reversal/refund/correction records (L551, L783, L797, L1240).
- Invoice line items (L793 refers to "line amounts").
- Receipts (L785, L1240).
- File metadata for D4 (L36).
- Invitation and password-reset token storage (L508-509); email/phone
  verification only if required (L507).
- Role/permission definitions beyond membership roles (L457-465).
- Legal-hold/retention-class fields (0.2 L51; D8).
- Tenant timezone/settings (not defined; L352 and L410 only reference scheduled
  sessions, so a timezone requirement is itself `TBD`).

### 5.2 Data dictionary decision points

| ID | Table/group | Source | Existing approved requirement | Minimum decisions still TBD | Consequence if unresolved | Smallest clarification question | ADR affected |
|---|---|---|---|---|---|---|---|
| DD-01 | `identity.users` | L345, L507 | None beyond D1 authentication and D5 parent exclusion. | Columns, unique login identifiers, account status, password-hash storage, disablement/deletion fields, timestamps, indexes. | Identity migration and login/signup cannot be implemented without inventing schema. | What is the approved `identity.users` schema, including unique identifiers and account status? | ADR-005, ADR-006 |
| DD-02 | `identity.sessions` | L346, L493 | D1: server-side sessions. Baseline L493 requires storing only a hash of the session identifier. | Exact columns, primary key, unique session hash, user/tenant FKs, expiry/revocation constraints, device/IP retention, indexes. | Session store and RLS bootstrap cannot be built deterministically. | What is the approved `identity.sessions` schema, including keys, expiry constraints, and retention fields? | ADR-004, ADR-005 |
| DD-03 | `tenancy.tenants` | L347, D5 L37 | D5: private teachers and centers only; schools deferred; no parents. | Columns, tenant type, name/status, uniqueness, termination state, audit fields; timezone settings only if the decision-maker requires them (`TBD`). | Tenant creation and tenant-root RLS cannot be implemented. | What columns and status values define a tenant, including tenant type and termination state? | ADR-004, ADR-006 |
| DD-04 | `tenancy.memberships` | L348, L457-465 | D5: future parent role must be addable without rebuilding identity. | Columns, unique `(user_id, tenant_id)`, role storage, membership status, `permissions_version`, invitation linkage, FKs, indexes. | Authorization and invitation flows cannot be built; duplicate memberships are possible. | What is the approved membership schema, including role storage and uniqueness? | ADR-005, ADR-006 |
| DD-05 | `academic.students` | L386-399 | None in Section 0.1; DDL is baseline. | `(tenant_id, id)` uniqueness for any composite FK target; student-code generation; status transitions; soft-delete/anonymization; timestamp default correction; indexes. | The one complete DDL example defines only `PRIMARY KEY (id)` and `UNIQUE (tenant_id, student_code)`, so a composite FK targeting `(tenant_id, id)` would lack a unique target; it may also store shifted timestamps, and student lifecycle is undefined. | What additional unique constraints and lifecycle fields must `academic.students` have? | ADR-006 |
| DD-06 | `academic.groups`, `academic.enrollments`, `academic.sessions` | L350-352, L409-410 | None. | Columns, statuses, capacity rules, enrollment dates, session scheduling/timezone, FKs, indexes. | Phase 3 academic flows cannot be implemented without invented columns and rules. | What are the approved schemas and lifecycle rules for groups, enrollments, and sessions? | ADR-003, ADR-006 |
| DD-07 | `attendance.attendance_records` | L353, L408, L1226-1229 | None. | Columns, attendance statuses, correction policy, audit fields, unique constraint confirmation, indexes. | Phase 4 attendance recording and correction cannot be implemented. | What are the approved attendance columns, statuses, and correction rules? | ADR-006 |
| DD-08 | `finance.invoices` | L354, L411, L791 | D6: operational finance; `NUMERIC(18,2)`; currency EGP; no double-entry. | Columns, status enum, due date, total/paid amounts, line items, `(tenant_id, id)` unique target, indexes, retention fields. | Phase 5 cannot create invoices; the partial index references undefined statuses. | What is the approved invoice schema and status model? | ADR-006, ADR-007 |
| DD-09 | `finance.payments`, `finance.payment_allocations` | L355-356, L412, L792-794 | D6: exact decimals, EGP, no direct deletion; D3: payment attempts/reconciliation. | Columns, statuses, provider references, student/invoice linkage, allocation uniqueness, `(tenant_id, id)` targets, reversal linkage. | Payments and allocations cannot be stored safely; concurrent overallocation remains possible. | What are the approved payment and allocation schemas, including status and provider-reference fields? | ADR-006, ADR-007 |
| DD-10 | `finance.expenses` | L357, L784 | D6 names the table; no detail. | Columns, categories, vendor, date, currency, status, approval, audit, indexes. | Phase 5 expense recording cannot be implemented. | What is the approved expense schema and approval rule? | ADR-006, ADR-007 |
| DD-11 | `subscriptions.subscriptions` | L358, L1251-1252 | None. | Plan, entitlement, usage/quota, billing state, source of truth, relationship to `finance`, EGP handling. | Phase 6 cannot enforce entitlements; subscription billing may duplicate finance. | What is the approved subscription/entitlement model, and which system owns subscription billing? | ADR-007, ADR-014 |
| DD-12 | `learning.ai_jobs` | L359, L376, L1262 | None; Phase 7. | Columns, JSON schemas, statuses, cost/token fields, provider references, retention/deletion fields, indexes. | Phase 7 cannot store or validate AI jobs. | What is the approved AI job schema and JSON contract? | ADR-013 |
| DD-13 | `platform.audit_logs`, `platform.idempotency_records`, `platform.outbox_events`, `platform.background_jobs` | L360-363, L377, L413-414, L883-896 | D3: idempotency for payments and webhooks. D6: audit trail for sensitive operations. D8: configurable retention and audit period. | Columns, PKs, tenant/platform scope, statuses, indexes, retention/cleanup, replay/dead-letter fields. | Audit, idempotency, outbox, and jobs cannot be implemented consistently. | What are the approved platform table schemas and scope rules? | ADR-004, ADR-009 |
| DD-14 | Missing finance tables | L35, L551, L783, L793, L1240 | D3 requires payment attempts and reconciliation; D6 requires no direct deletion and documented reversal/cancellation; baseline L797 requires append-only reversal records. | Reversal/refund table, payment-attempt table, reconciliation table, invoice-line table, receipt table; keys, constraints, indexes, retention. | Binding finance requirements have nowhere to persist; reversals and reconciliation cannot be audited. | Which exact tables will store reversals/refunds, payment attempts, reconciliation, invoice lines, and receipts? | ADR-007 |
| DD-15 | Missing non-finance tables | L36, L51, L508-509, L457-465 | D4 requires file metadata; D8 requires configurable retention; 0.2 L51 (provisional) excludes data under legal hold; baseline L508-509 defines password-reset and invitation flows. | File metadata, invitation/reset/verification tokens, role/permission definitions, legal-hold/retention class; tenant settings/timezone only if required (`TBD`); keys, constraints, indexes. | File, auth, and retention features cannot be implemented; legal holds have no storage. | Which tables and fields will store files, auth tokens, roles, and legal holds, and are tenant settings required? | ADR-004, ADR-005, ADR-011, ADR-012 |
| DD-16 | Cross-schema and composite FKs | L370-371, L394-397, L450, L794 | None. | Which cross-schema FKs are permitted; who owns their migrations; whether every composite-FK target gets `UNIQUE (tenant_id, id)`. | The example FK contradicts the same-schema rule; composite FKs fail without a unique target. | Which cross-schema FKs are allowed, and where is each `(tenant_id, id)` unique constraint defined? | ADR-003, ADR-006 |
| DD-17 | Cross-cutting DDL rules | L373, L392-393, L398, L411, L419-422 | None. | Timestamp default correction; `updated_at` maintenance; status enums/transitions; page-size values; index catalogue; null ordering for keyset pagination. | DDL may store shifted instants; status constraints and pagination indexes are inconsistent. | What are the approved timestamp default, `updated_at` rule, status enums, page sizes, and index list? | ADR-006, ADR-008 |

### 5.3 Finance business-rule decision points

| ID | Rule | Source | Existing approved requirement | Missing decision or conflict | Consequence if unresolved | Smallest clarification question | ADR affected |
|---|---|---|---|---|---|---|---|
| FR-01 | Overpayment | L791, L796, L1396 | D6: operational finance; EGP; exact decimals. | `paid_amount <= total_amount` is enforced (L791), but overpayment behavior is undefined (L796). Whether overpayment is rejected, held as credit, or represented elsewhere is unstated. | The invoice constraint may conflict with product behavior; payments could be rejected or misclassified. | Is overpayment allowed, and if so, where is the excess represented? | ADR-007 |
| FR-02 | Partial payment and allocation order | L782, L796 | D6: payment allocations exist. | Whether partial payments are allowed; allocation order; whether a payment may be allocated to multiple invoices; unallocated credit handling. | Allocation behavior varies by implementer; invoices may be settled inconsistently. | What are the partial-payment and allocation-order rules? | ADR-007 |
| FR-03 | Allocation and balance invariants | L791-792, L794, L799, L809 | D6: database constraints and ACID transactions. | No stated invariant that `SUM(allocations.amount) <= payment.amount`, allocation `<= invoice remaining`, or that `invoice.paid_amount` equals the sum of allocations. | Concurrent allocations can over-apply a payment while every stated `CHECK` passes; balances can drift. | What exact invariant links payments, allocations, and `invoice.paid_amount`, and how is it enforced? | ADR-007 |
| FR-04 | Reversal, refund, and correction | L551, L783, L797, L1240 | D6: no direct deletion of approved financial records; documented reversal/cancellation. D3: payment attempts/reconciliation. | No reversal/refund table; `CHECK (amount > 0)` (L792) forbids a negative reversal row; whether reversals are new rows, signed amounts, or status changes is unstated. | The required reversal workflow cannot be implemented without violating the amount check or mutating history. | What exact record represents a reversal, refund, or correction, and how is immutability enforced? | ADR-007 |
| FR-05 | Discounts and proration | L793 | D6: rounding applies at defined computation points, including percentage discount or proration. | Whether discounts/proration are in MVP; how they are represented; how they affect invoice totals and allocations. | Invoice totals and line amounts cannot be computed consistently. | Are discounts and proration in MVP scope, and where are they represented? | ADR-007 |
| FR-06 | Rounding points | L793 | D6: `MidpointRounding.AwayFromZero`; `NUMERIC(18,2)`; round only at explicitly defined points. | The exact computation points are not enumerated; whether line amounts, discounts, tax, proration, and allocations round independently is unstated. | Different implementations produce different totals; invoice and reporting totals may diverge. | At which exact computation points is rounding applied, and in what order? | ADR-007 |
| FR-07 | Tax | L46 only (legal-review reference); no tax rules | None; L46 only requires legal review against tax/accounting obligations. | Whether tax/VAT is in MVP scope; calculation, rounding, reporting, and storage. | If tax is required, invoices and reports will be wrong; if not, scope is ambiguous. | Is tax/VAT in MVP scope, and if yes, what calculation and storage rules apply? | ADR-007 |
| FR-08 | Receipts | L785, L1240 | None in Section 0.1; baseline L785 defines a receipt as a representation of a payment, not a substitute. | Whether receipts are persisted or generated; numbering; immutability; retrieval and retention. | Receipt behavior cannot be implemented or audited consistently. | Are receipts persisted records or generated documents, and what numbering/immutability rules apply? | ADR-007 |
| FR-09 | Expenses | L357, L784 | D6 names `finance.expenses`. | Categories, vendor, date, currency, status, approval, audit, reporting. | Expense recording and reporting cannot be implemented. | What are the expense fields, approval rule, and reporting treatment? | ADR-007 |
| FR-10 | Isolation and deadlock handling | L799, L809 | D6: PostgreSQL ACID transactions; baseline L799 uses `xmin` or row locks. | Isolation level, lock ordering, deadlock retry policy, and transaction timeout are unstated. | Concurrent payments may deadlock, retry unsafely, or corrupt balances. | Which isolation level, lock order, and deadlock-retry policy apply to finance transactions? | ADR-002, ADR-007 |
| FR-11 | Payment attempts and reconciliation | L35, L800, L1115 | D3: persisted payment-attempt and reconciliation records; baseline L800: reconcile provider status. | Table schemas, status values, provider references, reconciliation schedule, mismatch handling, and post-restore reconciliation are undefined. | Attempts and reconciliation cannot be stored or audited; restore may leave provider state inconsistent. | Which tables and workflow store payment attempts and provider reconciliation? | ADR-007, ADR-012 |
| FR-12 | Idempotency and webhook concurrency | L413, L795 | D3: idempotency and webhook signature verification; baseline L795 applies idempotency to payment creation and external webhooks. | Record fields, response snapshot, replay window, concurrent-duplicate behavior, and webhook tenant scope are undefined. | Duplicate payments or webhook effects are possible; retries may return inconsistent responses. | What is the idempotency record contract and concurrent-duplicate behavior? | ADR-007, ADR-009 |
| FR-13 | Invoice status and overdue | L354, L411, L791 | None in Section 0.1; baseline L354/L411 include settlement status. | Status enum, transitions, whether `Overdue` is stored or derived, and when it changes. | The partial index and settlement logic cannot be implemented consistently. | What is the invoice status enum and transition rule, and is `Overdue` stored or derived? | ADR-006, ADR-007 |

### 5.4 Finance rules that are already fixed

These are not open for redesign without reopening Section 0.1:

- EGP only in the MVP; `CHAR(3)` currency with `CHECK (currency = 'EGP')`
  (D6; L374).
- `NUMERIC(18,2)` for monetary values; no floating point (D6; L789).
- No double-entry ledger (D6).
- No direct deletion of approved financial records (D6; L797).
- Audit trail for sensitive operations (D6; L798).
- PostgreSQL transactions for related writes (D6; L807-812).

The open questions above concern the **rules and storage** needed to apply these
decisions, not whether the decisions themselves apply.

---

## 6. Performance

### 6.1 Every conflicting performance statement

| Location | Statement | Status |
|---|---|---|
| L10 | "Design and validate for 200+ HTTP requests/second under a defined workload; this is a test target, not a guarantee until benchmarked." | Baseline objective; uses "200+". |
| L39 (D7) | "200 HTTP requests/second ... 80% reads / 20% writes; at least 30 minutes; p95 < 300 ms ...; technical error rate < 1%; initial dataset 50,000 students..." | Binding. Uses "200", not "200+". |
| L206 | "The definition of '200 requests/second': request mix, payload sizes, read/write ratio, latency target, test duration, and deployment size." | Baseline says the definition still requires approval. |
| L820-830 | "'200 RPS' is not a complete performance specification. Before benchmarking, agree on..." including sustained/peak/burst, mix, concurrent users, payloads, data volume, auth behavior, topology, latency/error, duration, external providers. | Baseline; reopens fields. |
| L832-838 | "**Recommended initial acceptance target (proposed, must be approved):**" 200 RPS/30 minutes; error below 1% for expected valid traffic; p95 < 300 ms and p99 < 800 ms; no leakage/duplicates/backlog. | Baseline; explicitly proposed and unapproved. |
| L844 | "Do not claim 'the system supports 200 RPS' until a repeatable load test proves it..." | Baseline acceptance principle. |
| L912 | "Sustained: hold 200 RPS for 30 minutes." | Baseline test profile. |
| L916 | "Mixed workload: student list/read, student creation, attendance recording, financial allocations, dashboard reads, and AI job submission." | Baseline adds AI and writes beyond the 80/20 description. |
| L921-945 | k6 ramps to 200 RPS for 5 minutes; thresholds `p(95)<300`, `p(99)<800`; single GET `/students?limit=25`. | Example contradicts the 30-minute and mixed-workload statements. |
| L950-954 | Load test uses `ACCESS_TOKEN` and `Authorization: Bearer`. | Conflicts with D1 cookie sessions and L496 CSRF. |
| L1378 | "200+ RPS acceptance target met or explicitly re-scoped." | Release checklist uses "200+" and permits re-scoping. |
| L1379 | "`p95`/`p99` latency and error rate are within approved targets." | p99 is a release gate but has no D7 target. |
| L1399 | "**200 RPS workload definition:** define workload mix, latency/error SLOs, dataset size, and hardware before declaring success." | Section 21 says the workload is still open. |

### 6.2 Performance decision points

| ID | Field | Source | Existing approved requirement | Missing decision or conflict | Consequence if unresolved | Smallest clarification question | ADR affected |
|---|---|---|---|---|---|---|---|
| PF-01 | Request rate | L10, L39, L1378, L1399 | D7: 200 HTTP requests/second. | L10 and L1378 say "200+"; L1399 says "200"; whether the acceptance threshold is exactly 200 or at least 200 is unstated. | The pass/fail boundary is ambiguous at 200-250 RPS. | Is the acceptance threshold exactly 200 RPS or 200+ RPS? | ADR-015 |
| PF-02 | Load shape | L39, L820-822 | D7: "validated by load test" and at least 30 minutes. | Whether 200 RPS is sustained average, peak, or burst is asked at L822 and not answered. | A short peak could be mistaken for sustained capacity. | Is 200 RPS a sustained average, a peak, or a burst? | ADR-015 |
| PF-03 | Workload mix | L39, L206, L823, L916 | D7: 80% reads / 20% writes. | L206 says mix requires approval; L823 adds reports/uploads/AI; L916 adds AI job submission and writes. | Tests may not represent the approved traffic; capacity claims are not comparable. | What exact request mix defines the acceptance test? | ADR-015 |
| PF-04 | Duration | L39, L912, L939 | D7: at least 30 minutes. | The k6 example holds 200 RPS for 5 minutes (L939); soak duration is undefined. | A 5-minute run cannot prove the 30-minute requirement. | Is the minimum acceptance duration 30 minutes, and is a longer soak required? | ADR-015 |
| PF-05 | p95 | L39, L835, L945, L1379 | D7: p95 < 300 ms for ordinary API endpoints, excluding external-service and heavy-job paths. | Scope of "ordinary" is not enumerated; reports, uploads, AI, and background paths are unclear. | Some endpoints may be held to the wrong threshold; results may be incomparable. | Which exact endpoints are included in the p95 < 300 ms population? | ADR-015 |
| PF-06 | p99 | L39, L835, L945, L1379 | D7 says to record p95/p99 but sets no p99 target. | L835 and L945 set p99 < 800 ms; L1379 treats p99 as a release gate. | A release gate exists without an approved threshold. | Is p99 < 800 ms approved, or should p99 be recorded but not gated? | ADR-015 |
| PF-07 | Error-rate definition | L39, L834, L944, L1379 | D7: "technical error rate < 1%". | "Technical" is undefined; L834 says "API error rate below 1% for expected valid traffic; expected business validation errors are reported separately"; the k6 threshold is `http_req_failed`. | Different teams count 4xx, timeouts, and business errors differently; pass/fail is unstable. | Which status codes and failure classes count toward the technical error rate? | ADR-015 |
| PF-08 | Dataset and distribution | L39, L826, L917 | D7: initial dataset 50,000 students across several tenants of different sizes. | Tenant size distribution, data growth, and whether 50,000 is fixed or a minimum are unstated. | Results may not represent the required tenant skew. | What exact tenant distribution and dataset size define the acceptance test? | ADR-015 |
| PF-09 | Environment and hardware | L39, L832, L838, L907 | D7: initial test sizing 2 API instances at 2 vCPU/4 GB, test database 4 vCPU/16 GB; "starting point, not a production spec." | Whether that sizing is the acceptance environment; staging similarity; network topology; PostgreSQL/PgBouncer configuration. | Results cannot be reproduced or compared to production. | What exact environment and hardware are approved for the acceptance test? | ADR-015 |
| PF-10 | Endpoint paths | L39, L835, L916, L953 | D7: test student, attendance, invoice, payment, dashboard, and background-job paths. | D7 does not say whether reports are "ordinary" and excludes heavy-job paths from the p95 target; baseline L835 limits the p95 population to non-report endpoints; L916 adds AI; the k6 script tests one student GET. | Coverage gaps allow an unvalidated path to fail in production. | Which exact endpoint paths and background jobs must the test cover? | ADR-015 |
| PF-11 | Authentication behavior | L33, L827, L950-954 | D1: cookie sessions for the MVP; JWT/OIDC only for future mobile or standalone clients. | The only example uses a bearer token; whether login/session/CSRF overhead is included is unstated. | The test does not exercise the approved auth path and may be invalid. | Must the load test use cookie sessions and CSRF, and is login included? | ADR-015 |
| PF-12 | Concurrency and payloads | L820-829, L933-934 | D7 does not set VUs or payload sizes. | Concurrent virtual users, request/response sizes, think time, and ramp shape are undefined; the example preallocates 50 VUs, max 500. | Capacity results depend on unapproved test parameters. | What VU/concurrency model, payload sizes, and ramp shape are approved? | ADR-015 |
| PF-13 | External providers | L39, L830, L918 | D7 excludes external-service and heavy-job paths from the p95 target. | Whether external providers are included in the test, and whether background-job paths are subject to the p95 target, is unresolved. | External latency may be misattributed to the API, or excluded without an approved decision. | Are external providers included in the measurement, and are background-job paths subject to the p95 target? | ADR-015 |
| PF-14 | Pass/fail and re-scope authority | L844, L1283, L1378, L1399 | D7: do not claim 200 RPS before the test passes. | L1378 permits "explicitly re-scoped"; L1283 requires approved SLOs; who approves a re-scope and where it is recorded is unstated. | A failed target can be re-scoped informally; release evidence is not controlled. | Who may approve a performance re-scope, and in which record? | ADR-015 |

### 6.3 Fields a single performance approval must fix (review checklist, not an approved requirement) — PROPOSED — NOT APPROVED

The following fields are `TBD` until a single approval record fixes them:

- [ ] Exactly 200 RPS or 200+ RPS (PF-01).
- [ ] Sustained average, peak, or burst (PF-02).
- [ ] Exact read/write/report/upload/AI mix (PF-03).
- [ ] Minimum duration and soak duration (PF-04).
- [ ] p95 threshold and exact included endpoint population (PF-05).
- [ ] p99 threshold, or an explicit decision not to gate on p99 (PF-06).
- [ ] Technical error-rate definition, including treatment of 4xx and business
      errors (PF-07).
- [ ] Dataset size and tenant-size distribution (PF-08).
- [ ] Environment, hardware, database topology, and PgBouncer mode (PF-09).
- [ ] Endpoint and background-job coverage (PF-10).
- [ ] Cookie/CSRF authentication model (PF-11).
- [ ] VU/concurrency, payload sizes, and ramp shape (PF-12).
- [ ] Whether external providers are included (PF-13).
- [ ] Pass/fail authority and re-scope record (PF-14).

---

## 7. Security and operations

### 7.1 Decision points

| ID | Area | Source | Existing approved requirement | Missing decision or conflict | Consequence if unresolved | Smallest clarification question | ADR affected |
|---|---|---|---|---|---|---|---|
| SO-01 | Role and permission matrix | L457-472, L479, L1171 | D5: future parent role; no parents in MVP. | Exact roles, permissions, owner-only operations, and separation of duties are undefined. | Authorization tests and Phase 2 exit gate cannot be completed. | What is the approved role/permission matrix? | ADR-005 |
| SO-02 | `permissionsVersion` mismatch | L447, L480, L495, L497 | D1: version verified on each request. | Whether mismatch returns 401 or 403, revokes, or re-establishes the session; whether role-definition edits increment every affected membership; whether the old session ID is revoked. | Session behavior is inconsistent; revoked permissions may remain usable or users may be logged out incorrectly. | What exact status and session action occur on a version mismatch, and who increments it? | ADR-005 |
| SO-03 | Session timeouts | L493, L495 | D1: server-side sessions. | Idle timeout and absolute timeout defaults (60 minutes/12 hours) are "starting defaults"; whether they are approved is unstated. | Session lifetime is not approved; security and UX expectations differ. | Are 60-minute idle and 12-hour absolute timeouts approved? | ADR-005 |
| SO-04 | Cookie and CSRF scope | L33, L494, L496, L994 | D1: `HttpOnly`, `Secure`, `SameSite`; CSRF "where needed". | L496 requires anti-forgery on every state-changing request; L994 says "when ... require it"; `SameSite=Lax` versus `Strict` is optional. | CSRF tests and frontend behavior are ambiguous; some state-changing endpoints may be unprotected. | Is CSRF mandatory on every cookie-authenticated state-changing endpoint, including login and tenant switching? | ADR-005 |
| SO-05 | Password hasher and policy | L499 | None in Section 0.1; baseline L499 requires hashed passwords and never plaintext. | PBKDF2 or Argon2id; iteration/memory parameters; minimum length/complexity; breach-list; reuse; reset token TTL. | Password storage and policy cannot be implemented consistently; security review cannot approve it. | Which password hasher and password policy are approved? | ADR-005 |
| SO-06 | Verification and MFA | L507, L513 | None in Section 0.1. | Email/phone verification "if required"; MFA "optional" for platform admins/high-risk roles. Whether either is in MVP is unstated. | Phase 2 cannot determine required flows; mock email/SMS cannot support them. | Are email/phone verification and MFA required in the MVP, and for which roles? | ADR-005 |
| SO-07 | Rate limits and lockout | L499, L512, L991-992 | None in Section 0.1; baseline L499/L512 require login rate limiting and monitoring. | No numeric limits for login, reset, invitation, per-IP, per-user, or per-tenant; no lockout duration. | Brute-force protection and 429 behavior cannot be tested. | What exact rate limits and lockout values are approved? | ADR-005, ADR-008 |
| SO-08 | Session cleanup | L61, L493 | D1: server-side sessions. L61 is a provisional retention default, not approved. | Expired/revoked sessions retained 30 days by provisional default; no cleanup job, batch size, or audit rule. | Session rows grow unbounded or are deleted without an approved policy. | Is the 30-day session retention approved, and what job deletes expired sessions? | ADR-005 |
| SO-09 | Retention durations | D8 L40, L46-63 | D8: configurable, data-type-specific; no final legal durations. | Provisional defaults for financial records, users, students, audit, AI, files, sessions, idempotency, and backups are unapproved. | Production cannot claim retention compliance; deletion may be too early or too late. | Which provisional retention values are approved, and which remain TBD pending legal review? | ADR-012 |
| SO-10 | Legal hold | L51, D8 | D8 requires configurable retention; 0.2 L51 excludes data under legal hold from automatic deletion. | No legal-hold field, table, approval workflow, scope, or release mechanism. | Legal-hold data could be deleted; holds cannot be audited. | How is a legal hold recorded, applied, reviewed, and released? | ADR-012 |
| SO-11 | Global retention and derived copies | L49-50, L60, L345, L360 | D8: deletion covers files and derived copies; retention is configurable. | Retention job is tenant-scoped (L49), but users, sessions, audit, and platform jobs are global/mixed; derived-copy inventory is undefined. | Global records may never be deleted; derived copies may survive deletion. | How does retention run for global records and enumerate derived copies? | ADR-004, ADR-012 |
| SO-12 | Backup retention | L63, L1111 | None approved; L63 is a provisional default, and L1111 is a baseline requirement to define the schedule. | 35-day backup retention is provisional; the daily base backup plus WAL schedule is not an approved value. | Backup storage and deletion cannot be configured or audited. | Is 35-day backup retention approved, and what backup schedule applies? | ADR-012 |
| SO-13 | RPO and RTO | L1109-1110, L1404 | None approved; L1108 says define before production. | Maximum acceptable data loss and restore time are unstated; availability target is unstated. | Production recovery commitments cannot be made or tested. | What RPO, RTO, and availability target are approved? | ADR-012 |
| SO-14 | Restore authorization | L1114, L1119 | None approved. | Who may initiate a restore; whether a second approver is required; which environment is used; what evidence/notification is required. | A restore could be initiated without authorization or without preserving evidence. | Who can initiate a restore, who approves it, and what evidence is recorded? | ADR-012 |
| SO-15 | PITR outbox/job/payment handling | L1115-1116 | None approved; Section 15 requires it. | How outbox events and background jobs avoid duplicate external effects after PITR; how payment records are reconciled. | Restore may replay payments, emails, or jobs, causing duplicate side effects. | How are outbox, jobs, and payment state reconciled after PITR? | ADR-012 |
| SO-16 | Audit retention and PII | L58, L377, L998, L1012, L1027 | D8 requires a fixed audit period; 0.2 L58 gives 24 months and ties financial audit to financial retention. | 24-month audit retention is provisional; `old_values`/`new_values` may contain PII; redaction and access rules are undefined. | Audit data may be over-retained or expose PII; financial audit retention may be inconsistent. | What audit retention, redaction, and access rules are approved? | ADR-004, ADR-010, ADR-012 |
| SO-17 | Hosting, region, secrets, CI | L34, L67, L185, L190, L200, L1098, L1398 | D2: provider-agnostic containers; provider/region not selected. | Hosting provider, region, managed PostgreSQL/HA/PgBouncer, CI platform, and secret manager are unselected. | Production deployment and data residency cannot be approved; secret handling is implementation-specific. | Which hosting/region, CI, secret manager, and PostgreSQL topology are approved? | ADR-011 |
| SO-18 | Availability target | L1283, L1404 | None approved. | Expected uptime and SLOs are undefined; Phase 8 exit gate requires "approved SLOs". | Phase 8 cannot exit; operations cannot set alerts or error budgets. | What availability SLO is approved for launch? | ADR-010, ADR-012 |

---

## 8. Phasing

### 8.1 Source phase map

| Phase | Source | Deliverables / exit gate | Relationship to launch |
|---|---|---|---|
| Phase 0 --- Discovery and architecture approval | L1167-1178 | MVP scope/exclusions, roles/permission matrix, finance rules, architecture diagrams, ADRs; exit gate is agreement on pilot scope and deferrals. | Source-defined prerequisite. |
| Phase 1 --- Engineering foundation | L1180-1195 | Solution structure, DbContext/interceptor, migrations, CI, provider interfaces/mocks, retention skeleton. | Source-defined foundation. |
| Phase 2 --- Identity and tenancy | L1197-1208 | Identity/tenancy schemas, BFF sessions, tenant creation/owner membership, invitations, RLS, cross-tenant tests. | Source-defined core. |
| Phase 3 --- Academic core | L1210-1221 | Students, groups, enrollments, sessions, pagination, indexes. | Source-defined core. |
| Phase 4 --- Attendance | L1223-1233 | Attendance table, bulk upsert, correction, summaries in `reporting`, concurrency tests. | Source-defined core; depends on reporting. |
| Phase 5 --- Finance core | L1235-1246 | Invoices, payments, allocations, expenses, receipts/reversals, idempotency, outbox, reconciliation. | Source-defined core. |
| Phase 6 --- SaaS operations and reporting | L1248-1257 | Subscriptions/entitlements, reporting MVs, metrics, export/outbox contract. | Source-defined phase; launch dependency TBD. |
| Phase 7 --- AI integration | L1259-1270 | AI jobs, provider adapter, quotas, JSON validation, privacy, retries, evaluation. | Source-defined later phase. |
| Phase 8 --- Performance and production readiness | L1272-1283 | k6 suite, 200 RPS benchmark, security/RLS pen test, PITR exercise, runbooks, rollback rehearsal. | Source-defined production gate. |
| Phase 9 --- Scale and evolve | L1285-1292 | Query optimization, Redis/broker/read replicas/service extraction only after measurement. | Source-defined post-launch. |

### 8.2 Proposed separation --- PROPOSED — NOT APPROVED

This classification is a review hypothesis, not an approved MVP definition. It
must be confirmed by PH-01.

| ID | Item | Source | Existing approved requirement | Proposed classification | Consequence if unresolved | Decision needed | ADR affected |
|---|---|---|---|---|---|---|---|
| PH-01 | MVP definition and launch scope | L1167-1178, L1283, L1378-1379 | None for the launch scope; D1-D8 apply to their named topics. | Launch blocker | Phase 0 cannot exit and the Phase 8 gate cannot be evidenced without an agreed scope. | Which phases/capabilities are in the launch, and which are explicitly deferred? | README; all ADRs |
| PH-02 | AI integration | L1259-1270, L1402 | None; AI is not in Section 0.1. | Later phase unless launch scope includes AI | AI remains unimplementable and unapproved; if it is in launch, Phase 7 blocks. | Is AI in launch scope? | ADR-013 |
| PH-03 | Analytics/data engineering | L1255, L1403 | None. | Later phase unless launch scope includes analytics | The MVP data-sharing mode, freshness, and export contract remain undefined. | Is analytics in launch scope, and which sharing mode is required? | ADR-014 |
| PH-04 | Subscriptions and entitlements | L358, L1251-1252, L1400 | None; D6 is tenant operational finance, not subscription billing. | Later phase unless launch scope includes subscriptions | Entitlements and subscription billing cannot be enforced or reconciled. | Are subscriptions in launch scope? | ADR-007, ADR-014 |
| PH-05 | Reporting dependency | L1230, L1244, L1253 | None. | Launch blocker if Phase 4/5 reports are in launch | Phase 4/5 reporting deliverables have no owning foundation. | Is the reporting foundation moved earlier, or are Phase 4/5 reports deferred? | ADR-003, ADR-010 |
| PH-06 | Performance and production readiness | L1272-1283, L1378-1379 | D7: 200 RPS performance target. | Launch blocker | Phase 8 cannot exit without approved SLOs, load-test evidence, security tests, PITR, and rollback. | Are all Phase 8 exit criteria required for launch? | ADR-015 |
| PH-07 | Production provider gate | L74, L1200-1203, L1272-1283 | D2: provider-agnostic containers; D3: mock payment/email/SMS adapters in the MVP; L71 adds an object-storage mock. | Launch blocker if production uses external capabilities | L74's production gate cannot be satisfied or explicitly waived. | Which real adapters are required for launch? | ADR-011 |

### 8.3 Source-based launch dependencies

These are dependencies stated by the source, not reviewer-selected requirements:

- Phase 0 cannot exit without MVP scope, roles/permissions, finance rules, and
  ADRs (L1169-1178).
- Phase 2 cannot exit without tenant creation, owner membership, RLS, and
  cross-tenant tests (L1200-1208).
- Phase 5 cannot exit without finance invariants under retry/concurrency/failure
  (L1238-1246).
- Phase 6 depends on subscriptions, reporting, and an export/outbox contract
  (L1251-1255).
- Phase 7 depends on AI jobs, provider adapter, quotas, validation, privacy,
  retries, and evaluation (L1262-1270).
- Phase 8 cannot exit without approved SLOs and closed security/data-integrity
  defects (L1283).

---

## 9. Prioritized questions for the human decision-maker

These are the smallest questions that unblock the largest set of downstream
decisions. They are ordered by dependency, not by perceived difficulty.

### Blocking authority

**Q1.** Which statement is approved: Section 0.1 only, the whole v2.1 document,
or a named subset, and what is the exact approval record? (AS-01)

**Q2.** Will ADRs be accepted individually or as a package, and which ADRs are
required before Phase 1/2? (AS-02)

**Q3.** Are D5, D6, and D7 final for the MVP, and should L204-L206 and L1399 be
treated as stale open items? (AS-03)

### Production boundary

**Q4.** Does the production launch require real payment, email, SMS, and object
storage adapters, or is the MVP a pre-production/closed pilot? (PB-01 to PB-04)

**Q5.** If email/SMS remain mocked, are password reset, invitations, and
verification explicitly out of launch scope, and what MFA mechanism, if any, is
required? (PB-02, PB-03, SO-06)

**Q6.** Is file storage in launch scope, and if yes, is a real S3-compatible
adapter required? (PB-04)

**Q7.** Is AI excluded from launch, and if not, which provider and contract gate
apply? (PB-05)

**Q8.** Which production webhook and reconciliation contract is required before
launch? (PB-06, IT-12, FR-11)

### Identity and tenancy

**Q9.** Who may create a tenant, what tenant type is required, and how is the
first owner bootstrapped atomically? (IT-01, IT-02)

**Q10.** How does the server read `identity.sessions` before tenant context exists,
and which RLS policy permits it? (IT-03)

**Q11.** How does tenant switching work, including session rotation and
no-membership behavior? (IT-04)

**Q12.** Does every tenant-scoped command run in an explicit transaction, or will
an approved interceptor apply tenant context per command? (IT-05)

**Q13.** Which tables are RLS-exempt or platform-scoped, what policy governs
`tenancy.tenants`, how do workers, reports, exports, and materialized views get
tenant context, and through which role do platform operations run? (IT-06 to
IT-08, IT-11)

**Q14.** Does the MVP include platform administrators, and what is the exact
role/permission matrix for owners, teachers, secretaries, and platform admins?
(IT-09, IT-10, SO-01)

### Data and finance

**Q15.** Who owns and approves the full data dictionary, and what is the approval
gate before the first migration? (DD-01 to DD-17)

**Q16.** Which exact tables and schemas store reversals/refunds, payment attempts,
reconciliation, invoice lines, receipts, files, auth tokens, and legal holds?
(DD-14, DD-15)

**Q17.** Which cross-schema FKs are permitted, and where is each
`(tenant_id, id)` unique target defined? (DD-16)

**Q18.** What are the approved overpayment, partial-payment, allocation-order,
reversal, discount, rounding, tax, receipt, expense, and invoice-status rules?
(FR-01 to FR-09, FR-13)

**Q19.** What are the approved allocation invariants, `paid_amount` source of
truth, isolation level, and deadlock-retry policy? (FR-03, FR-10)

**Q20.** What is the idempotency and webhook concurrency contract, including the
replay window and concurrent-duplicate behavior? (FR-12)

### Performance

**Q21.** Is the target exactly 200 RPS or 200+ RPS, sustained or peak, and for
what minimum duration? (PF-01, PF-02, PF-04)

**Q22.** Is p99 < 800 ms approved, or should p99 be recorded but not gated, and
who may approve a performance re-scope? (PF-06, PF-14)

**Q23.** What exact status codes and failure classes count toward the technical
error rate? (PF-07)

**Q24.** What exact mix, dataset/tenant distribution, environment/hardware,
endpoint coverage, p95 population, VU model, and authentication model define the
acceptance test? (PF-03, PF-05, PF-08 to PF-13)

### Security and operations

**Q25.** What are the approved session timeouts, CSRF scope, password hasher and
policy, verification/MFA requirements, rate limits, and session-cleanup rule?
(SO-02 to SO-08)

**Q26.** Which retention values are approved, how are legal holds recorded and
released, and how does retention cover global records and derived copies?
(SO-09 to SO-11, SO-16)

**Q27.** What are the approved RPO, RTO, availability SLO, backup retention,
restore authorization and evidence requirements, and hosting/CI/secret-manager
choices? (SO-12 to SO-15, SO-17, SO-18)

### Phasing

**Q28.** Which phases are in the launch, and are AI, analytics, subscriptions,
and reporting deferred or required? (PH-01 to PH-07)

---

## 10. Scope of the original package (historical)

This section is retained as the pre-approval scope statement. It is superseded by
section 12. The original package did not approve Section 0.1, any ADR, provider,
region, legal retention period, role, finance rule, schema, SLO, or security
parameter, and it did not implement anything. Those approvals were subsequently
recorded by the Project Owner on 2026-10-27 in the owner addendum.

## 11. Verification (updated 2026-10-27)

- The architecture document was read but not modified.
- Source SHA-256 remains
  `07024b761a30572fdb37b72516796fdbd3e65c1bb4dcb57f8d257479c0a517e8`.
- All 15 ADRs carry an owner acceptance record dated 2026-10-27.
- The decision points above trace to the recorded line numbers.
- Section 12 resolves the decision points and maps Q1-Q28.
- The independent review findings F1-F25 are reflected in the review report;
  this package references the resulting decisions, not new requirements.
- No production evidence is claimed for load, restore, provider sandbox, or
  legal review.

## 12. Owner resolution — 2026-10-27

**Authority:** Project Owner, recorded 2026-10-27 in
[`OWNER-DECISION-ADDENDUM-2026-10-27.md`](OWNER-DECISION-ADDENDUM-2026-10-27.md).
The complete v2.1 architecture is approved. Section 0.1 controls. The source
document was not modified.

**External prerequisites (not reopened decisions):** provider credentials and
accounts, the AWS cost estimate and provisioning authorization, qualified
Egyptian legal/accounting review for financial retention and minors' data,
Project Owner approval of the data dictionary before the first migration is
applied, and target-environment performance/restore evidence. These are
recorded in addendum section 8 and are not silent TBDs.

### 12.1 Decision-point resolution

| ID | Status | Recorded answer |
|---|---|---|
| AS-01 | Answered | Whole v2.1 approved; Section 0.1 controls; Project Owner; 2026-10-27. |
| AS-02 | Answered | ADRs accepted individually at the phase gates in addendum section 8. |
| AS-03 | Answered | D5-D7 are final; L204-L206 and L1399 are stale conflicting references. |
| PB-01 | Answered | Real Paymob payment adapter for launch, sandbox-verified before live credentials. |
| PB-02 | Answered | Real Amazon SES for password reset and invitations. |
| PB-03 | Answered | Real SMS Misr adapter; SMS is in launch scope for notifications, not a login gate. |
| PB-04 | Answered | Real private Amazon S3 with CloudFront signed delivery URLs. |
| PB-05 | Answered | Real OpenAI behind `IAiProvider`; draft-only output until teacher approval. |
| PB-06 | Answered | Signed webhooks, persisted attempts, provider event IDs, reconciliation records, and post-restore reconciliation. |
| IT-01 | Answered | Platform-team-only tenant provisioning; private teacher or center; atomic owner membership; no self-service. |
| IT-02 | Answered | Platform creates the owner identity and invitation atomically; acceptance sets the password; no active membership yields no tenant access. |
| IT-03 | Answered | Global `identity.users`/`identity.sessions`; narrow hashed-cookie session lookup; active membership verified before tenant context. |
| IT-04 | Answered | Tenant switch rotates the session identifier and active tenant; no active membership is rejected. |
| IT-05 | Answered | Every tenant-scoped command uses an explicit transaction with transaction-local tenant/user settings; missing context fails closed. |
| IT-06 | Answered | Separate `educore_platform` role/connection for narrow audited platform operations; no `BYPASSRLS`. |
| IT-07 | Answered | `tenancy.tenants` uses an `id = current tenant` policy and EF filter. |
| IT-08 | Answered | Users and sessions are global; memberships use user/tenant bootstrap policies; platform tables use nullable tenant scope plus the platform role. |
| IT-09 | Answered | Platform operators exist as separate, narrowly scoped, audited identities. |
| IT-10 | Answered | Owner, Secretary, and Platform Operator matrix; secretary permissions are explicit; finance and user administration are not defaults. |
| IT-11 | Answered | Workers, reports, exports, and materialized views must set tenant context per operation; no blanket bypass. |
| IT-12 | Answered | Verified provider event resolves the tenant through a narrow platform lookup before tenant context, idempotency, and business writes. |
| DD-01 | Answered | `identity.users` draft schema recorded in the data dictionary; approval of the dictionary gates the first applied migration. |
| DD-02 | Answered | `identity.sessions` stores a SHA-256 token hash, active tenant, permission version, idle/absolute expiry, revocation, and minimal metadata. |
| DD-03 | Answered | `tenancy.tenants` stores name, unique slug, type, status, timezone, academic-year settings, and timestamps. |
| DD-04 | Answered | `tenancy.memberships` has unique `(tenant_id, user_id)`, role, status, explicit permissions JSONB, `permissions_version`, and invitation linkage. |
| DD-05 | Answered | Students have tenant-unique codes, guardian contact fields, lifecycle status, anonymization fields, and `UNIQUE (tenant_id, id)`. |
| DD-06 | Answered | Groups, enrollments, and class sessions use tenant-scoped composite keys, capacity, status, UTC instants, and tenant timezone settings for display. |
| DD-07 | Answered | Attendance uses Present/Absent/Late/Excused, unique `(tenant_id, class_session_id, student_id)`, and audited corrections. |
| DD-08 | Answered | Invoices have immutable lines, explicit statuses, EGP amounts, due dates, transactional paid amount, and composite uniqueness. |
| DD-09 | Answered | Payments and allocations use positive amounts, method/source, provider references, explicit status, and locked invariants. |
| DD-10 | Answered | Expenses store category, vendor, date, amount, currency, status, notes, actor, and audit. |
| DD-11 | Answered | Subscriptions have plans, entitlements, five-day grace, soft suspension, and separate subscription billing records. |
| DD-12 | Answered | `learning.ai_jobs` stores versioned JSONB input/output, model, tokens, cost, status, reviewer, and retention deadline. |
| DD-13 | Answered | Platform tables use explicit schemas, nullable tenant scope where global, status indexes, lease/retry fields, and cleanup rules. |
| DD-14 | Answered | Added `finance.reversals`, `payment_attempts`, `reconciliation_records`, `invoice_lines`, and `receipts`. |
| DD-15 | Answered | Added file objects, reset/verification/invitation tokens, retention policies/runs, and legal holds. |
| DD-16 | Answered | Cross-schema FKs are limited to tenancy roots and coordinated academic references; composite FK targets get `UNIQUE (tenant_id, id)`. |
| DD-17 | Answered | UTC `timestamptz` defaults, interceptor-maintained `updated_at`, explicit enums, page sizes 25/100, and documented indexes. |
| FR-01 | Answered | Reject overpayment; no negative balance or unallocated credit. |
| FR-02 | Answered | Partial payments allowed; explicit allocations only; multiple invoices allowed; no automatic order. |
| FR-03 | Answered | Allocations are authoritative; `paid_amount` is a transactional cache; locked invariants prevent overallocation. |
| FR-04 | Answered | Immutable reversal/refund/correction rows in `finance.reversals`; originals are not mutated or deleted. |
| FR-05 | Answered | Discounts and proration are out of the first release. |
| FR-06 | Answered | Round line amounts with `MidpointRounding.AwayFromZero`; totals sum already-rounded lines. |
| FR-07 | Answered | Tax is out of the first release pending qualified local review. |
| FR-08 | Answered | Receipts are persisted, numbered, immutable records linked to payments. |
| FR-09 | Answered | Expenses are tenant operational records with category, vendor, date, amount, status, notes, and audit. |
| FR-10 | Answered | `READ COMMITTED` plus explicit `SELECT ... FOR UPDATE`; invoice-id then payment-id lock order; three deadlock retries with jitter. |
| FR-11 | Answered | Persisted attempts and reconciliation records; provider status is reconciled on a schedule and after restore. |
| FR-12 | Answered | `Idempotency-Key` for payments; provider event dedupe by `(provider, provider_event_id)`; seven-day replay; stored outcome; 409 for in-progress duplicates. |
| FR-13 | Answered | `Draft`, `Issued`, `PartiallyPaid`, `Paid`, `Void`; overdue is derived from due date and balance. |
| PF-01 | Answered | Exactly 200 RPS sustained average is the acceptance threshold. |
| PF-02 | Answered | Sustained average, not burst or short peak. |
| PF-03 | Answered | 80% reads / 20% writes. |
| PF-04 | Answered | At least 30 minutes, with 5-minute ramp and 5-minute cool-down. |
| PF-05 | Answered | Ordinary API population in addendum section 7.1; external/heavy paths excluded. |
| PF-06 | Answered | p99 < 800 ms is an additional release gate. |
| PF-07 | Answered | Technical errors are 5xx, timeouts, transport failures, and unhandled exceptions; expected 4xx business errors are excluded. |
| PF-08 | Answered | 50,000 students across five tenants: 30,000/10,000/5,000/2,500/2,500. |
| PF-09 | Answered | Two API instances at 2 vCPU/4 GB and PostgreSQL at 4 vCPU/16 GB as the documented starting environment. |
| PF-10 | Answered | Student, attendance, invoice, payment, dashboard, and job enqueue/status paths; external calls and heavy jobs excluded. |
| PF-11 | Answered | Cookie/BFF sessions and CSRF are included; login is setup, not steady-state traffic. |
| PF-12 | Answered | Arrival-rate executor at 200 RPS, auto-scaled VUs to a documented maximum, bounded payloads, 5-minute ramp/cooldown. |
| PF-13 | Answered | External providers are simulated/excluded; job execution and AI/video paths are separate. |
| PF-14 | Answered | Only a dated Project Owner decision with evidence may re-scope the target. |
| SO-01 | Answered | Owner, Secretary, Platform Operator permission matrix recorded in addendum section 3. |
| SO-02 | Answered | Permission-version mismatch revokes the session and returns 401; role edits increment affected memberships. |
| SO-03 | Answered | 60-minute idle and 12-hour absolute session timeouts. |
| SO-04 | Answered | CSRF is mandatory on every cookie-authenticated state-changing request, including login and tenant switching. |
| SO-05 | Answered | PBKDF2 `PasswordHasher`, minimum 12-character passwords, 30-minute reset tokens; breach-list integration is deferred. |
| SO-06 | Answered | Email/phone verification is not a login gate; MFA is not in the first release. |
| SO-07 | Answered | Login 10/min/IP and 5/min/account; reset 5/hour; invitations 20/hour/tenant; 15-minute lockout after five failures. |
| SO-08 | Answered | Expired/revoked sessions are retained 30 days, then cleaned by a scheduled job. |
| SO-09 | Answered | Ordinary data through one academic year plus two months; financial/accounting data separate pending legal review; audit 24 months; AI raw payloads 30 days; idempotency 7 days; backups 35 days. |
| SO-10 | Answered | Legal holds are explicit records with scope, reason, actor, review, and release; holds block deletion. |
| SO-11 | Answered | Global retention runs under the platform role; derived copies are inventoried and covered by policy. |
| SO-12 | Answered | 35-day backup retention with daily base backups plus WAL/PITR. |
| SO-13 | Answered | 99.5% monthly availability objective, RPO <= 15 minutes, RTO <= 4 hours. |
| SO-14 | Answered | Restore requires a named platform authorizer and recorded evidence; it runs in isolation first. |
| SO-15 | Answered | Pause outbox/jobs after PITR, reconcile provider payments, then resume; duplicate external effects are prohibited. |
| SO-16 | Answered | 24-month audit default, PII redaction, restricted access; financial audit retention follows the financial class. |
| SO-17 | Answered | AWS `me-central-1`, ECS Fargate, RDS PostgreSQL 17 Multi-AZ, S3, CloudFront, SES, Secrets Manager, CloudWatch, GitHub Actions. Cost authorization is required before paid resources. |
| SO-18 | Answered | 99.5% monthly availability objective for launch, subject to measured evidence and cost review. |
| PH-01 | Answered | Phases 1-7 plus Phase 8 production readiness are the first release; Phase 9 scale work is deferred. |
| PH-02 | Answered | AI is in launch scope, subject to teacher approval and provider credentials. |
| PH-03 | Answered | Dashboards, reports, and access-controlled exports are in scope; external warehouse integration is deferred. |
| PH-04 | Answered | Subscriptions and entitlements are in launch scope. |
| PH-05 | Answered | Reporting foundation is included; Phase 4/5 reports are not deferred. |
| PH-06 | Answered | All Phase 8 exit criteria are required for production; test/load evidence must be produced, not asserted. |
| PH-07 | Answered | Real Paymob, SES, SMS Misr, WhatsApp Cloud, S3/CloudFront, and OpenAI adapters are required for launch. |

### 12.2 Q1-Q28 resolution

The full wording is in addendum section 9. Every question has a recorded answer;
none is an unexplained TBD.

| Q | Answer |
|---|---|
| Q1 | Complete v2.1 approved; Section 0.1 controls; Project Owner; 2026-10-27. |
| Q2 | Individual ADR acceptance at the phase gates. |
| Q3 | D5-D7 are final; later references are stale. |
| Q4 | Real production release with real provider adapters. |
| Q5 | SES reset/invitation email; real SMS/WhatsApp; no MFA or verification gate. |
| Q6 | Real S3 private storage and CloudFront signed delivery. |
| Q7 | OpenAI exam generation in scope; no student-identifying data; teacher approval required. |
| Q8 | Signed webhooks, attempts, idempotency, reconciliation, sandbox verification. |
| Q9 | Platform-only tenant provisioning; private teacher/center; no parents/schools; no self-service. |
| Q10 | Narrow pre-tenant hashed-cookie session lookup; global identity tables; membership verification. |
| Q11 | Rotate session on tenant change; verify membership and permission version; reject no membership. |
| Q12 | Explicit tenant transaction with transaction-local context; fail closed. |
| Q13 | Global identity exemptions; membership bootstrap; tenant-root policy; platform role; per-operation worker/report context; no general bypass. |
| Q14 | Owner/Secretary/Platform Operator matrix; future parent role reserved. |
| Q15 | Backend lead drafts the data dictionary; owner approval before first migration; approval date remains an external prerequisite. |
| Q16 | Added finance reversal/attempt/reconciliation/line/receipt, file, auth-token, invitation, legal-hold, and retention tables. |
| Q17 | Composite `(tenant_id, id)` targets; limited cross-schema FKs; migration order recorded. |
| Q18 | Finance rules in addendum section 5.1. |
| Q19 | Allocations authoritative; paid amount cache; READ COMMITTED plus row locks and lock order. |
| Q20 | Payment `Idempotency-Key`; provider event dedupe; stored outcome; 409 in progress; seven-day replay; narrow webhook resolution. |
| Q21 | Exactly 200 RPS sustained for at least 30 minutes. |
| Q22 | p99 < 800 ms release gate; re-scope only by dated owner decision. |
| Q23 | Technical errors are 5xx, timeouts, transport failures, and unhandled exceptions; expected 4xx excluded. |
| Q24 | Load definition in addendum section 7.1, including cookie/CSRF and 50,000-student distribution. |
| Q25 | 60-minute idle/12-hour absolute sessions; CSRF; PBKDF2; 12-character minimum; no MFA; rate limits; 30-day session cleanup. |
| Q26 | Academic year plus two months ordinary retention; distinct financial class; audit 24 months; AI raw 30 days; idempotency 7 days; backups 35 days; legal holds; dry runs. |
| Q27 | 99.5% availability objective, RPO 15 minutes, RTO 4 hours, 35-day backups, isolated restore, AWS `me-central-1`/ECS/RDS/S3/CloudFront/SES/Secrets Manager/CloudWatch, GitHub Actions; cost estimate first. |
| Q28 | Phases 1-7 plus Phase 8 are the first release; Phase 9 scale work deferred; AI, subscriptions, reporting, and exports included; external warehouse deferred. |

### 12.3 Explicit external prerequisites

These items remain open but are not missing product decisions:

1. Provider accounts, contracts, sandbox credentials, live credentials, sender
   identities, WhatsApp templates, Paymob integration IDs, SES production access,
   and OpenAI API access.
2. AWS cost estimate and explicit authorization before creating any paid resource.
3. Qualified Egyptian legal/accounting review of financial retention, tax,
   minors' data, and communication consent before production retention jobs.
4. Project Owner approval of the data dictionary before the first migration is
   applied.
5. Target-environment load-test evidence, restore exercises, security testing,
   and provider sandbox verification. No such evidence is claimed.

---

## Appendix A --- Decision record template

**PROPOSED — NOT APPROVED.** This template is a recording aid, not a decision.

| Field | Entry |
|---|---|
| Decision ID | |
| Source location(s) | |
| Existing approved requirement | |
| Decision | |
| Scope and exclusions | |
| Decision-maker | |
| Date and time zone | |
| Evidence / approval record | |
| ADR link | |
| Status | TBD / Approved / Rejected / Deferred |
| Follow-up | |
