# ADR-007 - Financial scope and ACID consistency

- **Status:** Accepted for implementation (owner-approved 2026-10-27; production prerequisites in section 9.4)
- **Date:** 2026-10-27
- **Decision owner:** Project Owner (legal name not recorded in the repository)
- **Source authority:** Binding D3 and D6; baseline section 10; sections 5, 11
- **Traceability:** lines 35, 38, 354-357, 774-813, 1235-1246, 1319-1342

## 1. Context

EduCore records what students owe, what they pay, how payments are allocated to
invoices, and tenant expenses. The source explicitly chooses **operational
finance**, not a full accounting system, and requires PostgreSQL ACID
transactions, exact decimals, EGP-only currency, idempotency, auditability, and
immutable reversals. The detailed business rules are not yet approved.

## 2. Decision

### Binding input (D6)

- **Scope:** operational finance, not a full accounting system (line 38).
- **Tables:** `finance.invoices`, `finance.payments`,
  `finance.payment_allocations`, `finance.expenses` (line 38).
- **Currency:** EGP only for the MVP; single currency per system; no
  mixed-currency logic; `CHECK (currency = 'EGP')` that a future migration can
  relax; `NUMERIC(18,2)` and an explicit `currency CHAR(3)` on every monetary
  record (line 38).
- **Correctness:** PostgreSQL transactions for related writes; database
  constraints for amounts and relationships; idempotency for payment recording;
  audit trail for sensitive operations; **no direct deletion** of approved
  financial records (documented reversal/cancellation instead); optimistic
  concurrency where needed; **no double-entry ledger** in the MVP (line 38).

### Binding input (D3, payment provider)

- No real payment provider in the MVP: define `IPaymentProvider` and implement a
  mock adapter only (line 35).
- Payment requirements: idempotency, webhook signature verification, **persisted
  payment-attempt and reconciliation records**, no storage of sensitive card
  data, mock adapter in tests, provider sandbox before launch (line 35).

### Baseline (pending ADR approval)

- **Concepts** (lines 778-785): invoice/due, payment, payment allocation,
  refund/reversal/correction as a separately recorded immutable event, expense,
  and receipt as a representation of a payment (not a substitute for the payment
  record).
- **Exact money:** `decimal` in C# mapped to `NUMERIC(18,2)`; no
  `float`/`double` (line 789).
- **Database checks** (lines 790-792):
  - invoices: `CHECK (total_amount > 0 AND paid_amount >= 0 AND paid_amount <= total_amount)`;
  - payments and allocations: `CHECK (amount > 0)`.
- **Rounding:** `MidpointRounding.AwayFromZero`, applied only at explicitly
  defined computation points (for example percentage discount or proration),
  never implicitly during storage or summation; totals are sums of
  already-rounded line amounts (line 793).
- **Tenant-safe relationships:** payments, invoices, and allocations must share
  the same `tenant_id`, enforced by composite foreign keys such as
  `FOREIGN KEY (tenant_id, invoice_id) REFERENCES finance.invoices (tenant_id, id)`
  (line 794).
- **Idempotency:** `platform.idempotency_records` for payment creation and
  external payment webhooks (line 795).
- **Business rules to define:** overpayment, partial payment, allocation order,
  refund, cancellation, and correction behaviour (line 796).
- **Immutability:** do not silently mutate or delete a historical payment; use
  append-only reversal records (line 797).
- **Audit:** traceable history in `platform.audit_logs` (line 798).
- **Concurrency:** `xmin` as an EF Core concurrency token on invoices and
  payments, or explicit `SELECT ... FOR UPDATE` row locking, so simultaneous
  allocations cannot corrupt balances (line 799).
- **Reconciliation:** reconcile external payment provider status with internal
  state (line 800).
- **Reporting:** dashboard totals in `reporting` must be exactly recomputable
  from `finance` source records (line 801).
- **Transaction boundary** (lines 807-812): one PostgreSQL transaction inserts
  the payment, allocations, invoice balance updates, audit record, and
  `PaymentRecorded` outbox event; commit atomically; never hold the transaction
  open while calling an external provider.
- **Expenses:** `finance.expenses` exists for center operational expenses
  (line 357); detailed rules are not provided.

### Proposed recommendation (NOT approved)

None. The finance business rules are deliberately unresolved in the source and
must not be invented. The open items below are blockers.

## 3. Consequences

- Operational finance is simpler than a double-entry ledger but cannot answer
  accounting-grade questions the product has not defined.
- EGP-only removes currency conversion complexity for the MVP; a future
  multi-currency migration will be significant.
- Append-only reversals preserve history but require additional tables and
  reporting logic that the current schema map does not show.
- Idempotency and row locking are mandatory for retries and concurrent
  allocations; without them, payments can be double-recorded or invoices
  over-allocated.
- Every financial mutation must write an audit record and, where applicable, an
  outbox event in the same transaction.
- Reconciliation with a real provider cannot be implemented until a provider and
  its webhook contract are selected; the mock only proves the mechanics.

## 4. Alternatives considered

- **Double-entry ledger / full accounting:** explicitly excluded from the MVP
  (D6, line 38).
