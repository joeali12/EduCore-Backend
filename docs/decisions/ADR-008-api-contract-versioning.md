# ADR-008 - REST API contract and versioning

- **Status:** Accepted for implementation (owner-approved 2026-10-27; production prerequisites in section 9.4)
- **Date:** 2026-10-27
- **Decision owner:** Project Owner (legal name not recorded in the repository)
- **Source authority:** Baseline section 8; section 19 requires this ADR
- **Traceability:** lines 526-614, 1319-1342

## 1. Context

The frontend, AI team, and data consumers need stable, versioned HTTP contracts.
The source defines REST conventions, status codes, Problem Details, cursor
pagination, and contract ownership, but only an example endpoint list.

## 2. Decision

### Baseline (pending ADR approval)

- **Base path:** `/api/v1` (line 530).
- **Naming:** plural resource names; consistent JSON camelCase (line 532).
- **Methods:** `PATCH` for partial changes only when semantics are clear; action
  endpoints for commands that are not simple resource updates, such as payment
  reversal (line 532).
- **Example endpoints** (lines 536-554): tenant creation/current tenant, staff
  invitations, students (list/create/get/patch), groups, enrollments, sessions,
  attendance, invoices, payments, payment reversals, finance report, AI jobs
  (submit/status).
- **Status codes** (lines 560-573): 200, 201 (+ `Location` where appropriate),
  202, 204, 400, 401, 403, 404, 409, 413, 422 (optional/consistent), 429, 500,
  503.
- **Error shape:** RFC 9457 Problem Details with `type`, `title`, `status`,
  `code`, `traceId`, and `errors` (lines 577-590). No stack traces, PostgreSQL
  constraint names, SQL syntax errors, secrets, or internal implementation
  details (line 592).
- **List shape:** `{ "items": [], "nextCursor": null, "hasMore": false }`
  (lines 598-604).
- **Pagination:** composite keyset cursors `(sort_column, id)` for large
  collections; document filtering/sorting; enforce server-side page-size caps
  (lines 596-606).
- **Contract ownership:** Backend owns the OpenAPI specification and behaviour
  within a released version; frontend reviews endpoint names, fields, errors,
  pagination, and auth assumptions; breaking changes require a versioning or
  migration plan; generated clients are optional (lines 610-614).
- **Contract visibility:** API changes must be visible in PRs and communicated
  before merge (line 614).

### Proposed recommendation (NOT approved)

None. The source selects the conventions. The items below are unresolved.

## 3. Consequences

- A consistent contract reduces frontend rework and enables a mock server before
  backend implementation.
- Cursor pagination avoids offset drift but makes random access and total counts
  harder; the source does not define total counts.
- Problem Details gives clients a stable error envelope, but an error-code
  catalogue is still needed for programmatic handling.
- URL-path versioning is simple but creates parallel endpoint maintenance when a
  new major version is introduced; the long-term versioning policy is not
  defined.
- The example endpoint list is not a complete API inventory; auth, session,
  CSRF, tenant switching, file upload/download, and platform-admin endpoints are
  absent.

## 4. Alternatives considered

- **Header or media-type versioning:** not addressed by the source; the base path
  `/api/v1` is the recorded choice.
- **Offset pagination:** implicitly superseded by composite keyset cursors for
  large collections (lines 420, 596-606).
- **Returning EF entities directly:** explicitly avoided (line 647).
- **Generated clients:** allowed only if the frontend agrees on the generator and
  language conventions (line 613).

**TBD:** record any alternatives that were actually considered before the ADR
is accepted.

## 5. Open decisions / TBD

| ID | Open item | Exact clarification needed |
|---|---|---|
| 008-A | 400 vs 422 | The source says 422 may be used consistently for semantic validation but must not be mixed arbitrarily (line 570). Which convention applies to which validation failures? |
| 008-B | 404 vs 403 disclosure | Line 567 says 404 covers "resource unavailable or not visible under the product's disclosure policy", but no disclosure policy is defined. For a cross-tenant or unauthorized resource, which status is returned? |
| 008-C | Error-code catalogue | What are the stable `code` values, naming convention, and mapping to HTTP statuses? |
| 008-D | Cursor format and direction | How is the composite cursor encoded (opaque base64? signed? encrypted?), how are sort values normalised, and how are invalid/tampered cursors rejected? Is the comparison generated per sort direction (`>` ascending, `<` descending), and how are null sort values ordered? See report P2-28. |
| 008-E | Sort/filter allow-list | Which fields are sortable/filterable per endpoint, and how are unindexed fields rejected? |
| 008-F | Page-size defaults | Lines 419-420 give "e.g., 25" and "e.g., 100"; confirm the actual default and hard maximum. |
| 008-G | Idempotency contract | What header name is used, which endpoints require it, what is the replay window, and what happens on a concurrent duplicate (return stored response vs 409)? |
| 008-H | Optimistic concurrency contract | The source returns 409 for `xmin` conflicts (line 568). Does the API expose `ETag`/`If-Match`, a version field, or neither? |
| 008-I | Auth/session endpoints | The endpoint list omits login, logout, session refresh, CSRF token, signup, tenant switching, password reset, and invitation acceptance. Approve the full inventory. |
| 008-J | OpenAPI generation | Code-first, spec-first, or maintained document? See ADR-001 item 001-F. |
| 008-K | Deprecation policy | How much notice is required, and what headers/docs announce deprecation? |
| 008-L | Rate-limit contract | Which headers (`Retry-After`, remaining quota) are returned on 429, and are limits exposed to clients? |
| 008-M | Request size limits | The source requires 413 and bounded bodies (lines 569, 854, 989) but gives no values. |
| 008-N | `traceId` source | Is `traceId` the OpenTelemetry trace ID, a separate correlation ID, or both? |
| 008-O | OpenAPI exposure | Is the OpenAPI document public, authenticated, or environment-restricted? The source does not say. |
| 008-P | Idempotency response snapshot | What is stored in the response snapshot, for how long (0.2 says 7 days), and how is PII minimised? See ADR-009. |

