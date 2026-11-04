# EduCore Backend Re-Audit and Release Readiness Report

**Date:** 2026-11-02  
**Workspace:** `/home/youssef/code/EduCore-Backend`  
**Revision:** uncommitted working tree; no usable Git repository  
**Verdict:** **NOT RELEASE READY**

## 1. Verdict and reasons

The code-level remediation is materially stronger and the current working tree
passes a clean Release build, 136/136 integration tests, NuGet audit,
migration-model consistency, and API/OpenAPI/health smoke. That is not enough
to ship. Release is blocked by four independent classes of evidence:

1. **No provenance or review record.** `.git` contains only
   `dotnet-projectdata`. There is no branch, diff, commit, PR, or saved review.
   `gstack-checks detect/status` exit 3, `gstack-review-read` returns
   `NO_REVIEWS`, and `gstack-ship-preflight --base main` stops on a detached
   base branch.
2. **Open product defects and owner decisions.** A stranded checkout can still
   leave a placeholder provider order and an `InProgress` idempotency record
   with no recovery path. Reconciliation churn, global `paid_amount` repair,
   file-object authorization, print-token lifetime, platform permission
   taxonomy, retention gaps, and several operational controls remain open.
3. **External gates have not run.** Paymob sandbox and merchant-region
   acceptance, other provider sandboxes, legal/accounting and data-dictionary
   approval, AWS cost authorization, the 30-minute 200 RPS load gate, backup/PITR
   restore, and deployment authorization are all unverified.
4. **The migrations have not been applied to a real environment.** Four
   migrations plus `db/rls.sql` and `db/roles.sql` are migration-as-code only.
   The new index migration creates indexes non-concurrently and needs a
   deployment/lock plan and data-dictionary approval.

Release can be reconsidered after the blocking defects in section 5 are closed
or explicitly accepted by the owner, the external gates run, and the changes are
committed on a feature branch with a saved review.

## 2. Scope, source precedence, and constraints

Source precedence used:

1. `AGENTS.md` and owner addendum.
2. `EduCore_Backend_Architecture_v2_1_merged.md`, approved ADRs, and approved
   implementation plan.
3. Current source, tests, and migrations.
4. External provider and platform documentation.

The audit covered finance/reporting, payment-provider webhooks, auth/session,
authorization, worker/outbox, retention, migrations, RLS/roles, API contracts,
and release operations. Five read-only specialist audits are retained at
`/tmp/opencode/audit-auth.md`, `audit-paymob.md`, `audit-finance.md`,
`audit-authz.md`, and `audit-ops.md`.

Constraints honored: no production deployment, no persistent or shared database
migration, no cloud resource, no live provider credential or call, no live
payment or message, no commit, push, PR, or Git repair. All database work used
disposable PostgreSQL 17 containers.

The native gstack skill invocation is permission-denied in this harness. The
installed `SKILL.md` files under `/home/youssef/gstack/` were read and the
investigate, plan-engineering-review, review, verify, QA, and ship stages were
followed only as far as the missing Git repository allows. This limitation is
disclosed rather than hidden.

## 3. Commands and results

All commands were run from `/home/youssef/code/EduCore-Backend`.

