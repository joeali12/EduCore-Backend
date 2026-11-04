# ADR-005 - Authentication and authorization (BFF cookie sessions)

- **Status:** Accepted for implementation (owner-approved 2026-10-27; production prerequisites in section 9.4)
- **Date:** 2026-10-27
- **Decision owner:** Project Owner (legal name not recorded in the repository)
- **Source authority:** Binding D1; baseline sections 6.3, 7; section 19 requires this ADR
- **Traceability:** lines 33, 455-524, 1197-1208, 1319-1342

## 1. Context

The MVP is a same-site web application. The source chooses a Backend-for-Frontend
(BFF) model with server-side sessions identified by secure cookies, rather than
exposing JWTs to browser JavaScript. Authorization is membership- and
permission-based, with `permissionsVersion` checked on every request so role
changes take effect immediately.

## 2. Decision

### Binding input (D1)

- **Web BFF with secure cookies** for the MVP: `HttpOnly`, `Secure`, `SameSite`;
  CSRF protection where needed; **never** store access tokens in Local Storage
  (line 33).
- **Sessions are server-side** (section 7.1); tenant context and
  `permissionsVersion` are verified against active membership on each request
  (line 33).
- **OAuth/OIDC or short-lived JWT + refresh-token rotation** is added only when a
  mobile app or standalone API clients are required; not in the MVP (line 33).

### Baseline (pending ADR approval)

- **Same-site deployment:** frontend and API must be on the same site (for
  example `app.example.com` and `api.example.com`, or the same origin behind a
  reverse proxy) for `SameSite` cookies; a frontend BFF forwards the cookie
  unchanged (line 491).
- **Session store:** PostgreSQL `identity.sessions` with hashed session
  identifier, `user_id`, active `tenant_id`, `permissions_version`, `created_at`,
  `last_seen_at`, `idle_expires_at`, `absolute_expires_at`, `revoked_at`, and
  coarse device/IP metadata; only a **hash** of the session identifier is stored;
  no Redis for sessions (line 493).
- **Cookie:** `HttpOnly`, `Secure`, `SameSite=Lax` (`Strict` where UX allows),
  `__Host-` prefix, `Path=/`, no `Domain`, opaque random value with at least
  128 bits of entropy from a cryptographic RNG (line 494).
- **Lifetime:** sliding idle timeout and fixed absolute timeout, configurable;
  starting defaults **60 minutes idle, 12 hours absolute**; issue a new session
  identifier on login and on any privilege or tenant-context change to prevent
  fixation (line 495).
- **CSRF:** anti-forgery token **or** a custom request header that browsers
  cannot send cross-site without a CORS preflight, on every state-changing
  request (`POST`, `PUT`, `PATCH`, `DELETE`), in addition to `SameSite`; CORS
  with an explicit origin allow-list and credentials only for approved origins;
  no wildcard origins with credentials (line 496).
- **Authorization on every request:** load the session; check expiry/revocation;
  verify membership is active; compare session `permissions_version` with the
  membership's current value; any role/permission change increments the version
  (line 497).
- **Revocation:** logout, password change, account disablement, and membership
  removal revoke relevant sessions (`revoked_at`); provide "revoke all my
  sessions" (line 498).
- **Password security:** hash with ASP.NET Core `IPasswordHasher<T>` (PBKDF2
  with a high iteration count) **or** `Argon2id`; never store plaintext or
  reversibly encrypted passwords; apply login rate limiting and lockout/back-off
  per account and per IP (line 499).
- **Prohibitions:** no tokens in Local Storage or Session Storage; no session
  identifiers in URLs; do not log cookies (line 500).
- **Future extension (not MVP):** if mobile/standalone clients are approved, add
  OAuth2/OIDC or short-lived access JWTs (5-10 minutes) with refresh-token
  rotation, family tracking, and reuse detection in a new ADR; keep the
  membership + `permissionsVersion` logic shared (line 501).
- **Required flows** (lines 503-514): signup/account creation policy; login,
  tenant switching, logout; email or phone verification **if required**;
  password reset with expiring, single-use hashed tokens; staff invitation and
  acceptance; session revocation (single and all); account disablement; rate
  limiting and brute-force monitoring; **optional** MFA for platform
  administrators and high-risk roles; audit logging for privileged account and
  permission changes.
- **Authorization model** (lines 455-472): permissions grouped into roles;
  example permissions include `students.read/create/update/archive`,
  `groups.manage`, `attendance.read/record/correct`,
  `finance.read/invoices.create/payments.record/payments.reverse`,
  `staff.invite/manage`, `reports.read`, `subscription.manage`; authorization
  must account for tenant membership, role/permission, resource ownership/state,
  separation of duties for sensitive finance operations "where required", and
  platform-admin privileges distinct from tenant admins.
- **Avoid** (lines 516-522): secrets/tokens in logs; account-existence
  enumeration; trusting frontend role names or `tenantId`; one long-lived bearer
  token as a substitute for session lifecycle; platform administrators with
  implicit unaudited access.

