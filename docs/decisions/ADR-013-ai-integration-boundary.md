# ADR-013 - AI integration boundary

- **Status:** Accepted for implementation (owner-approved 2026-10-27; production prerequisites in section 9.4)
- **Date:** 2026-10-27
- **Decision owner:** Project Owner (legal name not recorded in the repository)
- **Source authority:** Baseline sections 9.2, 17 Phase 7; D3 does not cover AI providers
- **Traceability:** lines 649-706, 1259-1270, 1402, 1319-1342

## 1. Context

EduCore will add AI-assisted workflows after the core MVP. The source requires AI
to sit behind the backend's authorization, tenancy, job, quota, audit, and secret
boundaries. AI must never receive unrestricted production database credentials or
bypass tenant authorization. The AI provider, schemas, quotas, and human-review
rules are not yet approved.

## 2. Decision

### Baseline (pending ADR approval)

**Ownership** (lines 653-666):

- **Backend owns:** user/tenant authorization and permission checks; AI job
  creation, state in `learning.ai_jobs`, cancellation policy, rate limits, usage
  quotas; selecting allowed input data and removing unnecessary personal data;
  provider secrets/configuration; timeouts, retries, concurrency limits, audit
  trail, cost tracking; persistence and authorization of generated results in
  validated JSONB.
- **AI team owns:** model/provider selection and evaluation; prompt/model
  versions and inference logic; input/output JSON schemas per capability; quality
  evaluation, safety tests, latency/cost benchmarks; clear indication of which
  outputs are generated and may require teacher review.

**Integration flow** (lines 668-682):

1. Backend API authorizes tenant/user and feature entitlement.
2. Validate request and quotas.
3. Create an AI job in `learning.ai_jobs` with a correlation ID.
4. Enqueue the job in `platform.background_jobs` in the same ACID transaction.
5. Worker claims the job with `FOR UPDATE SKIP LOCKED`.
6. AI adapter sends the minimum required context to the provider/model.
7. Validate model output against a JSON schema and policy.
8. Persist result and usage/cost metadata in `learning.ai_jobs` (JSONB).
9. Mark the job `Succeeded`/`Failed`.
10. Frontend polls status or receives a notification.

**Contract example** (lines 686-695): `jobId`, `type`, `status`, `createdAt`.
**Suggested states:** `Queued`, `Running`, `Succeeded`, `Failed`, `Cancelled`
(only if cancellation is supported); allowed transitions must be defined
(line 684).

**Safeguards** (lines 697-706):

- Never treat model output as trusted code or SQL.
- Validate structured output against a strict JSON schema before persisting to
  JSONB.
- Protect against prompt injection from uploaded or retrieved content.
- Do not expose secrets, internal prompts, or other tenants' data.
- Apply per-tenant rate/cost quotas.
- Log provider, model/version, duration, token/usage estimate, status, and
  correlation ID; avoid sensitive prompt logging by default.
- Set hard timeouts; retry only appropriate transient failures; avoid duplicate
  paid calls through job/idempotency controls.
- Human review is required where generated content has meaningful educational
  consequences.
- AI provider outages must not take down core student/attendance/finance
  endpoints.

**Async rule:** do not call an LLM synchronously for long-running generation;
create a job, return `202 Accepted`, process in a worker, and let the client poll
or be notified. Synchronous calls are acceptable only for short, bounded
operations with strict timeouts and limits (line 163).

**Data:** `learning.ai_jobs` stores metadata, status, cost, and JSONB
input/output; never secrets (line 359). Provisional retention: raw inputs/outputs
30 days, then job metadata only (line 59).

**Phase 7 deliverables** (lines 1259-1270): table/worker, provider adapter,
quotas/cost controls, JSON schema validation, privacy minimization and
prompt-injection defenses, retry/dead-letter, frontend status experience, AI
evaluation and latency/cost baseline.

### Proposed recommendation (NOT approved)

None. The AI provider, schemas, quotas, and review policy are not in the source.
This ADR does not select them.

## 3. Consequences

- Async jobs isolate AI latency and outages from core endpoints, but add job
  state, polling, and notification complexity.
- JSONB gives flexibility for model outputs but requires strict schema
  validation and versioning.
- Per-tenant quotas and cost tracking are mandatory; without them, one tenant can
  exhaust shared capacity or budget.
- Human review adds workflow and product scope that is not yet defined.
- The backend must store prompts/results carefully to avoid PII and cross-tenant
  leakage.

## 4. Alternatives considered

- **Synchronous LLM calls:** allowed only for short, bounded operations with
  strict timeouts and limits (line 163).
- **AI direct database access:** explicitly prohibited; AI must not receive
  unrestricted production credentials (lines 651, 115).
- **Treating model output as code/SQL:** explicitly prohibited (line 698).
- **Unbounded prompt logging:** explicitly discouraged (line 703).

**TBD:** the source does not select an AI provider or record alternatives.

## 5. Open decisions / TBD (blocking)

