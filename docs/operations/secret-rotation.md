# Secret Rotation Runbook

**Principle:** Secrets live in an approved secret store and are injected at
runtime. They are never committed, logged, returned by API responses, or placed
in ticket comments.

## Inventory

| Secret | Consumer | Rotation impact |
|---|---|---|
| Database runtime password | API, worker (`educore_app`) | New connections only; deploy all tasks |
| Database migration password | Release job (`educore_migrator`) | Release pipeline only |
| Session/cookie signing material | API BFF | Existing sessions may be invalidated |
| Paymob API key, integration/iframe IDs, HMAC, public key | API | Online checkout and webhook verification |
| Amazon SES sender/IAM credentials | Worker/API | Email delivery |
| SMS Misr username/password/sender | Worker/API | SMS delivery |
| Meta WhatsApp token/phone number ID | Worker/API | WhatsApp delivery |
| S3/CloudFront keys or task role | API/worker | Uploads, downloads, signed URLs |
| OpenAI API key | Worker/API | AI draft generation |
| OTLP collector credentials | API/worker | Observability only |

## Rotation procedure

1. Generate the new secret in the provider or secret manager. Do not reuse an old
   value.
2. Verify the provider-side validity with a sandbox/test call where the provider
   supports it. Never send to a real student as a test.
3. Update the secret store and deploy a new task revision. Use a rolling deploy;
   do not edit environment variables in a running task.
4. Confirm health/readiness and a non-destructive provider check.
5. Revoke the old secret after all tasks are healthy. For sessions, bump
   `permissions_version` or revoke sessions if the material may be compromised.
6. Record the rotation date, operator, secret name (not value), and verification
   result in the operations log.
7. If a secret may have been exposed, treat it as compromised immediately:
   revoke first, then investigate. Preserve audit logs and notify the owner.

## Provider-specific notes

- Paymob: update the dashboard callback/notification configuration in the same
  window as the HMAC secret change. A mismatch rejects legitimate webhooks.
- AWS: prefer ECS task roles over static keys. If static keys are unavoidable,
  rotate them through the secret store and remove the old access key.
- CloudFront: a key-pair rotation invalidates old signed URLs. Announce the
  expected upload/download disruption.
- OpenAI/AI: an API key rotation does not delete stored AI job data. Raw payload
  retention still follows the approved 30-day default.
