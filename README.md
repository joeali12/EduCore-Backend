# EduCore Backend

ASP.NET Core **.NET 10** modular monolith for EduCore, implementing the
owner-approved architecture in `EduCore_Backend_Architecture_v2_1_merged.md`.
Decisions and approvals live in `docs/decisions/`.

| Layer | Project |
| --- | --- |
| HTTP API (BFF) | `src/EduCore.Api` |
| Application contracts / permissions | `src/EduCore.Application`, `src/EduCore.Contracts` |
| Domain | `src/EduCore.Domain` |
| EF Core, providers, jobs | `src/EduCore.Infrastructure` |
| Background worker | `workers/EduCore.Worker` |
| Integration tests | `tests/EduCore.Infrastructure.Tests` |

## Status (honest)

| Gate | State |
| --- | --- |
| Agreed **code** security gates (WebAuthn MFA for platform ops, VerifyFull SSL templates, identity least-privilege, FilesRead ACL, local HTTPS staging) | **Done** — see PR history / `docs/operations/production-readiness-gates-report.md` |
| Local HTTPS smoke (`https://localhost:8443/health/ready`) | **Done** (Caddy) |
| Public cloud TLS (ACM + ALB + real domain) | **Paused** — no domain/DNS yet (`docs/operations/cloud-tls-edge-runbook.md`) |
| Live providers / PITR drill / public launch | **Not declared** |

Do **not** treat this repository as “production launched” until the cloud TLS
edge and remaining external gates are proven.

## Team collaboration (local for now)

Collaborators (Frontend, Database, AI, Backend) work from **this GitHub repo**
and run the stack **on each machine locally**. There is no shared cloud staging
until a real domain + ACM/ALB exist.

| Team | Where to look | Local expectation |
| --- | --- | --- |
| **Frontend** | Start at [`demos/share/`](demos/share/) (UI demo + handoff), then wire the **new** client to `src/EduCore.Contracts`, OpenAPI (`/openapi/v1.json` in Development), and `src/EduCore.Api/Features/` | Call `http://localhost:8082`; cookie `educore.sid` + CSRF `X-CSRF-Token`, or JWT per `DEMO-1.md` |
| **Database** | Start at [`demos/share/HANDOFF-DATABASE.md`](demos/share/HANDOFF-DATABASE.md), then EF migrations under `src/EduCore.Infrastructure/Persistence/Migrations`, `db/roles.sql`, `db/rls.sql` | Apply migrate then roles/RLS; app role is `educore_app` (no hard DELETE on `identity.users` / `identity.sessions`) |
| **AI** | Integrated in backend: `AiService`, `HttpAiProvider` / `OpenAiProvider`, plus `Providers__*` / `AiService__*` in `.env.example` | Use `Providers__Mode=Sandbox` or `Disabled` locally; Live needs a real OpenAI key later |
| **Backend** | `src/`, `workers/`, `tests/`, `DEMO-1.md` | Own API/worker behavior; keep CI/`dotnet test` green |

**Branch note (`demo/1-layered-api`):** this branch is backend + AI + integration handoff only. There is no frontend harness in-repo — new UI lives outside and integrates via contracts/API.

**Shared local bring-up (every developer):**

```bash
git pull
docker compose up -d postgres s3mock
docker compose --profile setup run --rm migrate
docker compose --profile setup run --rm --no-deps configure-db
docker compose up --build -d
curl --fail http://localhost:8082/health/ready
```

Optional HTTPS on the laptop: see `docs/operations/local-https-staging.md`
(`https://localhost:8443`). Payments in Sandbox use `FakePaymentProvider` (no
real charges). Prefer working from `main` after the readiness PR is merged, or
coordinate on one agreed feature branch.

## Security (what the backend enforces)

- **Auth:** BFF HttpOnly session cookie + CSRF (`X-CSRF-Token`); opaque session
  tokens never appear in JSON/OpenAPI.
- **Platform MFA:** active platform operators must complete WebAuthn
  (`Fido2`) before a full session is issued (dev bypass rejected in Production).
- **Tenancy:** EF query filters + forced RLS on tenant tables (`db/rls.sql`);
  global `identity.*` stays without blanket RLS by design (ADR-004).
- **H-01 compensations:** `educore_app` cannot `DELETE` `identity.users` /
  `identity.sessions`; expired session purge uses
  `identity.purge_expired_sessions()` (SECURITY DEFINER). Residual note:
  `docs/operations/identity-h01-residual.md`.
