# ADR-010 - Observability and operations

- **Status:** Accepted for implementation (owner-approved 2026-10-27; production prerequisites in section 9.4)
- **Date:** 2026-10-27
- **Decision owner:** Project Owner (legal name not recorded in the repository)
- **Source authority:** Baseline section 13; section 19 requires this ADR
- **Traceability:** lines 1006-1051, 1319-1342

## 1. Context

EduCore must be operable under multi-tenant load, diagnose database and external
provider failures, detect cross-tenant or financial anomalies, and provide
health signals on any container platform. The source requires structured logs,
OpenTelemetry metrics/traces, health checks, and runbooks.

## 2. Decision

### Baseline (pending ADR approval)

- **Logs:** timestamp, severity, service/version, environment, trace ID, request
  ID, endpoint, status code, duration, and safe tenant/user identifiers where
  appropriate (line 1011).
- **Log redaction:** no passwords, access tokens, refresh tokens, payment
  secrets, or unnecessary personal data (lines 1012, 997, 1156).
- **Metrics** (lines 1015-1022):
  - requests/sec and request count;
  - error rate by endpoint/status;
  - p50/p95/p99 HTTP and database query latency;
  - Npgsql connection-pool active/idle/waiting and command failures;
  - PostgreSQL `pg_stat_statements` top queries by total/mean time and shared
    buffer usage;
  - CPU, memory, GC, restarts;
  - outbox/background-job depth, oldest-job age, retry count, failed count;
  - AI provider latency, job failure rate, cost/usage.
- **Tracing:** incoming request through use cases, Npgsql commands, and external
  HTTP calls; correlation IDs propagated to jobs and outbox; no sensitive data
  or PII in span attributes (lines 1024-1027).
- **Health checks** (lines 1029-1036):
  - `/health/live`: process is running;
  - `/health/ready`: instance can serve safely and connect to PostgreSQL
    (`SELECT 1`);
  - dependency health for PostgreSQL and critical storage;
  - liveness must not depend on every external provider;
  - no secrets or connection strings in responses.
- **Runbooks to create** (lines 1038-1050): API latency/5xx, PostgreSQL
  unavailable/failover/lock contention, pool exhaustion, job/outbox backlog,
  AI provider outage/cost spike, failed payment webhook/reconciliation, suspected
  cross-tenant exposure, PITR restore, release rollback/schema compatibility,
  secret rotation, tenant/user disablement.
- **Telemetry stack:** OpenTelemetry; Serilog only if its sinks/features are
  needed (lines 182-183).

### Proposed recommendation (NOT approved)

None. The source selects the signals and the OpenTelemetry abstraction; the
backend/vendor and thresholds are open.

## 3. Consequences

- OpenTelemetry keeps instrumentation vendor-neutral, but an exporter/backend and
  retention policy are still required.
- High-cardinality labels (tenant ID, user ID, request ID) can increase
  observability cost; the source says "where appropriate" but does not define
  cardinality limits.
- Health checks that include PostgreSQL can cause readiness flapping during
  database maintenance; the source separates liveness for this reason.
- Runbooks are required but not yet written; on-call ownership is TBD.
- Error-rate and latency targets are tied to the performance target (ADR-015);
  alert thresholds are not defined.

## 4. Alternatives considered

- **Serilog vs built-in `ILogger<T>`:** Serilog is optional, not decided
  (line 182).
- **Observability backend/vendor:** not selected; hosting provider is open
  (line 34).
- **Liveness depending on external providers:** explicitly rejected (line 1036).

**TBD:** record any additional alternatives that were actually considered before
acceptance.

## 5. Open decisions / TBD