| Command | Result | Evidence |
|---|---|---|
| `dotnet clean EduCore.slnx -c Release` then `dotnet build EduCore.slnx -c Release` | Build succeeded, 0 warnings, 0 errors | `/tmp/opencode/final-build4.log` |
| `dotnet test EduCore.slnx -c Release --no-build` | 136 passed, 0 failed, 0 skipped | `/tmp/opencode/final-test4.log` |
| Focused heartbeat test, fix removed, then restored | Failed `Assert.True() Failure` without `set_config('app.worker')`; passed after restore | `/tmp/opencode` session evidence |
| `EDUCORE_DESIGN_CONNECTION=... dotnet ef migrations has-pending-model-changes` | No changes since the last migration | `/tmp/opencode/final-ef-pending3.log` |
| `dotnet list EduCore.slnx package --vulnerable --include-transitive` | No vulnerable packages in all seven projects | `/tmp/opencode/final-nuget-audit3.log` |
| Release API against disposable PostgreSQL 17: `curl /health/live`, `/health/ready`, `/openapi/v1.json` | 200 Healthy, 200 Healthy, 200; OpenAPI 3.1.1, 64 paths | `/tmp/opencode/final-health-live.json`, `final-health-ready.json`, `final-openapi.json` |
| `dotnet format EduCore.slnx --verify-no-changes --no-restore` | Exit 2; 15 pre-existing findings: 9 IMPORTS, 6 CHARSET, 0 WHITESPACE | `/tmp/opencode/final-format6.log` |
| `gstack-checks detect` / `status` | Exit 3: "not inside a git repository" | `/tmp/opencode/final-gstack-gates.log` |
| `gstack-review-read` | `NO_REVIEWS`; tree/head unknown | `/tmp/opencode/final-gstack-gates.log` |
| `gstack-ship-preflight --base main` | Exit 3: detached base branch, ship from a feature branch | `/tmp/opencode/final-gstack-gates.log` |
| `git rev-parse --show-toplevel` / `git branch --show-current` | Exit 128: not a git repository | `/tmp/opencode/final-gstack-gates.log` |

Formatting is not a configured CI gate. The 15 findings are pre-existing import
ordering and migration file encoding issues. The migrations I added in this pass
were written without a BOM and do not add a charset finding.

One smoke attempt initially returned `503 Unhealthy` because the disposable
container's `educore_app` password did not match the development default. The API
failed closed correctly. Resetting the role password inside that disposable
container only made readiness return 200. No product defect or persistent data
change was involved.

## 4. Finding register: original review findings F-01 to F-13 and G-01

Version applicability for this table: .NET 10, EF Core 10, PostgreSQL 17,
ASP.NET Core minimal APIs, and the Paymob documentation dated in section 7.
"Test" names are the permanent regression tests in
`tests/EduCore.Infrastructure.Tests/`.