### Proposed recommendation (NOT approved)

None. The source selects the authentication model. The open items below are
security decisions that must be made by the authorized owner.

## 3. Consequences

- Browser JavaScript never sees an access token, reducing XSS token theft.
- Server-side sessions add a database read/write per request (or a cache, which
  is not in the MVP) and require cleanup.
- Cookie-based auth requires a same-site deployment and a CSRF mechanism.
- Immediate revocation and permission changes are possible through
  `permissions_version`.
- The MVP cannot serve a mobile app or standalone API client without a future
  ADR, as D1 requires.
- Optional MFA is not a launch requirement unless the owner makes it one.
- Password hashing choice affects package dependencies and CPU cost.

## 4. Alternatives considered

- **JWT access token + refresh-token rotation:** explicitly deferred to a future
  mobile/standalone-client ADR; not MVP (D1, lines 33, 501).
- **OAuth/OIDC:** future extension, not MVP (D1).
- **Access tokens in Local Storage/Session Storage:** explicitly prohibited
  (lines 33, 500).
- **Redis session store:** explicitly prohibited for sessions (line 493).
- **One long-lived bearer token:** explicitly an anti-pattern (line 521).
- **Trusting a client-provided tenant/role:** explicitly prohibited (lines 453,
  520).

**TBD:** record any additional alternatives that were actually considered before
acceptance.

## 5. Open decisions / TBD (blocking)

| ID | Open item | Exact clarification needed |
|---|---|---|
| 005-A | Signup/account creation policy | Line 505 lists a signup policy but does not define it. Who can create an account, is email/phone verification required, and how is the first tenant/owner created? This blocks the first vertical slice (lines 1300-1302). |
| 005-B | Role/permission matrix | Which roles exist for private teachers and centers (owner, teacher, secretary, etc.), and which permissions does each hold? The source gives example permissions (lines 459-465) but no matrix. |
| 005-C | Tenant switching | What is the flow for a user with multiple memberships to switch active tenant, and how is the session identifier rotated? |
| 005-D | Invitations | What is the invitation token lifetime/storage, who may invite, how are existing users handled, and what are seat/limit rules? |
| 005-E | Password hasher | `IPasswordHasher<T>` (PBKDF2) or Argon2id? The source allows either (line 499). |
| 005-F | CSRF mechanism | Anti-forgery token or custom request header? The source allows either (line 496). |
| 005-G | Session identifier hash | Which hash algorithm and parameters protect session identifiers at rest? |
| 005-H | Password policy | Minimum length/complexity, breach-list checks, reuse policy, and reset token TTL are not defined. |
| 005-I | Email/phone verification | Is verification required in the MVP? Line 507 says "if required"; the mock email/SMS adapters cannot deliver real messages (see ADR-011). |
| 005-J | MFA scope | Is MFA required for platform administrators or high-risk roles in the MVP? Line 513 says "optional". |
| 005-K | Rate limits/lockout | What are the login, password-reset, and invitation rate limits and lockout/back-off values? |
| 005-L | `permissionsVersion` mismatch | When the session version and membership version differ, return 401 or 403, revoke the session, or re-establish the session context? Does editing a role definition increment every affected membership's version, and is the old session identifier revoked? Define the exact response and transactional update rule (lines 447, 480, 495, 497). See report P2-27. |
| 005-M | Account disablement | What triggers disablement, who can perform it, and how are all sessions revoked? |
| 005-N | Account enumeration | Which responses are returned for login, signup, password reset, and invitation to avoid revealing whether an account exists? |
| 005-O | Platform administrator | Does the MVP include platform administrators? If yes, how are they provisioned, authenticated, authorized, audited, and separated from tenant admins? |
| 005-P | Separation of duties | Which finance operations require separation of duties ("where required", line 471)? |
| 005-Q | Session cleanup | Expired/revoked sessions are retained 30 days by provisional default (0.2); confirm the job and deletion rule. |
| 005-R | Cookie name/domain | Approve the cookie name and deployment domain assumptions; `__Host-` requires no `Domain` attribute and `Path=/`. |
| 005-S | CORS origins | Which origins are approved per environment? |
| 005-T | Audit events | Which authentication/authorization events are audited, and does an audit failure block the operation? See ADR-004. |
| 005-U | Parent role future | D5 requires roles/permissions that can later add a parent role without rebuilding identity. Confirm the extensibility constraint before the role schema is fixed. |

## 6. Security and operational impact

- This ADR is security-critical. Mistakes can cause session theft, fixation,
  CSRF, privilege escalation, account enumeration, or cross-tenant access.
- Session data and password hashes require encryption at rest/backups and
  least-privilege database access.
- Login and password-reset endpoints need rate limiting and monitoring for
  brute-force/credential-stuffing (lines 499, 512).
- Cookies must never be logged; error responses must not reveal account
  existence (lines 518-519).
- `permissionsVersion` changes must be transactional with membership/role
  updates, or a revoked user may retain access.
- Platform administrators require explicit audit and policy; no implicit access
  (line 522).
