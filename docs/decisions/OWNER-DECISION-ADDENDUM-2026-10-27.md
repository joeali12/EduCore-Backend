# Owner Decision Addendum --- 2026-10-27

**Status:** Recorded owner decision. This addendum records the Project Owner's
instructions dated 2026-10-27. It is not legal advice, does not invent a legal
name, and does not claim any earlier approval date.

**Approver:** Project Owner

**Approval date:** 2026-10-27

**Evidence:** Project Owner implementation instruction recorded in the EduCore
project session on 2026-10-27. No legal name is available in the repository.

**Scope:** Approval of the complete `EduCore_Backend_Architecture_v2_1_merged.md`
(v2.1), with Section 0.1 controlling wherever the document says it takes
precedence; acceptance of the 15 ADRs individually at the phase gates below; and
the clarifications recorded in this addendum.

**Source integrity:** The architecture source was not modified. Its SHA-256 is
`07024b761a30572fdb37b72516796fdbd3e65c1bb4dcb57f8d257479c0a517e8`.

---

## 1. Resolution of Q1-Q3

| Question | Recorded answer |
|---|---|
| **Q1 — Approval scope** | The complete v2.1 architecture document is approved in full. Section 0.1 (D1-D8) remains controlling wherever the document says it takes precedence. The approval is recorded as dated 2026-10-27 with the approver `Project Owner`. No earlier approval date is claimed. |
| **Q2 — ADR acceptance** | ADRs are accepted individually before the first phase that depends on each ADR. The gates are: before Phase 1, ADR-001, ADR-002, ADR-003, ADR-006, ADR-008, ADR-009, ADR-010, ADR-011, ADR-012, and ADR-015; before Phase 2, additionally ADR-004 and ADR-005; before Phase 5, ADR-007; before Phase 6, ADR-014; before Phase 7, ADR-013. |
| **Q3 — D5-D7 and later references** | D5 is stated at L37, D6 at L38, and D7 at L39. Under L29 and L197, L204-L206 and L1399 do not reopen D5-D7. They are conflicting or stale references to be handled consistently with Section 0.1. The architecture document itself is not edited to remove them. |

---

## 2. Approved product scope

The first release is a real production release used by real teachers. It is not a
mock-only pilot. The full required product scope is in scope; only very
large-scale expansion and premature infrastructure are deferred.

- Tenant provisioning is performed by the EduCore platform team, with atomic
  creation of the teacher-owner membership. There is no unrestricted self-service
  tenant signup.
- Supported tenant types are teacher-owned education centers and private
  teachers. Schools and parent login accounts remain out of MVP scope. Guardian
  contact details may be stored for student communication.
- Students, groups, enrollments, sessions, attendance, absences, exams, marks,
  analytics, monthly dues, payments, dashboards, reports, and exports are in
  scope.
- Exams may be authored through an AI-assisted workflow or the teacher's editor.
  AI-generated exams remain drafts until teacher review and approval.
- Exam printing uses a platform template. A teacher may select a group and
  generate one personalized paper per student, including the student's name and a
  unique QR token. The QR contains no readable personal data; it contains an
  opaque, unguessable token mapped server-side to the student and exam/print
  assignment. Cross-tenant lookup and token enumeration are prohibited.
- `.xlsx` import/export is supported for student and operational data, including
  payment report downloads. `.docx` import/export is supported where practical;
  the in-platform exam editor is the primary authoring experience. Exports are
  protected against spreadsheet formula injection.
- Secure video and file uploads use object storage, never PostgreSQL `BYTEA` or
  `JSONB`. Objects are private; access uses short-lived authorized URLs.
- Real payment processing, payment webhooks, reconciliation, email password
  reset, SMS, and WhatsApp Business API integration are in scope.
- Teacher subscription billing has a five-calendar-day grace period from the due
  date. The teacher retains full functionality during those five days. After the
  grace period, new paid operations are soft-suspended; login, read access,
  exports, financial records, payment, and reactivation remain available.
- EduCore subscription billing is separate from each teacher's student
  tuition/dues.

---

