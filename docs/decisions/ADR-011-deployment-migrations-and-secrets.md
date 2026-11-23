# ADR-011 - Deployment, migrations, and secrets

- **Status:** Accepted for implementation (owner-approved 2026-10-27; production prerequisites in section 9.4)
- **Date:** 2026-10-27
- **Decision owner:** Project Owner (legal name not recorded in the repository)
- **Source authority:** Binding D2 and D4; baseline sections 0.3, 14; section 19 requires this ADR
- **Traceability:** lines 34, 36, 65-74, 1054-1103, 1319-1342

## 1. Context

EduCore must deploy a modular monolith as containers on an unspecified provider,
with managed PostgreSQL, S3-compatible object storage, provider-agnostic
configuration, controlled migrations, and secrets outside source control.
Hosting provider, region, CI platform, and secret manager are intentionally not
selected.

## 2. Decision

### Binding input (D2)

- **Modular monolith**, no microservices (line 34).
- **Docker** for development, test, and production (line 34).
- **Managed PostgreSQL** with backups, restore, monitoring, and HA per budget
  (line 34).
- **No Kubernetes in phase 1** (line 34).
- **API and background worker** are logically separate and may run as two
  managed services when needed (line 34).
- **Hosting provider and region are not selected**; build provider-agnostic with
  containers and environment-based configuration only (line 34).

### Binding input (D4)

- **S3-compatible object storage**; provider not selected; code against an
  S3-compatible abstraction; never store files as `BLOB`/`JSONB`; metadata in
  PostgreSQL; signed URLs; validate type/size; enforce access control; define
  deletion/retention (line 36).

### Baseline (pending ADR approval)

- **Configuration:** all environment-specific values (connection strings, bucket
  names, endpoints, provider keys, webhook secrets) from environment variables
  or the platform secret manager; no provider names or URLs in code; secrets
  never in source control (line 69).
- **Containers:** one Dockerfile for API and worker (same image, different entry
  command); local `docker-compose` includes PostgreSQL 17 and MinIO; health
  endpoints `/health/live` and `/health/ready` work on any container platform
  (line 70).
- **Interfaces/mocks:** `IPaymentProvider`, `IEmailProvider`, `ISmsProvider`,
  `IObjectStorage`; deterministic mock/in-memory adapters selected by
  configuration; provider-specific code only in Infrastructure adapters (line
  71).
- **Webhooks:** payment webhook endpoint built and tested against the mock
  (signature verification, idempotency, replay protection) (line 72).
- **Contract tests:** each interface has a shared suite that every adapter must
  pass (line 73).
- **Readiness rule:** production deployment is blocked until a real adapter has
  passed contract tests in the provider's sandbox (line 74). **This conflicts
  with the MVP mock-only decision; see ADR-007 and review finding B-01.**
- **Environments** (lines 1056-1063): Local (Docker Compose PostgreSQL 17,
  synthetic seed, .NET User Secrets excluded from Git); CI (build/test on every
  PR with Testcontainers PostgreSQL); Staging (production-like managed
  PostgreSQL, isolated non-production data); Production (restricted access,
  managed secrets, WAL/PITR backups, monitoring, release approvals).
- **No production PII in development/staging** without a documented and approved
  masking process (line 1063).
- **CI pipeline** (lines 1065-1079): restore; Release build; unit +
  `NetArchTest`; integration tests with Testcontainers; EF Core migration bundle
  generation/validation; format/style/static analysis; dependency and secret
  scanning; image build; OpenAPI artifact; migrate/deploy staging; smoke and
  contract tests; approval; migrate/deploy production; post-deployment checks.
- **Migrations** (lines 1081-1091):
  - **never** run `Database.MigrateAsync()` automatically in `Program.cs` in
    production;
  - execute EF Core Migration Bundles as an explicit gated CI/CD step;
  - use Expand-and-Contract for breaking changes;
  - create large indexes with `CREATE INDEX CONCURRENTLY`, outside a transaction
    block (`suppressTransaction: true`);
  - set a strict `lock_timeout` (example `5s`) so migrations fail fast;
  - version integration events independently of table shapes.
