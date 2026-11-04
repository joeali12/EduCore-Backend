# ADR-015 - Performance targets and load testing

- **Status:** Accepted for implementation (owner-approved 2026-10-27; production prerequisites in section 9.4)
- **Date:** 2026-10-27
- **Decision owner:** Project Owner (legal name not recorded in the repository)
- **Source authority:** Binding D7; baseline section 11; section 19 requires this ADR
- **Traceability:** lines 39, 816-977, 1374-1381, 1399, 1319-1342

## 1. Context

EduCore's performance objective is a measured 200+ HTTP requests/second under a
defined workload. The source explicitly says this is a test target, not a
guarantee until benchmarked in the target environment. It also says not to claim
200 RPS before the test passes. The detailed workload and acceptance criteria
contain an internal conflict that must be resolved.

## 2. Decision

### Binding input (D7)

- **Target:** 200 HTTP requests/second validated by load test (line 39).
- **Mix:** 80% reads / 20% writes (line 39).
- **Duration:** at least 30 minutes (line 39).
- **Latency:** p95 < 300 ms for ordinary API endpoints, excluding external-service
  and heavy-job paths (line 39).
- **Error rate:** technical error rate < 1% (line 39).
- **Dataset:** 50,000 students across several tenants of different sizes
  (line 39).
- **Paths:** test student, attendance, invoice, payment, dashboard, and
  background-job paths, not just simple reads (line 39).
- **Initial test sizing (starting point, not a production spec):** 2 API
  instances at 2 vCPU / 4 GB each; test database 4 vCPU / 16 GB (line 39).
- **Recording:** environment, dataset, request mix, p95/p99, error rate, and
  resource usage (line 39).
- **Claim rule:** do not claim 200 RPS before the test passes (lines 39, 844).

### Baseline (pending ADR approval)

- **Capacity reality:** 200 RPS is not 200 users; request costs vary; a
  dashboard aggregation, upload, AI request, and indexed lookup are different
  (lines 840-844).
- **Performance practices** (lines 846-858): stateless API; async I/O; pooled
  Npgsql data source or `AddDbContextPool`; `AsNoTracking`/projections; Dapper
  for reporting; verified composite/partial indexes; Materialized Views or
  summary tables for expensive dashboards; bounded bodies/page sizes/filters;
  cancellation tokens; strict external/database timeouts; background processing
  for long work; per-tenant rate limits/quotas.
- **Caching:** start without Redis; optimize queries/indexes first; no
  authorization/financial-only caching; cache keys include tenant and
  authorization scope; invalidation must be defined (lines 860-874).
- **Test profiles** (lines 905-919): smoke (1-5 RPS), ramp (50/100/150/200/250),
  sustained (200 RPS for 30 minutes), spike, soak, stress, mixed workload,
  tenant skew, dependency degradation, recovery.
- **Example k6 script** (lines 921-963): ramping arrival rate to 200 RPS;
  thresholds `http_req_failed < 0.01`, p95 < 300 ms, p99 < 800 ms; GET
  `/api/v1/students?limit=25` with a bearer token.
- **Capacity investigation order** (lines 965-977): validate script/environment;
  locate latency; inspect traces and `pg_stat_statements`; review
  `EXPLAIN (ANALYZE, BUFFERS)`; check pool/locks/CPU/memory/GC/thread pool;
  payload/JSON costs; MV/cache; job/outbox backlog; change one variable at a
  time; scale only after identifying the bottleneck.
- **Release checklist:** load test completed on a documented staging
  environment; 200+ RPS met or explicitly re-scoped; p95/p99 within approved
  targets (lines 1376-1379).

### Proposed recommendation (NOT approved)

None. The source selects the target and test tool; the open items below are
clarifications. The **example** script is not an acceptance test and conflicts
with D1 (see 015-D).

## 3. Consequences

- The target is measurable only after the workload, environment, dataset, and
  exclusions are fixed.
- Load testing requires a production-like staging environment, realistic seed
  data, and cookie/session authentication; this is significant setup work.
- Passing 200 RPS on a toy GET endpoint would not satisfy D7; the test must
  include writes, finance, attendance, dashboards, and jobs.
- p99 is mentioned in section 11.1/11.7 and the release checklist but is absent
  from D7; it cannot be treated as approved without confirmation.
- The example script's bearer token conflicts with the BFF cookie model and
  cannot authenticate against the MVP.
- Caching must not be used to mask query/index problems.

## 4. Alternatives considered

- **k6 or an equivalent repeatable tool:** the source allows either (line 191).
- **Redis/cache to meet the target:** explicitly not a default; measurement
  first (lines 187, 211, 862).
- **Read replicas:** deferred until measurement justifies them (line 1291).
- **Scaling resources before identifying the bottleneck:** explicitly rejected
  in the investigation order (line 977).

**TBD:** record any additional alternatives that were actually considered before
acceptance.

## 5. Open decisions / TBD (blocking)

