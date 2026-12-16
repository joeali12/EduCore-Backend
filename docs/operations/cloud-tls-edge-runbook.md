# Cloud TLS edge runbook (EduCore)

Local Caddy HTTPS proves forwarded-header behavior. Public launch needs a real
edge in the **project Region** (`educore` profile → `eu-north-1` unless AWS
Settings shows otherwise).

> Do **not** follow the generic `deploying-custom-domain-rest-api` skill for
> EduCore. That SOP builds API Gateway + Lambda + demo authorizer. EduCore is
> ASP.NET on containers behind an HTTPS load balancer (ADR-011).

## Architecture target

```text
Browser (HTTPS)
  → ACM certificate on ALB (or CloudFront → ALB)
  → Application Load Balancer (TLS terminate)
  → ECS Fargate service(s): API (+ Worker separate)
  → RDS PostgreSQL 17 (SSL Mode=VerifyFull)
```

Same-site BFF cookies require the public web origin and API to share an
approved parent domain (or documented cross-site cookie policy). Prefer
`app.<domain>` + `api.<domain>` with HTTPS everywhere.

## Prerequisites (human / AWS Settings)

1. Signed-in CLI: `aws login --profile educore` (session currently expired).
2. Confirm Region in AWS Settings → project Overview → Additional Info → Region
   (expect `eu-north-1` for this profile).
3. Approved FQDN(s): `api.<domain>`, optionally `app.<domain>`.
4. DNS authority: Route 53 hosted zone **or** external DNS that can create ACM
   validation CNAMEs and ALB aliases.
5. Spend limit / paid plan check before creating ALB, ACM (free), ECS, RDS.
6. Cost authorization before paid resources (owner Q27 / ADR-011).

## Steps (when credentials are live)

### 1. Inventory

```bash
export AWS_PROFILE=educore
export AWS_REGION=eu-north-1   # or confirmed project Region
aws sts get-caller-identity
aws acm list-certificates --region "$AWS_REGION"
aws elbv2 describe-load-balancers --region "$AWS_REGION"
aws ecs list-clusters --region "$AWS_REGION"
aws route53 list-hosted-zones
```

### 2. ACM certificate (Regional, for ALB)

Request DNS-validated cert covering `api.<domain>` (and `app.<domain>` if the
ALB/CloudFront terminates that name too).

```bash
aws acm request-certificate \
  --domain-name api.<domain> \
  --subject-alternative-names app.<domain> \
  --validation-method DNS \
  --region "$AWS_REGION"
```

Create the ACM DNS validation records in the hosted zone, then wait until
`Status=ISSUED`.

### 3. ALB HTTPS listener

- Listener `:443` with the ACM cert, TLS 1.2+.
- Forward to the API target group (ECS).
- Optional HTTP `:80` → redirect to HTTPS.
- Set `Platform__TrustForwardedHeaders=true` and
  `Platform__TrustedProxyNetworks` to the ALB VPC CIDR(s) only.
- Set `Platform__PublicApiBaseUrl` / `Auth__PublicWebBaseUrl` /
  `Auth__WebAuthn__Origins` / `Cors__AllowedOrigins` / `AllowedHosts` to the
  real HTTPS origins (no localhost bypass in Production).

### 4. DNS

- Alias/A record `api.<domain>` → ALB.
- Web app DNS as designed (CloudFront or separate host).

### 5. Prove the gate

```bash
curl --fail https://api.<domain>/health/ready
# Expect 200 and a sanitized ready payload (no migration/RLS leakage).
```

Also: platform-operator WebAuthn enrollment against the real HTTPS origin
(`Auth__WebAuthn__ServerDomain` / `Origins` must match).

## Out of scope for this runbook

- Live Paymob/SES secrets
- PITR restore drill (see `restore-runbook.md`)
- Marketing SEO / Product Hunt (site-launch-checklist — frontend later)

## Status

| Item | State |
| --- | --- |
| Local HTTPS (Caddy) | Done |
| AWS CLI session (`educore`) | **Live** (account `383982714456`, Region `eu-north-1`, plan FREE + $100 credits) |
| Inventory (`eu-north-1`) | Empty: no ACM / ALB / ECS / Route 53 / RDS yet |
| ACM / ALB / public DNS | **Paused** — no domain/DNS yet; resume after FQDN is purchased |
| Public launch declaration | No until edge proof above |

**Owner decision (2026-11-11):** stop cloud TLS edge work until a domain is available.
Do not create ALB/ECS/ACM until then.