- **Production topology** (lines 1093-1102): HTTPS ingress/load balancer; two or
  more stateless API replicas when availability justifies; managed PostgreSQL 17
  with HA, backups, and PgBouncer; object storage; managed secret storage;
  centralized logs/metrics/traces; separate worker deployment when needed.
- **Backups/recovery:** see ADR-012.

### Proposed recommendation (NOT approved)

None. The source selects the deployment model and leaves the provider open. The
open items below must not be filled by assumption.

## 3. Consequences

- Container/provider agnosticism preserves portability but defers concrete
  operational choices (region, HA, network, secret manager).
- One image for API and worker simplifies builds; the entry command and
  configuration must be carefully separated.
- Migration bundles add a deployment step and require database role/credential
  separation; they prevent startup races but introduce pipeline coupling.
- Expand-and-Contract increases the number of releases for breaking schema
  changes.
- Mock adapters allow development without vendors but conflict with the
  production readiness rule until resolved (see B-01).
- Data masking is required before staging can use realistic data.

## 4. Alternatives considered

- **Kubernetes:** explicitly excluded in phase 1 (line 34).
- **Microservices:** explicitly excluded (line 34).
- **Automatic `Database.MigrateAsync()` at startup:** explicitly prohibited for
  production (line 1084).
- **Managed container platform vs VM-based deployment:** not selected (line 192).
- **GitHub Actions vs organization-standard CI:** not selected (line 185).
- **Hosting provider/region, managed PostgreSQL, PgBouncer, HA, secret manager:**
  not selected (lines 34, 42, 1398).

**TBD:** record the actual alternatives and rationale before acceptance.

## 5. Open decisions / TBD (blocking)

| ID | Open item | Exact clarification needed |
|---|---|---|
| 011-A | Hosting provider and region | Which provider/region, and what data-residency obligations apply? D2 and Section 21 item 3 leave this open. |
| 011-B | Managed PostgreSQL/HA/PgBouncer | Which managed service, HA topology, backup/PITR configuration, and pooling mode? |
| 011-C | CI platform | GitHub Actions or organization-standard CI (line 185)? |
| 011-D | Container registry/image signing | Which registry, and are image signing/SBOM required in addition to scanning? |
| 011-E | Secret manager | Which platform secret manager/vault, and how are secrets rotated? |
| 011-F | Domains/TLS | Which domains, certificates, and same-site layout (ADR-005) are approved per environment? |
| 011-G | Database roles | Define application, migration, reporting, and platform roles, ownership, grants, and connection strings (ADR-004). |
| 011-H | Migration bundle execution | Where is the bundle stored, which identity runs it, how is it approved, and how are failures handled? |
| 011-I | Rollback/down migrations | Is rollback a down migration, a forward fix, or a restore? The source requires a rollback rehearsal (line 1381) but not a policy. |
| 011-J | Expand-and-Contract ownership | Who approves the expand/backfill/contract plan for each breaking change? |
| 011-K | Staging data masking | What masking process is approved before production-like data is used? |
| 011-L | Configuration validation | How are missing/invalid environment variables detected at startup? |
| 011-M | Object storage adapter | Which S3-compatible provider (if any) is real in production, and how does the mock/in-memory adapter behave? See B-01. |
| 011-N | Production readiness rule | Resolve the conflict between "no real provider in the MVP" (line 35) and "production deployment is blocked until a real adapter passes sandbox tests" (line 74), including email/SMS and object storage. |
| 011-O | Worker deployment | When is the worker split into a separate managed service, and how is it scaled? |
| 011-P | Backup/restore ownership | Who can initiate restore, and how is PITR rehearsed? See ADR-012. |
| 011-Q | Image base/hardening | Base image, target architecture, non-root/read-only filesystem, and vulnerability gates (ADR-001). |
| 011-R | Incident response/credential rotation | The security baseline requires documented procedures (line 1002); ownership and location are TBD. |

## 6. Security and operational impact

- Secrets must never be committed or baked into images; environment/secret
  manager injection is mandatory (lines 69, 190).
- The application database role must not own tables or have `BYPASSRLS`
  (ADR-004).
- Migration bundles need a separate, tightly controlled credential.
- Images and dependencies must be scanned (line 996); registry access must be
  restricted.
- TLS is required for HTTP and PostgreSQL (`SslMode=VerifyFull` where supported)
  (line 990).