| ID / severity | Exact evidence | Failing behavior and minimal reproduction | Authority | Fix and regression test |
|---|---|---|---|---|
| F-01 High | `ReportingService.cs:28-159`, `:209-288`; finance contracts | Dashboard/monthly/payment/export used gross amounts after partial reversal. Repro: complete payment, partially reverse, read report; net was overstated. | ADR-007 007-F/007-T; owner addendum | Net retained amounts derived from allocation reversal totals; gross and reversed exposed separately. Tests: `Partially_reversed_payment_reports_net_amount_with_gross_and_reversals`, `Fully_reversed_payment_reports_zero_and_derived_reversed_status_without_rewriting_original_fields`. |
| F-02 High | `PermissionsAndRules.cs:124-160`; payment endpoint contracts | Undefined numeric or composite enum strings were accepted or failed late. Repro: `POST /api/v1/payments` with method `"999"`, `"-1"`, `"Cash,Cash"`. | API contract; ADR-007 input validation | `EnumValues.Parse/ParseRequired` use `Enum.IsDefined`; rejected before side effects. Tests: `Undefined_payment_method_is_rejected_before_any_payment_side_effect` (four cases). |
| F-03 High | `EfUnitOfWork.cs:9-69`; `FinanceService.cs:341-387` | Transaction retry was absent or split across nested scopes. Repro: inject PostgreSQL `40P01` on first attempts. | ADR-007 deadlock retry | `EfUnitOfWork` owns three total attempts, fresh transaction, jitter, tracker clearing, `DbUpdateException` unwrapping. Tests: `Deadlock_is_retried_with_a_fresh_transaction_and_succeeds_on_the_third_attempt`, `A_fourth_deadlock_is_not_retried`, `Wrapped_deadlock_from_SaveChanges_is_retried`. |
| F-04 High | `FinanceService.cs:266-440`, `:791-1040` | Concurrent same-key requests could race, replay a stale response, or double-reverse. Repro: two concurrent payment/reversal requests with one key. | Owner idempotency decision | Advisory lock, hash-first replay, stored status/body, `409 IDEMPOTENCY_IN_PROGRESS`, fail-closed expiry/cleanup, reversal key persisted. Tests: `Concurrent_payment_requests_with_the_same_idempotency_key_fail_the_duplicate_with_409`, `Reversal_requires_an_idempotency_key_and_replays_instead_of_double_reversing`, `Reversal_replay_after_idempotency_cleanup_fails_closed`, `Expired_idempotency_record_fails_closed_instead_of_replaying_the_payment`. Expired status remains 400 pending owner decision. |
| F-05 High | Migration `20261031210150_RemediationConstraints.cs:11-49` | Concurrent invitations for one tenant/email could create multiple pending rows. Repro: two concurrent invitations with the same normalized email. | ADR-005 invitations; plan | Filtered unique index plus expired-pending preflight. Tests: `Concurrent_invitations_for_the_same_email_create_one_pending_record`, `Expired_pending_invitation_does_not_block_reinviting_the_same_email`. |
| F-06 High | `FinanceService.cs:406-408`, `:850-852`, `:1103`; quota services | Concurrent creates could exceed student, staff, enrollment, or AI quotas. Repro: parallel requests at the limit. | Approved plan quotas | Transaction-scoped advisory locks; distinct staff counting. Tests: `Concurrent_student_creates_cannot_exceed_the_plan_limit`, `Concurrent_invitations_cannot_exceed_the_plan_staff_limit`, `Concurrent_enrollments_cannot_exceed_group_capacity`, `Concurrent_ai_queue_requests_cannot_exceed_the_monthly_quota`. |
| F-07 High | `FinanceService.cs:341-690` | Provider I/O inside accounting locks could hold invoice/payment locks for the provider timeout. Repro: slow fake provider plus concurrent invoice update. | ADR-007 lock scope | Claim transaction, provider I/O outside locks, finalize transaction. Tests: `Provider_io_does_not_hold_accounting_row_locks`, `Provider_failure_is_recorded_and_a_retry_does_not_call_the_provider_again`. |
| F-08 High | `AuthService.cs:792-801`; `ExamService.cs:229-283` | Platform-operator status bypassed tenant `exams.approve`. Repro: platform operator without active tenant owner/approval permission approves an exam. | ADR-005 platform/tenant separation | Tenant membership and explicit approval permission required; AI review locks and rejects concurrent approval. Tests: `Platform_operator_status_does_not_bypass_tenant_exam_approval_permission`, `Platform_operator_status_does_not_bypass_ai_exam_approval_permission`, `Ai_review_cannot_reapprove_an_exam_approved_by_a_concurrent_direct_approval`. |
| F-09 High | `FinanceService.cs:978-1044`; migration `20261101204205_ReversalAllocationLedger.cs`; `db/roles.sql` | Reversals and allocation lineage were mutable and original payment fields could be rewritten. Repro: SQL `UPDATE`/`DELETE` on reversal rows; reversal then reread payment. | ADR-007 append-only financial evidence | Append-only triggers, runtime revokes, derived status/net amounts, per-reversal allocation ledger. Tests: `Reversal_rows_cannot_be_updated_or_deleted`, `Reversal_allocation_lineage_rows_cannot_be_updated_or_deleted`, `Each_partial_reversal_keeps_its_own_allocation_lineage`, late-success tests. |
| F-10 Medium | `AiInputPrivacy.cs:13-80`; `AiService.cs:51`; `BackgroundJobProcessor.cs:593` | Raw prompts containing emails, phones, student codes, or labelled identifiers could reach persistence or the provider. Repro: enqueue an AI job with `parent@example.com` or `STU-000123`. | Owner privacy addendum; ADR-010 | Deterministic redaction/rejection before persistence and dispatch, including group subject and worker recheck. Tests: privacy theory, `Ai_queue_rejects_personal_data_before_persisting_a_job`, `Ai_generation_rejects_personal_data_hidden_in_the_group_subject`, `Worker_rechecks_privacy_before_dispatch_and_never_sends_the_prompt`. Residual: free-form names cannot be detected reliably; provider DLP/legal approval remains external. |
| F-11 Medium | `AuthService.cs:212-228`; `SessionMiddleware.cs` | Every request wrote session timestamps, and a revoked session could be extended. Repro: request at +10s, +61s, after logout. | ADR-005 session policy | Conditional atomic touch, 60-second throttle, 60-minute idle expiry, revoked sessions never extended. Test: `Session_touch_is_throttled_and_cannot_extend_a_revoked_session`. |
| F-12 Medium | `ApiExceptionMiddleware.cs:78-82` | Suspended subscriptions returned an inconsistent status or dead past-due alias. Repro: suspended subscription request. | API contract; ADR error mapping | `SUBSCRIPTION_SUSPENDED` maps to 402 only; dead alias removed. Test: `Suspended_subscription_maps_to_payment_required_and_has_no_past_due_alias`. |
| F-13 Medium | `Program.cs:70-90`, `:176-180`; rate-limit options | Rate limits were not configurable or the load-test allowlist was unsafe. Repro: Production with load mode enabled and empty/invalid CIDR. | ADR-015; owner decision Q21 | Configuration-driven partitions, scoped load allowlist, startup rejection of unsafe combinations. The 30-minute 200 RPS gate was **not run** and is not claimed. |
| G-01 Medium | `EduCoreDbContext.cs:464-475`, `:851` | `ReversalAllocation` had no tenant query filter and single-column FKs. Repro: cross-tenant lineage read/write attempt. | ADR-006; RLS policy | Tenant query filter fixed and RLS coverage test passes. Composite tenant-aware FKs remain open (section 5). |