## 3. Roles and tenant isolation

| Principal | Approved scope |
|---|---|
| **Owner** | Full operational control inside their own tenant: students, groups, exams, attendance, finance, analytics, reports, files, and staff permissions. No platform-wide technical or infrastructure privileges. |
| **Secretary** | Only the permissions explicitly assigned by the owner. Defaults may include data entry, exam preparation/marking, and video uploads. Finance administration and user/role administration are not granted by default. |
| **Platform operator** | Separate internal identity with narrowly scoped platform permissions and audited administrative actions. Not a tenant owner and not a tenant data superuser. |
| **Future parent** | Reserved for future compatibility; no parent login or parent account in the MVP. |

Tenant isolation is enforced end-to-end by application authorization, PostgreSQL
RLS, tenant-scoped foreign keys, tenant context on every tenant operation, and
cross-tenant tests required by the architecture. No general-purpose RLS bypass is
created.

Web authentication uses server-side BFF sessions. Session lookup is narrowly
scoped so it can read a session before tenant context exists. The session is
rotated when tenant context changes. CSRF protection is required for every
cookie-authenticated state-changing request. Active membership and
`permissionsVersion` are verified on each request.

---

## 4. Providers and low-cost launch

Provider interfaces remain in place so replacements do not require domain
rewrites. The initial Egypt launch defaults are:

| Capability | Approved provider/configuration |
|---|---|
| Payments | Paymob hosted checkout/API. Sandbox contract verification is required before production credentials are enabled. Signed webhooks, persisted attempts, provider event IDs, provider-status reconciliation, and no card-data storage. |
| SMS | SMS Misr API with separate test and live configuration. |
| WhatsApp | Meta WhatsApp Business Cloud API, with approved templates where required and stored recipient opt-in/communication preferences. |
| Email | Amazon SES for transactional password-reset and invitation messages. |
| Files/video | Amazon S3 private storage and CloudFront signed delivery URLs; direct, short-lived authorized uploads where appropriate. |
| AI exam generation | OpenAI API behind `IAiProvider`; model selection is configuration, not hard-coded. Only minimum curriculum/exam content is sent. Student names, phone numbers, guardian details, attendance, payment, and other student-identifying data are prohibited. A teacher must approve AI output before publishing or printing. |
| Hosting | AWS `me-central-1` (UAE), containers, managed PostgreSQL, object storage, and a managed container service. No Kubernetes. A cost estimate must precede any paid resource; this record creates no cloud resources. |

The initial architecture remains a modular monolith, one repository, managed
PostgreSQL, containers, and PostgreSQL-backed outbox/background jobs using
`FOR UPDATE SKIP LOCKED`. No Redis, Kafka, RabbitMQ, service mesh, or
microservices are added without measured need. The target load is not asserted
until measured on the target environment.

---

## 5. Data, finance, and business rules

- EGP only for MVP monetary records, with exact decimals and the D6 constraints.
- Partial payments and explicit allocations are supported. Overpayment is
  rejected. An allocation must not exceed the remaining invoice balance or the
  payment balance.
- `finance.payment_allocations` are the authoritative allocation records.
  `finance.invoices.paid_amount` is maintained transactionally from allocations,
  with reconciliation checks. Concurrent financial writes use row locks and a
  consistent lock order.
- Approved financial records are never deleted. Reversals, refunds, and
  corrections are immutable records linked to the original transaction.
- Online payments and teacher-recorded cash payments are distinguished by
  payment method/source. Invoice lines, payment attempts, provider
  reconciliation, receipts, expenses, reversals, idempotency, and audit records
  are stored in explicit relational tables.
- Payment creation and provider webhooks are idempotent. Provider events are
  deduplicated by provider and provider event ID. Outcome data is persisted so
  retries return a consistent result.
- Invoice statuses are explicit and validated. `Overdue` is derived from due date
  and outstanding balance, not set only by a background status update.
- Subscription billing is separate from student tuition. The five-calendar-day
  grace period is implemented as stated in section 2.
