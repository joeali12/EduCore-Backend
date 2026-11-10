# EduCore Backend

Implementation of the owner-approved EduCore architecture in
`EduCore_Backend_Architecture_v2_1_merged.md`. The source document is preserved
byte-for-byte; the implementation decisions and owner approvals are recorded in
`docs/decisions/`.

## What is implemented

- ASP.NET Core `.NET 10` modular monolith (`src/EduCore.Api`) and worker
  (`workers/EduCore.Worker`).
- PostgreSQL 17 persistence with EF Core, Dapper queue leases, schema-per-module
  layout, composite tenant foreign keys, EF query filters, and forced RLS
  policies in `db/rls.sql`.
- BFF server-side sessions, CSRF protection, permission checks, tenant switching,
  platform-only provisioning, and audited operations.
- Academic, attendance, exams/printing, finance, subscriptions, reporting,
  AI drafts, file tickets, notifications, and retention services.
- Provider adapters behind configuration: Paymob, Amazon SES, SMS Misr, Meta
  WhatsApp Cloud API, S3/CloudFront, and OpenAI. Disabled/sandbox adapters never
  claim live delivery.
- PostgreSQL outbox and background jobs with `FOR UPDATE SKIP LOCKED`.
- Academic-year retention for ordinary academic data, audited platform legal
  holds, dry-run reporting, and queued private object deletion that coordinates
  with active holds.
- Dockerfiles, local PostgreSQL/S3-mock compose, build-only GitHub Actions, and
  operations runbooks.

## What is new in this snapshot (data-ready v3)

This snapshot adds local performance tooling and the Windows path for the
synthetic dataset. Everything below is local-only: it never contacts a payment,
messaging, or AI provider. A file-by-file summary is in
[`docs/changes/2026-11-10-data-ready-v3-upload.md`](docs/changes/2026-11-10-data-ready-v3-upload.md).

### Load test (`tools/performance/EduCore.LoadTest`)

A `.NET 10` console harness that measures the API under real load instead of
relying on theoretical numbers:

- Authenticates through `POST /api/v1/auth/login`, keeps the BFF session cookie,
  and sends `X-CSRF-Token` on every write.
- Mixes 80% reads (`/api/v1/students/`, `/api/v1/groups/`,
  `/api/v1/reports/dashboard`, `/api/v1/reports/payments`) with 20% attendance
  writes, using deterministic identifiers that match the synthetic seed.
- Schedules a target RPS with a concurrency ceiling and reports achieved RPS,
  p50/p95/p99 latency, HTTP and technical error rates, status-code counts,
  dropped requests, and the maximum observed concurrency.
- Writes `artifacts/performance/load-test-<timestamp>.json` plus a per-request
  `.csv`.

Options: `--base-url` (default `http://localhost:8082`), `--rps` (200),
`--seconds` (1800), `--concurrency` (500), `--email`, `--output`. The password
comes from `EDUCORE_LOADTEST_PASSWORD`; the default is a local-only test
credential.

### Windows seed (`tools/performance/seed-local.ps1`)

PowerShell equivalent of `seed-local.sh` with the same guards: it requires
`-ApplyLocalSyntheticData`, verifies the `educore-postgres` container runs
`postgres:17-alpine`, verifies a local Unix-socket connection to database
`educore`, and asks for the literal confirmation `SEED LOCAL EDUCORE` before
running `tools/performance/seed-local.sql` in a transaction.

### Compose changes

- PostgreSQL is published on `127.0.0.1:${EDUCORE_POSTGRES_HOST_PORT:-5435}:5432`,
  so a conflicting host port no longer requires editing the file.
- A `loadtest` service runs under the `performance` profile on the compose
  network, so the API sees an in-network client and cookie auth keeps working.
- The API service raises `RateLimit__GlobalPermitLimit` to `30000` for the local
  loopback stack only, so the load profile measures the API rather than the
  production-safe limiter.

### Run the local load profile