## 5. Finding register: re-audit findings

### 5.1 Fixed in this pass

| ID | Area | Evidence | Regression test |
|---|---|---|---|
| FIN D-01, D-14, D-15 | Money precision and allocation normalization | `PermissionsAndRules.cs:108-117`; `FinanceService.cs:794-795`, reversal and payment normalization | `Overprecise_money_is_rejected_before_any_financial_side_effect`, `Reversal_rejects_an_overprecise_amount_before_mutating_the_ledger` |
| FIN D-03, D-04 | Reversal ledger and cross-payment idempotency race | `FinanceService.cs:846-901`, `:929-978`; `finance.reversal_allocations` | `Reversal_requires_an_idempotency_key_and_replays_instead_of_double_reversing`, `Each_partial_reversal_keeps_its_own_allocation_lineage` |
| FIN D-05 | Export polling type isolation and audit entity | `ReportingService.cs:254-288`; endpoint calls pass expected job type | `Export_polling_is_bound_to_the_expected_family_and_audits_the_correct_entity_type` |
| FIN D-06 | Receipt after full reversal | `FinanceService.cs:1634-1697` | `Receipt_after_a_partial_reversal_snapshots_gross_reversed_and_net_amounts`, `Receipt_is_rejected_after_a_full_reversal` |
| FIN D-07, D-08, D-12 | Report bounds, DST, tenant-local defaults | `ReportingService.cs:118-159`, `:302-361`; endpoint defaults | `Report_range_rejects_oversized_windows_and_the_maximum_date`, `Report_boundaries_handle_a_midnight_dst_gap`, `Payment_report_uses_paid_at_as_the_period_basis`, `Monthly_finance_attributes_a_reversal_to_the_reversal_month` |
| FIN D-09, D-10, A6 | Failure finalization and provider HTTP mapping | `FinanceService.cs:341-387`, `:646-690`; `ApiExceptionMiddleware.cs` | `Provider_failure_is_recorded_and_a_retry_does_not_call_the_provider_again` (502 and 504 cases) |
| FIN D-11 | Report/reconciliation indexes | Migration `20261102203600_ReportAndReconciliationIndexes.cs`; `EduCoreDbContext.cs` index declarations | `Report_and_reconciliation_indexes_are_present` |
| PAYM D1, D3, D4 | Terminal status, refund/void, pending events | `PaymobPaymentProvider.cs:117-176`; `FinanceService.cs:1063-1450` | `Pending_webhook_does_not_suppress_the_later_success_for_the_same_transaction`, `Refund_webhook_is_recorded_for_review_without_crediting_the_invoice`, `Void_webhook_marks_the_attempt_cancelled_without_crediting_the_invoice` |
| PAYM D5 | Audit terminal webhook/reconciliation transitions | `FinanceService.cs` terminal paths | Webhook/reconciliation tests plus audit assertions |
| PAYM D6 | Expired checkout URL/token replay | `FinanceService.cs:525-619`, `:735`; response redaction | `A_pending_online_checkout_reserves_the_invoice_balance`; response persistence no longer exposes the token |
| PAYM D7, D13 | Provider identity, amount, currency, reference validation | `PaymobPaymentProvider.cs:117-176`; `FinanceService.cs:1063-1130` | `Unknown_order_and_amount_mismatch_webhooks_fail_closed` |
| PAYM D8 | Webhook body size and malformed JSON | `FinanceEndpoints.cs:102-145` | Webhook malformed/oversize cases |
| PAYM D9 | Distinct successful transaction duplicate charge | `FinanceService.cs:1296-1325` | `A_distinct_successful_transaction_for_a_completed_order_is_flagged_as_a_duplicate_charge` |
| PAYM D10 | Reversal clamps `paid_amount` instead of recomputing | `FinanceService.cs:1004-1030` | `Reversal_recomputes_paid_amount_from_allocations_and_audits_existing_drift` |
| PAYM D12 | Unknown-order/missing-payment handling | `FinanceService.cs:1100-1120`; durable reconciliation record | `Unknown_order_and_amount_mismatch_webhooks_fail_closed` |
| AUTH-01..03 | Account/invitation limits, generic lockout | `AccountRateLimiter.cs`; `AuthEndpoints.cs:26-29`, `:99-122`, `:174-177`; `AuthService.cs:45-79` | `Account_rate_limiter_is_case_insensitive_and_resets_after_the_window`, `Locked_out_login_uses_the_same_generic_error_as_invalid_credentials`, `Concurrent_failed_logins_cannot_lose_lockout_increments` |
| AUTH-04..07 | Invitation/reset serialization, tenant-switch expiry | `AuthService.cs:367-380`, `:427-446`, `:289-290` | `Switching_tenant_rotates_the_token_without_extending_the_absolute_session_expiry`; accept/reset tests |
| AUTH-10 | Platform-operator audit actor | `AuthService.cs:790` | Operator audit assertions |
| AUTHZ 3 | Operator tenant-owner bypass | `AuthService.cs:792-801` | `Platform_operator_status_does_not_bypass_tenant_exam_approval_permission` |
| AUTHZ 4 | Permission normalization fail-closed | `PermissionsAndRules.cs:65-90` | `Explicit_permission_lists_are_fail_closed_and_unknown_names_are_rejected` |
| OPS 1, 2 | Worker lease renewal and fencing | `BackgroundJobProcessor.cs:400-416` heartbeat sets `app.worker`; completion/failure require lease owner | `Worker_lease_renewal_uses_the_worker_policy_and_fences_a_stale_owner`, `Worker_reclaims_expired_running_lease_and_dead_letters_exhausted_lease` |
| OPS 12, AUTHZ B | Outbox backoff and transaction-local worker flag | `OutboxPublisher.cs:29-96`; `OutboxEventStatus.DeadLettered` | `Outbox_publisher_dead_letters_events_that_exhausted_their_attempts`, `Worker_retries_a_job_and_scopes_worker_flag_to_each_transaction` |

