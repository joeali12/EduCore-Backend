# ADR-009 - Asynchronous jobs, outbox, and SKIP LOCKED

- **Status:** Accepted for implementation (owner-approved 2026-10-27; production prerequisites in section 9.4)
- **Date:** 2026-10-27
- **Decision owner:** Project Owner (legal name not recorded in the repository)
- **Source authority:** Baseline sections 9.2, 9.3, 11.5; section 19 requires this ADR
- **Traceability:** lines 649-706, 708-755, 876-903, 1319-1342

## 1. Context

EduCore must move long-running work (AI jobs, exports, reports, notifications,
outbox publishing, retention) out of HTTP request handlers without adding a
message broker on day one. The source uses PostgreSQL tables with
`FOR UPDATE SKIP LOCKED` claiming, leases, retries, and a transactional outbox.

## 2. Decision

### Baseline (pending ADR approval)

- **Async API pattern:** return `202 Accepted` with a job identifier; the client
  polls or receives a notification (lines 163, 553-554, 879).
- **Storage:** `platform.background_jobs` for jobs and
  `platform.outbox_events` for durable events (lines 362-363, 880).
- **Claiming:** use `SELECT ... FOR UPDATE SKIP LOCKED` inside a short
  transaction to claim a bounded batch (lines 881-897).
- **Lease and recovery:** set `locked_by`, `started_at`, `lease_expires_at`,
  and increment `attempt_count`; re-queue rows whose lease expired (lines
  892-898).
- **External calls:** claim and lease in a short transaction, commit, then call
  external providers outside the row-locking transaction (line 899).
- **Delivery semantics:** at-least-once; consumers/handlers must be idempotent;
  exactly-once side effects across external systems are not promised (line 900).
- **Retries:** transient failures use exponential backoff and jitter
  (`attempt_count`, `next_retry_at`) (line 901).
- **Dead letter / replay:** permanently failed jobs move to `Failed` or a
  dead-letter state with an operator replay endpoint (line 902).
- **Transactional outbox:** events are written in the same ACID transaction as
  the business change (lines 810, 1242).
- **AI jobs:** create the job and enqueue it in the same transaction; the worker
  claims it, calls the adapter with minimum context, validates output against a
  JSON schema, persists status/cost metadata, and marks the job terminal (lines
  668-682).
- **Suggested AI job states:** `Queued`, `Running`, `Succeeded`, `Failed`,
  `Cancelled` (only if cancellation is supported); transitions must be defined
  (line 684).
- **No broker by default:** RabbitMQ/Kafka are conditional and require measured
  throughput, fan-out, retention, or operational need (lines 188-189, 211, 898).

### Proposed recommendation (NOT approved)

None. The source selects the mechanism. The open items below must be resolved
before implementation of the affected jobs.

## 3. Consequences

- The MVP avoids a broker and keeps job/event state inside the same ACID
  database.
- PostgreSQL becomes part of the queue's availability and performance path;
  queue depth, oldest-job age, and lock contention must be monitored (line 1021).
- At-least-once delivery requires every handler and consumer to be idempotent.
- `SKIP LOCKED` prevents simultaneous duplicate claims but does not provide
  exactly-once execution or crash-free leases; lease expiry and retry logic are
  mandatory (line 898).
- Dead-letter/replay requires an authorized operator path and audit trail.
- Outbox growth and job-row growth require retention/cleanup policies that the
  source does not define.

## 4. Alternatives considered

- **RabbitMQ or a managed queue:** deferred until justified (lines 188-189,
  211, 898).
- **Kafka or a large event platform:** explicitly not a default (lines 110,
  211).
- **Exactly-once delivery:** explicitly not promised (line 900).
- **Synchronous AI calls:** allowed only for short, bounded operations with
  strict timeouts and limits (line 163).

**TBD:** record any additional alternatives that were actually considered before
acceptance.

## 5. Open decisions / TBD

| ID | Open item | Exact clarification needed |
|---|---|---|
| 009-A | MVP event publication scope | Are outbox events published to any consumer in the MVP, or only persisted? Line 724 says "when required"; Section 21 item 8 leaves analytics freshness open. |
| 009-B | Table schemas | Approve columns, types, constraints, indexes, and status enums for `platform.background_jobs` and `platform.outbox_events`, beyond the illustrative SQL at lines 883-896. |
| 009-C | Global/platform jobs | `platform.background_jobs` is "usually tenant scoped" (line 363), but retention and outbox publishing may be platform-wide. Approve nullable/partitioned tenant scope or a separate platform job path. |
| 009-D | Job retention/cleanup | How long are completed/failed jobs and processed outbox rows retained, and what deletes them? No value is defined. |
| 009-E | Replay endpoint contract | What is the endpoint, who may call it, what authorization/audit applies, and what are the replay idempotency guarantees? |
| 009-F | Dead-letter storage | Is `Failed` a status on the same table or a separate dead-letter table? What is the poison-message policy? |
| 009-G | Lease/retry values | Initial lease duration, batch size, max attempts, backoff base, and jitter policy are not defined. |
| 009-H | Ordering | Are events/jobs ordered per tenant/entity? The source does not promise ordering. |
| 009-I | PITR duplicate handling | Section 15 requires handling outbox/jobs after PITR to avoid duplicate external effects (line 1116); no mechanism is defined. |
| 009-J | Cancellation | Is user/job cancellation supported in the MVP? The AI states are "suggested" and cancellation is conditional (line 684). |
| 009-K | AI job transitions | Approve the exact state machine and which transitions are allowed. |
| 009-L | RLS for workers | Background jobs must configure `ITenantContext` and RLS before executing (line 481). Confirm how platform/global jobs satisfy this without bypassing isolation. |
| 009-M | Observability | Queue depth, oldest-job age, retry count, and failed count are required (line 1021); thresholds and alerting are TBD. |
| 009-N | Outbox publisher | Which process publishes events, how does it record publication, and how are duplicate publishes handled? |
| 009-O | Idempotency keys | For jobs with external paid calls, which idempotency key is used, and where is it stored? |
| 009-P | Claim/reclaim query semantics | The illustrative claim query filters only `status = 'Queued' AND scheduled_at <= NOW()` (line 886). It does not check `next_retry_at`, so failed jobs are immediately reclaimable, and it does not reclaim `Running` rows with an expired lease (line 898). Approve the exact claim/reclaim SQL and state machine, including expired-lease recovery and max attempts. See report P2-30. |

