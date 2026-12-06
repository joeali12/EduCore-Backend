# H-01 identity residual acceptance

## Decision

Blanket RLS on `identity.*` remains **out of scope** (ADR-004 global identity /
owner decision). Professional closure for H-01 is least-privilege DML plus
platform MFA, not RLS that would break login bootstrap.

## Compensating controls (implemented)

1. `db/roles.sql` revokes `DELETE` on `identity.users` and `identity.sessions`
   from `educore_app`. Disablement uses `status` / `disabled_at`; session end
   uses `revoked_at`.
2. `TRUNCATE` on identity schema tables is revoked from `educore_app`.
3. Expired-session retention uses `identity.purge_expired_sessions()` (SECURITY
   DEFINER, migrator-owned) so operational cleanup cannot raw-DELETE.
4. Platform-operator login requires WebAuthn MFA (unless an explicit
   development bypass that Production rejects at startup).
5. Password reset, lockout, and account disable revoke active sessions.

## Residual risk (accepted)

A compromised `educore_app` database role can still **SELECT** (and UPDATE where
granted) rows in `identity.users`, including `password_hash`, because pre-tenant
login and session resolution require global reads. Compensating controls reduce
blast radius (no hard DELETE, MFA for platform operators, session revoke) but
do **not** remove hash readability after role compromise.

Treat DB role credentials as tier-0 secrets; rotate on suspicion; keep app and
migrator roles separate.