### 5.2 Open defects, risks, and owner decisions

These are not claims of completion. Each needs a fix, an explicit acceptance, or
an owner decision before release.

| ID / severity | Exact evidence | Impact / minimal reproduction | Required action or decision |
|---|---|---|---|
| PAYM D2 High | `FinanceService.cs:525-532`, `:595-606`; `PaymobPaymentProvider.cs:48` | Process exit or finalize failure after the claim leaves `ProviderOrderId = pending:<paymentId>` and an `InProgress` idempotency record. Retries return 409; the scheduler queries the placeholder and cannot resolve the real order. Repro: throw after claim commit, then retry. | Add a resumable recovery job keyed by the durable merchant reference; confirm legacy order inquiry by `merchant_order_id` in sandbox or adopt Intention `special_reference`. Owner decision R1/R3. |
| FIN D-02 High | `FinanceService.cs:1004-1030`, `:1394-1413` | `paid_amount` is corrected opportunistically on reversal/webhook, but no scheduled global comparison/repair exists. Repro: manually set `invoices.paid_amount = 0` with unchanged allocations; no job repairs it. | Add a reconciliation job that compares allocations, ledger, and cache, reports mismatches, and repairs only completed/reversed payments. ADR-007 007-T. |
| FIN D-09 residual High | `FinanceService.cs:482`, `:709-713` | A crash after an `InProgress` idempotency record is written has no repair path; retries return 409 until the seven-day expiry. | Add stale-record recovery/ownership or a documented operator repair. Test crash-after-claim. |
| PAYM/FIN D-11, D-13 High | `PaymentReconciliationScheduler.cs:45-80` | Failed reconciliation jobs are re-enqueued every 15 minutes indefinitely; abandoned placeholder attempts can starve newer attempts at `LIMIT 1000`. | Add attempt age/backoff caps, a `last_reconciled_at`, terminal abandonment, and operator alerting; test repeated pending/dead-letter behavior. |
| AUTH-08 Medium | `AuthEndpoints.cs` (no endpoint) | No account-disablement or revoke-all-sessions operation. Repro: compromised session cannot be globally revoked by a user/admin. | Add scoped disable/revoke-all with audit and tests, or document an accepted manual runbook. |
| AUTH-09 / AUTHZ E Medium | `Options.cs:147-156`; `BackgroundJobProcessor.cs:523-534`; `RetentionService.cs:679-699` | Several retention options are advertised but hardcoded; AI TTL has a double-delay boundary; platform-scoped audit rows (`tenant_id IS NULL`) are never deleted. | Wire options, define AI TTL semantics, add platform audit retention with RLS delete/anonymize policy and tests. |
| AUTHZ 5 Medium | `LearningEndpoints.cs:51-71`; `FileService.cs:119-175` | Any secretary with `FilesUpload` can complete another user's upload and download any tenant file; no creator/group ACL. Repro: user B completes/downloads user A's file. | Owner decision on file access model, then add `FilesRead`/creator/group checks and tests. |
| AUTHZ 6 Medium | `AuditWriter` call sites; `db` audit tables | Audit snapshots are not PII-redacted; 24-month store can contain student/guardian names, phones, emails. | Add allow-listed/redacted audit payloads and serialization guard; ADR-006:201. |
| AUTHZ 7 Medium | `RetentionService.cs` operational cleanup; `BackgroundJobProcessor.cs:490-553` | Operational cleanup does not consistently honor legal holds for every record class. | Extend hold checks or document scope; add tests for held sessions/outbox/jobs. |
| AUTHZ A Medium | `TenantProvisioningService.cs:63-65`, `:181-189`; `EduCoreDbContext.cs:191` | Concurrent same-slug provisioning returns 500 instead of `TENANT_SLUG_EXISTS`; one transaction may roll back after partial work. Repro: two concurrent provisioning requests with one slug. | Translate unique violation or use atomic insert; test one 201 and one 409. |
| AUTHZ C Medium | `db/rls.sql` (no `identity.` policies) | `identity.users` and `identity.sessions` are global and unprotected by RLS. Pre-tenant lookup is intentional, but a compromised app role can read them. | Add narrowly scoped RLS/security-definer access or document and test the accepted pre-tenant boundary. |
| AUTHZ D Medium | `ExamService.cs:388-455` | Two concurrent print rotations can both return tokens; the later commit invalidates the first batch. Repro: two concurrent rotations. | Add an exam/assignment advisory lock or `FOR UPDATE`; test one consistent winner. |
| AUTHZ F Low | `ApiContracts.cs:25-28`; `PermissionsAndRules.cs:30` | `SettingsManage` is defined but unused; `SubscriptionsWrite` is not in the tenant catalog, so `IsKnown` rejects it. | Wire or remove the permissions and add catalog tests. |
| OPS 3, 7-11 High/Medium | `BackgroundJobProcessor.cs:490-553`; `Program.cs:222-223`; `DatabaseHealthCheck.cs:15-20` | No bounded queue drain; readiness checks only `CanConnectAsync`, so a missing migration or RLS policy still returns Healthy; invitation email failure leaves a pending invitation with no resend; platform audit retention is absent. | Implement bounded drain/backpressure; readiness checks for migration history and RLS; invitation resend/recovery; retention closure. Add operational tests. |
| G-01 residual Low | `EduCoreDbContext.cs:464-475`; migration `20261101204205` | `ReversalAllocation` has a tenant query filter but single-column FKs, not composite tenant-aware FKs. A bug could reference another tenant's allocation. | Add alternate keys and composite FKs, or record an explicit defense-in-depth acceptance. |
| PAYM D14 High | `FinanceService.cs` (no provider refund/void execution) | Refund/void callbacks are recorded for review but no provider refund/void API call is executed. | Owner decision on execution scope and failure handling; then implement with sandbox tests. |
| PAYM A1/A3/A4/A5/A7/A8/A9 High/Medium | `FinanceService.cs:1486-1580`; `PaymobPaymentProvider.cs:133`; scheduler; options | No reconciliation list/resolve operator workflow; one-hour reservation vs delayed callbacks; capture state ignored; raw signed payload not retained; scheduler starvation; config validation gaps; unused attempt statuses. | Resolve each in section 6; several need Paymob sandbox evidence or owner product decisions. |
| AUTH R-01 Medium | `Program.cs:151-180`; `AccountRateLimiter.cs` | In-process limits multiply across API replicas. | Deploy one instance for first release or add a distributed limiter; document the enforcement point. |
| AUTH R-03 / transport Medium | `AuthEndpoints.cs` login; `Program.cs:195-202` | Login is CSRF-exempt; HSTS exists but there is no `UseHttpsRedirection`; direct HTTP exposure would be unsafe. | Require a trusted TLS proxy with tests/documentation, or add HTTPS redirection and an origin check for login. |
| IDEMPOTENCY status Low | `ApiExceptionMiddleware.cs` mapping | `IDEMPOTENCY_KEY_EXPIRED` returns 400; the owner decision has not fixed the status. | Owner decision and contract test. |
| Logging outbox Low | `LoggingOutboxTransport` | If deployed unchanged, outbox rows become Published but no consumer receives them. | Replace transport or document as a non-production limitation. |