- The backend lead drafts the data dictionary; the Project Owner approves it
  before the first migration. Composite `(tenant_id, id)` uniqueness and
  tenant-scoped foreign keys are used for tenant-owned relationships. Cross-schema
  foreign keys are coordinated with the owning module.

### 5.1 Finance rule clarifications

| Rule | Recorded decision |
|---|---|
| Overpayment | Reject; no negative invoice balance and no unallocated overpayment credit in the first release. |
| Partial payment | Allowed. |
| Allocation | Explicit allocations only. An allocation may target one or more invoices, subject to the remaining balances. No automatic allocation order is assumed. |
| Invoice balance | `payment_allocations` are authoritative; `invoices.paid_amount` is a transactional cache and must equal the sum of non-reversed allocations. |
| Locking | Lock invoice rows in ascending `id` order, then payment rows in ascending `id` order, then write allocations. Use `READ COMMITTED` plus explicit `SELECT ... FOR UPDATE`; retry deadlocks up to three times with jitter. |
| Reversal/refund/correction | Separate immutable rows in `finance.reversals`, linked to the original payment/invoice, with type, amount, reason, actor, and timestamps. The original payment is not mutated or deleted. |
| Invoice status | `Draft`, `Issued`, `PartiallyPaid`, `Paid`, `Void`. `Overdue` is derived from `due_date` and outstanding balance. |
| Receipts | Persisted, numbered, immutable records linked to a payment; retrievable as a document representation. |
| Rounding | `MidpointRounding.AwayFromZero` at the invoice-line amount computation point; totals sum already-rounded line amounts. No implicit rounding during storage or summation. |
| Tax | Not included in the first release. Egyptian tax/accounting treatment remains subject to qualified local review. |
| Discounts/proration | Not included in the first release. If required later, a separate dated decision is required. |
| Payment methods | `Cash` and `Online`/provider are distinct. Cash is teacher-recorded; online is provider-created and reconciled. |
| Expenses | Tenant operational expense records with category, vendor, date, amount, currency, status, notes, and audit. |
| Idempotency | `Idempotency-Key` is required for payment creation. Provider webhooks use `(provider, provider_event_id)` as the deduplication key. Completed duplicates return the stored outcome; in-progress duplicates return `409`. The replay window is seven days. |

---

## 6. Retention and privacy

- Ordinary tenant educational/operational data (student profiles and contacts,
  groups, attendance, exams, marks, reports, uploaded videos, and files) is
  retained through one complete academic year plus two months after that
  academic year ends. Academic-year boundaries are configurable per tenant. The
  data is then deleted or anonymized by the approved retention workflow, except
  where an explicit legal hold applies.
- Financial/accounting records, invoices, receipts, payment attempts,
  reconciliation records, and required audit evidence use a distinct retention
  class. They are not automatically deleted at 14 months. The
  one-year-plus-two-month rule does not override a mandatory statutory retention
  period or a legal hold.
- Retention is implemented as configurable policies with dry-run/reporting,
  audit trail, legal hold, and derived-copy coverage. No destructive bulk
  deletion is run without a reviewed policy and a dry-run result.
- The Project Owner does not claim legal compliance. Egyptian accounting/tax
  retention duration and processing of minors' data require review by qualified
  local counsel/accounting advice before production retention jobs are enabled.
  Until that review is recorded, financial retention remains configurable and
  automatic deletion of financial records is blocked.
- Consent and communication preferences for student/guardian contact are
  recorded. Consent is not inferred from possession of a phone number.

---

## 7. Performance and operational targets

- D7 is binding: validate exactly 200 HTTP requests/second, 80% reads / 20%
  writes, for at least 30 minutes, using 50,000 students across multiple tenants
  of different sizes. Cover students, attendance, invoices, payments,
  dashboards, and background-job paths.
- Apply p95 < 300 ms to ordinary API endpoints, excluding external-service and
  heavy-job paths, with a technical error rate below 1%.
- p99 < 800 ms is an additional release gate for the same ordinary API endpoint
  population. External provider latency and AI/video processing metrics remain
  separate from ordinary API latency.
- Load-test authentication uses cookie/BFF sessions and CSRF. The old
  bearer-token example is not the acceptance model.