```bash
docker compose up -d postgres
docker compose --profile setup run --rm migrate
docker compose --profile setup run --rm --no-deps configure-db
./tools/performance/seed-local.sh --apply-local-synthetic-data
docker compose up --build -d
docker compose --profile performance run --rm loadtest
```

On Windows PowerShell use
`.\tools\performance\seed-local.ps1 -ApplyLocalSyntheticData` for the seed step,
or run the harness directly with
`dotnet run --project tools/performance/EduCore.LoadTest -- --rps 200 --seconds 300`.

A passing local run is not performance-gate evidence; the measured 200-RPS run in
the target environment is still required.

## Build

The approved SDK is .NET 10.0.403 (see `global.json`):

```bash
dotnet restore EduCore.slnx
dotnet build EduCore.slnx
```

The solution includes PostgreSQL 17 integration tests for payment webhook
idempotency, allocation integrity, overpayment handling, reversal/webhook races,
forced tenant RLS, academic-year retention and legal holds, file deletion,
provider DI configuration, report-export auditing, and worker retry,
lease-recovery, and dead-letter behavior. The tests use Testcontainers and
require Docker; they create and remove an isolated disposable database
container. Run them with:

```bash
dotnet test EduCore.slnx
```

These tests are not a substitute for the full API workflow suite, provider
sandbox verification, target-environment load test, or restore exercise.

## Local dependencies

```bash
docker compose up -d postgres s3mock
```

This starts a disposable PostgreSQL 17 instance with local-only roles and the
Moto S3-compatible mock.
It does not apply migrations automatically. Use the procedure in
`docs/operations/database-provisioning.md` with the local migration role, then
run `db/roles.sql` and `db/rls.sql`. For the full local API/worker stack see
`docs/operations/local-docker.md`.

Local-only connection values are in `src/EduCore.Api/appsettings.Development.json`
and `workers/EduCore.Worker/appsettings.Development.json`. They are not
production credentials.

### Frontend-local payment path

Development and compose default to `Providers__Mode=Sandbox` without Paymob
credentials. In that configuration the API registers the in-process
`FakePaymentProvider`. It never opens sockets and cannot charge a card.

- Cash payments work with no provider.
- Online checkout returns `https://payments.local.test/checkout/fake-{paymentId}`.
- Simulate a paid webhook with `POST /api/v1/payment-webhooks/FakePayment` and
  header `X-Paymob-Signature: fake` (or query `hmac=fake`, or omit the
  signature). Body fields: `eventId`, `orderId`, `amount`, `currency`,
  `success`.
- Setting `Providers__Mode=Live` refuses incomplete Paymob configuration and
  never registers the fake provider.

A developer-only static harness lives in `frontend-test/` (serve on
`http://localhost:5173`). See `frontend-test/README.md`.

### OpenAPI for frontend clients

With the API running in Development:

```bash
curl -sS http://localhost:5152/openapi/v1.json
```

Compose maps the API to `http://localhost:8082`. Cookie auth uses
`educore.sid` plus CSRF header `X-CSRF-Token` for state-changing calls after
login.

## Configuration

Copy `.env.example` into an approved secret store. Production requires
environment-provided `Platform__ConnectionString` and, when
`Providers__Mode=Live`, all six provider configurations. Live startup fails fast
if any provider is incomplete, and refuses `Paymob:Sandbox=true`.

The API and worker must use `educore_app` (RLS enforced). Migrations use
`educore_migrator`; the application never auto-migrates at startup.

## Status and caveats

- The initial EF migration exists but has not been applied to any database.
- The data dictionary (`docs/data-dictionary-draft.md`) requires review before
  the first migration application.
- No cloud resource, paid provider account, deployment, live message, or card
  charge was created.
- No production performance or restore evidence exists yet. See
  `docs/operations/performance-test-plan.md` and
  `docs/operations/restore-runbook.md`.
- Financial/accounting retention and minors' data processing require qualified
  local legal/accounting review.