## 6. Owner decisions still needed

1. Paymob legacy order/payment-key flow vs Intention API, and merchant region.
2. Refund/void execution scope and provider failure handling.
3. Platform permission taxonomy and per-resource scoping.
4. File access model: tenant-wide staff access vs creator/group ACL.
5. Print-token TTL and rotation semantics.
6. AI raw-prompt retention and provider DLP/legal terms.
7. Legal-hold scope for operational records.
8. `IDEMPOTENCY_KEY_EXPIRED` HTTP status.
9. Whether one API instance is acceptable until a distributed rate limiter exists.
10. Whether `ReversalAllocation` composite tenant FKs are required before launch or accepted as defense-in-depth.

## 7. Research register

Internal authorities:

- `EduCore_Backend_Architecture_v2_1_merged.md`, SHA-256
  `07024b761a30572fdb37b72516796fdbd3e65c1bb4dcb57f8d257479c0a517e8`.
- `docs/decisions/OWNER-DECISION-ADDENDUM-2026-10-27.md`, SHA-256
  `51fccf2e54c42f65e5c22fdc469c9779aab523bd4ecf4355ca7785ef1c871c1d`.
- ADR-005 authentication/authorization, ADR-006 relational/JSONB/audit,
  ADR-007 financial ACID consistency, ADR-010 observability, ADR-015 load
  testing.
