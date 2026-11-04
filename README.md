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
- Dockerfiles, local PostgreSQL/Moto S3-mock compose, build-only GitHub Actions, and
  operations runbooks.

## Database team: start here

EduCore uses PostgreSQL 17. Before changing or applying a schema, review the
draft data dictionary and the approved database decisions:

- Schema and table intent: [`docs/data-dictionary-draft.md`](docs/data-dictionary-draft.md)
- Provisioning, roles, and RLS verification: [`docs/operations/database-provisioning.md`](docs/operations/database-provisioning.md)
- EF model and migrations: `src/EduCore.Infrastructure/Persistence/`
- Runtime grants: [`db/roles.sql`](db/roles.sql)
- Forced row-level security policies: [`db/rls.sql`](db/rls.sql)
- Cluster bootstrap: `db/00-bootstrap.sql`; local-only bootstrap: `db/local-init.sql`
- Relevant decisions: ADR-002, ADR-004, ADR-006, ADR-007, and ADR-011 in [`docs/decisions/`](docs/decisions/)

### Start an isolated local database

Prerequisites: Docker Compose v2 and the .NET 10.0.403 SDK. From the repository
root, start PostgreSQL, apply EF migrations as `educore_migrator`, then apply
runtime grants and RLS policies:

```bash
docker compose up -d postgres
docker compose --profile setup run --rm migrate
docker compose --profile setup run --rm --no-deps configure-db
```

The local database is available to database clients at `127.0.0.1:5434`,
database `educore`. Use `educore_migrator` only for schema changes and
`educore_app` for runtime access. Local-only credentials are in `docker-compose.yml`;
never reuse them in a shared or production environment.

To start the API and worker after setup:

```bash
docker compose up --build -d
curl --fail http://localhost:8082/health/ready
```

`docker compose down` stops services and retains the database volume. Avoid
`docker compose down --volumes` unless you intentionally want to erase the local
database. See [`docs/operations/local-docker.md`](docs/operations/local-docker.md)
for the full stack and frontend test harness.

### Schema-change workflow

1. Review the data dictionary and relevant ADRs. The dictionary is a draft; do
   not apply migrations to a persistent/shared database until the required owner
   and legal/accounting reviews are recorded.
2. Update the EF model and add a migration under
   `src/EduCore.Infrastructure/Persistence/Migrations/` using the pinned local
   `dotnet-ef` tool:
   ```bash
   dotnet tool restore
   # Replace AddFeatureName with a descriptive migration name.
   dotnet ef migrations add AddFeatureName \
     --project src/EduCore.Infrastructure \
     --startup-project src/EduCore.Api \
     --output-dir Persistence/Migrations
   ```
   Review generated migration code and SQL before requesting review.
3. Update `db/roles.sql` and `db/rls.sql` when table or permission changes need
   new grants or policies. Tenant-owned data must keep tenant keys and forced
   RLS.
4. Run `dotnet test EduCore.slnx -c Release`. By default, tests use an isolated
   disposable Testcontainers PostgreSQL database.

**Test database safety:** never set `EDUCORE_TEST_PG_ADMIN` to the local Compose
database or any shared database. The test fixture applies migrations and
truncates application tables in the database named by that connection string.

The local demo teacher account is not seeded in a fresh database. Database
setup and integration tests do not require it; the frontend harness needs a
separately provisioned local teacher account.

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

This starts PostgreSQL 17 and the Moto S3-compatible mock with local-only
credentials. It does not apply migrations automatically. Follow the database
team setup above. For the complete local API/worker stack see
`docs/operations/local-docker.md`.

Local `appsettings.Development.json` files are ignored by Git and may exist on a
developer machine. A fresh clone should use the Compose setup; never copy local
credentials into a shared or production environment.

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

`.env.example` documents configuration names and sample values; it contains no
live provider credentials. Keep actual `.env` files and local settings out of
Git. Production secrets must come from the approved secret manager. Production
requires `Platform__ConnectionString` and, when `Providers__Mode=Live`, all six
provider configurations. Live startup fails fast if any provider is incomplete
and refuses `Paymob:Sandbox=true`.

The API and worker must use `educore_app` (RLS enforced). Migrations use
`educore_migrator`; the application never auto-migrates at startup.

## Status and caveats

- EF migrations have been exercised against isolated integration-test and
  developer-local Compose databases. No migration has been approved for a
  persistent shared or production database.
- The data dictionary (`docs/data-dictionary-draft.md`) remains a draft and
  requires review before migrations are applied to a persistent database.
- No cloud resource, paid provider account, deployment, live message, or card
  charge was created.
- No production performance or restore evidence exists yet. See
  `docs/operations/performance-test-plan.md` and
  `docs/operations/restore-runbook.md`.
- Financial/accounting retention and minors' data processing require qualified
  local legal/accounting review.