- The mock email/SMS adapters affect verification and password-reset delivery in
  any production-like environment (see ADR-011).

## 7. Review trigger

Revisit this ADR if:

- A mobile app or standalone API client is approved (D1 future extension).
- MFA becomes mandatory or a platform-admin console is introduced.
- A security incident or penetration test finds a session/CSRF/authorization
  defect.
- Password-hashing guidance changes.
- A parent role is added (D5 future).
- Session-store load affects the performance target.

## 8. Traceability

- Binding D1: line 33.
- Authorization model: lines 455-472.
- BFF session architecture: lines 487-501.
- Required flows: lines 503-514.
- Avoid list: lines 516-522.
- Tenant context verification: lines 443-453.
- Isolation tests: lines 474-483.
- First vertical slice: lines 1296-1311.
- ADR requirement: lines 1319-1342.
## 9. Owner acceptance record — 2026-10-27

**Status:** Accepted for implementation by the Project Owner on 2026-10-27.
**Approval record:** `OWNER-DECISION-ADDENDUM-2026-10-27.md` sections 2, 3, and 9.
Sections 1-8 above are preserved.

### 9.1 Existing architecture text

D1 selects server-side BFF cookie sessions. Session identifiers are hashed at
rest, cookies are `HttpOnly`/`Secure`/`SameSite`, the session rotates on tenant
context change, CSRF applies to cookie-authenticated state changes, and active
membership plus `permissionsVersion` are checked on every request. Password
reset and invitations exist. Roles must be extensible for a future parent role.
Section 2 above is unchanged.

### 9.2 Owner-approved clarifications

- No self-service tenant signup. The platform team provisions tenants and the
  first owner atomically.
- Owner has full tenant operational control but no platform infrastructure
  privileges. Secretary receives only explicitly assigned permissions; finance
  and user/role administration are not defaults.
- Platform operators are separate, audited identities.
- MFA is not required in the first release. Email/phone verification is not a
  login gate.
- Invitations and password resets use real SES in production; SMS/WhatsApp are
  real provider integrations.

### 9.3 Implementation details

| Open item | Disposition |
|---|---|
| 005-A | Platform-only tenant creation; owner invitation created atomically; owner accepts and sets a password. |
| 005-B | Owner/Secretary/Platform Operator matrix; permissions are enumerated constants; owner bypasses tenant permission checks; secretary uses assigned permissions. |
| 005-C | Tenant switch verifies active membership, rotates the session token, updates active tenant and permission version. |
| 005-D | Invitation tokens are 32 random bytes, stored as SHA-256 hashes, valid seven days; owner/platform may invite; no seat limits in the first release. |
| 005-E | ASP.NET Core `PasswordHasher<T>` (PBKDF2). |
| 005-F | ASP.NET Core antiforgery cookie + `X-CSRF-TOKEN` header, validated on every unsafe cookie-authenticated request. |
| 005-G | Session tokens are 32 random bytes, base64url encoded; only SHA-256 hashes are stored. |
| 005-H | Minimum 12 characters, no composition rule; reset token 30 minutes; breached-password list deferred. |
| 005-I | Verification is not a login gate; real email is used for reset/invitation and real SMS for notifications. |
| 005-J | MFA is not in the first release. |
| 005-K | Login 10/min/IP and 5/min/account; reset 5/hour/account; invitations 20/hour/tenant; 15-minute lockout after five failures. |
| 005-L | Revoke the session and return 401 on `permissionsVersion` mismatch; role edits increment affected membership versions. |
| 005-M | Platform operators can disable accounts; disablement revokes all sessions transactionally. |
| 005-N | Generic login/reset/invitation responses to limit account enumeration. |
| 005-O | Platform operators are separate identities with a `platform_operators` record and audited endpoints. |
| 005-P | Separation of duties is not enforced in small tenants for the first release; platform-only provisioning is enforced. |
| 005-Q | Expired/revoked sessions are retained 30 days, then deleted by the cleanup job. |
| 005-R | Cookie `__Host-educore.sid` in production (Path=/, no Domain, Secure, HttpOnly, SameSite=Lax); development uses a non-prefixed cookie over HTTP. |
| 005-S | CORS is disabled for the same-site BFF by default; per-environment origins are configuration-only. |
| 005-T | Login success/failure, logout, tenant switch, invitation, reset, disablement, and permission changes are audited; audit failure is fatal for provisioning and financial/security-critical mutations where it is part of the transaction. |
| 005-U | Permissions are data-driven; a future parent role can be added without changing identity tables. |

### 9.4 Remaining TBD / external prerequisites

- Real SES/SMS/WhatsApp credentials and verified sender/template identities are
  not present.
- Rate limiting is in-process for the first release; a distributed limiter is a
  future scale decision.
- Breach-list password checks, MFA, and platform-operator hardware-key policy are
  deferred.
- Authentication integration tests are not run.

### 9.5 Acceptance effect

Accepted for implementation. Production authentication requires provider
credentials and unrun security verification.