- **Multiple currencies / mixed-currency logic:** explicitly excluded (D6,
  line 38).
- **Mutable/deletable payment history:** explicitly prohibited (D6; line 797).
- **Real payment provider in the MVP:** explicitly excluded (D3, line 35).

**TBD:** record any additional alternatives that were actually considered before
acceptance.

## 5. Open decisions / TBD (blocking)

| ID | Open item | Exact clarification needed |
|---|---|---|
| 007-A | Finance rulebook | Define overpayment, partial payment, allocation order, refund, cancellation, correction, discount, proration, and receipt behaviour (lines 793-797; Section 21 item 1 at line 1396). |
| 007-B | Reversal/refund storage | The source requires immutable reversal records and a reversal endpoint (lines 551, 783, 797, 1240), but the table map has no reversal/refund table. Approve the table(s), link to the original payment/invoice, amount/direction, reason, actor, and audit fields. Line 792 also requires `CHECK (amount > 0)` on payments and allocations, which conflicts with representing a reversal as a negative row; decide separate reversal table vs signed amount and how immutability is enforced. |
| 007-C | Payment attempts | Binding D3 requires persisted payment-attempt records (line 35), but no such table exists in the schema map. Approve the table and its relationship to payments, idempotency, and provider status. |
| 007-D | Reconciliation records | Binding D3 requires persisted reconciliation records (line 35), but no such table or job is defined. Approve the record shape, reconciliation schedule, mismatch handling, and operator workflow. |
| 007-E | Invoice/payment statuses | The partial index references `Issued`, `PartiallyPaid`, `Overdue` (line 411), but no enum or transition rules exist. Define statuses, transitions, and whether `Overdue` is stored or derived. |
| 007-F | Allocation invariants | The source checks `amount > 0` per allocation but does not define `SUM(allocations) <= payment.amount`, `allocation <= invoice remaining`, or how `paid_amount` stays consistent with allocations. Approve the invariants and enforcement mechanism (constraint, trigger, or locked application transaction). |
| 007-G | Overpayment | The invoice check forbids `paid_amount > total_amount` (line 791), but overpayment behaviour is undefined (line 796). If overpayment is allowed, the constraint conflicts; if not, define rejection/credit handling. |
| 007-H | Transaction isolation | Which isolation level and locking order apply to invoice/payment/allocation transactions? The source requires ACID and row locks but does not state an isolation level or deadlock-retry policy. |
| 007-I | Rounding points | Which computations round, at what scale, and in what order? Line 793 gives examples, not an exhaustive rule. |
| 007-J | Invoice line items | Line 793 refers to "already-rounded line amounts", but the schema map has no invoice-line table. Confirm whether invoices have line items; if yes, approve the table and totals rules. |
| 007-K | Tax | The source does not mention tax/VAT. Confirm whether tax is in scope for the MVP; if yes, approve the calculation, rounding, and reporting rules. Do not assume. |
| 007-L | Payment methods/provider | Which payment methods are recorded manually in the MVP, and which require the mock provider? How are cash, card, transfer, and external references represented? |
| 007-M | Receipts | Is a receipt a generated document, a stored record, or both? What numbering, immutability, and retrieval rules apply? |
| 007-N | Expenses | Define expense categories, dates, vendors, currency, status, approval, and audit rules; the schema map only names the table. |
| 007-O | Idempotency semantics | Define the idempotency record fields, concurrent duplicate behaviour, replay window, and whether the business write and record commit in one transaction. |
| 007-P | Audit failure | Must an audit write failure roll back the financial transaction? For finance, line 810 implies yes; confirm for all financial mutations. |
| 007-Q | Financial retention/legal hold | D8 says no automatic deletion, but legal-hold and retention-class fields are not defined. See ADR-012. |
| 007-R | Subscription billing | Is EduCore subscription billing part of `finance`, `subscriptions`, or a separate provider flow? D6 describes tenant operational finance; the relationship is undefined. |
| 007-S | Currency coverage | Confirm `currency` on every monetary table, including allocations and expenses, and whether subscription billing is also EGP-only. |
| 007-T | `paid_amount` source of truth | Is `invoices.paid_amount` authoritative, or a cached projection of allocations? Define repair/reconciliation rules if they diverge. |
| 007-U | Provider reconciliation after restore | Section 15 requires reconciling external payment records after PITR (line 1115); define the procedure. See ADR-012. |
| 007-V | Webhook tenant resolution | External payment webhooks require idempotency (line 795), but the idempotency key is tenant-scoped (lines 361, 413) and no tenant context exists until the provider event is verified and mapped. Define signature verification, tenant lookup, idempotency key/scope, and the endpoint. See report P1-17 and ADR-004 004-Q. |

## 6. Security and operational impact

- Financial corruption is a business-critical risk; all invariants must be
  tested under retry, concurrency, and simulated provider failure (line 1246).
- No sensitive card data may be stored (D3); the mock adapter must not create a
  false sense of PCI compliance.
- Payment webhooks must verify signatures, be idempotent, and resist replay
  (lines 35, 995).
- Audit records and financial records are sensitive; access must be
  least-privilege and retained per policy.
