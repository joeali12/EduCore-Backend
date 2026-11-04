# Performance Verification Plan

**Status:** Planned, not executed. No performance claim is made in this
repository. The owner's release gate is measured evidence, not an estimate.

## Approved target

- Exactly 200 requests per second, 80% reads / 20% writes, sustained for at least
  30 minutes.
- Dataset of 50,000 students spread across multiple tenant sizes.
- p95 < 300 ms and p99 < 800 ms at the API boundary.
- Technical error rate < 1%.
- Cookie-authenticated, CSRF-protected requests for state-changing operations.
- No synthetic shortcut that bypasses the BFF session and CSRF path.

## Staging rate-limit allowlist

The production global limiter defaults to 600 requests per minute per client IP.
A 200 RPS load generator would therefore receive `429` responses. Staging may
enable an explicit, scoped allowlist instead of weakening the production policy:

```json
{
  "RateLimit": {
    "GlobalPermitLimit": 600,
    "GlobalWindowSeconds": 60,
    "LoadTestEnabled": true,
    "AllowLoadTestInProduction": false,
    "LoadTestPermitLimit": 30000,
    "LoadTestWindowSeconds": 60,
    "LoadTestAllowedNetworks": ["203.0.113.10/32"]
  }
}
```

- `LoadTestEnabled` is `false` in the committed configuration, including the
  production configuration. Enabling it requires an explicit deployment change.
- Startup fails if the allowlist is enabled without at least one exact IP/CIDR,
  or if it is enabled in Production without `AllowLoadTestInProduction=true`.
- Only the configured load-generator egress addresses receive the elevated
  limit; all other clients keep the production limit. Endpoint policies
  (login/reset/webhook/print) use the same per-client override for allowlisted
  addresses.
- This configuration has **not** been used to run the 30-minute 200 RPS gate.
  The gate remains unmeasured until the evidence in this document exists.

## Environment

- Production-like PostgreSQL 17, managed instance class, and realistic indexes.
- API and worker images built from the release commit.
- Load generator outside the application subnets; record its egress.
- TLS termination and load balancer behavior matching production.
- Redis/Kafka are not part of the architecture and must not be introduced to make
  the test pass.

## Test data

- Generate tenant sizes that reflect the approved mix, totaling 50,000 students.
- Include students with enrollments, attendance, invoices, payments, exams, and
  files so reads exercise joins and filters, not only primary-key lookups.
- Use synthetic names and contact details. Never load real student or guardian
  data into a test environment.
- Keep tenant A and tenant B data present and verify isolation during the load
  test with explicit cross-tenant negative requests.

## Scenarios

1. **Read-heavy dashboard/reporting**: student list with keyset pagination, group
   details, invoice/payment views, exam lists, and monthly reporting windows.
2. **Write path**: create/update students, enrollment changes, attendance upsert,
   exam draft creation, invoice/payment creation with idempotency keys.
3. **Auth/CSRF**: login, tenant switch, cookie-authenticated POST/PATCH with
   `X-CSRF-Token`.
4. **Provider-independent paths**: never call live Paymob/SMS/WhatsApp/SES/
   OpenAI; use the sandbox/disabled adapters for load testing or explicitly
   stubbed provider endpoints approved for the test.
5. **Worker contention**: run the worker with realistic queue depth and observe
   `FOR UPDATE SKIP LOCKED` behavior, deadlocks, retries, and lease expiry.

## Measurements to capture

- Request rate, p50/p95/p99, error rate, status-code distribution.
- CPU/memory, connection-pool saturation, PostgreSQL wait events, deadlocks,
  locks, WAL, autovacuum, and slow query samples.
- API instance count, database instance class, and storage IOPS.
- Worker queue latency and outbox lag.
- Any 429s from rate limiting (should be explained; not counted as success).

## Evidence format

Store the test commit SHA, infrastructure revision, dataset size, scenario
definition, raw results, query plans, and dashboards. A release claim must link
to that evidence. Until then the status remains **not measured**.