- The source's initial test sizing is the starting benchmark setup, not a
  production guarantee. Record environment, data distribution, request mix,
  endpoint population, p95/p99, error rate, and resource use.
- Initial operational objectives: 99.5% monthly availability, RPO <= 15 minutes,
  RTO <= 4 hours, and 35-day backup retention, with periodic restore exercises.
  These are internal initial objectives, not customer-facing contractual
  guarantees, until validated against cost and provider capabilities.
- Restore into an isolated environment first, record the authorizer and evidence,
  prevent external side effects from replaying, reconcile payment state, and only
  then resume jobs/outbox delivery.

### 7.1 Load-test definition used for implementation

These are engineering test parameters, not product promises:

- Exactly 200 RPS sustained average for 30 minutes, with a 5-minute ramp and a
  5-minute cool-down.
- 80% reads / 20% writes.
- Five synthetic tenants: 30,000, 10,000, 5,000, 2,500, and 2,500 students.
- Initial environment: two API instances at 2 vCPU / 4 GB each and a PostgreSQL
  test database at 4 vCPU / 16 GB, in a documented staging environment. This is
  the D7 starting point, not a production guarantee.
- Ordinary API population: student list/get/create/update, attendance record,
  invoice list/create, payment record, dashboard read, and background-job
  enqueue/status. Exclude external-provider calls, AI generation, video
  processing, and large report/export generation from the p95/p99 population.
- Cookie session validation and CSRF are included. Login is a separate setup step,
  not part of the steady-state measured requests.
- Payloads are bounded to the API's documented limits; the test records actual
  sizes.
- Technical errors are 5xx responses, timeouts, transport failures, and unhandled
  exceptions. Expected 4xx business validation errors are excluded. A 429 counts
  as technical unless the test intentionally exceeds a quota.
- The Project Owner may re-scope the target only through a dated decision record
  with evidence. No load-test evidence exists yet.

---

## 8. ADR acceptance and phase gates

| Phase gate | ADRs accepted |
|---|---|
| Before Phase 1 | ADR-001, ADR-002, ADR-003, ADR-006, ADR-008, ADR-009, ADR-010, ADR-011, ADR-012, ADR-015 |
| Before Phase 2 | ADR-004, ADR-005 |
| Before Phase 5 | ADR-007 |
| Before Phase 6 | ADR-014 |
| Before Phase 7 | ADR-013 |

Each ADR records the existing architecture text, the owner-approved
clarifications, implementation details, and remaining TBD separately. Residual
TBDs do not reopen the accepted decision unless they are expressly identified as
blocking. The following remain genuine external or gating dependencies:

- **Data dictionary approval:** the backend lead drafts it; the Project Owner
  approves it before the first migration is applied.
- **Provider credentials/accounts:** Paymob, SMS Misr, Meta WhatsApp, AWS
  SES/S3/CloudFront, and OpenAI credentials or sandbox accounts are not present
  in the repository.
- **Procurement:** the AWS cost estimate must be produced and explicitly
  authorized before any paid resource is created.
- **Legal:** Egyptian accounting/tax retention and minors' data processing
  require qualified local review before production retention jobs are enabled.
- **Performance evidence:** no target-environment load test has been run.

---

## 9. Q1-Q28 decision map

`Answered` means the owner record supplies the decision. `TBD` is used only for
the external/gating dependencies listed in section 8.