## 6. Security and operational impact

- The 404/403 decision affects tenant information disclosure and must be tested
  in the cross-tenant isolation suite (lines 474-483).
- Problem Details must not leak database or provider internals (line 592).
- Cookie-based auth requires CSRF protection on state-changing endpoints
  (ADR-005); the API contract must expose the token mechanism.
- Idempotency is required for payment creation and webhooks (line 795); the
  header/behaviour must be part of the contract.
- Rate limiting and request-size limits are security controls, not just
  performance controls (lines 989-993).

## 7. Review trigger

Revisit this ADR if:

- The frontend contract review changes endpoint shapes.
- A mobile or standalone API client is approved (D1 future extension).
- A breaking change requires a new major version.
- A new error category or idempotency requirement appears.
- OpenAPI tooling changes.

## 8. Traceability

- API standards: lines 526-614.
- Pagination: lines 417-423, 594-606.
- Tenant isolation tests: lines 474-483.
- Auth/session rules: lines 487-524 (ADR-005).
- Finance idempotency: lines 787-801 (ADR-007).
- ADR requirement: lines 1319-1342.
## 9. Owner acceptance record — 2026-10-27

**Status:** Accepted for implementation by the Project Owner on 2026-10-27.
**Approval record:** `OWNER-DECISION-ADDENDUM-2026-10-27.md` sections 1 and 7.
Sections 1-8 above are preserved.

### 9.1 Existing architecture text

The API uses `/api/v1`, explicit resource endpoints, standard HTTP status codes,
Problem Details, cursor pagination, stable error codes, idempotency for risky
operations, optimistic concurrency, and OpenAPI. Cross-tenant or unauthorized
resources must not disclose existence. Section 2 above is unchanged.

### 9.2 Owner-approved clarifications

- No bearer tokens are used by the web app; cookie/BFF sessions and CSRF are the
  authentication model.
- The load-test acceptance model also uses cookies and CSRF.
- Idempotency is required for payment creation and provider webhooks use
  provider-event deduplication.
- The API is versioned under `/api/v1`; breaking changes require a new version.

### 9.3 Implementation details

| Open item | Disposition |
|---|---|
| 008-A | Malformed syntax -> 400; semantic/business validation -> 422; authorization/authentication -> 401/403. |
| 008-B | Cross-tenant/unauthorized resources return 404 where disclosure would reveal existence. |
| 008-C | Error codes are stable uppercase snake case (for example `VALIDATION_FAILED`, `OVERPAYMENT_REJECTED`, `RESOURCE_NOT_FOUND`). |
| 008-D | Cursor is base64url JSON with sort key and direction, signed with HMAC-SHA256 and scoped to the endpoint; invalid signatures return 400. |
| 008-E | Sort/filter allow-lists are explicit per endpoint; unindexed fields are rejected. |
| 008-F | Default page size 25; maximum 100. |
| 008-G | `Idempotency-Key` header; required for payment creation; seven-day replay; duplicate completed returns stored outcome; in-progress returns 409. |
| 008-H | `ETag`/`If-Match` use the `xmin` concurrency token where exposed; conflicts return 409. |
| 008-I | Auth/session endpoints include CSRF, login, logout, session, switch-tenant, forgot/reset password, invitation accept, and invitation create. |
| 008-J | Code-first OpenAPI generated by the API and exposed only in Development by default. |
| 008-K | Deprecation uses `Deprecation`/`Sunset` headers; minimum notice is a future owner policy. |
| 008-L | 429 responses include `Retry-After`; quota headers are exposed only where configured. |
| 008-M | JSON request body limit 1 MB; import upload limit 25 MB; export downloads stream. |
| 008-N | `traceId` is the OpenTelemetry trace ID; a correlation ID is accepted as a fallback. |
| 008-O | OpenAPI is Development-only by default; production exposure is a configuration decision. |
| 008-P | Idempotency snapshots are minimal JSON responses without secrets/PII, retained seven days. |

### 9.4 Remaining TBD / external prerequisites

- No contract tests or generated-client validation were run.
- The deprecation-notice duration and production OpenAPI exposure require owner
  policy.
- Cursor HMAC key rotation is not automated.

### 9.5 Acceptance effect

Accepted for implementation. API compatibility evidence remains a release gate.