| ID | Open item | Exact clarification needed |
|---|---|---|
| 013-A | AI provider | Which provider/model(s) are approved, who approves them, and what data-residency/privacy terms apply? D3 covers payment/email/SMS only, not AI. |
| 013-B | Adapter interface | Section 0.3 defines `IPaymentProvider`, `IEmailProvider`, `ISmsProvider`, and `IObjectStorage`, but **not** an AI provider interface. Is a shared `IAiProvider` abstraction + contract tests required, or is the AI team's adapter contract different? |
| 013-C | Input/output schemas | Approve the JSON schema per AI capability, schema versioning, and validation rules. |
| 013-D | Quotas/cost limits | Define per-tenant rate limits, token/cost quotas, currency, and enforcement/response behaviour. |
| 013-E | Retention | Confirm the 30-day raw input/output provisional default and the metadata-only rule (0.2), and how deletion covers derived copies. |
| 013-F | Human review | Define which outputs have "meaningful educational consequences", who reviews them, and how review status is stored. |
| 013-G | Prompt injection | Define the threat model and concrete defenses for uploaded/retrieved content. |
| 013-H | PII minimization | Define which fields may be sent to the provider, redaction rules, and data classification. |
| 013-I | Job states/transitions | Approve the state machine; the source only suggests states (line 684). |
| 013-J | Cancellation | Is cancellation supported in the MVP/Phase 7? If yes, define who can cancel and what happens to provider calls. |
| 013-K | Timeouts/retries/concurrency | Define hard timeouts, retryable error classes, backoff, and concurrency limits. |
| 013-L | Cost tracking | Define the cost fields, units, currency, and reporting source. |
| 013-M | AI contract versioning | How is the AI job contract versioned independently of the backend API? |
| 013-N | Evaluation/safety | Define acceptance criteria for model quality, safety tests, and latency/cost benchmarks. |
| 013-O | Provider outage | Define the degradation behaviour and runbook beyond "core endpoints stay healthy". |
| 013-P | Audit | Which AI actions/inputs/outputs are audited, and how is sensitive content protected? |
| 013-Q | Entitlements | Which subscription entitlements gate AI features, and how are quotas enforced? See ADR-007/ADR-014. |

## 6. Security and operational impact

- AI context is a derived copy of tenant data; it needs the same tenant and
  authorization controls as the source records.
- Provider credentials must live in the secret manager, never in code or logs.
- Model output must be treated as untrusted input and validated before storage or
  display.
- Prompt injection can exfiltrate data or trigger unsafe actions; defenses are
  mandatory before launch.
- AI outages/cost spikes need runbooks (line 1044).
- Raw prompt/result retention may contain PII; the 30-day default is provisional.

## 7. Review trigger

Revisit this ADR if:

- An AI provider is selected or changed.
- The input/output schemas or capabilities change.
- A quota/cost incident occurs.
- Human-review or privacy obligations change.
- A prompt-injection incident occurs.
- The AI job volume requires independent worker scaling.

## 8. Traceability

- AI integration model: lines 649-706.
- Async rule: line 163.
- AI table: line 359.
- AI retention: line 59.
- Phase 7 deliverables: lines 1259-1270.
- Open AI privacy/cost item: line 1402.
- ADR requirement: lines 1319-1342.
## 9. Owner acceptance record — 2026-10-27

**Status:** Accepted for implementation by the Project Owner on 2026-10-27.
**Approval record:** `OWNER-DECISION-ADDENDUM-2026-10-27.md` sections 4 and 6.
Sections 1-8 above are preserved.

### 9.1 Existing architecture text

AI is an assistive boundary. Student data must be minimized, output must be
structured and validated, teacher review is required before meaningful
educational use, costs/quotas must be controlled, and provider outages must not
take down core endpoints. The source proposes `learning.ai_jobs` and teacher
approval but does not select a provider. Section 2 above is unchanged.

### 9.2 Owner-approved clarifications

- OpenAI is the initial provider behind `IAiProvider`; model selection is
  configuration, not hard-coded.
- AI exam generation is in launch scope and produces drafts until teacher
  review/approval.
- Only minimum curriculum/exam content is sent. Student names, phone numbers,
  guardian details, attendance, payments, and other student-identifying data are
  prohibited.
- The AI provider account/API key is an external prerequisite.

### 9.3 Implementation details

| Open item | Disposition |
|---|---|
| 013-A | OpenAI API; model and base URL are configuration; provider terms/data processing agreement are procurement prerequisites. |
| 013-B | `IAiProvider` abstraction with a request/response contract is implemented. |
| 013-C | Versioned JSON schema for exam generation; output is validated before storage; invalid output fails the job. |
| 013-D | Per-tenant monthly AI quota and per-request token cap; over-quota returns 429 without a provider call. |
| 013-E | Raw AI input/output retained 30 days by default; metadata retained with the job; derived copies are not created. |
| 013-F | Draft -> teacher review -> `Approved`/`Rejected`; only approved output can be published or printed. |
| 013-G | System prompts delimit untrusted content; model output is never executed; teacher review is mandatory. |
| 013-H | PII minimization is enforced before serialization; prohibited-field checks reject requests. |
| 013-I | Job states: `Queued`, `Running`, `Completed`, `Failed`, `Approved`, `Rejected`. |
| 013-J | Queued jobs may be cancelled; running provider calls are not forcibly cancelled. |
| 013-K | 60-second provider timeout, two retries for transient failures, concurrency limit two per tenant. |
| 013-L | Store prompt/completion tokens and provider cost in USD; no currency conversion claim. |
| 013-M | AI contract version is stored with each job; incompatible versions are rejected. |
| 013-N | Model quality/safety evaluation criteria are documented; no evaluation has been run. |
| 013-O | Provider outage marks the job failed/retryable; core API remains available. |
| 013-P | Requesting user, model, tokens, cost, status, and approval are audited; raw content is access-restricted and redacted where possible. |
| 013-Q | AI entitlement/quotas are enforced through the subscriptions module; defaults are configuration. |

### 9.4 Remaining TBD / external prerequisites

- OpenAI API key, organization/project configuration, model approval, data
  processing terms, and cost authorization are not present.
- No prompt evaluation, safety test, load test, or live provider call has been
  run.
- AI raw-content retention and minors' data processing require legal review.

### 9.5 Acceptance effect

Accepted for implementation of the boundary. Live AI use is blocked on provider
credentials and evaluation.