- Staging/production data separation and masking are required (line 1063).
- Health endpoints must not expose secrets or connection strings.
- Rollback and PITR must be rehearsed before production (lines 1381, 1119).

## 7. Review trigger

Revisit this ADR if:

- A hosting provider/region or managed PostgreSQL service is selected.
- CI/CD or secret-management standards change.
- A migration causes downtime or data loss.
- A real provider adapter is introduced.
- Data-residency or compliance requirements change.
- The worker needs independent scaling.

## 8. Traceability

- Binding D2/D4: lines 34, 36.
- Provider-agnostic rules: lines 65-74.
- Environments/CI/CD: lines 1054-1091.
- Production topology: lines 1093-1102.
- Open hosting item: line 1398.
- ADR requirement: lines 1319-1342.
## 9. Owner acceptance record — 2026-10-27

**Status:** Accepted for implementation by the Project Owner on 2026-10-27.
**Approval record:** `OWNER-DECISION-ADDENDUM-2026-10-27.md` sections 4 and 8.
Sections 1-8 above are preserved.

### 9.1 Existing architecture text

D2 requires provider-agnostic containers and no Kubernetes prerequisite. D4
requires private object storage, metadata in PostgreSQL, signed URLs, validation,
access control, and retention. Production is blocked until real adapters pass
sandbox tests. Migrations are versioned, reviewed, expand-and-contract where
needed, and never automatically applied at application startup. Secrets are not
baked into images. Section 2 above is unchanged.

### 9.2 Owner-approved clarifications

- Hosting: AWS `me-central-1` (UAE), containers, managed PostgreSQL, S3,
  CloudFront, SES, Secrets Manager, CloudWatch, and a managed container service.
- No Kubernetes.
- Real Paymob, SES, SMS Misr, Meta WhatsApp Cloud API, S3/CloudFront, and OpenAI
  adapters are required for launch. D3's mock-only sentence is superseded; its
  safety requirements remain.
- No paid resource may be created before a cost estimate and explicit owner
  authorization.
- CI: GitHub Actions.

### 9.3 Implementation details

| Open item | Disposition |
|---|---|
| 011-A | AWS `me-central-1`; data residency subject to legal review. |
| 011-B | RDS for PostgreSQL 17, Multi-AZ for production, PITR enabled; no PgBouncer initially. |
| 011-C | GitHub Actions build/scan workflow; deployment jobs disabled until authorization. |
| 011-D | Amazon ECR with scan-on-push; image signing/SBOM is a follow-up. |
| 011-E | AWS Secrets Manager; environment variables at runtime; no secrets in images or repository. |
| 011-F | Same-site BFF on HTTPS; ACM certificates and Route 53 DNS are provisioning prerequisites. |
| 011-G | `educore_owner`, `educore_app`, `educore_platform`; optional `educore_report`; connection strings separate. |
| 011-H | Migration bundle is stored as a versioned artifact and run as a one-off ECS task by `educore_owner` after approval. |
| 011-I | Forward-fix is the default rollback; a restore is used only for catastrophic failure. |
| 011-J | Expand/backfill/contract is owned by the backend lead and reviewed per change. |
| 011-K | Staging data must be synthetic or masked; no production PII in staging. |
| 011-L | Startup configuration validation fails fast for missing required production settings. |
| 011-M | S3 in production; MinIO for local development; disabled/null adapter fails safely. |
| 011-N | Real adapters are required for launch; sandbox verification precedes live credential enablement. |
| 011-O | Worker runs as a separate ECS service on the same image family. |
| 011-P | Restore authority is defined in ADR-012. |
| 011-Q | Non-root Linux images; read-only filesystem where supported; vulnerability scanning. |
| 011-R | Incident/secret-rotation procedures are documented in `docs/operations/`. |

### 9.4 Remaining TBD / external prerequisites

- AWS account, cost estimate, explicit provisioning authorization, domains,
  certificates, and budget alerts are not present.
- Provider accounts, credentials, sandbox verification, and production access
  approvals are not present.
- No deployment, migration application, image build/push, or secret creation has
  occurred.
- Data-residency and legal review remain outstanding.

### 9.5 Acceptance effect

Accepted for implementation. No cloud resource or production deployment is
authorized by this ADR.