| ID | Open item | Exact clarification needed |
|---|---|---|
| 015-A | Target status conflict | D7 says the 200 RPS definition is approved; line 832 says the acceptance target is "proposed, must be approved"; line 1399 says the workload is still open. Confirm that D7 prevails and which residual values remain open. |
| 015-B | p99 | Is p99 < 800 ms an approved acceptance target? D7 does not include it; section 11.1/11.7 and the release checklist reference it. |
| 015-C | Technical error rate | Define "technical error" vs expected business validation errors (4xx) and how each is measured. |
| 015-D | Load-test authentication | The example uses `Authorization: Bearer ${ACCESS_TOKEN}` (line 955), which conflicts with D1's BFF cookie sessions and no-token-in-browser rule. Approve a cookie + CSRF load-test flow. |
| 015-E | Example script scope | The example only GETs students, holds 200 RPS for 5 minutes, and has no 80/20 write mix or 30-minute hold. Confirm it is illustrative only, or replace it with an acceptance script. |
| 015-F | Payload/concurrency/session | Define request/response payload sizes, concurrent virtual users, session reuse, and think time. |
| 015-G | Dataset distribution | Define the exact tenant count/size distribution, student/attendance/invoice/payment volumes, and seed generation. |
| 015-H | Test environment | Confirm the acceptance hardware, network location, database topology, and whether D7's "starting point" sizing is the actual test environment. |
| 015-I | Endpoint exclusions | Define exactly which "external-service and heavy-job paths" are excluded from p95. |
| 015-J | Test profiles as gates | Which of the smoke/ramp/sustained/spike/soak/stress/tenant-skew/degradation/recovery profiles are acceptance gates vs exploratory? |
| 015-K | Resource limits | Define the "agreed safe operating limits" for PostgreSQL CPU, active connections, buffer-cache hit ratio, and disk IOPS (line 837). |
| 015-L | External providers | Are external providers mocked/simulated during the test, and how is degradation tested? |
| 015-M | Results artifact | What report format, storage location, and approval sign-off are required? |
| 015-N | Background-job paths | Which jobs are included, at what rate, and how is backlog measured? |
| 015-O | Re-scope process | If the target is not met, who can re-scope it, and what evidence is required? |
| 015-P | Cache rules | If a cache is added later, which metrics prove it is needed and how is tenant/authorization isolation tested? |

## 6. Security and operational impact

- Load tests can create or mutate real-looking data; use synthetic/isolated data
  and tenant-scoped fixtures.
- Cookie/CSRF authentication must be simulated without weakening security
  (no bearer bypass in production code).
- Load testing can cause denial of service if run against production; use a
  documented staging environment (line 907).
- Per-tenant quotas/rate limits must be active during the test to reflect
  production behaviour.
- Results must not be represented as a production guarantee until the exact
  environment/workload is documented (lines 39, 844).

## 7. Review trigger

Revisit this ADR if:

- The workload, dataset, or environment changes.
- The 200 RPS target is met, missed, or re-scoped.
- p95/p99 or error-rate targets change.
- A cache, read replica, or architecture change is proposed.
- A load test reveals a bottleneck or data-isolation issue.

## 8. Traceability

- Binding D7: line 39.
- Performance objective and practices: lines 816-977.
- Load-test profiles: lines 905-919.
- Example script: lines 921-963.
- Release checklist: lines 1374-1381.
- Open workload item: line 1399.
- ADR requirement: lines 1319-1342.
## 9. Owner acceptance record — 2026-10-27

**Status:** Accepted for implementation by the Project Owner on 2026-10-27.
**Approval record:** `OWNER-DECISION-ADDENDUM-2026-10-27.md` section 7.
Sections 1-8 above are preserved.

### 9.1 Existing architecture text

D7 requires validation of exactly 200 HTTP requests/second, 80% reads/20% writes,
for at least 30 minutes, with 50,000 students across multiple tenant sizes, p95
< 300 ms, and a technical error rate below 1%. The source's example script and
bearer-token auth are illustrative, not acceptance evidence. Section 2 above is
unchanged.

### 9.2 Owner-approved clarifications

- Exactly 200 RPS sustained average is the gate; "200+" is not the gate.
- p99 < 800 ms is an additional release gate.
- Cookie/BFF sessions and CSRF are required in the load test.
- A re-scope requires a dated Project Owner decision with evidence.
- No 200 RPS claim may be made before the test is run and recorded.

### 9.3 Implementation details

| Open item | Disposition |
|---|---|
| 015-A | D7 prevails; L1399's open workload is stale. |
| 015-B | p99 < 800 ms is approved as a release gate. |
| 015-C | Technical errors: 5xx, timeouts, transport failures, unhandled exceptions; expected 4xx excluded; 429 counts unless quota testing is intentional. |
| 015-D | Cookie session + CSRF flow; login is setup, not steady-state. |
| 015-E | The example script is illustrative only and is not the acceptance test. |
| 015-F | Arrival-rate 200 RPS, 5-minute ramp, 30-minute sustain, 5-minute cool-down, auto-scaled VUs with a documented maximum, bounded payloads. |
| 015-G | 50,000 students across 30,000/10,000/5,000/2,500/2,500 tenants. |
| 015-H | Two API instances at 2 vCPU/4 GB and PostgreSQL at 4 vCPU/16 GB as the starting environment; final environment recorded with results. |
| 015-I | Include students, attendance, invoices, payments, dashboards, job enqueue/status. Exclude providers, AI generation, video processing, large exports. |
| 015-J | Sustained run is the gate; smoke/ramp/spike/soak/stress/tenant-skew/degradation/recovery are exploratory unless separately approved. |
| 015-K | Record CPU, connections, cache hit ratio, IOPS, and saturation; limits are set from evidence. |
| 015-L | External providers are simulated; provider degradation tests are separate. |
| 015-M | Results include environment, data distribution, mix, endpoint population, p95/p99, errors, resources, and owner sign-off. |
| 015-N | Job enqueue/status included; job execution measured separately. |
| 015-O | Only a dated Project Owner decision with evidence may re-scope. |
| 015-P | No cache is added; any future cache requires measured need and tenant/authorization isolation evidence. |

### 9.4 Remaining TBD / external prerequisites

- No load test has been run. No performance claim is made.
- The staging environment, instrumentation, k6/load-generation access, and cost
  authorization are not present.
- Resource limits and alert thresholds require measured results.
- The test harness itself is not added because tests were not authorized.

### 9.5 Acceptance effect

Accepted for implementation of the target definition. Production performance
remains unproven.