- External provider calls must occur outside the database transaction
  (line 812).
- Dashboard totals must be exactly recomputable from source records; a reporting
  error must not become the source of truth.

## 7. Review trigger

Revisit this ADR if:

- The finance rulebook is approved or changed.
- A real payment provider is selected.
- Overpayment/refund/discount/tax requirements change.
- A double-entry ledger is proposed.
- Reconciliation or PITR reveals duplicate/missing payments.
- Multi-currency is proposed.

## 8. Traceability

- Binding D3/D6: lines 35, 38.
- Finance tables/concepts: lines 354-357, 778-785.
- Financial invariants: lines 787-801.
- ACID/outbox transaction: lines 803-813.
- Finance phase deliverables: lines 1235-1246.
- Open question: line 1396.
- ADR requirement: lines 1319-1342.
## 9. Owner acceptance record — 2026-10-27

**Status:** Accepted for implementation by the Project Owner on 2026-10-27.
**Approval record:** `OWNER-DECISION-ADDENDUM-2026-10-27.md` section 5.
Sections 1-8 above are preserved.

### 9.1 Existing architecture text

D6 requires operational finance in EGP, exact decimals, ACID transactions,
idempotent payment/webhook handling, persisted payment attempts and
reconciliation, no card-data storage, no direct deletion of approved financial
records, and immutable reversal/cancellation records. D3 requires real-provider
safety behavior; the mock-only sentence is superseded by the owner clarification.
Section 2 above is unchanged.

### 9.2 Owner-approved clarifications

- Partial payments and explicit allocations are supported; overpayment is
  rejected.
- `payment_allocations` are authoritative; `invoices.paid_amount` is a
  transactional cache.
- Reversals, refunds, and corrections are immutable linked records; originals are
  never mutated or deleted.
- Tax, discounts, and proration are out of the first release.
- Subscription billing is separate from student tuition.
- The five-calendar-day subscription grace period is approved.

### 9.3 Implementation details

| Open item | Disposition |
|---|---|
| 007-A | Rules recorded: partial allowed, explicit allocations, reject overpayment, no auto allocation order; reversals/refunds/corrections immutable; tax/discount/proration out. |
| 007-B | `finance.reversals` stores type, amount, reason, actor, original links, and timestamps; positive amounts and a direction/type field avoid negative-amount conflicts. |
| 007-C | `finance.payment_attempts` stores provider, provider order/event IDs, amount, status, redacted payloads, and timestamps. |
| 007-D | `finance.reconciliation_records` stores provider event, matched payment/attempt, status, details, resolver, and resolution time. |
| 007-E | Invoice statuses are `Draft`, `Issued`, `PartiallyPaid`, `Paid`, `Void`; `Overdue` is derived. |
| 007-F | Allocation invariants are enforced in a serializable application transaction with invoice-then-payment row locks; `paid_amount` is recomputed from non-reversed allocations. |
| 007-G | Overpayment is rejected; no unallocated credit balance is created. |
| 007-H | `READ COMMITTED` plus `SELECT ... FOR UPDATE`; invoice rows by ascending id, then payment rows; three deadlock retries with jitter. |
| 007-I | Line amounts are rounded with `MidpointRounding.AwayFromZero` to two decimals; totals sum rounded line amounts; storage does not re-round. |
| 007-J | `finance.invoice_lines` is added with description, quantity, unit amount, line amount, and order. |
| 007-K | Tax is excluded from the first release pending qualified local review. |
| 007-L | Payment methods distinguish teacher-recorded cash from provider online payments; provider references are stored. |
| 007-M | `finance.receipts` stores a numbered, immutable snapshot linked to a payment. |
| 007-N | Expenses store category, vendor, date, amount, EGP, status, notes, actor, and audit. |
| 007-O | `Idempotency-Key` is required for payment creation; stored outcome for seven days; 409 for in-progress duplicates; business write and record share one transaction. |
| 007-P | Finance audit rows are written in the same transaction; an audit failure rolls back the financial mutation. |
| 007-Q | Financial records use a separate retention class and are blocked from automatic deletion pending legal review; legal holds are explicit records. |
| 007-R | Subscription billing lives in the `subscriptions` schema and is separate from tenant tuition finance. |
| 007-S | All MVP monetary tables store `EGP`; subscription billing is EGP-only. |
| 007-T | Allocations are authoritative; `paid_amount` is a cache; reconciliation can repair drift and reports mismatches. |
| 007-U | After PITR, outbox/jobs are paused and payment provider state is reconciled before resuming. |
| 007-V | Paymob signature is verified, the tenant is resolved through a narrow platform lookup, then tenant context, idempotency, and finance writes occur. |

### 9.4 Remaining TBD / external prerequisites

- Paymob merchant account, integration IDs, HMAC secret, and sandbox
  verification are not present.
- Financial/accounting retention duration requires qualified local review.
- No live charge, webhook, reconciliation run, or PITR reconciliation exercise has
  occurred. Financial correctness tests are not run.
- Reconciliation schedule and operator workflow require production-ops approval.

### 9.5 Acceptance effect

Accepted for implementation. It is not a certification of financial correctness
or provider readiness.
