# ADR-001 - .NET runtime and platform baseline

- **Status:** Accepted for implementation (owner-approved 2026-10-27; production prerequisites in section 9.4)
- **Date:** 2026-10-27
- **Decision owner:** Project Owner (legal name not recorded in the repository)
- **Source authority:** Baseline stack, section 3.1; suggested ADR list, section 19
- **Traceability:** lines 8-10, 169-193, 1319-1342, 1429-1434

## 1. Context

EduCore is a C# backend with a modular-monolith architecture, a relational
PostgreSQL data store, and a requirement for automated unit, architecture,
integration, contract, and load testing. The source document proposes a specific
runtime and tooling baseline.

## 2. Decision

### Baseline (pending ADR approval)

The source records these as the baseline stack (lines 169-193):

- **Language and runtime:** C# on **.NET 10 LTS**; keep patch versions current
  (lines 8, 174).
- **HTTP API:** ASP.NET Core Web API (line 175).
- **Data access:** EF Core 10 with the Npgsql provider for command/domain
  persistence and migrations; Dapper for high-throughput read/reporting queries
  (line 177).
- **API contract:** OpenAPI (line 178).
- **Validation:** FluentValidation **or** a consistent built-in validation
  strategy; the choice is not made (line 179).
- **Unit tests:** xUnit, including `NetArchTest` boundary tests (line 180).
- **Integration tests:** xUnit + Testcontainers for PostgreSQL (line 181).
- **Logs:** `ILogger<T>` with structured logging; Serilog only if its sinks or
  features are needed (line 182).
- **Telemetry:** OpenTelemetry, including Npgsql instrumentation (line 183).
- **Local containers:** Docker Compose (line 184).
- **CI/CD:** GitHub Actions **or** organization-standard CI; not selected
  (line 185).
- **Load testing:** k6 or an equivalent repeatable tool (line 191).
- **Containers in production:** managed container platform or VM-based
  deployment initially; Kubernetes is not a prerequisite (line 192).

### Proposed recommendation (NOT approved)

None. The source does not provide a basis for recommending a runtime change, and
this review must not reopen the baseline.

## 3. Consequences

- The stack is supported by a single LTS runtime and a single primary database
  provider, reducing runtime variability.
- EF Core 10 and Npgsql versions are coupled; upgrades must be evaluated
  together.
- Testcontainers requires a container runtime in CI and local development.
- OpenTelemetry and OpenAPI require exporter/generator choices that the source
  does not make.
- Choosing FluentValidation versus built-in validation affects package
  dependencies and must be decided before the first validation implementation.

## 4. Alternatives considered

The source does not record alternatives for the runtime or test stack. This ADR
does not invent them. The only alternatives explicitly rejected elsewhere are
architectural (microservices, Kubernetes, Kafka, Redis by default), not runtime
alternatives.

**TBD:** the decision owner must record any alternatives that were actually
considered before this ADR is accepted.

## 5. Open decisions / TBD

| ID | Open item | Exact clarification needed |
|---|---|---|
| 001-A | Exact .NET SDK version and patch-update cadence | Which .NET 10 SDK feature band/patch is the baseline, and what is the update policy? "Keep patch versions current" is a principle, not a pinned version. |
| 001-B | Container base images | Which SDK/runtime base images, Linux distribution, and target CPU architecture are approved? |
| 001-C | CI platform | GitHub Actions or an organization-standard CI? The source allows either. |
| 001-D | Validation library | FluentValidation or built-in validation? The source allows either but requires one consistent strategy. |
| 001-E | Serilog | Is Serilog required, or is `ILogger<T>` sufficient for the MVP? |
| 001-F | OpenAPI generation | Code-first generation, spec-first, or a maintained document? The source requires OpenAPI but not the mechanism. |
| 001-G | Container hardening | The source requires image scanning but does not define non-root execution, read-only filesystems, or image-signing requirements. Confirm whether these are in scope. |

## 6. Security and operational impact

- .NET patch currency is a security requirement in spirit (line 174); the exact
  servicing process is not defined.
- Dependency and container-image scanning are required (line 996), but scanning
  tools and gates are not selected.
- Secrets must not be baked into images (lines 69, 190).
- CI must run unit, architecture, integration, and migration validation steps
  (lines 1065-1079); the CI platform choice affects how those gates are
  implemented.

## 7. Review trigger

Revisit this ADR if:

- .NET 10 leaves support or a required patch is unavailable.
- Npgsql/EF Core 10 compatibility requires a runtime change.
- The organization standardises CI or container base images.
- The MVP moves to a runtime that cannot use the selected LTS.

## 8. Traceability

- Primary stack: lines 8-10.
- Baseline stack table: lines 169-193.
- CI pipeline: lines 1065-1079.
- ADR requirement: lines 1319-1342.
- Final recommendation: lines 1431-1434.
## 9. Owner acceptance record — 2026-10-27

**Status:** Accepted for implementation by the Project Owner on 2026-10-27.
**Approval record:** `OWNER-DECISION-ADDENDUM-2026-10-27.md` sections 4 and 8.
Sections 1-8 above are the preserved architecture/review text.

### 9.1 Existing architecture text

The source baseline is C# on .NET 10 LTS, ASP.NET Core, EF Core 10 + Npgsql,
Dapper for reporting reads, OpenAPI, structured logging, OpenTelemetry, Docker
Compose, GitHub Actions or organisation-standard CI, and containers without
Kubernetes. The source says to keep patch versions current. Section 2 above is
unchanged.

### 9.2 Owner-approved clarifications

- This is a real production release, not a mock-only pilot, and no cloud
  resources or credentials have been authorized for creation in this task.
- The complete v2.1 architecture is approved; Section 0.1 controls.
- The owner instruction for this implementation task is that no test project is
  added and no test is run unless the owner explicitly requests it. The
  architecture's testing requirements remain future release gates.

### 9.3 Implementation details

| Open item | Disposition |
|---|---|
| 001-A | Baseline is .NET SDK **10.0.403**, target `net10.0`; patch updates are applied monthly and for security releases. |
| 001-B | Linux x64 containers from `mcr.microsoft.com/dotnet/sdk:10.0` and `mcr.microsoft.com/dotnet/aspnet:10.0`; run as a non-root user. |
| 001-C | GitHub Actions, with build and static checks only; deployment jobs are not enabled. |
| 001-D | Built-in validation and explicit application guards; no additional validation framework is introduced. |
| 001-E | `ILogger<T>` plus OpenTelemetry; Serilog is not required. |
| 001-F | Code-first OpenAPI generation through the ASP.NET Core OpenAPI package. |
| 001-G | Non-root execution and read-only-friendly containers are implemented; image scanning is a CI gate; image signing/SBOM attestation remains a release-hardening follow-up. |

Pinned implementation versions: EF Core 10.0.14, Npgsql EF provider 10.0.3,
Dapper 2.1.89, OpenTelemetry 1.20.1. Package versions are centrally managed.

### 9.4 Remaining TBD / external prerequisites

- Production image digests, registry, signing, SBOM attestation, and CI secret
  configuration are not established because no registry or cloud account is
  authorized.
- Test suites and architecture tests are intentionally absent for this task,
  per the owner instruction. Their absence is not evidence that the release
  gates pass.
- The exact future test framework versions and NetArchTest rule catalogue remain
  release-engineering decisions.

### 9.5 Acceptance effect

Accepted for implementation. This does not certify a production deployment,
container hardening audit, or test completion.
