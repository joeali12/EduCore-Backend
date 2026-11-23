# Indicative AWS Cost Estimate

**Status:** Planning estimate only. **No AWS resource has been created and no
charge has been incurred.** This is not a quote and must be replaced with an AWS
Pricing Calculator estimate for the approved account and `me-central-1` region
before provisioning authorization.

## Assumptions

- Region: AWS Middle East (UAE), `me-central-1`, where the approved architecture
  places the workload.
- API: two ECS Fargate tasks, 1 vCPU / 2 GB each, behind one ALB.
- Worker: one ECS Fargate task, 0.5 vCPU / 1 GB, non-production baseline.
- PostgreSQL: one managed PostgreSQL 17 instance, Multi-AZ, encrypted storage,
  automated backups, 35-day retention.
- Moderate storage: 100 GB database and 100 GB private S3, 100 GB CloudFront
  egress for the initial production release.
- One NAT gateway per availability zone unless VPC endpoints replace it.
- No Kubernetes, Redis, Kafka, RabbitMQ, service mesh, or separate services.
- Logs/metrics retention matches the approved operational defaults; actual
  ingestion is unknown.

## Monthly baseline range (USD, indicative)

| Item | Low | High | Notes |
|---|---:|---:|---|
| RDS PostgreSQL Multi-AZ + storage + backups | 250 | 500 | Verify instance class, IOPS, and Multi-AZ pricing |
| ECS Fargate API + worker | 60 | 130 | Small baseline; scales with traffic |
| Application Load Balancer | 25 | 45 | LCU-dependent |
| NAT gateways / VPC endpoints | 40 | 120 | Two-AZ resilience assumption |
| S3 storage + requests | 5 | 20 | 100 GB, versioning/lifecycle not finalized |
| CloudFront | 10 | 40 | 100 GB egress assumption |
| SES | 1 | 10 | 1,000–10,000 emails/month, approximate |
| CloudWatch logs/metrics/alarms | 20 | 70 | Retention and ingestion vary |
| Secrets Manager / KMS | 5 | 20 | Rotation and key usage |
| Route 53 / ACM | 1 | 5 | Hosted zone and certificate |
| **Baseline subtotal** | **~417** | **~960** | Excludes variable providers and taxes |

## Excluded or variable

- Paymob per-transaction fees and settlement charges.
- SMS Misr per-message fees.
- Meta WhatsApp conversation/message fees.
- OpenAI token usage (the current price fields default to zero until the owner
  supplies approved rates).
- Amazon SES dedicated IPs, if procurement requests them.
- Load-testing compute and data transfer.
- Egyptian taxes, withholding, and currency conversion.
- Engineering, support, and procurement costs.

## Before provisioning

1. Replace assumptions with measured data (expected students, messages, AI
   usage, retention, egress).
2. Obtain a current AWS Pricing Calculator estimate for `me-central-1`.
3. Obtain provider quotes for Paymob, SMS Misr, Meta WhatsApp, SES, and OpenAI.
4. Get explicit owner authorization for each paid resource and a spending cap.
5. Create budgets/alerts before creating the first billable resource.

No credentials, account IDs, budgets, or approval dates beyond the owner record
of 2026-10-27 are invented here.