| Q | Status | Recorded answer | Decision IDs / ADRs |
|---|---|---|---|
| Q1 | Answered | Complete v2.1 approved; Section 0.1 controls; Project Owner; 2026-10-27. | AS-01; all ADRs |
| Q2 | Answered | Individual ADR acceptance at the phase gates in section 8. | AS-02; all ADRs |
| Q3 | Answered | D5-D7 are stated in Section 0.1; L204-L206 and L1399 do not reopen them. | AS-03; ADR-015 |
| Q4 | Answered | Real production release; real Paymob, SES, SMS Misr, Meta WhatsApp, S3/CloudFront, and OpenAI adapters. | PB-01 to PB-05; ADR-007/011/013 |
| Q5 | Answered | SES password reset/invitations; SMS and WhatsApp integrations are real. MFA is not required for the first release. Email/phone verification is not a login gate. | PB-02/03, SO-06; ADR-005/011 |
| Q6 | Answered | Real S3 private storage with CloudFront signed delivery; direct short-lived uploads. | PB-04; ADR-011 |
| Q7 | Answered | AI exam generation is in scope with OpenAI behind `IAiProvider`; no student-identifying data; teacher approval before use. | PB-05; ADR-013 |
| Q8 | Answered | Paymob signed webhooks, provider event IDs, idempotency, attempts, reconciliation, and sandbox verification. | PB-06, IT-12, FR-11; ADR-004/007/011 |
| Q9 | Answered | Platform-team tenant provisioning with atomic owner membership; private teacher or center; no self-service; no parents/schools. | IT-01/02; ADR-004/005 |
| Q10 | Answered | Narrow pre-tenant session lookup by hashed cookie; global `identity.users`/`identity.sessions`; bootstrap membership policy by user id; tenant set only after active membership verification. | IT-03, IT-08; ADR-004/005 |
| Q11 | Answered | Verify active membership, rotate session identifier, update active tenant and `permissionsVersion`; reject when no active membership. | IT-04, SO-02; ADR-005 |
| Q12 | Answered | Every tenant-scoped command runs in an explicit transaction with transaction-local `app.current_tenant_id`; missing context fails closed. | IT-05; ADR-004 |
| Q13 | Answered | Global identity tables are exempt; memberships use a user/tenant bootstrap policy; tenants use `id`; platform tables use tenant policy or the separate `educore_platform` role; workers, reports, exports, and MVs set tenant context per operation; no general `BYPASSRLS`. | IT-06/07/08/11; ADR-004/009 |
| Q14 | Answered | Owner, Secretary, and Platform Operator matrix in section 3; platform operators are separate audited identities; future parent role reserved. | IT-09/10, SO-01; ADR-005 |
| Q15 | Answered | Backend lead drafts the data dictionary; Project Owner approval is required before the first migration. The draft is a gating deliverable; approval date is TBD. | DD-01 to DD-17; ADR-006 |
| Q16 | Answered | Tables: `finance.reversals`, `finance.payment_attempts`, `finance.reconciliation_records`, `finance.invoice_lines`, `finance.receipts`, `platform.file_objects`, `identity.password_reset_tokens`, `identity.invitations`, `identity.email_verification_tokens`, `platform.legal_holds`, `platform.retention_policies`, `platform.retention_runs`. | DD-14/15; ADR-005/007/011/012 |
| Q17 | Answered | Tenant-owned tables carry `UNIQUE (tenant_id, id)` when used as composite-FK targets. Cross-schema FKs are permitted to `tenancy.tenants` and from finance to academic student/group records, coordinated by the owning module; migration order is tenancy, identity, academic, attendance, finance, subscriptions, learning, notifications, platform. | DD-16; ADR-003/006 |
| Q18 | Answered | Rules in section 5.1: partial payments, explicit allocations, reject overpayment, immutable reversals, EGP, derived overdue, receipts, expenses, no tax/discount/proration in first release. | FR-01 to FR-09, FR-13; ADR-007 |
| Q19 | Answered | Allocations authoritative; `paid_amount` transactional cache; `READ COMMITTED` plus row locks; invoice-id then payment-id lock order; three deadlock retries. | FR-03/10; ADR-002/007 |
| Q20 | Answered | `Idempotency-Key` for payment creation; provider event dedupe by `(provider, provider_event_id)`; stored outcome; 409 for in-progress duplicates; seven-day replay; pre-tenant resolution through a narrow verified webhook path. | FR-12, IT-12; ADR-007/009 |
| Q21 | Answered | Exactly 200 RPS sustained average for at least 30 minutes; 200+ is not the gate. | PF-01/02/04; ADR-015 |
| Q22 | Answered | p99 < 800 ms is a release gate for the same ordinary endpoint population; re-scope only by dated Project Owner decision with evidence. | PF-06/14; ADR-015 |
| Q23 | Answered | Technical errors are 5xx, timeouts, transport failures, and unhandled exceptions; expected 4xx business errors are excluded; 429 counts unless intentionally exceeding quota. | PF-07; ADR-015 |
| Q24 | Answered | Mix, dataset, environment, endpoint population, cookie/CSRF auth, and load parameters in section 7.1; record p95/p99 and resource use. | PF-03/05/08 to PF-13; ADR-015 |
| Q25 | Answered | 60-minute idle / 12-hour absolute sessions; CSRF on every cookie-authenticated state-changing request; PBKDF2 `PasswordHasher`; minimum 12-character passwords; no MFA in first release; login/reset/invitation rate limits; 30-day expired/revoked session cleanup. | SO-02 to SO-08; ADR-005 |
| Q26 | Answered | Academic year + 2 months for ordinary data; distinct financial class with no automatic financial deletion pending legal review; 24-month audit default; 30-day sessions; 7-day idempotency; 30-day AI raw payloads; 35-day backups; legal holds and derived-copy coverage; dry-run required. | SO-09 to SO-11, SO-16; ADR-004/012 |
| Q27 | Answered | 99.5% monthly availability objective, RPO <= 15 minutes, RTO <= 4 hours, 35-day backups, isolated restore with authorizer/evidence, payment reconciliation before resuming; AWS `me-central-1`, ECS Fargate, RDS PostgreSQL 17 Multi-AZ, S3, CloudFront, SES, Secrets Manager, CloudWatch/OpenTelemetry; GitHub Actions CI. Cost estimate required before paid resources. | SO-12 to SO-15, SO-17/18; ADR-010/011/012 |
| Q28 | Answered | First release includes Phases 1-7 and Phase 8 production readiness; Phase 9 scale work is deferred. AI, subscriptions, reporting, and exports are included. External data-warehouse integration is deferred; outbox and access-controlled exports are included. | PH-01 to PH-07; all ADRs |