| ID | Open item | Exact clarification needed |
|---|---|---|
| 010-A | Observability backend | Which logs/metrics/traces backend and exporter are approved? No vendor is selected. |
| 010-B | SLOs and alerts | What availability, latency, error-rate, backlog, and cost thresholds trigger alerts? |
| 010-C | Log retention | How long are application/access logs retained, and where? D8 covers audit logs, not general logs. |
| 010-D | PII redaction | Which fields are classified as PII, and what redaction/scrubbing rules apply to logs and spans? |
| 010-E | Sampling | What trace sampling strategy and rate apply in each environment? |
| 010-F | Dashboards | Which dashboards are required for launch, and who owns them? |
| 010-G | On-call/escalation | Who is on call, what are the severities, and what are the escalation paths? Section 21 item 10 is open. |
| 010-H | Dependency health endpoint | What is the path and response shape for dependency health, and which dependencies are included? |
| 010-I | Serilog | Is Serilog required, or is `ILogger<T>` sufficient? See ADR-001 item 001-E. |
| 010-J | Metric labels | Which labels are permitted, and how is cardinality controlled? |
| 010-K | Runbook ownership | Who writes and reviews each required runbook, and by which phase? |
| 010-L | AI cost metrics | Which cost dimensions and currency are recorded for AI usage? |

## 6. Security and operational impact

- Logs and traces can leak secrets or PII; redaction is a release gate (lines
  997, 1012, 1156).
- Health endpoints must not expose connection strings or internal topology
  (line 1036).
- Tenant identifiers in logs must be handled as potentially sensitive data.
- Audit logs are separate from application logs and have their own retention
  rules (ADR-004 and ADR-012).
- Observability cost can grow with tenant and request cardinality; quotas and
  sampling are needed.

## 7. Review trigger

Revisit this ADR if:

- A hosting/observability provider is selected.
- SLOs or availability targets are approved.
- An incident reveals missing signals or excessive cardinality.
- Log/trace retention or privacy obligations change.
- The AI provider adds new cost or latency signals.

## 8. Traceability

- Observability requirements: lines 1006-1051.
- Security baseline: lines 981-1002.
- Performance metrics: lines 816-977 (ADR-015).
- Release checklist: lines 1374-1388.
- ADR requirement: lines 1319-1342.
## 9. Owner acceptance record — 2026-10-27

**Status:** Accepted for implementation by the Project Owner on 2026-10-27.
**Approval record:** `OWNER-DECISION-ADDENDUM-2026-10-27.md` sections 7 and 8.
Sections 1-8 above are preserved.

### 9.1 Existing architecture text

The source requires structured logs, traces, metrics, health checks, dashboards,
alerts, and runbooks. Telemetry must not leak secrets or unnecessary PII. Health
checks must distinguish liveness from dependency readiness. Section 2 above is
unchanged.

### 9.2 Owner-approved clarifications

- Initial objectives: 99.5% monthly availability, RPO <= 15 minutes, RTO <= 4
  hours, and 35-day backups.
- These are internal objectives, not customer contracts, until validated.
- No telemetry vendor is required; OpenTelemetry is the boundary.

### 9.3 Implementation details

| Open item | Disposition |
|---|---|
| 010-A | OpenTelemetry with OTLP export; console exporter in development; AWS CloudWatch is the deployment target. |
| 010-B | Alerts cover availability, 5xx rate, p95/p99 latency, queue depth/age, and backup age; numeric alert thresholds are configuration. |
| 010-C | General application logs 30 days; security/audit records follow the 24-month audit class. |
| 010-D | Passwords, session/CSRF/API tokens, provider secrets, and unnecessary guardian/student PII are redacted. |
| 010-E | 100% sampling in development, 10% head sampling default in production; errors always sampled. |
| 010-F | Launch dashboards: API health, latency, errors, database, jobs/outbox, payments/webhooks, and AI usage. |
| 010-G | On-call roster, severities, and escalation paths are not invented; they require an operations owner. |
| 010-H | `/health/live` and `/health/ready` are implemented; readiness checks PostgreSQL and configuration. |
| 010-I | `ILogger<T>` plus OpenTelemetry; no Serilog dependency. |
| 010-J | No high-cardinality tenant/user IDs in metric labels; use bounded route/status labels. |
| 010-K | Runbooks are drafted in `docs/operations/`; named owners remain an external prerequisite. |
| 010-L | AI usage records provider tokens and USD cost; currency conversion is not asserted. |

### 9.4 Remaining TBD / external prerequisites

- On-call ownership, alert thresholds, paging integration, and production
  telemetry retention require an operations owner.
- No dashboards or telemetry have been deployed or validated.
- Legal/security review of log retention and PII redaction is pending.

### 9.5 Acceptance effect

Accepted for implementation. Operational readiness is not claimed.