## 6. Security and operational impact

- Jobs can execute with elevated data access; every job must carry an explicit
  tenant scope and set RLS context before touching tenant data (line 481).
- The operator replay endpoint is a privileged operation and must be audited.
- External calls must not hold database locks (line 899).
- Queue backlog can become a denial-of-service vector; rate limits and
  per-tenant quotas apply (line 858).
- Outbox events may contain PII; payload minimisation and retention are
  required.
- Failed jobs must not leak secrets or PII into logs.

## 7. Review trigger

Revisit this ADR if:

- Queue volume, fan-out, retention, or latency exceeds PostgreSQL table targets
  (line 898).
- A broker is proposed.
- The data team requires event publication.
- PITR or replay produces duplicate external effects.
- AI job volume or cost requires separate worker scaling.

## 8. Traceability

- AI integration contract: lines 649-706.
- Data integration/outbox: lines 708-755.
- Background work/SKIP LOCKED: lines 876-903.
- Finance outbox transaction: lines 803-813.
- Tenant isolation for jobs: line 481.
- ADR requirement: lines 1319-1342.
## 9. Owner acceptance record — 2026-10-27

**Status:** Accepted for implementation by the Project Owner on 2026-10-27.
**Approval record:** `OWNER-DECISION-ADDENDUM-2026-10-27.md` sections 4 and 7.
Sections 1-8 above are preserved.

### 9.1 Existing architecture text

PostgreSQL-backed outbox and background jobs use `FOR UPDATE SKIP LOCKED`, lease
and retry fields, dead-letter handling, tenant-aware execution, and no external
broker in the MVP. External effects must be idempotent. PITR must not replay
duplicate side effects. Section 2 above is unchanged.

### 9.2 Owner-approved clarifications

- Outbox/jobs are the only asynchronous mechanism in the first release.
- Workers set tenant context per job and do not use a general RLS bypass.
- Real provider calls are made only through configured adapters; absent
  configuration fails safely.
- Payment reconciliation occurs before jobs/outbox resume after a restore.

### 9.3 Implementation details

| Open item | Disposition |
|---|---|
| 009-A | Outbox events are persisted and processed by in-process handlers; no external broker or analytics consumer is connected in the MVP. |
| 009-B | Tables and statuses are defined in the data dictionary with lease, retry, dead-letter, and payload fields. |
| 009-C | `platform.background_jobs` and `outbox_events` use nullable `tenant_id`; platform jobs use the platform role, tenant jobs use tenant context. |
| 009-D | Completed/failed jobs and published events are retained 30 days, then cleaned by a platform job. |
| 009-E | Replay is a platform-only audited endpoint; it resets a dead-letter job to queued with a new idempotency key. |
| 009-F | `DeadLettered` is a status on the same table; no separate DLQ table. |
| 009-G | Lease 5 minutes, batch 20, max 5 attempts, exponential backoff with jitter. |
| 009-H | No cross-job ordering guarantee; per-aggregate ordering is not promised. |
| 009-I | After PITR, a platform flag pauses publishers/workers; outbox/jobs are reconciled and payment state verified before resumption. |
| 009-J | Cancellation is supported only for queued AI jobs; running provider calls are not cancelled. |
| 009-K | AI job states: `Queued`, `Running`, `Completed`, `Failed`, `Approved`, `Rejected`. |
| 009-L | Worker claims under the platform role, then executes each tenant job inside a tenant transaction. |
| 009-M | Metrics include queue depth, oldest queued age, retries, failures, and dead letters; thresholds are configured, not asserted. |
| 009-N | Outbox publisher is the worker; publication is marked transactionally; duplicates are tolerated and handlers are idempotent. |
| 009-O | External paid calls use the job/idempotency key stored on the job/attempt. |
| 009-P | Claim query filters due `Queued`/`Failed` jobs by `next_attempt_at` and reclaims expired `Running` leases; max-attempt exhaustion moves to `DeadLettered`. |

### 9.4 Remaining TBD / external prerequisites

- No external event consumer or warehouse is connected.
- Job/outbox load, PITR replay, and dead-letter exercises are not run.
- Alert thresholds require operations ownership.

### 9.5 Acceptance effect

Accepted for implementation. The queue is not certified under load or restore
until evidence exists.