- `docs/plans/2026-10-27-educore-implementation.md` and
  `docs/decisions/DECISION-PACKAGE-2026-10-27.md`.

External sources:

- Paymob: integration paths, transaction callbacks (updated 2026-06-01), HMAC
  transaction callback, transaction inquiry by order/reference (updated
  2026-06-28), Create Intention, Refund, Void, Postman collections, and the
  Paymob AI integration skill. These are the basis for Paymob claims; pending
  callback delivery, transaction-id reuse, legacy inquiry by
  `merchant_order_id`, double-success, and late capture still require merchant
  sandbox verification.
- OWASP Session Management and Logging cheat sheets; NIST SP 800-63B.
- Microsoft ASP.NET Core options validation and EF Core migration guidance.
- PostgreSQL 17 date/time and RLS documentation.
- .NET 10 `TimeZoneInfo` behavior for `Africa/Cairo` DST boundaries.

Version applicability: product tests ran on .NET SDK 10.0.403 with EF Core
10.0.3 tooling against PostgreSQL 17. The EF tooling printed a version warning
because the runtime is 10.0.14; this is a tooling mismatch, not a product build
failure. Paymob behavior is versioned by the documentation dates above and is
not treated as independently verified without sandbox evidence.

## 8. Migrations and database artifacts

