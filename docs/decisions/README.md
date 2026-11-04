# EduCore Architecture Decision Records

**Status:** Owner-approved for implementation on **2026-10-27** by the
**Project Owner**. No legal name is recorded in the repository. The approval
record is [`OWNER-DECISION-ADDENDUM-2026-10-27.md`](OWNER-DECISION-ADDENDUM-2026-10-27.md).

**Source:** `EduCore_Backend_Architecture_v2_1_merged.md` (v2.1). The complete
v2.1 document is approved; Section 0.1 (D1-D8) controls wherever the document
says it takes precedence. The source document was not modified.

**Source SHA-256:**
`07024b761a30572fdb37b72516796fdbd3e65c1bb4dcb57f8d257479c0a517e8`.

## Governance

- ADRs are accepted individually before the first phase that depends on them.
- An accepted ADR separates existing architecture text, owner-approved
  clarifications, implementation details, and remaining external prerequisites.
- Residual TBDs do not reopen an accepted decision unless the ADR says they
  block. They are listed so production claims cannot outrun evidence.
- The architecture source remains byte-for-byte unchanged.
- No deployment, paid cloud resource, live provider message, real card charge,
  or production credential is authorized by this directory.

### Phase gates

| Gate | ADRs accepted |
|---|---|
| Before Phase 1 | ADR-001, ADR-002, ADR-003, ADR-006, ADR-008, ADR-009, ADR-010, ADR-011, ADR-012, ADR-015 |
| Before Phase 2 | ADR-004, ADR-005 |
| Before Phase 5 | ADR-007 |
| Before Phase 6 | ADR-014 |
| Before Phase 7 | ADR-013 |

All 15 ADRs now carry an owner acceptance record, because implementation work
has begun in phase order. "Accepted" means the architecture decision is
authorized; it does not mean the production evidence in section 9.4 of each ADR
exists.

## Status legend

| Status | Meaning |
|---|---|
| `Accepted for implementation` | Approved by the Project Owner on 2026-10-27; implementation may proceed under the listed external prerequisites. |
| `Draft` | Historical pre-approval state. Not used after 2026-10-27. |
| `Superseded` | Replaced by a later dated decision. Not currently used. |

## Index

| ADR | Title | Status | Acceptance basis |
|---|---|---|---|
| [ADR-001](ADR-001-dotnet-runtime.md) | .NET runtime and platform baseline | Accepted for implementation | Addendum §4, §8 |
| [ADR-002](ADR-002-postgresql-and-efcore-data-access.md) | PostgreSQL 17 and EF Core 10 + Dapper | Accepted for implementation | Addendum §4, §5 |
| [ADR-003](ADR-003-modular-monolith-and-schema-isolation.md) | Modular monolith and schema isolation | Accepted for implementation | Addendum §2, §4 |
| [ADR-004](ADR-004-multi-tenancy-defense-in-depth.md) | Multi-tenancy defense in depth (EF filters + RLS) | Accepted for implementation | Addendum §3, §8 |
| [ADR-005](ADR-005-authentication-authorization.md) | Authentication and authorization (BFF cookie sessions) | Accepted for implementation | Addendum §2, §3, §9 |
| [ADR-006](ADR-006-relational-jsonb-modeling-and-indexes.md) | Relational + JSONB modeling and indexes | Accepted for implementation | Addendum §5, §8 |
| [ADR-007](ADR-007-financial-acid-consistency.md) | Financial scope and ACID consistency | Accepted for implementation | Addendum §5 |
| [ADR-008](ADR-008-api-contract-versioning.md) | REST API contract and versioning | Accepted for implementation | Addendum §1, §7 |
| [ADR-009](ADR-009-async-jobs-and-outbox-skip-locked.md) | Async jobs, outbox, SKIP LOCKED | Accepted for implementation | Addendum §4, §7 |
| [ADR-010](ADR-010-observability.md) | Observability and operations | Accepted for implementation | Addendum §7, §8 |
| [ADR-011](ADR-011-deployment-migrations-and-secrets.md) | Deployment, migrations, and secrets | Accepted for implementation | Addendum §4, §8 |
| [ADR-012](ADR-012-backup-pitr-recovery.md) | Backup, PITR, and recovery | Accepted for implementation | Addendum §6, §7 |
| [ADR-013](ADR-013-ai-integration-boundary.md) | AI integration boundary | Accepted for implementation | Addendum §4, §6 |
| [ADR-014](ADR-014-data-engineering-integration.md) | Data engineering integration | Accepted for implementation | Addendum §2, §8 |
| [ADR-015](ADR-015-performance-targets.md) | Performance targets and load testing | Accepted for implementation | Addendum §7 |

## Records

- [Owner decision addendum](OWNER-DECISION-ADDENDUM-2026-10-27.md) — controlling
  record of the 2026-10-27 approval, Q1-Q28 answers, and external prerequisites.
- [Decision package](DECISION-PACKAGE-2026-10-27.md) — decision inventory, now
  resolved by the addendum.
- [Review report](REVIEW-2026-10-27.md) — historical pre-approval findings. Its
  blockers are resolved or explicitly carried as external prerequisites; it is
  not itself an approval.
- [Implementation plan](../plans/2026-10-27-educore-implementation.md).
- [Data dictionary draft](../data-dictionary-draft.md) — implementation draft
  requiring Project Owner approval before the first migration is applied.

## Change control

- Only the Project Owner may accept an ADR or reopen an accepted decision.
- A production-gating TBD remains a gate until its evidence is recorded.
- The architecture source is preserved; clarifications are recorded in the
  addendum and ADR section 9, not by editing the source.