- **Transport templates:** Production connection strings document
  `SSL Mode=VerifyFull`; startup fail-closes on non-encrypting SslMode and on
  wildcard `AllowedHosts`.
- **Files ACL (model B):** download/complete allows creator, `files.read`, or
  `users.manage`; secretary role defaults include `files.read`.
- **Roles:** runtime `educore_app` (DML + RLS); schema changes only via
  `educore_migrator` — never `Database.MigrateAsync()` at API startup.
- **Providers:** `Providers:Mode=Live` refuses incomplete config and Paymob
  sandbox; Disabled/Sandbox adapters never claim live delivery.

Ops pointers: `docs/operations/local-https-staging.md`,
`docs/operations/secret-rotation.md`, `docs/operations/tenant-isolation-incident.md`,
`docs/operations/restore-runbook.md`.

## Tests

Suite: **xUnit + Testcontainers PostgreSQL 17** (Docker required unless
`EDUCORE_TEST_PG_ADMIN` points at an isolated disposable DB).

```bash
export DOTNET_ROOT="${DOTNET_ROOT:-$HOME/.dotnet}"
export PATH="$DOTNET_ROOT:$PATH"
dotnet test EduCore.slnx
```

Recent green run on the readiness branch: **190 passed**.

| Area | Test classes (representative) |
| --- | --- |
| Auth / sessions / MFA | `AuthAndConcurrencyTests`, `SessionRevocationTests`, `WebAuthnMfaTests` |
| Startup / public contracts | `Batch1SecurityConfigurationTests`, `ProductionConfigurationTests` |
| DB privileges / RLS | `IdentityLeastPrivilegeTests`, `DatabaseSecurityVerificationTests`, finance/tenant isolation |
| Files ACL | `FilesReadAclTests` |
| Finance / webhooks / concurrency | `SecurityAndFinanceRegressionTests`, `FinanceAndTenantIsolationTests`, `PaymobIntentionTests` |
| Capacity / AI / privacy | `CapacityPrivacyAndAiTests` |
| Reporting / retention | `ReportingAndFinancialAuditTests`, cleanup cases in finance/isolation |
| Architecture / providers | `ArchitectureBoundaryTests`, `ProviderRegistrationTests` |

These tests are **not** a substitute for: full browser E2E, live provider
sandbox, target-environment load test, or a PITR restore drill.

## Build

Approved SDK: **.NET 10.0.403** (`global.json`).

```bash
dotnet restore EduCore.slnx
dotnet build EduCore.slnx
```

## Local stack

```bash
docker compose up -d postgres s3mock
docker compose --profile setup run --rm migrate
docker compose --profile setup run --rm --no-deps configure-db
docker compose up --build -d
curl --fail http://localhost:8082/health/ready
```

Optional local HTTPS (Caddy on `:8443`):

```bash
docker compose -f docker-compose.yml -f docker-compose.https.yml --profile https up --build -d
curl -k --fail https://localhost:8443/health/ready
```

Details: `docs/operations/local-docker.md`, `docs/operations/local-https-staging.md`,
`docs/operations/database-provisioning.md`.

Copy `.env.example` into an approved secret store for non-local environments.
Production requires `Platform__ConnectionString` and, when `Providers__Mode=Live`,
complete provider configuration.

### Frontend-local payment path

Compose/Development default to `Providers__Mode=Sandbox` without Paymob
credentials → in-process `FakePaymentProvider` (no sockets, no charges). Point the
new frontend origin at `Auth__PublicWebBaseUrl` / `Cors__AllowedOrigins` (compose
defaults include `http://localhost:5173` for a local UI server).

### Load test (local only)

See `tools/performance/` and `docs/operations/performance-test-plan.md`. A local
passing run is not production performance-gate evidence.

## Configuration highlights

| Key | Purpose |
| --- | --- |
| `Platform__ConnectionString` | Runtime DB (`educore_app`); Production → `SSL Mode=VerifyFull` |
| `Platform__TrustForwardedHeaders` / `TrustedProxyNetworks` | Only behind a known proxy (Caddy/ALB) |
| `Auth__WebAuthn__*` | Platform MFA RP id/origins; bypass/test flags must be false in Production |
| `Auth__PublicWebBaseUrl` / `Cors__AllowedOrigins` | Real HTTPS origins in Production |
| `Providers__Mode` | `Disabled` \| `Sandbox` \| `Live` |

## What this repo does not include yet

- Purchased public domain / Route 53 / ACM / ALB proof
- Live SES/Paymob (and related) production secrets
- Documented PITR restore evidence against a managed database
- Automatic cloud deployment pipelines beyond build CI