| Artifact | Purpose | SHA-256 |
|---|---|---|
| `20261031210150_RemediationConstraints.cs` | Pending-invitation unique index, duplicate preflight, append-only reversal trigger | `892bb8454b596f6ee1bfbd7250450293d4061157ffbba13de44842246be4d29e` |
| `20261031215607_ReversalIdempotencyKey.cs` | Reversal idempotency key and lookup index | `e11642aee12235796e8d582fcc8203207f8938e2dae229321b869a8a32a3d4f9` |
| `20261101204205_ReversalAllocationLedger.cs` | Reversal allocation ledger, append-only triggers, legacy column removal | `1876fa196bd65e4307352428de50663c1634003646cbe5c1c15855cf66372a26` |
| `20261102203600_ReportAndReconciliationIndexes.cs` | Six report/scheduler indexes | `5c211ca875eec8f0e260ff32e0456789898450afdebe27f3b9a1a5d4f9940ec5` |
| `db/rls.sql` | Forced RLS policies, including reversal lineage | `ffb40f91bf87d84faa713651d50ec84c51d427a82add5124bd80e60d76dd0d80` |
| `db/roles.sql` | Runtime grants/revokes, append-only privileges | `a553b0f7b52fa6c14c892972ac1088b65c47dee1b19f03cf8cbc78a36642f79e` |

The migrations and scripts were applied only to disposable Testcontainers and
disposable smoke databases. No persistent environment was migrated. The new
index migration should be reviewed for lock duration and run in an approved
maintenance window; data-dictionary approval is still required.

## 9. Document and QA hashes

- Architecture: `07024b761a30572fdb37b72516796fdbd3e65c1bb4dcb57f8d257479c0a517e8`
  (unchanged).
- Owner addendum: `51fccf2e54c42f65e5c22fdc469c9779aab523bd4ecf4355ca7785ef1c871c1d`
  (unchanged).
- Implementation plan before the re-audit record:
  `f4135e734c90e2cd996309cbb480403a0ce83afdd954cef2106046d925695c14`;
  after the re-audit record:
  `a348e7b01008440518f829d5480e9d5286342b8ced80b3d089b166f8e84155c9`.
- QA report:
  `.gstack/qa-reports/run-20261102T203941Z/functional-report.md`,
  SHA-256 `f793d91f2f5c27811a5777bc6d21723666db708d8d407b1c796dc560a40dc876`.
- Remediation working plan:
  `/tmp/opencode/remediation-plan.md`,
  SHA-256 `9a244be77eb82b92a161af531dd578358d069b23ba4a11e226cbe3e90b395b0b`.

## 10. Git provenance

There is no usable Git repository. `git rev-parse --show-toplevel` and
`git branch --show-current` exit 128. `.git` contains only `dotnet-projectdata`.
There is therefore no branch, diff, commit, tag, PR, review binding, or release
receipt. All work is uncommitted working-tree state. No commit, push, PR, or Git
repair was performed.

## 11. Readiness statement

**Not release ready.** The code-level remediation has a fresh green build, a
136-test suite, clean migration-model consistency, clean NuGet audit, and a
passing API/OpenAPI/health smoke. The remaining blockers are the open defects and
owner decisions in sections 5 and 6, the unrun external gates, the absence of
production migration approval, and the absence of Git/review provenance. Do not
deploy this working tree to production or represent the 30-minute load gate,
provider sandbox, restore exercise, or deployment gate as passed.
