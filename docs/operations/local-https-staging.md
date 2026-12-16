# Local HTTPS staging (Caddy)

This stack terminates TLS on the host loopback with Caddy and proxies to the
API container. It is a **code/staging gate** for HTTPS + forwarded headers. It
is not a substitute for ACM/ALB on an approved public domain.

## Why

- Cookie `Secure` and WebAuthn origins expect HTTPS in production-shaped flows.
- `Platform:TrustForwardedHeaders` must only trust the compose proxy CIDR.
- Operators can prove ready/live health over TLS before cloud edge work.

## Start

From the repository root (after the usual migrate + configure-db setup):

```sh
docker compose -f docker-compose.yml -f docker-compose.https.yml --profile https up --build -d
```

The `caddy` service listens on `127.0.0.1:8443`. The API remains available on
plain `127.0.0.1:8082` for non-TLS local work.

## Verify

```sh
curl -k --fail https://localhost:8443/health/ready
curl -k -I https://localhost:8443/health/live
```

Expect HTTP 200 from ready when Postgres is healthy. `-k` is required because
Caddy uses its local CA, not a public certificate.

## Configuration notes

Compose sets:

| Setting | Value |
| --- | --- |
| `Platform__PublicApiBaseUrl` | `https://localhost:8443` |
| `Auth__PublicWebBaseUrl` | `https://localhost:8443` (API-facing links in this profile) |
| `Platform__TrustForwardedHeaders` | `true` |
| `Platform__TrustedProxyNetworks__0` | `172.16.0.0/12` (default bridge/user networks) |
| `Auth__WebAuthn__Origins__0` | `https://localhost:8443` |
| `Cors__AllowedOrigins__0` | `https://localhost:8443` |

If your Docker network uses a different private CIDR, adjust
`TrustedProxyNetworks` before trusting forwarded headers.

## Out of scope

- Public DNS, ACM, ALB, or CloudFront
- Hardware WebAuthn policy for the operations team
- Live SES/Paymob credentials and PITR drills