---

## 10. Conflicts recorded without rewriting the architecture

| Source statement | Owner clarification | Handling |
|---|---|---|
| D3/L35: "No real provider in the MVP ... mock adapters only." | The first release is a real production release; Paymob, SES, SMS Misr, WhatsApp Cloud, S3/CloudFront, and OpenAI adapters are required. | Recorded here as an owner-approved clarification. The architecture text is preserved. ADR-007 and ADR-011 record that D3's mock-only sentence is superseded for the first release, while its payment-safety requirements remain binding. |
| L204-L206 and L1399 still list D5-D7 matters as open. | D5-D7 are final under Section 0.1 and L29. | Treated as conflicting/stale references. The architecture document is not edited. |
| L921-L963 example uses a bearer token. | Load tests use cookie/BFF sessions and CSRF. | ADR-015 records the example as illustrative and non-acceptance. |
| L392-L393 example timestamp default shifts `TIMESTAMPTZ`. | Use `DEFAULT NOW()`/`CURRENT_TIMESTAMP` for `TIMESTAMPTZ`, with UTC session policy. | ADR-006 records the technical correction; the architecture example is preserved. |
| 0.2 financial retention defaults could imply early deletion. | Financial records use a distinct retention class and are not auto-deleted pending legal review. | ADR-012 and the data dictionary record the retention class. |
| L74 production gate requires real adapters; D3 says mock-only. | Real adapters are required for launch; sandbox verification precedes live credentials. | ADR-011 records the resolution. |

---

## 11. Implementation authority and boundaries

- This addendum authorizes code and documentation changes in the existing
  repository only.
- It does not authorize deployment, creating paid AWS resources, registering
  provider accounts, sending live messages, charging cards, or using production
  credentials.
- The architecture source document remains unchanged.
- No test project is added and no test is run in this implementation task unless
  the Project Owner explicitly requests it.
- Provider accounts/credentials and the AWS cost authorization remain external
  prerequisites. The code must fail safely when they are absent and must not
  pretend a live transaction or message succeeded.
