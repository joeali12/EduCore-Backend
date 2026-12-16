--
-- PostgreSQL database dump
--

\restrict IyfdG4UME04HB8tYej6eXfHyxLx2kVO8BnL0PlUEg9hob8g6bMeBxNBCHgRSyF9

-- Dumped from database version 17.12
-- Dumped by pg_dump version 17.12

SET statement_timeout = 0;
SET lock_timeout = 0;
SET idle_in_transaction_session_timeout = 0;
SET transaction_timeout = 0;
SET client_encoding = 'UTF8';
SET standard_conforming_strings = on;
SELECT pg_catalog.set_config('search_path', '', false);
SET check_function_bodies = false;
SET xmloption = content;
SET client_min_messages = warning;
SET row_security = off;

DROP POLICY IF EXISTS tenant_self ON tenancy.tenants;
DROP POLICY IF EXISTS tenant_isolation ON tenancy.tenant_sequences;
DROP POLICY IF EXISTS tenant_isolation ON tenancy.memberships;
DROP POLICY IF EXISTS tenant_isolation ON tenancy.invitations;
DROP POLICY IF EXISTS platform_update ON tenancy.tenants;
DROP POLICY IF EXISTS platform_read ON tenancy.tenants;
DROP POLICY IF EXISTS platform_provision ON tenancy.tenants;
DROP POLICY IF EXISTS membership_tenant_read ON tenancy.tenants;
DROP POLICY IF EXISTS membership_self_read ON tenancy.memberships;
DROP POLICY IF EXISTS invitation_token_lookup ON tenancy.invitations;
DROP POLICY IF EXISTS tenant_isolation ON subscriptions.tenant_subscriptions;
DROP POLICY IF EXISTS tenant_isolation ON subscriptions.invoices;
DROP POLICY IF EXISTS teacher_scope ON subscriptions.invoices;
DROP POLICY IF EXISTS teacher_read_quota ON subscriptions.tenant_subscriptions;
DROP POLICY IF EXISTS teacher_no_write_sub ON subscriptions.tenant_subscriptions;
DROP POLICY IF EXISTS teacher_no_upd_sub ON subscriptions.tenant_subscriptions;
DROP POLICY IF EXISTS teacher_no_del_sub ON subscriptions.tenant_subscriptions;
DROP POLICY IF EXISTS worker_queue_access ON platform.background_jobs;
DROP POLICY IF EXISTS worker_outbox_access ON platform.outbox_events;
DROP POLICY IF EXISTS worker_expired_idempotency_read ON platform.idempotency_records;
DROP POLICY IF EXISTS worker_expired_idempotency_delete ON platform.idempotency_records;
DROP POLICY IF EXISTS tenant_isolation ON platform.retention_runs;
DROP POLICY IF EXISTS tenant_isolation ON platform.retention_policies;
DROP POLICY IF EXISTS tenant_isolation ON platform.outbox_events;
DROP POLICY IF EXISTS tenant_isolation ON platform.legal_holds;
DROP POLICY IF EXISTS tenant_isolation ON platform.idempotency_records;
DROP POLICY IF EXISTS tenant_isolation ON platform.file_objects;
DROP POLICY IF EXISTS tenant_isolation ON platform.background_jobs;
DROP POLICY IF EXISTS tenant_isolation ON platform.audit_logs;
DROP POLICY IF EXISTS teacher_scope ON platform.file_objects;
DROP POLICY IF EXISTS platform_read ON platform.audit_logs;
DROP POLICY IF EXISTS platform_lookup ON platform.legal_holds;
DROP POLICY IF EXISTS platform_global_policy ON platform.retention_policies;
DROP POLICY IF EXISTS global_policy_read ON platform.retention_policies;
DROP POLICY IF EXISTS global_auth_audit_insert ON platform.audit_logs;
DROP POLICY IF EXISTS tenant_isolation ON notifications.notifications;
DROP POLICY IF EXISTS tenant_isolation ON notifications.communication_preferences;
DROP POLICY IF EXISTS teacher_scope ON notifications.notifications;
DROP POLICY IF EXISTS teacher_scope ON notifications.communication_preferences;
DROP POLICY IF EXISTS tenant_isolation ON learning.video_assets;
DROP POLICY IF EXISTS tenant_isolation ON learning.ai_jobs;
DROP POLICY IF EXISTS teacher_scope ON learning.video_assets;
DROP POLICY IF EXISTS teacher_scope ON learning.ai_jobs;
DROP POLICY IF EXISTS worker_read ON finance.payments;
DROP POLICY IF EXISTS worker_read ON finance.payment_allocations;
DROP POLICY IF EXISTS worker_read ON finance.invoices;
DROP POLICY IF EXISTS tenant_isolation ON finance.reversals;
DROP POLICY IF EXISTS tenant_isolation ON finance.reversal_allocations;
DROP POLICY IF EXISTS tenant_isolation ON finance.reconciliation_records;
DROP POLICY IF EXISTS tenant_isolation ON finance.receipts;
DROP POLICY IF EXISTS tenant_isolation ON finance.payments;
DROP POLICY IF EXISTS tenant_isolation ON finance.payment_attempts;
DROP POLICY IF EXISTS tenant_isolation ON finance.payment_allocations;
DROP POLICY IF EXISTS tenant_isolation ON finance.invoices;
DROP POLICY IF EXISTS tenant_isolation ON finance.invoice_lines;
DROP POLICY IF EXISTS tenant_isolation ON finance.expenses;
DROP POLICY IF EXISTS teacher_scope ON finance.reversals;
DROP POLICY IF EXISTS teacher_scope ON finance.reversal_allocations;
DROP POLICY IF EXISTS teacher_scope ON finance.reconciliation_records;
DROP POLICY IF EXISTS teacher_scope ON finance.receipts;
DROP POLICY IF EXISTS teacher_scope ON finance.payments;
DROP POLICY IF EXISTS teacher_scope ON finance.payment_allocations;
DROP POLICY IF EXISTS teacher_scope ON finance.invoices;
DROP POLICY IF EXISTS teacher_scope ON finance.invoice_lines;
DROP POLICY IF EXISTS teacher_scope ON finance.expenses;
DROP POLICY IF EXISTS payment_webhook_lookup ON finance.payment_attempts;
DROP POLICY IF EXISTS payment_attempt_worker_maintain ON finance.payment_attempts;
DROP POLICY IF EXISTS tenant_isolation ON exams.exams;
DROP POLICY IF EXISTS tenant_isolation ON exams.exam_submissions;
DROP POLICY IF EXISTS tenant_isolation ON exams.exam_questions;
DROP POLICY IF EXISTS tenant_isolation ON exams.exam_print_assignments;
DROP POLICY IF EXISTS tenant_isolation ON exams.exam_marks;
DROP POLICY IF EXISTS teacher_scope ON exams.exams;
DROP POLICY IF EXISTS teacher_scope ON exams.exam_submissions;
DROP POLICY IF EXISTS teacher_scope ON exams.exam_questions;
DROP POLICY IF EXISTS teacher_scope ON exams.exam_print_assignments;
DROP POLICY IF EXISTS teacher_scope ON exams.exam_marks;
DROP POLICY IF EXISTS print_token_lookup ON exams.exam_print_assignments;
DROP POLICY IF EXISTS tenant_isolation ON attendance.attendance_records;
DROP POLICY IF EXISTS teacher_scope ON attendance.attendance_records;
DROP POLICY IF EXISTS tenant_isolation ON academic.students;
DROP POLICY IF EXISTS tenant_isolation ON academic.groups;
DROP POLICY IF EXISTS tenant_isolation ON academic.group_operational_signals;
DROP POLICY IF EXISTS tenant_isolation ON academic.group_assignments;
DROP POLICY IF EXISTS tenant_isolation ON academic.group_announcements;
DROP POLICY IF EXISTS tenant_isolation ON academic.enrollments;
DROP POLICY IF EXISTS tenant_isolation ON academic.class_sessions;
DROP POLICY IF EXISTS tenant_isolation ON academic.assignment_submissions;
DROP POLICY IF EXISTS teacher_update_guard ON academic.students;
DROP POLICY IF EXISTS teacher_update_guard ON academic.groups;
DROP POLICY IF EXISTS teacher_update_guard ON academic.enrollments;
DROP POLICY IF EXISTS teacher_scope ON academic.students;
DROP POLICY IF EXISTS teacher_scope ON academic.groups;
DROP POLICY IF EXISTS teacher_scope ON academic.group_operational_signals;
DROP POLICY IF EXISTS teacher_scope ON academic.group_assignments;
DROP POLICY IF EXISTS teacher_scope ON academic.group_announcements;
DROP POLICY IF EXISTS teacher_scope ON academic.enrollments;
DROP POLICY IF EXISTS teacher_scope ON academic.class_sessions;
DROP POLICY IF EXISTS teacher_scope ON academic.assignment_submissions;
DROP POLICY IF EXISTS teacher_insert_guard ON academic.students;
DROP POLICY IF EXISTS teacher_insert_guard ON academic.groups;
DROP POLICY IF EXISTS teacher_insert_guard ON academic.enrollments;
DROP POLICY IF EXISTS teacher_delete_guard ON academic.students;
DROP POLICY IF EXISTS teacher_delete_guard ON academic.groups;
DROP POLICY IF EXISTS teacher_delete_guard ON academic.enrollments;
DROP POLICY IF EXISTS student_portal_lookup ON academic.students;
ALTER TABLE IF EXISTS ONLY tenancy.tenant_sequences DROP CONSTRAINT IF EXISTS f_k_tenant_sequences_tenants_tenant_id;
ALTER TABLE IF EXISTS ONLY tenancy.memberships DROP CONSTRAINT IF EXISTS f_k_memberships_users_user_id;
ALTER TABLE IF EXISTS ONLY tenancy.memberships DROP CONSTRAINT IF EXISTS f_k_memberships_tenants_tenant_id;
ALTER TABLE IF EXISTS ONLY tenancy.invitations DROP CONSTRAINT IF EXISTS f_k_invitations_tenants_tenant_id;
ALTER TABLE IF EXISTS ONLY subscriptions.tenant_subscriptions DROP CONSTRAINT IF EXISTS f_k_tenant_subscriptions_plans_plan_id;
ALTER TABLE IF EXISTS ONLY subscriptions.invoices DROP CONSTRAINT IF EXISTS f_k_invoices_tenant_subscriptions_tenant_id_subscription_id;
ALTER TABLE IF EXISTS ONLY platform.file_objects DROP CONSTRAINT IF EXISTS f_k_file_objects_groups_tenant_id_group_id;
ALTER TABLE IF EXISTS ONLY notifications.notifications DROP CONSTRAINT IF EXISTS f_k_notifications_students_tenant_id_student_id;
ALTER TABLE IF EXISTS ONLY notifications.communication_preferences DROP CONSTRAINT IF EXISTS f_k_communication_preferences_students_tenant_id_student_id;
ALTER TABLE IF EXISTS ONLY learning.video_assets DROP CONSTRAINT IF EXISTS f_k_video_assets_groups_tenant_id_group_id;
ALTER TABLE IF EXISTS ONLY learning.video_assets DROP CONSTRAINT IF EXISTS f_k_video_assets_file_objects_tenant_id_file_object_id;
ALTER TABLE IF EXISTS ONLY learning.ai_jobs DROP CONSTRAINT IF EXISTS f_k_ai_jobs_groups_tenant_id_group_id;
ALTER TABLE IF EXISTS ONLY finance.reversals DROP CONSTRAINT IF EXISTS f_k_reversals_payments_tenant_id_payment_id;
ALTER TABLE IF EXISTS ONLY finance.reversals DROP CONSTRAINT IF EXISTS f_k_reversals_invoices_tenant_id_invoice_id;
ALTER TABLE IF EXISTS ONLY finance.reversal_allocations DROP CONSTRAINT IF EXISTS f_k_reversal_allocations_reversals_reversal_id;
ALTER TABLE IF EXISTS ONLY finance.reversal_allocations DROP CONSTRAINT IF EXISTS f_k_reversal_allocations_payment_allocations_payment_allocation;
ALTER TABLE IF EXISTS ONLY finance.reconciliation_records DROP CONSTRAINT IF EXISTS f_k_reconciliation_records_payments_tenant_id_payment_id;
ALTER TABLE IF EXISTS ONLY finance.reconciliation_records DROP CONSTRAINT IF EXISTS f_k_reconciliation_records_payment_attempts_tenant_id_payment_a;
ALTER TABLE IF EXISTS ONLY finance.receipts DROP CONSTRAINT IF EXISTS f_k_receipts_payments_tenant_id_payment_id;
ALTER TABLE IF EXISTS ONLY finance.payments DROP CONSTRAINT IF EXISTS f_k_payments_students_tenant_id_student_id;
ALTER TABLE IF EXISTS ONLY finance.payment_attempts DROP CONSTRAINT IF EXISTS f_k_payment_attempts_payments_tenant_id_payment_id;
ALTER TABLE IF EXISTS ONLY finance.payment_allocations DROP CONSTRAINT IF EXISTS f_k_payment_allocations_payments_tenant_id_payment_id;
ALTER TABLE IF EXISTS ONLY finance.payment_allocations DROP CONSTRAINT IF EXISTS f_k_payment_allocations_invoices_tenant_id_invoice_id;
ALTER TABLE IF EXISTS ONLY finance.invoices DROP CONSTRAINT IF EXISTS f_k_invoices_students_tenant_id_student_id;
ALTER TABLE IF EXISTS ONLY finance.invoices DROP CONSTRAINT IF EXISTS f_k_invoices_groups_tenant_id_group_id;
ALTER TABLE IF EXISTS ONLY finance.invoice_lines DROP CONSTRAINT IF EXISTS f_k_invoice_lines_invoices_tenant_id_invoice_id;
ALTER TABLE IF EXISTS ONLY exams.exams DROP CONSTRAINT IF EXISTS f_k_exams_groups_tenant_id_group_id;
ALTER TABLE IF EXISTS ONLY exams.exams DROP CONSTRAINT IF EXISTS f_k_exams_ai_jobs_tenant_id_ai_job_id;
ALTER TABLE IF EXISTS ONLY exams.exam_submissions DROP CONSTRAINT IF EXISTS f_k_exam_submissions_students_tenant_id_student_id;
ALTER TABLE IF EXISTS ONLY exams.exam_submissions DROP CONSTRAINT IF EXISTS f_k_exam_submissions_exams_tenant_id_exam_id;
ALTER TABLE IF EXISTS ONLY exams.exam_questions DROP CONSTRAINT IF EXISTS f_k_exam_questions_exams_tenant_id_exam_id;
ALTER TABLE IF EXISTS ONLY exams.exam_print_assignments DROP CONSTRAINT IF EXISTS f_k_exam_print_assignments_students_tenant_id_student_id;
ALTER TABLE IF EXISTS ONLY exams.exam_print_assignments DROP CONSTRAINT IF EXISTS f_k_exam_print_assignments_exams_tenant_id_exam_id;
ALTER TABLE IF EXISTS ONLY exams.exam_marks DROP CONSTRAINT IF EXISTS f_k_exam_marks_students_tenant_id_student_id;
ALTER TABLE IF EXISTS ONLY exams.exam_marks DROP CONSTRAINT IF EXISTS f_k_exam_marks_exams_tenant_id_exam_id;
ALTER TABLE IF EXISTS ONLY attendance.attendance_records DROP CONSTRAINT IF EXISTS f_k_attendance_records_students_tenant_id_student_id;
ALTER TABLE IF EXISTS ONLY attendance.attendance_records DROP CONSTRAINT IF EXISTS f_k_attendance_records_class_sessions_tenant_id_class_session_i;
ALTER TABLE IF EXISTS ONLY academic.students DROP CONSTRAINT IF EXISTS f_k_students_tenants_tenant_id;
ALTER TABLE IF EXISTS ONLY academic.groups DROP CONSTRAINT IF EXISTS f_k_groups_tenants_tenant_id;
ALTER TABLE IF EXISTS ONLY academic.groups DROP CONSTRAINT IF EXISTS f_k_groups_memberships_tenant_id_teacher_id;
ALTER TABLE IF EXISTS ONLY academic.group_operational_signals DROP CONSTRAINT IF EXISTS f_k_group_operational_signals_students_tenant_id_student_id;
ALTER TABLE IF EXISTS ONLY academic.group_operational_signals DROP CONSTRAINT IF EXISTS f_k_group_operational_signals_groups_tenant_id_group_id;
ALTER TABLE IF EXISTS ONLY academic.group_assignments DROP CONSTRAINT IF EXISTS f_k_group_assignments_groups_tenant_id_group_id;
ALTER TABLE IF EXISTS ONLY academic.group_assignments DROP CONSTRAINT IF EXISTS f_k_group_assignments_file_objects_tenant_id_attachment_file_id;
ALTER TABLE IF EXISTS ONLY academic.group_assignments DROP CONSTRAINT IF EXISTS f_k_group_assignments_exams_tenant_id_linked_exam_id;
ALTER TABLE IF EXISTS ONLY academic.group_announcements DROP CONSTRAINT IF EXISTS f_k_group_announcements_groups_tenant_id_group_id;
ALTER TABLE IF EXISTS ONLY academic.enrollments DROP CONSTRAINT IF EXISTS f_k_enrollments_students_tenant_id_student_id;
ALTER TABLE IF EXISTS ONLY academic.enrollments DROP CONSTRAINT IF EXISTS f_k_enrollments_groups_tenant_id_group_id;
ALTER TABLE IF EXISTS ONLY academic.class_sessions DROP CONSTRAINT IF EXISTS f_k_class_sessions_groups_tenant_id_group_id;
ALTER TABLE IF EXISTS ONLY academic.assignment_submissions DROP CONSTRAINT IF EXISTS f_k_assignment_submissions_students;
ALTER TABLE IF EXISTS ONLY academic.assignment_submissions DROP CONSTRAINT IF EXISTS f_k_assignment_submissions_assignments;
DROP TRIGGER IF EXISTS prevent_reversal_mutation ON finance.reversals;
DROP TRIGGER IF EXISTS prevent_reversal_allocation_mutation ON finance.reversal_allocations;
DROP INDEX IF EXISTS tenancy.i_x_tenants_slug;
DROP INDEX IF EXISTS tenancy.i_x_tenant_sequences_tenant_id_name;
DROP INDEX IF EXISTS tenancy.i_x_memberships_user_id;
DROP INDEX IF EXISTS tenancy.i_x_memberships_tenant_id_status;
DROP INDEX IF EXISTS tenancy.i_x_memberships_tenant_id_id;
DROP INDEX IF EXISTS tenancy.i_x_invitations_token_hash;
DROP INDEX IF EXISTS tenancy.i_x_invitations_tenant_id_status;
DROP INDEX IF EXISTS tenancy.i_x_invitations_tenant_id_normalized_email;
DROP INDEX IF EXISTS subscriptions.i_x_tenant_subscriptions_tenant_id;
DROP INDEX IF EXISTS subscriptions.i_x_tenant_subscriptions_plan_id;
DROP INDEX IF EXISTS subscriptions.i_x_plans_code;
DROP INDEX IF EXISTS subscriptions.i_x_invoices_tenant_id_subscription_id;
DROP INDEX IF EXISTS subscriptions.i_x_invoices_tenant_id_number;
DROP INDEX IF EXISTS subscriptions.i_x_invoices_tenant_id_id;
DROP INDEX IF EXISTS platform.i_x_retention_runs_tenant_id_started_at;
DROP INDEX IF EXISTS platform.i_x_retention_policies_tenant_id_data_class;
DROP INDEX IF EXISTS platform.i_x_outbox_events_tenant_id_occurred_at;
DROP INDEX IF EXISTS platform.i_x_outbox_events_status_occurred_at;
DROP INDEX IF EXISTS platform.i_x_legal_holds_tenant_id_entity_type_entity_id;
DROP INDEX IF EXISTS platform.i_x_idempotency_records_tenant_id_key_endpoint;
DROP INDEX IF EXISTS platform.i_x_idempotency_records_expires_at;
DROP INDEX IF EXISTS platform.i_x_file_objects_tenant_id_group_id;
DROP INDEX IF EXISTS platform.i_x_file_objects_tenant_id_bucket_object_key;
DROP INDEX IF EXISTS platform.i_x_background_jobs_tenant_id_idempotency_key;
DROP INDEX IF EXISTS platform.i_x_background_jobs_tenant_id_id;
DROP INDEX IF EXISTS platform.i_x_background_jobs_status_scheduled_at_next_attempt_at;
DROP INDEX IF EXISTS platform.i_x_background_jobs_status_locked_until;
DROP INDEX IF EXISTS platform.i_x_audit_logs_tenant_id_created_at;
DROP INDEX IF EXISTS platform.i_x_audit_logs_actor_user_id_created_at;
DROP INDEX IF EXISTS notifications.i_x_notifications_tenant_id_student_id_channel_created_at;
DROP INDEX IF EXISTS notifications.i_x_notifications_tenant_id_status_created_at;
DROP INDEX IF EXISTS notifications.i_x_notifications_tenant_id_id;
DROP INDEX IF EXISTS notifications.i_x_communication_preferences_tenant_id_student_id_channel;
DROP INDEX IF EXISTS notifications.i_x_communication_preferences_tenant_id_id;
DROP INDEX IF EXISTS learning.i_x_video_assets_tenant_id_id;
DROP INDEX IF EXISTS learning.i_x_video_assets_tenant_id_group_id;
DROP INDEX IF EXISTS learning.i_x_video_assets_tenant_id_file_object_id;
DROP INDEX IF EXISTS learning.i_x_ai_jobs_tenant_id_status_created_at;
DROP INDEX IF EXISTS learning.i_x_ai_jobs_tenant_id_retention_delete_after;
DROP INDEX IF EXISTS learning.i_x_ai_jobs_tenant_id_group_id_created_at;
DROP INDEX IF EXISTS identity.i_x_webauthn_credentials_user_id;
DROP INDEX IF EXISTS identity.i_x_webauthn_credentials_credential_id;
DROP INDEX IF EXISTS identity.i_x_webauthn_challenges_user_id;
DROP INDEX IF EXISTS identity.i_x_webauthn_challenges_pending_token_hash;
DROP INDEX IF EXISTS identity.i_x_webauthn_challenges_expires_at;
DROP INDEX IF EXISTS identity.i_x_users_normalized_email;
DROP INDEX IF EXISTS identity.i_x_sessions_user_id;
DROP INDEX IF EXISTS identity.i_x_sessions_token_hash;
DROP INDEX IF EXISTS identity.i_x_sessions_expires_at;
DROP INDEX IF EXISTS identity.i_x_sessions_active_tenant_id;
DROP INDEX IF EXISTS identity.i_x_refresh_tokens_user_id;
DROP INDEX IF EXISTS identity.i_x_refresh_tokens_token_hash;
DROP INDEX IF EXISTS identity.i_x_refresh_tokens_session_id;
DROP INDEX IF EXISTS identity.i_x_refresh_tokens_expires_at;
DROP INDEX IF EXISTS identity.i_x_platform_operators_user_id;
DROP INDEX IF EXISTS identity.i_x_password_reset_tokens_user_id;
DROP INDEX IF EXISTS identity.i_x_password_reset_tokens_token_hash;
DROP INDEX IF EXISTS identity.i_x_email_verification_tokens_token_hash;
DROP INDEX IF EXISTS identity.i_x_access_token_denials_user_id;
DROP INDEX IF EXISTS identity.i_x_access_token_denials_jti;
DROP INDEX IF EXISTS identity.i_x_access_token_denials_expires_at;
DROP INDEX IF EXISTS finance.i_x_reversals_tenant_id_payment_id;
DROP INDEX IF EXISTS finance.i_x_reversals_tenant_id_invoice_id;
DROP INDEX IF EXISTS finance.i_x_reversals_tenant_id_idempotency_key;
DROP INDEX IF EXISTS finance.i_x_reversals_tenant_id_id;
DROP INDEX IF EXISTS finance.i_x_reversals_tenant_id_created_at;
DROP INDEX IF EXISTS finance.i_x_reversal_allocations_tenant_id_reversal_id_payment_allocati;
DROP INDEX IF EXISTS finance.i_x_reversal_allocations_reversal_id;
DROP INDEX IF EXISTS finance.i_x_reversal_allocations_payment_allocation_id;
DROP INDEX IF EXISTS finance.i_x_reconciliation_records_tenant_id_provider_provider_event_id;
DROP INDEX IF EXISTS finance.i_x_reconciliation_records_tenant_id_payment_id;
DROP INDEX IF EXISTS finance.i_x_reconciliation_records_tenant_id_payment_attempt_id;
DROP INDEX IF EXISTS finance.i_x_reconciliation_records_tenant_id_id;
DROP INDEX IF EXISTS finance.i_x_receipts_tenant_id_receipt_number;
DROP INDEX IF EXISTS finance.i_x_receipts_tenant_id_payment_id;
DROP INDEX IF EXISTS finance.i_x_receipts_tenant_id_id;
DROP INDEX IF EXISTS finance.i_x_payments_tenant_id_student_id_status;
DROP INDEX IF EXISTS finance.i_x_payments_tenant_id_paid_at;
DROP INDEX IF EXISTS finance.i_x_payments_tenant_id_number;
DROP INDEX IF EXISTS finance.i_x_payments_tenant_id_idempotency_key;
DROP INDEX IF EXISTS finance.i_x_payment_attempts_tenant_id_provider_provider_order_id;
DROP INDEX IF EXISTS finance.i_x_payment_attempts_tenant_id_payment_id;
DROP INDEX IF EXISTS finance.i_x_payment_attempts_provider_status_updated_at;
DROP INDEX IF EXISTS finance.i_x_payment_attempts_provider_provider_order_id;
DROP INDEX IF EXISTS finance.i_x_payment_allocations_tenant_id_payment_id_invoice_id;
DROP INDEX IF EXISTS finance.i_x_payment_allocations_tenant_id_invoice_id;
DROP INDEX IF EXISTS finance.i_x_payment_allocations_tenant_id_id;
DROP INDEX IF EXISTS finance.i_x_invoices_tenant_id_student_id_status;
DROP INDEX IF EXISTS finance.i_x_invoices_tenant_id_status_due_date;
DROP INDEX IF EXISTS finance.i_x_invoices_tenant_id_number;
DROP INDEX IF EXISTS finance.i_x_invoices_tenant_id_issue_date;
DROP INDEX IF EXISTS finance.i_x_invoices_tenant_id_group_id;
DROP INDEX IF EXISTS finance.i_x_invoices_tenant_id_due_date;
DROP INDEX IF EXISTS finance.i_x_invoice_lines_tenant_id_invoice_id_sort_order;
DROP INDEX IF EXISTS finance.i_x_invoice_lines_tenant_id_id;
DROP INDEX IF EXISTS finance.i_x_expenses_tenant_id_id;
DROP INDEX IF EXISTS finance.i_x_expenses_tenant_id_expense_date;
DROP INDEX IF EXISTS exams.i_x_exams_tenant_id_group_id_status;
DROP INDEX IF EXISTS exams.i_x_exams_tenant_id_ai_job_id;
DROP INDEX IF EXISTS exams.i_x_exam_submissions_tenant_id_student_id;
DROP INDEX IF EXISTS exams.i_x_exam_submissions_tenant_id_id;
DROP INDEX IF EXISTS exams.i_x_exam_submissions_tenant_id_exam_id_student_id;
DROP INDEX IF EXISTS exams.i_x_exam_questions_tenant_id_id;
DROP INDEX IF EXISTS exams.i_x_exam_questions_tenant_id_exam_id_sort_order;
DROP INDEX IF EXISTS exams.i_x_exam_print_assignments_token_hash;
DROP INDEX IF EXISTS exams.i_x_exam_print_assignments_tenant_id_student_id;
DROP INDEX IF EXISTS exams.i_x_exam_print_assignments_tenant_id_id;
DROP INDEX IF EXISTS exams.i_x_exam_print_assignments_tenant_id_exam_id_student_id;
DROP INDEX IF EXISTS exams.i_x_exam_marks_tenant_id_student_id;
DROP INDEX IF EXISTS exams.i_x_exam_marks_tenant_id_id;
DROP INDEX IF EXISTS exams.i_x_exam_marks_tenant_id_exam_id_student_id;
DROP INDEX IF EXISTS attendance.i_x_attendance_records_tenant_id_student_id_recorded_at;
DROP INDEX IF EXISTS attendance.i_x_attendance_records_tenant_id_id;
DROP INDEX IF EXISTS attendance.i_x_attendance_records_tenant_id_class_session_id_student_id;
DROP INDEX IF EXISTS academic.i_x_students_tenant_id_student_code;
DROP INDEX IF EXISTS academic.i_x_students_tenant_id_status_full_name;
DROP INDEX IF EXISTS academic.i_x_groups_tenant_id_teacher_id_status;
DROP INDEX IF EXISTS academic.i_x_groups_tenant_id_status_name;
DROP INDEX IF EXISTS academic.i_x_group_operational_signals_tenant_id_student_id_resolved_at;
DROP INDEX IF EXISTS academic.i_x_group_operational_signals_tenant_id_group_id_created_at;
DROP INDEX IF EXISTS academic.i_x_group_assignments_tenant_id_linked_exam_id;
DROP INDEX IF EXISTS academic.i_x_group_assignments_tenant_id_id;
DROP INDEX IF EXISTS academic.i_x_group_assignments_tenant_id_group_id_due_on;
DROP INDEX IF EXISTS academic.i_x_group_assignments_tenant_id_attachment_file_id;
DROP INDEX IF EXISTS academic.i_x_group_announcements_tenant_id_group_id_published_at;
DROP INDEX IF EXISTS academic.i_x_enrollments_tenant_id_student_id_group_id;
DROP INDEX IF EXISTS academic.i_x_enrollments_tenant_id_id;
DROP INDEX IF EXISTS academic.i_x_enrollments_tenant_id_group_id_status;
DROP INDEX IF EXISTS academic.i_x_class_sessions_tenant_id_group_id_starts_at;
DROP INDEX IF EXISTS academic.i_x_assignment_submissions_tenant_assignment_student;
ALTER TABLE IF EXISTS ONLY tenancy.tenants DROP CONSTRAINT IF EXISTS p_k_tenants;
ALTER TABLE IF EXISTS ONLY tenancy.tenant_sequences DROP CONSTRAINT IF EXISTS p_k_tenant_sequences;
ALTER TABLE IF EXISTS ONLY tenancy.memberships DROP CONSTRAINT IF EXISTS p_k_memberships;
ALTER TABLE IF EXISTS ONLY tenancy.invitations DROP CONSTRAINT IF EXISTS p_k_invitations;
ALTER TABLE IF EXISTS ONLY tenancy.memberships DROP CONSTRAINT IF EXISTS a_k_memberships_tenant_id_user_id;
ALTER TABLE IF EXISTS ONLY subscriptions.tenant_subscriptions DROP CONSTRAINT IF EXISTS p_k_tenant_subscriptions;
ALTER TABLE IF EXISTS ONLY subscriptions.plans DROP CONSTRAINT IF EXISTS p_k_plans;
ALTER TABLE IF EXISTS ONLY subscriptions.invoices DROP CONSTRAINT IF EXISTS p_k_invoices;
ALTER TABLE IF EXISTS ONLY subscriptions.tenant_subscriptions DROP CONSTRAINT IF EXISTS a_k_tenant_subscriptions_tenant_id_id;
ALTER TABLE IF EXISTS ONLY platform.retention_runs DROP CONSTRAINT IF EXISTS p_k_retention_runs;
ALTER TABLE IF EXISTS ONLY platform.retention_policies DROP CONSTRAINT IF EXISTS p_k_retention_policies;
ALTER TABLE IF EXISTS ONLY platform.outbox_events DROP CONSTRAINT IF EXISTS p_k_outbox_events;
ALTER TABLE IF EXISTS ONLY platform.legal_holds DROP CONSTRAINT IF EXISTS p_k_legal_holds;
ALTER TABLE IF EXISTS ONLY platform.idempotency_records DROP CONSTRAINT IF EXISTS p_k_idempotency_records;
ALTER TABLE IF EXISTS ONLY platform.file_objects DROP CONSTRAINT IF EXISTS p_k_file_objects;
ALTER TABLE IF EXISTS ONLY platform.background_jobs DROP CONSTRAINT IF EXISTS p_k_background_jobs;
ALTER TABLE IF EXISTS ONLY platform.audit_logs DROP CONSTRAINT IF EXISTS p_k_audit_logs;
ALTER TABLE IF EXISTS ONLY platform.file_objects DROP CONSTRAINT IF EXISTS a_k_file_objects_tenant_id_id;
ALTER TABLE IF EXISTS ONLY platform.__ef_migrations_history DROP CONSTRAINT IF EXISTS "PK___ef_migrations_history";
ALTER TABLE IF EXISTS ONLY notifications.notifications DROP CONSTRAINT IF EXISTS p_k_notifications;
ALTER TABLE IF EXISTS ONLY notifications.communication_preferences DROP CONSTRAINT IF EXISTS p_k_communication_preferences;
ALTER TABLE IF EXISTS ONLY learning.video_assets DROP CONSTRAINT IF EXISTS p_k_video_assets;
ALTER TABLE IF EXISTS ONLY learning.ai_jobs DROP CONSTRAINT IF EXISTS p_k_ai_jobs;
ALTER TABLE IF EXISTS ONLY learning.ai_jobs DROP CONSTRAINT IF EXISTS a_k_ai_jobs_tenant_id_id;
ALTER TABLE IF EXISTS ONLY identity.webauthn_credentials DROP CONSTRAINT IF EXISTS p_k_webauthn_credentials;
ALTER TABLE IF EXISTS ONLY identity.webauthn_challenges DROP CONSTRAINT IF EXISTS p_k_webauthn_challenges;
ALTER TABLE IF EXISTS ONLY identity.users DROP CONSTRAINT IF EXISTS p_k_users;
ALTER TABLE IF EXISTS ONLY identity.sessions DROP CONSTRAINT IF EXISTS p_k_sessions;
ALTER TABLE IF EXISTS ONLY identity.refresh_tokens DROP CONSTRAINT IF EXISTS p_k_refresh_tokens;
ALTER TABLE IF EXISTS ONLY identity.platform_operators DROP CONSTRAINT IF EXISTS p_k_platform_operators;
ALTER TABLE IF EXISTS ONLY identity.password_reset_tokens DROP CONSTRAINT IF EXISTS p_k_password_reset_tokens;
ALTER TABLE IF EXISTS ONLY identity.email_verification_tokens DROP CONSTRAINT IF EXISTS p_k_email_verification_tokens;
ALTER TABLE IF EXISTS ONLY identity.access_token_denials DROP CONSTRAINT IF EXISTS p_k_access_token_denials;
ALTER TABLE IF EXISTS ONLY finance.reversals DROP CONSTRAINT IF EXISTS p_k_reversals;
ALTER TABLE IF EXISTS ONLY finance.reversal_allocations DROP CONSTRAINT IF EXISTS p_k_reversal_allocations;
ALTER TABLE IF EXISTS ONLY finance.reconciliation_records DROP CONSTRAINT IF EXISTS p_k_reconciliation_records;
ALTER TABLE IF EXISTS ONLY finance.receipts DROP CONSTRAINT IF EXISTS p_k_receipts;
ALTER TABLE IF EXISTS ONLY finance.payments DROP CONSTRAINT IF EXISTS p_k_payments;
ALTER TABLE IF EXISTS ONLY finance.payment_attempts DROP CONSTRAINT IF EXISTS p_k_payment_attempts;
ALTER TABLE IF EXISTS ONLY finance.payment_allocations DROP CONSTRAINT IF EXISTS p_k_payment_allocations;
ALTER TABLE IF EXISTS ONLY finance.invoices DROP CONSTRAINT IF EXISTS p_k_invoices;
ALTER TABLE IF EXISTS ONLY finance.invoice_lines DROP CONSTRAINT IF EXISTS p_k_invoice_lines;
ALTER TABLE IF EXISTS ONLY finance.expenses DROP CONSTRAINT IF EXISTS p_k_expenses;
ALTER TABLE IF EXISTS ONLY finance.payments DROP CONSTRAINT IF EXISTS a_k_payments_tenant_id_id;
ALTER TABLE IF EXISTS ONLY finance.payment_attempts DROP CONSTRAINT IF EXISTS a_k_payment_attempts_tenant_id_id;
ALTER TABLE IF EXISTS ONLY finance.invoices DROP CONSTRAINT IF EXISTS a_k_invoices_tenant_id_id;
ALTER TABLE IF EXISTS ONLY exams.exams DROP CONSTRAINT IF EXISTS p_k_exams;
ALTER TABLE IF EXISTS ONLY exams.exam_submissions DROP CONSTRAINT IF EXISTS p_k_exam_submissions;
ALTER TABLE IF EXISTS ONLY exams.exam_questions DROP CONSTRAINT IF EXISTS p_k_exam_questions;
ALTER TABLE IF EXISTS ONLY exams.exam_print_assignments DROP CONSTRAINT IF EXISTS p_k_exam_print_assignments;
ALTER TABLE IF EXISTS ONLY exams.exam_marks DROP CONSTRAINT IF EXISTS p_k_exam_marks;
ALTER TABLE IF EXISTS ONLY exams.exams DROP CONSTRAINT IF EXISTS a_k_exams_tenant_id_id;
ALTER TABLE IF EXISTS ONLY attendance.attendance_records DROP CONSTRAINT IF EXISTS p_k_attendance_records;
ALTER TABLE IF EXISTS ONLY academic.students DROP CONSTRAINT IF EXISTS p_k_students;
ALTER TABLE IF EXISTS ONLY academic.groups DROP CONSTRAINT IF EXISTS p_k_groups;
ALTER TABLE IF EXISTS ONLY academic.group_operational_signals DROP CONSTRAINT IF EXISTS p_k_group_operational_signals;
ALTER TABLE IF EXISTS ONLY academic.group_assignments DROP CONSTRAINT IF EXISTS p_k_group_assignments;
ALTER TABLE IF EXISTS ONLY academic.group_announcements DROP CONSTRAINT IF EXISTS p_k_group_announcements;
ALTER TABLE IF EXISTS ONLY academic.enrollments DROP CONSTRAINT IF EXISTS p_k_enrollments;
ALTER TABLE IF EXISTS ONLY academic.class_sessions DROP CONSTRAINT IF EXISTS p_k_class_sessions;
ALTER TABLE IF EXISTS ONLY academic.assignment_submissions DROP CONSTRAINT IF EXISTS assignment_submissions_pkey;
ALTER TABLE IF EXISTS ONLY academic.students DROP CONSTRAINT IF EXISTS a_k_students_tenant_id_id;
ALTER TABLE IF EXISTS ONLY academic.groups DROP CONSTRAINT IF EXISTS a_k_groups_tenant_id_id;
ALTER TABLE IF EXISTS ONLY academic.class_sessions DROP CONSTRAINT IF EXISTS a_k_class_sessions_tenant_id_id;
DROP TABLE IF EXISTS tenancy.tenants;
DROP TABLE IF EXISTS tenancy.tenant_sequences;
DROP TABLE IF EXISTS tenancy.memberships;
DROP TABLE IF EXISTS tenancy.invitations;
DROP TABLE IF EXISTS subscriptions.tenant_subscriptions;
DROP TABLE IF EXISTS subscriptions.plans;
DROP TABLE IF EXISTS subscriptions.invoices;
DROP TABLE IF EXISTS platform.retention_runs;
DROP TABLE IF EXISTS platform.retention_policies;
DROP TABLE IF EXISTS platform.outbox_events;
DROP TABLE IF EXISTS platform.legal_holds;
DROP TABLE IF EXISTS platform.idempotency_records;
DROP TABLE IF EXISTS platform.file_objects;
DROP TABLE IF EXISTS platform.background_jobs;
DROP TABLE IF EXISTS platform.audit_logs;
DROP TABLE IF EXISTS platform.__ef_migrations_history;
DROP TABLE IF EXISTS notifications.notifications;
DROP TABLE IF EXISTS notifications.communication_preferences;
DROP TABLE IF EXISTS learning.video_assets;
DROP TABLE IF EXISTS learning.ai_jobs;
DROP TABLE IF EXISTS identity.webauthn_credentials;
DROP TABLE IF EXISTS identity.webauthn_challenges;
DROP TABLE IF EXISTS identity.users;
DROP TABLE IF EXISTS identity.sessions;
DROP TABLE IF EXISTS identity.refresh_tokens;
DROP TABLE IF EXISTS identity.platform_operators;
DROP TABLE IF EXISTS identity.password_reset_tokens;
DROP TABLE IF EXISTS identity.email_verification_tokens;
DROP TABLE IF EXISTS identity.access_token_denials;
DROP TABLE IF EXISTS finance.reversals;
DROP TABLE IF EXISTS finance.reversal_allocations;
DROP TABLE IF EXISTS finance.reconciliation_records;
DROP TABLE IF EXISTS finance.receipts;
DROP TABLE IF EXISTS finance.payments;
DROP TABLE IF EXISTS finance.payment_attempts;
DROP TABLE IF EXISTS finance.payment_allocations;
DROP TABLE IF EXISTS finance.invoices;
DROP TABLE IF EXISTS finance.invoice_lines;
DROP TABLE IF EXISTS finance.expenses;
DROP TABLE IF EXISTS exams.exams;
DROP TABLE IF EXISTS exams.exam_submissions;
DROP TABLE IF EXISTS exams.exam_questions;
DROP TABLE IF EXISTS exams.exam_print_assignments;
DROP TABLE IF EXISTS exams.exam_marks;
DROP TABLE IF EXISTS attendance.attendance_records;
DROP TABLE IF EXISTS academic.students;
DROP TABLE IF EXISTS academic.groups;
DROP TABLE IF EXISTS academic.group_operational_signals;
DROP TABLE IF EXISTS academic.group_assignments;
DROP TABLE IF EXISTS academic.group_announcements;
DROP TABLE IF EXISTS academic.enrollments;
DROP TABLE IF EXISTS academic.class_sessions;
DROP TABLE IF EXISTS academic.assignment_submissions;
DROP FUNCTION IF EXISTS identity.purge_expired_sessions(p_limit integer);
DROP FUNCTION IF EXISTS finance.reject_reversal_mutation();
DROP FUNCTION IF EXISTS finance.reject_reversal_allocation_mutation();
DROP FUNCTION IF EXISTS app_private.is_worker();
DROP FUNCTION IF EXISTS app_private.is_teacher();
DROP FUNCTION IF EXISTS app_private.is_platform_operator();
DROP FUNCTION IF EXISTS app_private.flag(setting_name text);
DROP FUNCTION IF EXISTS app_private.current_user_id();
DROP FUNCTION IF EXISTS app_private.current_tenant_id();
DROP SCHEMA IF EXISTS tenancy;
DROP SCHEMA IF EXISTS subscriptions;
DROP SCHEMA IF EXISTS platform;
DROP SCHEMA IF EXISTS notifications;
DROP SCHEMA IF EXISTS learning;
DROP SCHEMA IF EXISTS identity;
DROP SCHEMA IF EXISTS finance;
DROP SCHEMA IF EXISTS exams;
DROP SCHEMA IF EXISTS attendance;
DROP SCHEMA IF EXISTS app_private;
DROP SCHEMA IF EXISTS academic;
--
-- Name: academic; Type: SCHEMA; Schema: -; Owner: -
--

CREATE SCHEMA academic;


--
-- Name: app_private; Type: SCHEMA; Schema: -; Owner: -
--

CREATE SCHEMA app_private;


--
-- Name: attendance; Type: SCHEMA; Schema: -; Owner: -
--

CREATE SCHEMA attendance;


--
-- Name: exams; Type: SCHEMA; Schema: -; Owner: -
--

CREATE SCHEMA exams;


--
-- Name: finance; Type: SCHEMA; Schema: -; Owner: -
--

CREATE SCHEMA finance;


--
-- Name: identity; Type: SCHEMA; Schema: -; Owner: -
--

CREATE SCHEMA identity;


--
-- Name: learning; Type: SCHEMA; Schema: -; Owner: -
--

CREATE SCHEMA learning;


--
-- Name: notifications; Type: SCHEMA; Schema: -; Owner: -
--

CREATE SCHEMA notifications;


--
-- Name: platform; Type: SCHEMA; Schema: -; Owner: -
--

CREATE SCHEMA platform;


--
-- Name: subscriptions; Type: SCHEMA; Schema: -; Owner: -
--

CREATE SCHEMA subscriptions;


--
-- Name: tenancy; Type: SCHEMA; Schema: -; Owner: -
--

CREATE SCHEMA tenancy;


--
-- Name: current_tenant_id(); Type: FUNCTION; Schema: app_private; Owner: -
--

CREATE FUNCTION app_private.current_tenant_id() RETURNS uuid
    LANGUAGE sql STABLE PARALLEL SAFE
    AS $$
    SELECT NULLIF(current_setting('app.current_tenant_id', true), '')::uuid
$$;


--
-- Name: current_user_id(); Type: FUNCTION; Schema: app_private; Owner: -
--

CREATE FUNCTION app_private.current_user_id() RETURNS uuid
    LANGUAGE sql STABLE PARALLEL SAFE
    AS $$
    SELECT NULLIF(current_setting('app.current_user_id', true), '')::uuid
$$;


--
-- Name: flag(text); Type: FUNCTION; Schema: app_private; Owner: -
--

CREATE FUNCTION app_private.flag(setting_name text) RETURNS boolean
    LANGUAGE sql STABLE PARALLEL SAFE
    AS $$
    SELECT COALESCE(NULLIF(current_setting(setting_name, true), '')::boolean, false)
$$;


--
-- Name: is_platform_operator(); Type: FUNCTION; Schema: app_private; Owner: -
--

CREATE FUNCTION app_private.is_platform_operator() RETURNS boolean
    LANGUAGE sql STABLE PARALLEL SAFE
    AS $$
    SELECT app_private.flag('app.is_platform_operator')
$$;


--
-- Name: is_teacher(); Type: FUNCTION; Schema: app_private; Owner: -
--

CREATE FUNCTION app_private.is_teacher() RETURNS boolean
    LANGUAGE sql STABLE PARALLEL SAFE
    AS $$
    SELECT EXISTS (
        SELECT 1
        FROM tenancy.memberships m
        WHERE m.tenant_id = app_private.current_tenant_id()
          AND m.user_id = app_private.current_user_id()
          AND m.role = 'Teacher'
          AND m.status = 'Active'
    )
$$;


--
-- Name: is_worker(); Type: FUNCTION; Schema: app_private; Owner: -
--

CREATE FUNCTION app_private.is_worker() RETURNS boolean
    LANGUAGE sql STABLE PARALLEL SAFE
    AS $$
    SELECT app_private.flag('app.worker')
$$;


--
-- Name: reject_reversal_allocation_mutation(); Type: FUNCTION; Schema: finance; Owner: -
--

CREATE FUNCTION finance.reject_reversal_allocation_mutation() RETURNS trigger
    LANGUAGE plpgsql
    AS $$
BEGIN
    RAISE EXCEPTION 'finance.reversal_allocations is append-only'
        USING ERRCODE = '55000';
END;
$$;


--
-- Name: reject_reversal_mutation(); Type: FUNCTION; Schema: finance; Owner: -
--

CREATE FUNCTION finance.reject_reversal_mutation() RETURNS trigger
    LANGUAGE plpgsql
    AS $$
BEGIN
    RAISE EXCEPTION 'finance.reversals is append-only'
        USING ERRCODE = '55000';
END;
$$;


--
-- Name: purge_expired_sessions(integer); Type: FUNCTION; Schema: identity; Owner: -
--

CREATE FUNCTION identity.purge_expired_sessions(p_limit integer DEFAULT 1000) RETURNS integer
    LANGUAGE plpgsql SECURITY DEFINER
    SET search_path TO 'identity', 'pg_temp'
    AS $$
DECLARE
    deleted_count integer;
BEGIN
    IF p_limit IS NULL OR p_limit < 1 THEN
        RAISE EXCEPTION 'p_limit must be a positive integer';
    END IF;

    WITH expired AS (
        SELECT id
        FROM identity.sessions
        WHERE (revoked_at IS NOT NULL AND revoked_at < now() - interval '30 days')
           OR (revoked_at IS NULL AND
               (expires_at < now() - interval '30 days' OR idle_expires_at < now() - interval '30 days'))
        ORDER BY COALESCE(revoked_at, expires_at), id
        LIMIT p_limit
        FOR UPDATE SKIP LOCKED
    )
    DELETE FROM identity.sessions s
    USING expired e
    WHERE s.id = e.id;

    GET DIAGNOSTICS deleted_count = ROW_COUNT;
    RETURN deleted_count;
END;
$$;


SET default_tablespace = '';

SET default_table_access_method = heap;

--
-- Name: assignment_submissions; Type: TABLE; Schema: academic; Owner: -
--

CREATE TABLE academic.assignment_submissions (
    id uuid NOT NULL,
    tenant_id uuid NOT NULL,
    assignment_id uuid NOT NULL,
    student_id uuid NOT NULL,
    file_id uuid,
    notes character varying(2000),
    submitted_at timestamp with time zone NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone NOT NULL
);

ALTER TABLE ONLY academic.assignment_submissions FORCE ROW LEVEL SECURITY;


--
-- Name: class_sessions; Type: TABLE; Schema: academic; Owner: -
--

CREATE TABLE academic.class_sessions (
    id uuid NOT NULL,
    group_id uuid NOT NULL,
    title character varying(200) NOT NULL,
    starts_at timestamp with time zone NOT NULL,
    ends_at timestamp with time zone NOT NULL,
    location character varying(200),
    status character varying(32) NOT NULL,
    created_by_user_id uuid,
    tenant_id uuid NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone NOT NULL
);

ALTER TABLE ONLY academic.class_sessions FORCE ROW LEVEL SECURITY;


--
-- Name: enrollments; Type: TABLE; Schema: academic; Owner: -
--

CREATE TABLE academic.enrollments (
    id uuid NOT NULL,
    student_id uuid NOT NULL,
    group_id uuid NOT NULL,
    enrolled_at date NOT NULL,
    status character varying(32) NOT NULL,
    tenant_id uuid NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone NOT NULL
);

ALTER TABLE ONLY academic.enrollments FORCE ROW LEVEL SECURITY;


--
-- Name: group_announcements; Type: TABLE; Schema: academic; Owner: -
--

CREATE TABLE academic.group_announcements (
    id uuid NOT NULL,
    group_id uuid NOT NULL,
    title character varying(200) NOT NULL,
    body character varying(8000) NOT NULL,
    published_at timestamp with time zone NOT NULL,
    created_by_user_id uuid NOT NULL,
    tenant_id uuid NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone NOT NULL
);

ALTER TABLE ONLY academic.group_announcements FORCE ROW LEVEL SECURITY;


--
-- Name: group_assignments; Type: TABLE; Schema: academic; Owner: -
--

CREATE TABLE academic.group_assignments (
    id uuid NOT NULL,
    group_id uuid NOT NULL,
    title character varying(200) NOT NULL,
    instructions character varying(4000),
    due_on date,
    attachment_file_id uuid,
    linked_exam_id uuid,
    created_by_user_id uuid NOT NULL,
    tenant_id uuid NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone NOT NULL
);

ALTER TABLE ONLY academic.group_assignments FORCE ROW LEVEL SECURITY;


--
-- Name: group_operational_signals; Type: TABLE; Schema: academic; Owner: -
--

CREATE TABLE academic.group_operational_signals (
    id uuid NOT NULL,
    group_id uuid NOT NULL,
    student_id uuid,
    signal_type character varying(40) NOT NULL,
    severity character varying(20) NOT NULL,
    title character varying(200) NOT NULL,
    detail character varying(4000),
    suggested_message character varying(4000),
    resolved_at timestamp with time zone,
    created_by_user_id uuid NOT NULL,
    tenant_id uuid NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone NOT NULL
);

ALTER TABLE ONLY academic.group_operational_signals FORCE ROW LEVEL SECURITY;


--
-- Name: groups; Type: TABLE; Schema: academic; Owner: -
--

CREATE TABLE academic.groups (
    id uuid NOT NULL,
    name character varying(200) NOT NULL,
    description character varying(2000),
    subject character varying(120),
    monthly_fee numeric(18,2) NOT NULL,
    capacity integer,
    status character varying(32) NOT NULL,
    academic_year character varying(40) NOT NULL,
    created_by_user_id uuid,
    tenant_id uuid NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone NOT NULL,
    schedule_days text[] DEFAULT ARRAY[]::text[] NOT NULL,
    schedule_time time without time zone,
    teacher_id uuid
);

ALTER TABLE ONLY academic.groups FORCE ROW LEVEL SECURITY;


--
-- Name: students; Type: TABLE; Schema: academic; Owner: -
--

CREATE TABLE academic.students (
    id uuid NOT NULL,
    student_code character varying(80) NOT NULL,
    full_name character varying(200) NOT NULL,
    guardian_name character varying(200),
    guardian_phone character varying(40),
    guardian_email character varying(320),
    date_of_birth date,
    gender character varying(30),
    status character varying(32) NOT NULL,
    notes character varying(2000),
    enrolled_at date NOT NULL,
    anonymized_at timestamp with time zone,
    created_by_user_id uuid,
    tenant_id uuid NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone NOT NULL,
    user_id uuid,
    activation_token_hash character varying(128),
    activation_expires_at timestamp with time zone,
    phone character varying(40),
    qr_payload character varying(160),
    agreed_fee numeric(18,2)
);

ALTER TABLE ONLY academic.students FORCE ROW LEVEL SECURITY;


--
-- Name: attendance_records; Type: TABLE; Schema: attendance; Owner: -
--

CREATE TABLE attendance.attendance_records (
    id uuid NOT NULL,
    class_session_id uuid NOT NULL,
    student_id uuid NOT NULL,
    status character varying(32) NOT NULL,
    notes character varying(1000),
    recorded_at timestamp with time zone NOT NULL,
    recorded_by_user_id uuid NOT NULL,
    corrected_at timestamp with time zone,
    corrected_by_user_id uuid,
    tenant_id uuid NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone NOT NULL
);

ALTER TABLE ONLY attendance.attendance_records FORCE ROW LEVEL SECURITY;


--
-- Name: exam_marks; Type: TABLE; Schema: exams; Owner: -
--

CREATE TABLE exams.exam_marks (
    id uuid NOT NULL,
    exam_id uuid NOT NULL,
    student_id uuid NOT NULL,
    score numeric(18,2) NOT NULL,
    graded_by_user_id uuid NOT NULL,
    graded_at timestamp with time zone NOT NULL,
    notes character varying(1000),
    tenant_id uuid NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone NOT NULL
);

ALTER TABLE ONLY exams.exam_marks FORCE ROW LEVEL SECURITY;


--
-- Name: exam_print_assignments; Type: TABLE; Schema: exams; Owner: -
--

CREATE TABLE exams.exam_print_assignments (
    id uuid NOT NULL,
    exam_id uuid NOT NULL,
    student_id uuid NOT NULL,
    token_hash character varying(64) NOT NULL,
    printed_at timestamp with time zone,
    print_batch_id uuid,
    tenant_id uuid NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone NOT NULL
);

ALTER TABLE ONLY exams.exam_print_assignments FORCE ROW LEVEL SECURITY;


--
-- Name: exam_questions; Type: TABLE; Schema: exams; Owner: -
--

CREATE TABLE exams.exam_questions (
    id uuid NOT NULL,
    exam_id uuid NOT NULL,
    sort_order integer NOT NULL,
    text text NOT NULL,
    marks numeric(18,2) NOT NULL,
    answer_key text,
    tenant_id uuid NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone NOT NULL,
    difficulty character varying(16) DEFAULT 'medium'::character varying NOT NULL,
    options_json jsonb DEFAULT '[]'::jsonb NOT NULL,
    question_type character varying(32) DEFAULT 'short_answer'::character varying NOT NULL
);

ALTER TABLE ONLY exams.exam_questions FORCE ROW LEVEL SECURITY;


--
-- Name: exam_submissions; Type: TABLE; Schema: exams; Owner: -
--

CREATE TABLE exams.exam_submissions (
    id uuid NOT NULL,
    exam_id uuid NOT NULL,
    student_id uuid NOT NULL,
    answers_json jsonb NOT NULL,
    auto_score numeric(18,2),
    final_score numeric(18,2),
    status character varying(32) NOT NULL,
    submitted_at timestamp with time zone NOT NULL,
    graded_at timestamp with time zone,
    graded_by_user_id uuid,
    notes character varying(1000),
    tenant_id uuid NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone NOT NULL
);

ALTER TABLE ONLY exams.exam_submissions FORCE ROW LEVEL SECURITY;


--
-- Name: exams; Type: TABLE; Schema: exams; Owner: -
--

CREATE TABLE exams.exams (
    id uuid NOT NULL,
    group_id uuid NOT NULL,
    title character varying(250) NOT NULL,
    instructions character varying(4000),
    total_marks numeric(18,2) NOT NULL,
    status character varying(32) NOT NULL,
    source character varying(32) NOT NULL,
    ai_job_id uuid,
    created_by_user_id uuid NOT NULL,
    approved_by_user_id uuid,
    approved_at timestamp with time zone,
    tenant_id uuid NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone NOT NULL
);

ALTER TABLE ONLY exams.exams FORCE ROW LEVEL SECURITY;


--
-- Name: expenses; Type: TABLE; Schema: finance; Owner: -
--

CREATE TABLE finance.expenses (
    id uuid NOT NULL,
    category character varying(120) NOT NULL,
    vendor character varying(200),
    expense_date date NOT NULL,
    amount numeric(18,2) NOT NULL,
    currency character varying(3) NOT NULL,
    status character varying(32) NOT NULL,
    notes character varying(2000),
    created_by_user_id uuid NOT NULL,
    tenant_id uuid NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone NOT NULL,
    CONSTRAINT ck_expenses_amount CHECK ((amount > (0)::numeric))
);

ALTER TABLE ONLY finance.expenses FORCE ROW LEVEL SECURITY;


--
-- Name: invoice_lines; Type: TABLE; Schema: finance; Owner: -
--

CREATE TABLE finance.invoice_lines (
    id uuid NOT NULL,
    invoice_id uuid NOT NULL,
    description character varying(500) NOT NULL,
    quantity numeric(18,4) NOT NULL,
    unit_amount numeric(18,2) NOT NULL,
    line_amount numeric(18,2) NOT NULL,
    sort_order integer NOT NULL,
    tenant_id uuid NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone NOT NULL,
    CONSTRAINT ck_invoice_lines_amounts CHECK (((quantity > (0)::numeric) AND (unit_amount >= (0)::numeric) AND (line_amount >= (0)::numeric)))
);

ALTER TABLE ONLY finance.invoice_lines FORCE ROW LEVEL SECURITY;


--
-- Name: invoices; Type: TABLE; Schema: finance; Owner: -
--

CREATE TABLE finance.invoices (
    id uuid NOT NULL,
    number character varying(40) NOT NULL,
    student_id uuid,
    group_id uuid,
    issue_date date NOT NULL,
    due_date date NOT NULL,
    currency character varying(3) NOT NULL,
    subtotal numeric(18,2) NOT NULL,
    total_amount numeric(18,2) NOT NULL,
    paid_amount numeric(18,2) NOT NULL,
    status character varying(32) NOT NULL,
    notes character varying(2000),
    created_by_user_id uuid NOT NULL,
    voided_by_user_id uuid,
    voided_at timestamp with time zone,
    tenant_id uuid NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone NOT NULL,
    CONSTRAINT ck_invoices_amounts CHECK (((subtotal >= (0)::numeric) AND (total_amount >= (0)::numeric) AND (paid_amount >= (0)::numeric) AND (paid_amount <= total_amount)))
);

ALTER TABLE ONLY finance.invoices FORCE ROW LEVEL SECURITY;


--
-- Name: payment_allocations; Type: TABLE; Schema: finance; Owner: -
--

CREATE TABLE finance.payment_allocations (
    id uuid NOT NULL,
    payment_id uuid NOT NULL,
    invoice_id uuid NOT NULL,
    amount numeric(18,2) NOT NULL,
    reversed_amount numeric(18,2) NOT NULL,
    tenant_id uuid NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone NOT NULL,
    CONSTRAINT ck_payment_allocations_amounts CHECK (((amount > (0)::numeric) AND (reversed_amount >= (0)::numeric) AND (reversed_amount <= amount)))
);

ALTER TABLE ONLY finance.payment_allocations FORCE ROW LEVEL SECURITY;


--
-- Name: payment_attempts; Type: TABLE; Schema: finance; Owner: -
--

CREATE TABLE finance.payment_attempts (
    id uuid NOT NULL,
    payment_id uuid,
    provider character varying(60) NOT NULL,
    provider_order_id character varying(200) NOT NULL,
    provider_event_id character varying(200),
    amount numeric(18,2) NOT NULL,
    currency character varying(3) NOT NULL,
    status character varying(32) NOT NULL,
    request_json jsonb,
    response_json jsonb,
    tenant_id uuid NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone NOT NULL,
    CONSTRAINT ck_payment_attempts_amount CHECK ((amount > (0)::numeric))
);

ALTER TABLE ONLY finance.payment_attempts FORCE ROW LEVEL SECURITY;


--
-- Name: payments; Type: TABLE; Schema: finance; Owner: -
--

CREATE TABLE finance.payments (
    id uuid NOT NULL,
    number character varying(40) NOT NULL,
    student_id uuid NOT NULL,
    amount numeric(18,2) NOT NULL,
    currency character varying(3) NOT NULL,
    method character varying(32) NOT NULL,
    source character varying(32) NOT NULL,
    status character varying(32) NOT NULL,
    provider character varying(60),
    provider_reference character varying(200),
    idempotency_key character varying(200),
    paid_at timestamp with time zone,
    recorded_by_user_id uuid NOT NULL,
    notes character varying(2000),
    tenant_id uuid NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone NOT NULL,
    CONSTRAINT ck_payments_amount CHECK ((amount > (0)::numeric))
);

ALTER TABLE ONLY finance.payments FORCE ROW LEVEL SECURITY;


--
-- Name: receipts; Type: TABLE; Schema: finance; Owner: -
--

CREATE TABLE finance.receipts (
    id uuid NOT NULL,
    payment_id uuid NOT NULL,
    receipt_number character varying(40) NOT NULL,
    issued_at timestamp with time zone NOT NULL,
    issued_by_user_id uuid NOT NULL,
    snapshot_json jsonb NOT NULL,
    tenant_id uuid NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone NOT NULL
);

ALTER TABLE ONLY finance.receipts FORCE ROW LEVEL SECURITY;


--
-- Name: reconciliation_records; Type: TABLE; Schema: finance; Owner: -
--

CREATE TABLE finance.reconciliation_records (
    id uuid NOT NULL,
    provider character varying(60) NOT NULL,
    provider_event_id character varying(200) NOT NULL,
    payment_id uuid,
    payment_attempt_id uuid,
    status character varying(32) NOT NULL,
    details_json jsonb,
    resolved_at timestamp with time zone,
    resolved_by_user_id uuid,
    tenant_id uuid NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone NOT NULL
);

ALTER TABLE ONLY finance.reconciliation_records FORCE ROW LEVEL SECURITY;


--
-- Name: reversal_allocations; Type: TABLE; Schema: finance; Owner: -
--

CREATE TABLE finance.reversal_allocations (
    id uuid NOT NULL,
    reversal_id uuid NOT NULL,
    payment_allocation_id uuid NOT NULL,
    amount numeric(18,2) NOT NULL,
    tenant_id uuid NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone NOT NULL,
    CONSTRAINT ck_reversal_allocations_amount CHECK ((amount > (0)::numeric))
);

ALTER TABLE ONLY finance.reversal_allocations FORCE ROW LEVEL SECURITY;


--
-- Name: reversals; Type: TABLE; Schema: finance; Owner: -
--

CREATE TABLE finance.reversals (
    id uuid NOT NULL,
    payment_id uuid,
    invoice_id uuid,
    type character varying(32) NOT NULL,
    amount numeric(18,2) NOT NULL,
    currency character varying(3) NOT NULL,
    reason character varying(2000) NOT NULL,
    provider_reference character varying(200),
    created_by_user_id uuid NOT NULL,
    tenant_id uuid NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone NOT NULL,
    idempotency_key character varying(200),
    CONSTRAINT ck_reversals_amount CHECK ((amount > (0)::numeric))
);

ALTER TABLE ONLY finance.reversals FORCE ROW LEVEL SECURITY;


--
-- Name: access_token_denials; Type: TABLE; Schema: identity; Owner: -
--

CREATE TABLE identity.access_token_denials (
    id uuid NOT NULL,
    jti character varying(64) NOT NULL,
    user_id uuid NOT NULL,
    session_id uuid,
    expires_at timestamp with time zone NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone NOT NULL
);


--
-- Name: email_verification_tokens; Type: TABLE; Schema: identity; Owner: -
--

CREATE TABLE identity.email_verification_tokens (
    id uuid NOT NULL,
    user_id uuid NOT NULL,
    token_hash character varying(64) NOT NULL,
    expires_at timestamp with time zone NOT NULL,
    used_at timestamp with time zone,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone NOT NULL
);


--
-- Name: password_reset_tokens; Type: TABLE; Schema: identity; Owner: -
--

CREATE TABLE identity.password_reset_tokens (
    id uuid NOT NULL,
    user_id uuid NOT NULL,
    token_hash character varying(64) NOT NULL,
    expires_at timestamp with time zone NOT NULL,
    used_at timestamp with time zone,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone NOT NULL
);


--
-- Name: platform_operators; Type: TABLE; Schema: identity; Owner: -
--

CREATE TABLE identity.platform_operators (
    id uuid NOT NULL,
    user_id uuid NOT NULL,
    status character varying(32) NOT NULL,
    notes character varying(1000),
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone NOT NULL
);


--
-- Name: refresh_tokens; Type: TABLE; Schema: identity; Owner: -
--

CREATE TABLE identity.refresh_tokens (
    id uuid NOT NULL,
    user_id uuid NOT NULL,
    session_id uuid NOT NULL,
    token_hash character varying(64) NOT NULL,
    access_jti character varying(64),
    family_id uuid,
    expires_at timestamp with time zone NOT NULL,
    revoked_at timestamp with time zone,
    replaced_at timestamp with time zone,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone NOT NULL
);


--
-- Name: sessions; Type: TABLE; Schema: identity; Owner: -
--

CREATE TABLE identity.sessions (
    id uuid NOT NULL,
    user_id uuid NOT NULL,
    token_hash character varying(64) NOT NULL,
    active_tenant_id uuid,
    permissions_version integer NOT NULL,
    last_seen_at timestamp with time zone NOT NULL,
    expires_at timestamp with time zone NOT NULL,
    idle_expires_at timestamp with time zone NOT NULL,
    revoked_at timestamp with time zone,
    ip_hash character varying(64),
    user_agent_hash character varying(64),
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone NOT NULL
);


--
-- Name: users; Type: TABLE; Schema: identity; Owner: -
--

CREATE TABLE identity.users (
    id uuid NOT NULL,
    email character varying(320) NOT NULL,
    normalized_email character varying(320) NOT NULL,
    password_hash character varying(500),
    full_name character varying(200) NOT NULL,
    phone character varying(40),
    status character varying(32) NOT NULL,
    email_confirmed boolean NOT NULL,
    last_login_at timestamp with time zone,
    disabled_at timestamp with time zone,
    failed_login_count integer NOT NULL,
    lockout_ends_at timestamp with time zone,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone NOT NULL
);


--
-- Name: webauthn_challenges; Type: TABLE; Schema: identity; Owner: -
--

CREATE TABLE identity.webauthn_challenges (
    id uuid NOT NULL,
    user_id uuid NOT NULL,
    purpose character varying(32) NOT NULL,
    pending_token_hash character varying(64) NOT NULL,
    options_json text NOT NULL,
    requested_tenant_id uuid,
    ip_hash character varying(64),
    user_agent_hash character varying(64),
    expires_at timestamp with time zone NOT NULL,
    consumed_at timestamp with time zone,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone NOT NULL
);


--
-- Name: webauthn_credentials; Type: TABLE; Schema: identity; Owner: -
--

CREATE TABLE identity.webauthn_credentials (
    id uuid NOT NULL,
    user_id uuid NOT NULL,
    credential_id bytea NOT NULL,
    public_key bytea NOT NULL,
    sign_count bigint NOT NULL,
    transports character varying(200),
    aa_guid uuid NOT NULL,
    last_used_at timestamp with time zone,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone NOT NULL
);


--
-- Name: ai_jobs; Type: TABLE; Schema: learning; Owner: -
--

CREATE TABLE learning.ai_jobs (
    id uuid NOT NULL,
    job_type character varying(60) NOT NULL,
    status character varying(32) NOT NULL,
    input_json jsonb NOT NULL,
    output_json jsonb,
    model character varying(120),
    prompt_tokens integer NOT NULL,
    completion_tokens integer NOT NULL,
    cost_usd numeric(18,6) NOT NULL,
    requested_by_user_id uuid NOT NULL,
    approved_by_user_id uuid,
    reviewed_at timestamp with time zone,
    retention_delete_after timestamp with time zone NOT NULL,
    error character varying(4000),
    tenant_id uuid NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone NOT NULL,
    group_id uuid
);

ALTER TABLE ONLY learning.ai_jobs FORCE ROW LEVEL SECURITY;


--
-- Name: video_assets; Type: TABLE; Schema: learning; Owner: -
--

CREATE TABLE learning.video_assets (
    id uuid NOT NULL,
    file_object_id uuid NOT NULL,
    group_id uuid,
    title character varying(250) NOT NULL,
    duration_seconds integer,
    status character varying(32) NOT NULL,
    created_by_user_id uuid NOT NULL,
    tenant_id uuid NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone NOT NULL
);

ALTER TABLE ONLY learning.video_assets FORCE ROW LEVEL SECURITY;


--
-- Name: communication_preferences; Type: TABLE; Schema: notifications; Owner: -
--

CREATE TABLE notifications.communication_preferences (
    id uuid NOT NULL,
    student_id uuid NOT NULL,
    channel character varying(32) NOT NULL,
    opt_in boolean NOT NULL,
    tenant_id uuid NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone NOT NULL
);

ALTER TABLE ONLY notifications.communication_preferences FORCE ROW LEVEL SECURITY;


--
-- Name: notifications; Type: TABLE; Schema: notifications; Owner: -
--

CREATE TABLE notifications.notifications (
    id uuid NOT NULL,
    channel character varying(32) NOT NULL,
    recipient character varying(320) NOT NULL,
    template character varying(120) NOT NULL,
    subject character varying(300),
    body character varying(8000) NOT NULL,
    status character varying(32) NOT NULL,
    provider_message_id character varying(300),
    error character varying(2000),
    sent_at timestamp with time zone,
    created_by_user_id uuid,
    tenant_id uuid NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone NOT NULL,
    student_id uuid
);

ALTER TABLE ONLY notifications.notifications FORCE ROW LEVEL SECURITY;


--
-- Name: __ef_migrations_history; Type: TABLE; Schema: platform; Owner: -
--

CREATE TABLE platform.__ef_migrations_history (
    "MigrationId" character varying(150) NOT NULL,
    "ProductVersion" character varying(32) NOT NULL
);


--
-- Name: audit_logs; Type: TABLE; Schema: platform; Owner: -
--

CREATE TABLE platform.audit_logs (
    id uuid NOT NULL,
    tenant_id uuid,
    actor_user_id uuid,
    actor_type character varying(32) NOT NULL,
    action character varying(120) NOT NULL,
    entity_type character varying(120) NOT NULL,
    entity_id uuid,
    old_values_json jsonb,
    new_values_json jsonb,
    ip_hash character varying(64),
    trace_id character varying(64),
    created_at timestamp with time zone NOT NULL
);

ALTER TABLE ONLY platform.audit_logs FORCE ROW LEVEL SECURITY;


--
-- Name: background_jobs; Type: TABLE; Schema: platform; Owner: -
--

CREATE TABLE platform.background_jobs (
    id uuid NOT NULL,
    tenant_id uuid,
    job_type character varying(120) NOT NULL,
    payload_json jsonb NOT NULL,
    status character varying(32) NOT NULL,
    attempts integer NOT NULL,
    max_attempts integer NOT NULL,
    scheduled_at timestamp with time zone NOT NULL,
    next_attempt_at timestamp with time zone,
    locked_until timestamp with time zone,
    lease_owner character varying(120),
    last_error character varying(4000),
    idempotency_key character varying(200),
    created_at timestamp with time zone NOT NULL,
    completed_at timestamp with time zone
);

ALTER TABLE ONLY platform.background_jobs FORCE ROW LEVEL SECURITY;


--
-- Name: file_objects; Type: TABLE; Schema: platform; Owner: -
--

CREATE TABLE platform.file_objects (
    id uuid NOT NULL,
    bucket character varying(200) NOT NULL,
    object_key character varying(500) NOT NULL,
    file_name character varying(300) NOT NULL,
    content_type character varying(200) NOT NULL,
    size_bytes bigint NOT NULL,
    checksum character varying(128),
    status character varying(32) NOT NULL,
    created_by_user_id uuid NOT NULL,
    deleted_at timestamp with time zone,
    tenant_id uuid NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone NOT NULL,
    group_id uuid,
    extracted_text text
);

ALTER TABLE ONLY platform.file_objects FORCE ROW LEVEL SECURITY;


--
-- Name: idempotency_records; Type: TABLE; Schema: platform; Owner: -
--

CREATE TABLE platform.idempotency_records (
    id uuid NOT NULL,
    tenant_id uuid NOT NULL,
    key character varying(200) NOT NULL,
    endpoint character varying(200) NOT NULL,
    request_hash character varying(64) NOT NULL,
    status character varying(32) NOT NULL,
    response_status_code integer,
    response_json jsonb,
    created_at timestamp with time zone NOT NULL,
    expires_at timestamp with time zone NOT NULL
);

ALTER TABLE ONLY platform.idempotency_records FORCE ROW LEVEL SECURITY;


--
-- Name: legal_holds; Type: TABLE; Schema: platform; Owner: -
--

CREATE TABLE platform.legal_holds (
    id uuid NOT NULL,
    tenant_id uuid,
    entity_type character varying(120) NOT NULL,
    entity_id uuid NOT NULL,
    reason character varying(2000) NOT NULL,
    applied_by_user_id uuid NOT NULL,
    applied_at timestamp with time zone NOT NULL,
    released_by_user_id uuid,
    released_at timestamp with time zone
);

ALTER TABLE ONLY platform.legal_holds FORCE ROW LEVEL SECURITY;


--
-- Name: outbox_events; Type: TABLE; Schema: platform; Owner: -
--

CREATE TABLE platform.outbox_events (
    id uuid NOT NULL,
    tenant_id uuid,
    event_type character varying(160) NOT NULL,
    aggregate_type character varying(120) NOT NULL,
    aggregate_id uuid NOT NULL,
    payload_json jsonb NOT NULL,
    occurred_at timestamp with time zone NOT NULL,
    published_at timestamp with time zone,
    attempts integer NOT NULL,
    status character varying(32) NOT NULL,
    last_error character varying(4000)
);

ALTER TABLE ONLY platform.outbox_events FORCE ROW LEVEL SECURITY;


--
-- Name: retention_policies; Type: TABLE; Schema: platform; Owner: -
--

CREATE TABLE platform.retention_policies (
    id uuid NOT NULL,
    tenant_id uuid,
    data_class character varying(80) NOT NULL,
    retention_months integer NOT NULL,
    enabled boolean NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone NOT NULL
);

ALTER TABLE ONLY platform.retention_policies FORCE ROW LEVEL SECURITY;


--
-- Name: retention_runs; Type: TABLE; Schema: platform; Owner: -
--

CREATE TABLE platform.retention_runs (
    id uuid NOT NULL,
    tenant_id uuid,
    data_class character varying(80) NOT NULL,
    dry_run boolean NOT NULL,
    status character varying(32) NOT NULL,
    cutoff_at timestamp with time zone NOT NULL,
    affected_count integer NOT NULL,
    details_json jsonb,
    started_at timestamp with time zone NOT NULL,
    completed_at timestamp with time zone,
    run_by_user_id uuid
);

ALTER TABLE ONLY platform.retention_runs FORCE ROW LEVEL SECURITY;


--
-- Name: invoices; Type: TABLE; Schema: subscriptions; Owner: -
--

CREATE TABLE subscriptions.invoices (
    id uuid NOT NULL,
    subscription_id uuid NOT NULL,
    number character varying(40) NOT NULL,
    period_start date NOT NULL,
    period_end date NOT NULL,
    amount numeric(18,2) NOT NULL,
    currency character varying(3) NOT NULL,
    due_date date NOT NULL,
    status character varying(32) NOT NULL,
    paid_at timestamp with time zone,
    provider_reference character varying(200),
    tenant_id uuid NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone NOT NULL
);

ALTER TABLE ONLY subscriptions.invoices FORCE ROW LEVEL SECURITY;


--
-- Name: plans; Type: TABLE; Schema: subscriptions; Owner: -
--

CREATE TABLE subscriptions.plans (
    id uuid NOT NULL,
    code character varying(40) NOT NULL,
    name character varying(120) NOT NULL,
    monthly_price numeric(18,2) NOT NULL,
    currency character varying(3) NOT NULL,
    ai_monthly_quota integer NOT NULL,
    max_students integer NOT NULL,
    max_staff integer NOT NULL,
    is_active boolean NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone NOT NULL
);


--
-- Name: tenant_subscriptions; Type: TABLE; Schema: subscriptions; Owner: -
--

CREATE TABLE subscriptions.tenant_subscriptions (
    id uuid NOT NULL,
    plan_id uuid NOT NULL,
    status character varying(32) NOT NULL,
    current_period_start date NOT NULL,
    current_period_end date NOT NULL,
    grace_ends_at date,
    next_billing_date date NOT NULL,
    tenant_id uuid NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone NOT NULL
);

ALTER TABLE ONLY subscriptions.tenant_subscriptions FORCE ROW LEVEL SECURITY;


--
-- Name: invitations; Type: TABLE; Schema: tenancy; Owner: -
--

CREATE TABLE tenancy.invitations (
    id uuid NOT NULL,
    email character varying(320) NOT NULL,
    normalized_email character varying(320) NOT NULL,
    token_hash character varying(64) NOT NULL,
    role character varying(32) NOT NULL,
    permissions jsonb NOT NULL,
    status character varying(32) NOT NULL,
    expires_at timestamp with time zone NOT NULL,
    invited_by_user_id uuid NOT NULL,
    accepted_at timestamp with time zone,
    tenant_id uuid NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone NOT NULL
);

ALTER TABLE ONLY tenancy.invitations FORCE ROW LEVEL SECURITY;


--
-- Name: memberships; Type: TABLE; Schema: tenancy; Owner: -
--

CREATE TABLE tenancy.memberships (
    id uuid NOT NULL,
    user_id uuid NOT NULL,
    role character varying(32) NOT NULL,
    status character varying(32) NOT NULL,
    permissions_version integer NOT NULL,
    permissions jsonb NOT NULL,
    accepted_at timestamp with time zone,
    tenant_id uuid NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone NOT NULL
);

ALTER TABLE ONLY tenancy.memberships FORCE ROW LEVEL SECURITY;


--
-- Name: tenant_sequences; Type: TABLE; Schema: tenancy; Owner: -
--

CREATE TABLE tenancy.tenant_sequences (
    id uuid NOT NULL,
    name character varying(60) NOT NULL,
    next_value bigint NOT NULL,
    tenant_id uuid NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone NOT NULL
);

ALTER TABLE ONLY tenancy.tenant_sequences FORCE ROW LEVEL SECURITY;


--
-- Name: tenants; Type: TABLE; Schema: tenancy; Owner: -
--

CREATE TABLE tenancy.tenants (
    id uuid NOT NULL,
    name character varying(200) NOT NULL,
    slug character varying(80) NOT NULL,
    type character varying(32) NOT NULL,
    status character varying(32) NOT NULL,
    time_zone_id character varying(100) NOT NULL,
    academic_year_start_month integer NOT NULL,
    academic_year_start_day integer NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone NOT NULL
);

ALTER TABLE ONLY tenancy.tenants FORCE ROW LEVEL SECURITY;


--
-- Data for Name: assignment_submissions; Type: TABLE DATA; Schema: academic; Owner: -
--

COPY academic.assignment_submissions (id, tenant_id, assignment_id, student_id, file_id, notes, submitted_at, created_at, updated_at) FROM stdin;
\.


--
-- Data for Name: class_sessions; Type: TABLE DATA; Schema: academic; Owner: -
--

COPY academic.class_sessions (id, group_id, title, starts_at, ends_at, location, status, created_by_user_id, tenant_id, created_at, updated_at) FROM stdin;
\.


--
-- Data for Name: enrollments; Type: TABLE DATA; Schema: academic; Owner: -
--

COPY academic.enrollments (id, student_id, group_id, enrolled_at, status, tenant_id, created_at, updated_at) FROM stdin;
41639153-b12e-4738-9682-c8925c7f6da9	3436f4f7-1654-4b8b-9621-7f6f221cdf44	da45789e-a14b-4916-a7ef-541cf63fa5e9	2026-12-09	Active	6909e33a-cff6-40e8-b4f8-f2b98e0c04f3	2026-12-09 01:42:04.45064+00	2026-12-09 01:42:04.45064+00
e0000001-eeee-4eee-8eee-eeeeeeeeeeee	10000001-dddd-4ddd-8ddd-dddddddddddd	f2222222-eeee-4eee-8eee-eeeeeeeeeeee	2026-12-09	Active	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 01:54:10.156477+00	2026-12-09 01:54:10.156477+00
e0000002-eeee-4eee-8eee-eeeeeeeeeeee	10000002-dddd-4ddd-8ddd-dddddddddddd	f1111111-eeee-4eee-8eee-eeeeeeeeeeee	2026-12-09	Active	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 01:54:10.156477+00	2026-12-09 01:54:10.156477+00
e0000003-eeee-4eee-8eee-eeeeeeeeeeee	10000003-dddd-4ddd-8ddd-dddddddddddd	f2222222-eeee-4eee-8eee-eeeeeeeeeeee	2026-12-09	Active	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 01:54:10.156477+00	2026-12-09 01:54:10.156477+00
e0000004-eeee-4eee-8eee-eeeeeeeeeeee	10000004-dddd-4ddd-8ddd-dddddddddddd	f1111111-eeee-4eee-8eee-eeeeeeeeeeee	2026-12-09	Active	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 01:54:10.156477+00	2026-12-09 01:54:10.156477+00
e0000005-eeee-4eee-8eee-eeeeeeeeeeee	10000005-dddd-4ddd-8ddd-dddddddddddd	f2222222-eeee-4eee-8eee-eeeeeeeeeeee	2026-12-09	Active	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 01:54:10.156477+00	2026-12-09 01:54:10.156477+00
e0000006-eeee-4eee-8eee-eeeeeeeeeeee	10000006-dddd-4ddd-8ddd-dddddddddddd	f1111111-eeee-4eee-8eee-eeeeeeeeeeee	2026-12-09	Active	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 01:54:10.156477+00	2026-12-09 01:54:10.156477+00
e0000007-eeee-4eee-8eee-eeeeeeeeeeee	10000007-dddd-4ddd-8ddd-dddddddddddd	f1111111-eeee-4eee-8eee-eeeeeeeeeeee	2026-12-09	Active	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 01:54:10.156477+00	2026-12-09 01:54:10.156477+00
e0000008-eeee-4eee-8eee-eeeeeeeeeeee	10000008-dddd-4ddd-8ddd-dddddddddddd	f2222222-eeee-4eee-8eee-eeeeeeeeeeee	2026-12-09	Active	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 01:54:10.156477+00	2026-12-09 01:54:10.156477+00
e0000009-eeee-4eee-8eee-eeeeeeeeeeee	10000009-dddd-4ddd-8ddd-dddddddddddd	f3333333-eeee-4eee-8eee-eeeeeeeeeeee	2026-12-09	Active	a1111111-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 01:54:10.156477+00	2026-12-09 01:54:10.156477+00
e0000010-eeee-4eee-8eee-eeeeeeeeeeee	10000010-dddd-4ddd-8ddd-dddddddddddd	f3333333-eeee-4eee-8eee-eeeeeeeeeeee	2026-12-09	Active	a1111111-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 01:54:10.156477+00	2026-12-09 01:54:10.156477+00
527cbb53-1d8b-46b1-ab77-e7b6861c6213	69713b67-e7cc-4dda-930f-fa9b48e74bdf	f4444444-eeee-4eee-8eee-eeeeeeeeeeee	2026-12-09	Active	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 01:57:28.177215+00	2026-12-09 01:57:28.177215+00
0f3d00e6-2eeb-4bb0-92de-8947eed6b57d	4a656774-425d-48eb-bc2d-211e0c0a9053	f4444444-eeee-4eee-8eee-eeeeeeeeeeee	2026-12-09	Active	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 03:23:49.469658+00	2026-12-09 03:23:49.469658+00
2036415c-5826-4eb4-810a-8408fb9d3952	9960d8d2-c310-49da-a87f-9bfe0c5e55ee	189d3bcc-c087-41f3-a1da-a8e51a6b628e	2026-12-14	Active	bfd36453-928d-4bf4-bc2f-7e070ed8d320	2026-12-14 22:03:57.187971+00	2026-12-14 22:03:57.187971+00
87c66c60-89dd-4092-adb4-1927d96efc61	6710e39a-66f1-4a4f-b66a-0fc624cf3a5e	189d3bcc-c087-41f3-a1da-a8e51a6b628e	2026-12-14	Active	bfd36453-928d-4bf4-bc2f-7e070ed8d320	2026-12-14 22:04:05.224077+00	2026-12-14 22:04:05.224077+00
c292d5fc-ca16-443d-850d-315368d2c250	a38f3c7d-be80-46b8-af98-2d32ae16f3c4	f4444444-eeee-4eee-8eee-eeeeeeeeeeee	2026-12-15	Active	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-15 00:16:38.201347+00	2026-12-15 00:16:38.201347+00
\.


--
-- Data for Name: group_announcements; Type: TABLE DATA; Schema: academic; Owner: -
--

COPY academic.group_announcements (id, group_id, title, body, published_at, created_by_user_id, tenant_id, created_at, updated_at) FROM stdin;
\.


--
-- Data for Name: group_assignments; Type: TABLE DATA; Schema: academic; Owner: -
--

COPY academic.group_assignments (id, group_id, title, instructions, due_on, attachment_file_id, linked_exam_id, created_by_user_id, tenant_id, created_at, updated_at) FROM stdin;
\.


--
-- Data for Name: group_operational_signals; Type: TABLE DATA; Schema: academic; Owner: -
--

COPY academic.group_operational_signals (id, group_id, student_id, signal_type, severity, title, detail, suggested_message, resolved_at, created_by_user_id, tenant_id, created_at, updated_at) FROM stdin;
\.


--
-- Data for Name: groups; Type: TABLE DATA; Schema: academic; Owner: -
--

COPY academic.groups (id, name, description, subject, monthly_fee, capacity, status, academic_year, created_by_user_id, tenant_id, created_at, updated_at, schedule_days, schedule_time, teacher_id) FROM stdin;
7c1bf08e-430e-454d-b404-ccfc3a5abee9	مجموعتي الأولى	اتعملت تلقائي عشان الـ AI يشتغل	عام	100.00	\N	Active	2026-2027	b2acff6f-372c-4b7b-9764-b218b65cf281	58936502-0f98-4c0d-8b0c-8042309a8caa	2026-12-06 23:06:30.851503+00	2026-12-06 23:06:30.851503+00	{}	\N	\N
29a7815b-bb6c-4bb1-86d9-1d8a18b18824	البدالي	\N	خرا	1.00	\N	Active	2026-2027	b2acff6f-372c-4b7b-9764-b218b65cf281	58936502-0f98-4c0d-8b0c-8042309a8caa	2026-12-06 23:10:06.139924+00	2026-12-06 23:10:06.139924+00	{}	\N	\N
c737dacd-a571-44fd-87ef-9480ba03705c	مجموعتي الأولى	اتعملت تلقائي عشان الـ AI يشتغل	عام	100.00	\N	Active	2026-2027	fe4ef45b-7045-4176-930d-2148c77edf86	fa4c63e0-1717-49cf-9b8c-33f5bbf106d9	2026-12-06 23:16:42.655166+00	2026-12-06 23:16:42.655166+00	{}	\N	\N
bb67d568-375c-432f-a203-0a24d961eded	ج1	\N	رياضيات	100.00	\N	Active	2026-2027	44dedc9c-fc2e-4be6-a4f4-e3b9cf5ba9db	81b3c467-c05a-4d38-b76c-e97f5b0de488	2026-12-06 23:17:36.099177+00	2026-12-06 23:17:36.099177+00	{}	\N	\N
c2fd7ad3-17e1-4720-a769-39ea5fc3ef32	جبر	\N	رياضيات	100.00	\N	Active	2026-2027	8ca004eb-9815-4b54-809d-0411c6aff01f	2a526a72-9dbd-4ed8-af3d-25bb38a9b8f7	2026-12-08 18:38:38.804989+00	2026-12-08 18:38:38.804989+00	{}	\N	\N
4c5a92e7-4016-4569-8089-48a5719ac51a	جبر	\N	رياضيات	100.00	\N	Active	2026-2027	afd701c5-9453-4626-b68a-b7bfe7f5f5ed	c693024d-4205-4da1-9479-20187cd2852d	2026-12-08 18:39:59.879109+00	2026-12-08 18:39:59.879109+00	{}	\N	\N
ffb22e43-161b-4c2e-b421-61410853b4b7	مجموعتي الأولى	اتعملت تلقائي عشان الـ AI يشتغل	.f	100.00	\N	Active	2026-2027	51989f8c-b1d1-45e1-89e0-776d5b020010	c54629ce-850d-455d-b824-41a14c736df4	2026-12-08 18:42:15.197749+00	2026-12-08 18:42:15.197749+00	{}	\N	\N
8a83a434-3b77-4c32-a038-4aed12aee07d	جبر	\N	رياضيات	100.00	\N	Active	2026-2027	2bb86f3a-d527-43b5-885a-34d0bc6ba079	c3ae15cf-de71-4e5a-b5ef-a0f2def15ee6	2026-12-09 01:05:47.504748+00	2026-12-09 01:05:47.504748+00	{}	\N	\N
70e0d27d-0f1f-498d-b20d-a892b0d23667	مجموعتي الأولى	اتعملت تلقائي عشان الـ AI يشتغل	عام	100.00	\N	Active	2026-2027	1293d365-cf45-491b-9cad-f058391087bb	6909e33a-cff6-40e8-b4f8-f2b98e0c04f3	2026-12-09 01:06:36.288389+00	2026-12-09 01:06:36.288389+00	{}	\N	\N
da45789e-a14b-4916-a7ef-541cf63fa5e9	حد و تلات 1	\N	Math	200.00	\N	Active	2026-2027	1293d365-cf45-491b-9cad-f058391087bb	6909e33a-cff6-40e8-b4f8-f2b98e0c04f3	2026-12-09 01:11:18.09929+00	2026-12-09 01:11:18.09929+00	{}	\N	\N
f1111111-eeee-4eee-8eee-eeeeeeeeeeee	عربي ٣ث	لغة عربية	لغة عربية	450.00	30	Active	2026-2027	bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 01:54:10.156477+00	2026-12-09 01:54:10.156477+00	{Sunday,Wednesday}	\N	b2222222-bbbb-4bbb-8bbb-bbbbbbbbbbbb
f2222222-eeee-4eee-8eee-eeeeeeeeeeee	كيمياء ٣ث — أ	كيمياء	كيمياء	600.00	30	Active	2026-2027	bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 01:54:10.156477+00	2026-12-09 01:54:10.156477+00	{Saturday,Tuesday}	\N	b3333333-bbbb-4bbb-8bbb-bbbbbbbbbbbb
f3333333-eeee-4eee-8eee-eeeeeeeeeeee	رياضيات ٣ث	رياضيات	رياضيات	500.00	30	Active	2026-2027	b6666666-bbbb-4bbb-8bbb-bbbbbbbbbbbb	a1111111-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 01:54:10.156477+00	2026-12-09 01:54:10.156477+00	{Monday,Thursday}	\N	b6666666-bbbb-4bbb-8bbb-bbbbbbbbbbbb
f4444444-eeee-4eee-8eee-eeeeeeeeeeee	مذاكرة يوسف	مجموعة الطالب لتوليد امتحانات المراجعة	كيمياء	0.00	30	Active	2026-2027	bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 01:54:10.156477+00	2026-12-09 01:54:10.156477+00	{Sunday}	\N	b7777777-bbbb-4bbb-8bbb-bbbbbbbbbbbb
e2db68bf-ca25-4585-9573-4e76e0a00881	aaa	\N	عامaaa	200.00	\N	Active	2026-2027	d0de21f8-03cb-4140-9d9f-7a5b9959d9e0	55c274e5-d97e-45f4-8e02-7e7f10f2b583	2026-12-12 01:09:55.360393+00	2026-12-12 01:09:55.360393+00	{}	\N	\N
7c2b1816-0a34-46c2-8a29-eb8591f7c67d	حد -1	\N	عربي	200.00	\N	Active	2026-2027	d526387b-82b0-4d18-89ba-cf8043da9aba	bfd36453-928d-4bf4-bc2f-7e070ed8d320	2026-12-14 22:03:23.43783+00	2026-12-14 22:03:23.43783+00	{}	\N	\N
189d3bcc-c087-41f3-a1da-a8e51a6b628e	اتنين	\N	احياء	200.00	\N	Active	2026-2027	d526387b-82b0-4d18-89ba-cf8043da9aba	bfd36453-928d-4bf4-bc2f-7e070ed8d320	2026-12-14 22:03:35.216972+00	2026-12-14 22:03:35.216972+00	{}	\N	\N
\.


--
-- Data for Name: students; Type: TABLE DATA; Schema: academic; Owner: -
--

COPY academic.students (id, student_code, full_name, guardian_name, guardian_phone, guardian_email, date_of_birth, gender, status, notes, enrolled_at, anonymized_at, created_by_user_id, tenant_id, created_at, updated_at, user_id, activation_token_hash, activation_expires_at, phone, qr_payload, agreed_fee) FROM stdin;
2c905636-f18a-4d76-b513-51acb7935951	STU-000001	محمد عادل	\N	\N	\N	\N	\N	Active	\N	2026-12-09	\N	1293d365-cf45-491b-9cad-f058391087bb	6909e33a-cff6-40e8-b4f8-f2b98e0c04f3	2026-12-09 01:08:25.844567+00	2026-12-09 01:08:25.844567+00	\N	\N	\N	\N	\N	\N
3436f4f7-1654-4b8b-9621-7f6f221cdf44	Maع-F4WV9X-yoAly	عجوه الحمصي	\N	\N	\N	\N	\N	Active	\N	2026-12-09	\N	1293d365-cf45-491b-9cad-f058391087bb	6909e33a-cff6-40e8-b4f8-f2b98e0c04f3	2026-12-09 01:42:04.338398+00	2026-12-09 01:42:04.338398+00	\N	4f000f3ab2db8dc58a57fb7ea3885de6a3c44eb0f2b77a6241431225087a24eb	2026-12-23 01:42:04.309592+00	\N	\N	\N
10000002-dddd-4ddd-8ddd-dddddddddddd	1002	ملك حسام	ولي ملك	+201200000002	\N	\N	\N	Active	\N	2026-12-09	\N	bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 01:54:10.156477+00	2026-12-09 01:54:10.156477+00	\N	\N	\N	\N	\N	\N
10000003-dddd-4ddd-8ddd-dddddddddddd	1003	كريم سعيد	ولي كريم	+201200000003	\N	\N	\N	Active	\N	2026-12-09	\N	bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 01:54:10.156477+00	2026-12-09 01:54:10.156477+00	\N	\N	\N	\N	\N	\N
10000004-dddd-4ddd-8ddd-dddddddddddd	1004	عمر خالد	ولي عمر	+201200000004	\N	\N	\N	Active	\N	2026-12-09	\N	bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 01:54:10.156477+00	2026-12-09 01:54:10.156477+00	\N	\N	\N	\N	\N	\N
10000005-dddd-4ddd-8ddd-dddddddddddd	1005	مريم أشرف	ولي مريم	+201200000005	\N	\N	\N	Active	\N	2026-12-09	\N	bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 01:54:10.156477+00	2026-12-09 01:54:10.156477+00	\N	\N	\N	\N	\N	\N
10000006-dddd-4ddd-8ddd-dddddddddddd	1006	أحمد طارق	ولي أحمد	+201200000006	\N	\N	\N	Active	\N	2026-12-09	\N	bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 01:54:10.156477+00	2026-12-09 01:54:10.156477+00	\N	\N	\N	\N	\N	\N
10000007-dddd-4ddd-8ddd-dddddddddddd	1007	سلمى حسن	ولي سلمى	+201200000007	\N	\N	\N	Active	\N	2026-12-09	\N	bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 01:54:10.156477+00	2026-12-09 01:54:10.156477+00	\N	\N	\N	\N	\N	\N
10000008-dddd-4ddd-8ddd-dddddddddddd	1008	آدم رمضان	ولي آدم	+201200000008	\N	\N	\N	Active	\N	2026-12-09	\N	bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 01:54:10.156477+00	2026-12-09 01:54:10.156477+00	\N	\N	\N	\N	\N	\N
10000009-dddd-4ddd-8ddd-dddddddddddd	2001	سلمى حسن	ولي سلمى	+201200000007	\N	\N	\N	Active	\N	2026-12-09	\N	b6666666-bbbb-4bbb-8bbb-bbbbbbbbbbbb	a1111111-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 01:54:10.156477+00	2026-12-09 01:54:10.156477+00	\N	\N	\N	\N	\N	\N
10000010-dddd-4ddd-8ddd-dddddddddddd	2002	آدم رمضان	ولي آدم	+201200000008	\N	\N	\N	Active	\N	2026-12-09	\N	b6666666-bbbb-4bbb-8bbb-bbbbbbbbbbbb	a1111111-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 01:54:10.156477+00	2026-12-09 01:54:10.156477+00	\N	\N	\N	\N	\N	\N
69713b67-e7cc-4dda-930f-fa9b48e74bdf	كيط-B54F4Q-يوأحمدعبدالرحم	طالب تجريبي RAG	\N	\N	\N	\N	\N	Active	\N	2026-12-09	\N	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 01:57:28.143121+00	2026-12-09 01:57:28.143121+00	\N	12f02faf088558186433886cef535314ae3d66ee10bc9aedc48d685a11ca354d	2026-12-23 01:57:28.128341+00	\N	\N	\N
4a656774-425d-48eb-bc2d-211e0c0a9053	ST-YZ5P65-YA	مسعد	عادل	01232323222	\N	\N	\N	Active	\N	2026-12-09	\N	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 03:23:49.429836+00	2026-12-09 03:23:49.456245+00	\N	6221b4fcc475ead5893d0e03d96f68230bdc11d43e20e2053827186ea8aff290	2026-12-23 03:23:49.414064+00	01232323220	EDUCORE|ST-YZ5P65-YA|4a656774425d48ebbc2d211e0c0a9053	\N
10000001-dddd-4ddd-8ddd-dddddddddddd	1001	يوسف أحمد	ولي يوسف	+201200000001	\N	\N	\N	Active	\N	2026-12-09	\N	bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 01:54:10.156477+00	2026-12-09 18:37:35.379535+00	b7777777-bbbb-4bbb-8bbb-bbbbbbbbbbbb	\N	\N	\N	\N	\N
6710e39a-66f1-4a4f-b66a-0fc624cf3a5e	ST-GQL4GG-YE	عادل	01122668809	01122668809	\N	\N	\N	Active	\N	2026-12-14	\N	d526387b-82b0-4d18-89ba-cf8043da9aba	bfd36453-928d-4bf4-bc2f-7e070ed8d320	2026-12-14 22:04:05.217521+00	2026-12-14 22:04:05.220244+00	\N	edb9f3364e3edd12b0767afe80abdef340381163d83e85393b4c9e7f31c667ac	2026-12-28 22:04:05.217345+00	01122668809	EDUCORE|ST-GQL4GG-YE|6710e39a66f14a4fb66a0fc624cf3a5e	\N
9960d8d2-c310-49da-a87f-9bfe0c5e55ee	ST-NHL5DN-YE	خالد	01122668809	01122668809	\N	\N	\N	Active	\N	2026-12-14	\N	d526387b-82b0-4d18-89ba-cf8043da9aba	bfd36453-928d-4bf4-bc2f-7e070ed8d320	2026-12-14 22:03:57.158635+00	2026-12-14 22:46:13.238987+00	\N	abe5302c6255cac7d94e7ce996fba12b67cec40606eefab4d4d8ede74127f61c	2026-12-28 22:46:13.231542+00	01122668809	EDUCORE|ST-NHL5DN-YE|9960d8d2c31049daa87f9bfe0c5e55ee	\N
a38f3c7d-be80-46b8-af98-2d32ae16f3c4	ST-S26JET-YA	يوسف	محمد	01122668840	\N	\N	\N	Active	\N	2026-12-15	\N	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-15 00:16:38.16329+00	2026-12-15 00:16:38.188+00	\N	25f173e22556705b623fe609efa731d6b00378f196728e9028f784de323e674c	2026-12-29 00:16:38.144814+00	01122668840	EDUCORE|ST-S26JET-YA|a38f3c7dbe8046b8af982d32ae16f3c4	300.00
\.


--
-- Data for Name: attendance_records; Type: TABLE DATA; Schema: attendance; Owner: -
--

COPY attendance.attendance_records (id, class_session_id, student_id, status, notes, recorded_at, recorded_by_user_id, corrected_at, corrected_by_user_id, tenant_id, created_at, updated_at) FROM stdin;
\.


--
-- Data for Name: exam_marks; Type: TABLE DATA; Schema: exams; Owner: -
--

COPY exams.exam_marks (id, exam_id, student_id, score, graded_by_user_id, graded_at, notes, tenant_id, created_at, updated_at) FROM stdin;
\.


--
-- Data for Name: exam_print_assignments; Type: TABLE DATA; Schema: exams; Owner: -
--

COPY exams.exam_print_assignments (id, exam_id, student_id, token_hash, printed_at, print_batch_id, tenant_id, created_at, updated_at) FROM stdin;
\.


--
-- Data for Name: exam_questions; Type: TABLE DATA; Schema: exams; Owner: -
--

COPY exams.exam_questions (id, exam_id, sort_order, text, marks, answer_key, tenant_id, created_at, updated_at, difficulty, options_json, question_type) FROM stdin;
444374f3-5b3e-410c-ba49-25d2dbc48db2	3f75177c-2ef7-42a2-af2a-5426eca287a2	1	ما ناتج 2 + 3؟	2.00	الاختيار الأول	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-15 00:13:16.493457+00	2026-12-15 00:13:16.511465+00	medium	["الاختيار الأول", "الاختيار الثاني", "الاختيار الثالث", "الاختيار الرابع"]	mcq
ca12c935-14cd-485b-8cec-7e7c294a7549	3f75177c-2ef7-42a2-af2a-5426eca287a2	2	اشرح الخطوات	2.00	\N	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-15 00:13:16.493457+00	2026-12-15 00:13:16.511465+00	medium	[]	essay
\.


--
-- Data for Name: exam_submissions; Type: TABLE DATA; Schema: exams; Owner: -
--

COPY exams.exam_submissions (id, exam_id, student_id, answers_json, auto_score, final_score, status, submitted_at, graded_at, graded_by_user_id, notes, tenant_id, created_at, updated_at) FROM stdin;
\.


--
-- Data for Name: exams; Type: TABLE DATA; Schema: exams; Owner: -
--

COPY exams.exams (id, group_id, title, instructions, total_marks, status, source, ai_job_id, created_by_user_id, approved_by_user_id, approved_at, tenant_id, created_at, updated_at) FROM stdin;
3f75177c-2ef7-42a2-af2a-5426eca287a2	f4444444-eeee-4eee-8eee-eeeeeeeeeeee	اختبار تجريبي سريع	أجب عن جميع الأسئلة التالية بوضوح.	4.00	Approved	Manual	\N	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	2026-12-15 00:13:16.493457+00	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-15 00:12:57.85436+00	2026-12-15 00:13:16.511465+00
\.


--
-- Data for Name: expenses; Type: TABLE DATA; Schema: finance; Owner: -
--

COPY finance.expenses (id, category, vendor, expense_date, amount, currency, status, notes, created_by_user_id, tenant_id, created_at, updated_at) FROM stdin;
0bd2a07e-4077-48ae-81a4-86d7ee4bbc90	إيجار / مرافق	\N	2026-12-15	1000.00	EGP	Recorded	\N	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-15 01:05:54.145755+00	2026-12-15 01:05:54.181902+00
\.


--
-- Data for Name: invoice_lines; Type: TABLE DATA; Schema: finance; Owner: -
--

COPY finance.invoice_lines (id, invoice_id, description, quantity, unit_amount, line_amount, sort_order, tenant_id, created_at, updated_at) FROM stdin;
d1b04c76-fe70-4efa-9225-1b9431c0bd39	d023d404-4d8f-4619-881e-a430001329cf	Tuition 2026-12	1.0000	200.00	200.00	1	6909e33a-cff6-40e8-b4f8-f2b98e0c04f3	2026-12-09 01:44:00.215506+00	2026-12-09 01:44:00.259055+00
6af3a841-0515-43b8-bd9c-889927ace932	e7ff2116-109a-479e-ab40-a39710a04ad5	Tuition 2026-12	1.0000	200.00	200.00	1	6909e33a-cff6-40e8-b4f8-f2b98e0c04f3	2026-12-09 01:44:01.68332+00	2026-12-09 01:44:01.685287+00
b0000001-ffff-4fff-8fff-ffffffffffff	a0000001-ffff-4fff-8fff-ffffffffffff	شهري كيمياء	1.0000	600.00	600.00	0	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 01:54:10.156477+00	2026-12-09 01:54:10.156477+00
b0000002-ffff-4fff-8fff-ffffffffffff	a0000002-ffff-4fff-8fff-ffffffffffff	شهري عربي	1.0000	450.00	450.00	0	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 01:54:10.156477+00	2026-12-09 01:54:10.156477+00
b0000003-ffff-4fff-8fff-ffffffffffff	a0000003-ffff-4fff-8fff-ffffffffffff	شهري كيمياء	1.0000	600.00	600.00	0	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 01:54:10.156477+00	2026-12-09 01:54:10.156477+00
b0000004-ffff-4fff-8fff-ffffffffffff	a0000004-ffff-4fff-8fff-ffffffffffff	شهري عربي	1.0000	450.00	450.00	0	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 01:54:10.156477+00	2026-12-09 01:54:10.156477+00
b0000005-ffff-4fff-8fff-ffffffffffff	a0000005-ffff-4fff-8fff-ffffffffffff	شهري كيمياء	1.0000	600.00	600.00	0	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 01:54:10.156477+00	2026-12-09 01:54:10.156477+00
b0000006-ffff-4fff-8fff-ffffffffffff	a0000006-ffff-4fff-8fff-ffffffffffff	شهري عربي	1.0000	450.00	450.00	0	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 01:54:10.156477+00	2026-12-09 01:54:10.156477+00
b0000007-ffff-4fff-8fff-ffffffffffff	a0000007-ffff-4fff-8fff-ffffffffffff	شهري رياضيات	1.0000	500.00	500.00	0	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 01:54:10.156477+00	2026-12-09 01:54:10.156477+00
b0000008-ffff-4fff-8fff-ffffffffffff	a0000008-ffff-4fff-8fff-ffffffffffff	شهري رياضيات	1.0000	500.00	500.00	0	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 01:54:10.156477+00	2026-12-09 01:54:10.156477+00
b0000009-ffff-4fff-8fff-ffffffffffff	a0000009-ffff-4fff-8fff-ffffffffffff	شهري رياضيات	1.0000	500.00	500.00	0	a1111111-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 01:54:10.156477+00	2026-12-09 01:54:10.156477+00
b0000010-ffff-4fff-8fff-ffffffffffff	a0000010-ffff-4fff-8fff-ffffffffffff	شهري رياضيات	1.0000	500.00	500.00	0	a1111111-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 01:54:10.156477+00	2026-12-09 01:54:10.156477+00
f6501ac5-8f44-4f1d-9f7a-fd8bda1c043f	b7f7a6c7-7666-43e9-a121-dc8a1d367d18	Tuition 2026-12	1.0000	194.00	194.00	1	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 03:35:40.900047+00	2026-12-09 03:35:40.912644+00
e06d51e5-e5a9-4eff-ad77-d013378ae419	7a3b967e-507d-4de1-bc5f-24c07b8e5305	Tuition 2026-12	1.0000	200.00	200.00	1	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 03:39:54.230125+00	2026-12-09 03:39:54.240618+00
d8380d02-9f91-4181-8e7c-daf6dfe5d66b	ae960fee-8cf4-484d-9faa-b32233b2c11b	Tuition 2026-12	1.0000	200.00	200.00	1	bfd36453-928d-4bf4-bc2f-7e070ed8d320	2026-12-14 22:04:54.976744+00	2026-12-14 22:04:55.027971+00
5e18ad44-512e-49fa-9170-4dc14d2993f7	3bc425e5-3187-4875-bd96-ce837bf95164	Tuition 2026-12	1.0000	200.00	200.00	1	bfd36453-928d-4bf4-bc2f-7e070ed8d320	2026-12-14 22:42:35.389609+00	2026-12-14 22:42:35.431056+00
91087908-0f7d-4881-b40e-4aa22b44ebca	7cdf5dea-ff61-4fd5-b6c7-07f262522469	Tuition 2026-12	1.0000	200.00	200.00	1	bfd36453-928d-4bf4-bc2f-7e070ed8d320	2026-12-14 22:54:03.03776+00	2026-12-14 22:54:03.039306+00
350d0ff9-babd-41e5-b427-489e2f8389f4	8638802f-2e08-4fa5-bf21-b99ed13f52f2	تحصيل 2026-12	1.0000	600.00	600.00	1	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-14 23:39:57.962055+00	2026-12-14 23:39:58.005832+00
44d40056-9a50-4995-8b9a-8ad95bf60db6	d3819689-d489-4cc7-9eea-1314c9ed3535	تحصيل 2026-12	1.0000	600.00	600.00	1	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-14 23:40:28.447864+00	2026-12-14 23:40:28.449173+00
7dffcb39-06f9-42d9-afa3-ee296d457a19	f8f4a4b5-2618-49c7-ad3d-e530b31d3911	تحصيل 2026-12	1.0000	1.00	1.00	1	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-14 23:40:40.395303+00	2026-12-14 23:40:40.395993+00
\.


--
-- Data for Name: invoices; Type: TABLE DATA; Schema: finance; Owner: -
--

COPY finance.invoices (id, number, student_id, group_id, issue_date, due_date, currency, subtotal, total_amount, paid_amount, status, notes, created_by_user_id, voided_by_user_id, voided_at, tenant_id, created_at, updated_at) FROM stdin;
d023d404-4d8f-4619-881e-a430001329cf	INV-2026-000001	3436f4f7-1654-4b8b-9621-7f6f221cdf44	da45789e-a14b-4916-a7ef-541cf63fa5e9	2026-12-01	2026-12-31	EGP	200.00	200.00	200.00	Paid	F6 collect 2026-12	1293d365-cf45-491b-9cad-f058391087bb	\N	\N	6909e33a-cff6-40e8-b4f8-f2b98e0c04f3	2026-12-09 01:44:00.215506+00	2026-12-09 01:44:00.393111+00
e7ff2116-109a-479e-ab40-a39710a04ad5	INV-2026-000002	2c905636-f18a-4d76-b513-51acb7935951	\N	2026-12-01	2026-12-31	EGP	200.00	200.00	200.00	Paid	F6 collect 2026-12	1293d365-cf45-491b-9cad-f058391087bb	\N	\N	6909e33a-cff6-40e8-b4f8-f2b98e0c04f3	2026-12-09 01:44:01.68332+00	2026-12-09 01:44:01.711866+00
a0000001-ffff-4fff-8fff-ffffffffffff	INV-1001	10000001-dddd-4ddd-8ddd-dddddddddddd	f2222222-eeee-4eee-8eee-eeeeeeeeeeee	2026-12-09	2026-12-16	EGP	600.00	600.00	0.00	Issued	\N	bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb	\N	\N	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 01:54:10.156477+00	2026-12-09 01:54:10.156477+00
a0000004-ffff-4fff-8fff-ffffffffffff	INV-1004	10000004-dddd-4ddd-8ddd-dddddddddddd	f1111111-eeee-4eee-8eee-eeeeeeeeeeee	2026-12-09	2026-12-16	EGP	450.00	450.00	0.00	Issued	\N	bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb	\N	\N	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 01:54:10.156477+00	2026-12-09 01:54:10.156477+00
a0000007-ffff-4fff-8fff-ffffffffffff	INV-1007	10000007-dddd-4ddd-8ddd-dddddddddddd	f1111111-eeee-4eee-8eee-eeeeeeeeeeee	2026-12-09	2026-12-16	EGP	450.00	450.00	0.00	Issued	\N	bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb	\N	\N	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 01:54:10.156477+00	2026-12-09 01:54:10.156477+00
a0000009-ffff-4fff-8fff-ffffffffffff	INV-2001	10000009-dddd-4ddd-8ddd-dddddddddddd	f3333333-eeee-4eee-8eee-eeeeeeeeeeee	2026-12-09	2026-12-16	EGP	500.00	500.00	0.00	Issued	\N	b6666666-bbbb-4bbb-8bbb-bbbbbbbbbbbb	\N	\N	a1111111-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 01:54:10.156477+00	2026-12-09 01:54:10.156477+00
a0000010-ffff-4fff-8fff-ffffffffffff	INV-2002	10000010-dddd-4ddd-8ddd-dddddddddddd	f3333333-eeee-4eee-8eee-eeeeeeeeeeee	2026-12-09	2026-12-06	EGP	500.00	500.00	0.00	Issued	\N	b6666666-bbbb-4bbb-8bbb-bbbbbbbbbbbb	\N	\N	a1111111-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 01:54:10.156477+00	2026-12-09 01:54:10.156477+00
a0000006-ffff-4fff-8fff-ffffffffffff	INV-1006	10000006-dddd-4ddd-8ddd-dddddddddddd	f1111111-eeee-4eee-8eee-eeeeeeeeeeee	2026-12-09	2026-12-06	EGP	450.00	450.00	400.00	PartiallyPaid	\N	bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb	\N	\N	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 01:54:10.156477+00	2026-12-09 03:32:21.544127+00
b7f7a6c7-7666-43e9-a121-dc8a1d367d18	INV-2026-000001	69713b67-e7cc-4dda-930f-fa9b48e74bdf	f4444444-eeee-4eee-8eee-eeeeeeeeeeee	2026-12-01	2026-12-31	EGP	194.00	194.00	194.00	Paid	F6 collect 2026-12	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	\N	\N	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 03:35:40.900047+00	2026-12-09 03:35:40.952127+00
a0000008-ffff-4fff-8fff-ffffffffffff	INV-1008	10000008-dddd-4ddd-8ddd-dddddddddddd	f2222222-eeee-4eee-8eee-eeeeeeeeeeee	2026-12-09	2026-12-06	EGP	600.00	600.00	600.00	Paid	\N	bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb	\N	\N	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 01:54:10.156477+00	2026-12-09 03:39:17.898801+00
7a3b967e-507d-4de1-bc5f-24c07b8e5305	INV-2026-000002	10000008-dddd-4ddd-8ddd-dddddddddddd	f4444444-eeee-4eee-8eee-eeeeeeeeeeee	2026-12-01	2026-12-31	EGP	200.00	200.00	200.00	Paid	F6 شهر | كيمياء | أ/ يوسف عبد المنعم	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	\N	\N	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 03:39:54.230125+00	2026-12-09 03:39:54.274755+00
a0000003-ffff-4fff-8fff-ffffffffffff	INV-1003	10000003-dddd-4ddd-8ddd-dddddddddddd	f2222222-eeee-4eee-8eee-eeeeeeeeeeee	2026-12-09	2026-12-06	EGP	600.00	600.00	600.00	Paid	\N	bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb	\N	\N	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 01:54:10.156477+00	2026-12-09 03:39:56.83721+00
ae960fee-8cf4-484d-9faa-b32233b2c11b	INV-2026-000001	9960d8d2-c310-49da-a87f-9bfe0c5e55ee	189d3bcc-c087-41f3-a1da-a8e51a6b628e	2026-12-01	2026-12-31	EGP	200.00	200.00	200.00	Paid	F6 شهر | احياء | يوسف	d526387b-82b0-4d18-89ba-cf8043da9aba	\N	\N	bfd36453-928d-4bf4-bc2f-7e070ed8d320	2026-12-14 22:04:54.976744+00	2026-12-14 22:04:55.172411+00
3bc425e5-3187-4875-bd96-ce837bf95164	INV-2026-000002	6710e39a-66f1-4a4f-b66a-0fc624cf3a5e	189d3bcc-c087-41f3-a1da-a8e51a6b628e	2026-12-01	2026-12-31	EGP	200.00	200.00	200.00	Paid	F6 شهر | احياء | يوسف	d526387b-82b0-4d18-89ba-cf8043da9aba	\N	\N	bfd36453-928d-4bf4-bc2f-7e070ed8d320	2026-12-14 22:42:35.389609+00	2026-12-14 22:42:35.558676+00
7cdf5dea-ff61-4fd5-b6c7-07f262522469	INV-2026-000003	6710e39a-66f1-4a4f-b66a-0fc624cf3a5e	189d3bcc-c087-41f3-a1da-a8e51a6b628e	2026-12-01	2026-12-31	EGP	200.00	200.00	200.00	Paid	F6 شهر | احياء | يوسف	d526387b-82b0-4d18-89ba-cf8043da9aba	\N	\N	bfd36453-928d-4bf4-bc2f-7e070ed8d320	2026-12-14 22:54:03.03776+00	2026-12-14 22:54:03.073281+00
8638802f-2e08-4fa5-bf21-b99ed13f52f2	INV-2026-000003	10000008-dddd-4ddd-8ddd-dddddddddddd	f2222222-eeee-4eee-8eee-eeeeeeeeeeee	2026-12-14	2026-12-31	EGP	600.00	600.00	600.00	Paid	تحصيل | كيمياء | أ/ يوسف عبد المنعم	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	\N	\N	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-14 23:39:57.962055+00	2026-12-14 23:39:58.148919+00
d3819689-d489-4cc7-9eea-1314c9ed3535	INV-2026-000004	10000008-dddd-4ddd-8ddd-dddddddddddd	f2222222-eeee-4eee-8eee-eeeeeeeeeeee	2026-12-14	2026-12-31	EGP	600.00	600.00	600.00	Paid	تحصيل | كيمياء | أ/ يوسف عبد المنعم	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	\N	\N	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-14 23:40:28.447864+00	2026-12-14 23:40:28.476603+00
f8f4a4b5-2618-49c7-ad3d-e530b31d3911	INV-2026-000005	4a656774-425d-48eb-bc2d-211e0c0a9053	f4444444-eeee-4eee-8eee-eeeeeeeeeeee	2026-12-14	2026-12-31	EGP	1.00	1.00	1.00	Paid	تحصيل | كيمياء | أ/ يوسف عبد المنعم	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	\N	\N	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-14 23:40:40.395303+00	2026-12-14 23:40:40.41975+00
a0000002-ffff-4fff-8fff-ffffffffffff	INV-1002	10000002-dddd-4ddd-8ddd-dddddddddddd	f1111111-eeee-4eee-8eee-eeeeeeeeeeee	2026-12-09	2026-12-16	EGP	450.00	450.00	450.00	Paid	\N	bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb	\N	\N	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 01:54:10.156477+00	2026-12-14 23:45:53.50747+00
a0000005-ffff-4fff-8fff-ffffffffffff	INV-1005	10000005-dddd-4ddd-8ddd-dddddddddddd	f2222222-eeee-4eee-8eee-eeeeeeeeeeee	2026-12-09	2026-12-16	EGP	600.00	600.00	600.00	Paid	\N	bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb	\N	\N	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 01:54:10.156477+00	2026-12-15 01:06:07.77612+00
\.


--
-- Data for Name: payment_allocations; Type: TABLE DATA; Schema: finance; Owner: -
--

COPY finance.payment_allocations (id, payment_id, invoice_id, amount, reversed_amount, tenant_id, created_at, updated_at) FROM stdin;
549a7d51-2c5d-456e-a1e0-c950074ed4cc	ef4005be-c786-4b47-bfb8-1669c7ce0793	d023d404-4d8f-4619-881e-a430001329cf	200.00	0.00	6909e33a-cff6-40e8-b4f8-f2b98e0c04f3	2026-12-09 01:44:00.338923+00	2026-12-09 01:44:00.393111+00
6aedb3ca-cebf-406e-b747-918b18af4047	d9b6ae23-a4de-46f1-9b3d-c7b8a4b53b3d	e7ff2116-109a-479e-ab40-a39710a04ad5	200.00	0.00	6909e33a-cff6-40e8-b4f8-f2b98e0c04f3	2026-12-09 01:44:01.709458+00	2026-12-09 01:44:01.711866+00
68e73499-0cd3-403c-8a90-08f5e34ad2cb	39427021-ee90-47bc-b1f6-6034e3d3669f	a0000008-ffff-4fff-8fff-ffffffffffff	200.00	0.00	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 01:57:59.481111+00	2026-12-09 01:57:59.556663+00
7dfc084b-dc1f-4963-9dbe-236f961294ad	fe1bd0a4-8fd4-4d8c-9dd2-39f9348f8910	a0000006-ffff-4fff-8fff-ffffffffffff	200.00	0.00	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 03:32:16.914466+00	2026-12-09 03:32:16.996754+00
7e93c539-0cf8-4e19-85d3-9506982c5874	974a389c-6e1e-4f3c-9f39-99cdc50577c8	a0000006-ffff-4fff-8fff-ffffffffffff	200.00	0.00	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 03:32:21.540656+00	2026-12-09 03:32:21.544127+00
1ab202eb-b209-4d56-84ac-049b4c93272b	f36810f1-eaa4-4e6a-862a-96782ec1aa45	b7f7a6c7-7666-43e9-a121-dc8a1d367d18	194.00	0.00	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 03:35:40.949873+00	2026-12-09 03:35:40.952127+00
6fcd7991-f278-4142-8956-4a4986383b66	ea354cb4-a1aa-479b-af68-3f4e14848393	a0000008-ffff-4fff-8fff-ffffffffffff	400.00	0.00	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 03:39:17.744509+00	2026-12-09 03:39:17.898801+00
3706bab5-c93a-4843-a157-154293a54af3	57d34a68-4a91-4706-ac01-0fb60645f163	7a3b967e-507d-4de1-bc5f-24c07b8e5305	200.00	0.00	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 03:39:54.272754+00	2026-12-09 03:39:54.274755+00
68d5141a-b7d6-4c1b-be89-76fe1a6749fc	d73176b8-1b2e-400f-8d2c-99cc3a432378	a0000003-ffff-4fff-8fff-ffffffffffff	600.00	0.00	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 03:39:56.834411+00	2026-12-09 03:39:56.83721+00
c6d23a25-ab97-4fa5-9119-d4e60ef089ed	7e277a47-f176-4c82-9ff2-97e0edb2cdf8	a0000005-ffff-4fff-8fff-ffffffffffff	500.00	0.00	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 03:40:23.739561+00	2026-12-09 03:40:23.742257+00
c155495c-bd3d-4dc6-9fa9-4aac5b2ea661	f94aba3f-5288-4e01-8810-051908606904	ae960fee-8cf4-484d-9faa-b32233b2c11b	200.00	0.00	bfd36453-928d-4bf4-bc2f-7e070ed8d320	2026-12-14 22:04:55.120181+00	2026-12-14 22:04:55.172411+00
655827fd-a541-4812-9ee7-607d4ceaa2af	5afcdf2d-9b1b-4362-9e95-23a151a7c9cd	3bc425e5-3187-4875-bd96-ce837bf95164	200.00	0.00	bfd36453-928d-4bf4-bc2f-7e070ed8d320	2026-12-14 22:42:35.501994+00	2026-12-14 22:42:35.558676+00
4f726969-0157-4c07-9184-d6b919b92c13	682506ed-b609-41e4-836a-d742cfc5154d	7cdf5dea-ff61-4fd5-b6c7-07f262522469	200.00	0.00	bfd36453-928d-4bf4-bc2f-7e070ed8d320	2026-12-14 22:54:03.069138+00	2026-12-14 22:54:03.073281+00
e5a6578f-305f-42b4-b56c-2c78c116ca52	f85c782c-0d39-4f58-98ac-99d9c5149ef0	8638802f-2e08-4fa5-bf21-b99ed13f52f2	600.00	0.00	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-14 23:39:58.094592+00	2026-12-14 23:39:58.148919+00
20bbd08b-5ccf-4891-b128-72e70b6e8e78	24025af0-b73c-4377-a73a-46c05524355f	d3819689-d489-4cc7-9eea-1314c9ed3535	600.00	0.00	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-14 23:40:28.474232+00	2026-12-14 23:40:28.476603+00
a780169e-5c31-4b44-bcbd-bd4214b5486f	42f537ea-1fd8-4a95-8135-e2a9bb36cbcb	f8f4a4b5-2618-49c7-ad3d-e530b31d3911	1.00	0.00	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-14 23:40:40.417882+00	2026-12-14 23:40:40.41975+00
7e3d4ee9-73f0-4eb1-8a10-138fa94e0e4d	4e385752-1f4d-4df4-b604-78db29c36f5f	a0000002-ffff-4fff-8fff-ffffffffffff	450.00	0.00	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-14 23:45:53.504431+00	2026-12-14 23:45:53.50747+00
c4d6ab11-ecac-4435-83d3-87c1450cdfeb	1fdd11df-743b-44c3-89f3-0c06ae96185d	a0000005-ffff-4fff-8fff-ffffffffffff	100.00	0.00	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-15 01:06:07.698727+00	2026-12-15 01:06:07.77612+00
\.


--
-- Data for Name: payment_attempts; Type: TABLE DATA; Schema: finance; Owner: -
--

COPY finance.payment_attempts (id, payment_id, provider, provider_order_id, provider_event_id, amount, currency, status, request_json, response_json, tenant_id, created_at, updated_at) FROM stdin;
\.


--
-- Data for Name: payments; Type: TABLE DATA; Schema: finance; Owner: -
--

COPY finance.payments (id, number, student_id, amount, currency, method, source, status, provider, provider_reference, idempotency_key, paid_at, recorded_by_user_id, notes, tenant_id, created_at, updated_at) FROM stdin;
ef4005be-c786-4b47-bfb8-1669c7ce0793	PAY-2026-000001	3436f4f7-1654-4b8b-9621-7f6f221cdf44	200.00	EGP	Cash	Teacher	Completed	\N	\N	17714e34-6a5a-465c-84be-839be5ccfdf7	2026-12-09 01:44:00.338923+00	1293d365-cf45-491b-9cad-f058391087bb	F6 2026-12	6909e33a-cff6-40e8-b4f8-f2b98e0c04f3	2026-12-09 01:44:00.338923+00	2026-12-09 01:44:00.393111+00
d9b6ae23-a4de-46f1-9b3d-c7b8a4b53b3d	PAY-2026-000002	2c905636-f18a-4d76-b513-51acb7935951	200.00	EGP	Cash	Teacher	Completed	\N	\N	0ca477fb-da7a-44e5-93d9-81a6818ffd07	2026-12-09 01:44:01.709458+00	1293d365-cf45-491b-9cad-f058391087bb	F6 2026-12	6909e33a-cff6-40e8-b4f8-f2b98e0c04f3	2026-12-09 01:44:01.709458+00	2026-12-09 01:44:01.711866+00
39427021-ee90-47bc-b1f6-6034e3d3669f	PAY-2026-000001	10000008-dddd-4ddd-8ddd-dddddddddddd	200.00	EGP	Cash	Teacher	Completed	\N	\N	cfc924fe-a2da-4e30-b2b5-d8332e852107	2026-12-09 01:57:59.481111+00	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	F6 2026-12	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 01:57:59.481111+00	2026-12-09 01:57:59.556663+00
fe1bd0a4-8fd4-4d8c-9dd2-39f9348f8910	PAY-2026-000002	10000006-dddd-4ddd-8ddd-dddddddddddd	200.00	EGP	Cash	Teacher	Completed	\N	\N	7b9a215a-4f81-45aa-9c90-29587130965e	2026-12-09 03:32:16.914466+00	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	F6 2026-12	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 03:32:16.914466+00	2026-12-09 03:32:16.996754+00
974a389c-6e1e-4f3c-9f39-99cdc50577c8	PAY-2026-000003	10000006-dddd-4ddd-8ddd-dddddddddddd	200.00	EGP	Cash	Teacher	Completed	\N	\N	f88ebe29-7ab2-4c7a-9c8b-57bd2faf3af9	2026-12-09 03:32:21.540656+00	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	F6 2026-12	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 03:32:21.540656+00	2026-12-09 03:32:21.544127+00
f36810f1-eaa4-4e6a-862a-96782ec1aa45	PAY-2026-000004	69713b67-e7cc-4dda-930f-fa9b48e74bdf	194.00	EGP	Cash	Teacher	Completed	\N	\N	1fd2fab1-6f76-40e9-85a6-d89824b825de	2026-12-09 03:35:40.949873+00	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	F6 2026-12	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 03:35:40.949873+00	2026-12-09 03:35:40.952127+00
ea354cb4-a1aa-479b-af68-3f4e14848393	PAY-2026-000005	10000008-dddd-4ddd-8ddd-dddddddddddd	400.00	EGP	Cash	Teacher	Completed	\N	\N	f7a0b5ff-2d2a-4f12-be8f-5e566692c0cd	2026-12-09 03:39:17.744509+00	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	F6 شهر | كيمياء | أ/ يوسف عبد المنعم	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 03:39:17.744509+00	2026-12-09 03:39:17.898801+00
57d34a68-4a91-4706-ac01-0fb60645f163	PAY-2026-000006	10000008-dddd-4ddd-8ddd-dddddddddddd	200.00	EGP	Cash	Teacher	Completed	\N	\N	4e5a2aa5-1b66-485f-88d5-4bdedabec986	2026-12-09 03:39:54.272754+00	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	F6 شهر | كيمياء | أ/ يوسف عبد المنعم	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 03:39:54.272754+00	2026-12-09 03:39:54.274755+00
d73176b8-1b2e-400f-8d2c-99cc3a432378	PAY-2026-000007	10000003-dddd-4ddd-8ddd-dddddddddddd	600.00	EGP	Cash	Teacher	Completed	\N	\N	7134f8a3-8e81-4fae-bf49-a0fd7669e1f4	2026-12-09 03:39:56.834411+00	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	F6 شهر | كيمياء | أ/ يوسف عبد المنعم	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 03:39:56.834411+00	2026-12-09 03:39:56.83721+00
7e277a47-f176-4c82-9ff2-97e0edb2cdf8	PAY-2026-000008	10000005-dddd-4ddd-8ddd-dddddddddddd	500.00	EGP	Cash	Teacher	Completed	\N	\N	8fc6bb30-8fba-4b21-aeb7-4711926564d3	2026-12-09 03:40:23.739561+00	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	F6 شهر | كيمياء | أ/ يوسف عبد المنعم	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 03:40:23.739561+00	2026-12-09 03:40:23.742257+00
f94aba3f-5288-4e01-8810-051908606904	PAY-2026-000001	9960d8d2-c310-49da-a87f-9bfe0c5e55ee	200.00	EGP	Cash	Teacher	Completed	\N	\N	a5a3052b-dfbb-4d15-bc82-66add4763bab	2026-12-14 22:04:55.120181+00	d526387b-82b0-4d18-89ba-cf8043da9aba	F6 شهر | احياء | يوسف	bfd36453-928d-4bf4-bc2f-7e070ed8d320	2026-12-14 22:04:55.120181+00	2026-12-14 22:04:55.172411+00
5afcdf2d-9b1b-4362-9e95-23a151a7c9cd	PAY-2026-000002	6710e39a-66f1-4a4f-b66a-0fc624cf3a5e	200.00	EGP	Cash	Teacher	Completed	\N	\N	753538c3-579a-4b34-8080-3dcce6a56323	2026-12-14 22:42:35.501994+00	d526387b-82b0-4d18-89ba-cf8043da9aba	F6 شهر | احياء | يوسف	bfd36453-928d-4bf4-bc2f-7e070ed8d320	2026-12-14 22:42:35.501994+00	2026-12-14 22:42:35.558676+00
682506ed-b609-41e4-836a-d742cfc5154d	PAY-2026-000003	6710e39a-66f1-4a4f-b66a-0fc624cf3a5e	200.00	EGP	Cash	Teacher	Completed	\N	\N	c3cb1420-ed4f-4831-9f77-0243a811c6de	2026-12-14 22:54:03.069138+00	d526387b-82b0-4d18-89ba-cf8043da9aba	F6 شهر | احياء | يوسف	bfd36453-928d-4bf4-bc2f-7e070ed8d320	2026-12-14 22:54:03.069138+00	2026-12-14 22:54:03.073281+00
f85c782c-0d39-4f58-98ac-99d9c5149ef0	PAY-2026-000009	10000008-dddd-4ddd-8ddd-dddddddddddd	600.00	EGP	Cash	Teacher	Completed	\N	\N	834fa284-dfbf-4a9b-bffa-e095cc3bca26	2026-12-14 23:39:58.094592+00	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	تحصيل | كيمياء | أ/ يوسف عبد المنعم	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-14 23:39:58.094592+00	2026-12-14 23:39:58.148919+00
24025af0-b73c-4377-a73a-46c05524355f	PAY-2026-000010	10000008-dddd-4ddd-8ddd-dddddddddddd	600.00	EGP	Cash	Teacher	Completed	\N	\N	be85146b-9e21-42dd-92b9-effb661dc48c	2026-12-14 23:40:28.474232+00	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	تحصيل | كيمياء | أ/ يوسف عبد المنعم	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-14 23:40:28.474232+00	2026-12-14 23:40:28.476603+00
42f537ea-1fd8-4a95-8135-e2a9bb36cbcb	PAY-2026-000011	4a656774-425d-48eb-bc2d-211e0c0a9053	1.00	EGP	Cash	Teacher	Completed	\N	\N	cc52c41e-f75a-429e-889c-0cbf6967b9e3	2026-12-14 23:40:40.417882+00	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	تحصيل | كيمياء | أ/ يوسف عبد المنعم	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-14 23:40:40.417882+00	2026-12-14 23:40:40.41975+00
4e385752-1f4d-4df4-b604-78db29c36f5f	PAY-2026-000012	10000002-dddd-4ddd-8ddd-dddddddddddd	450.00	EGP	Cash	Teacher	Completed	\N	\N	0c2e2a2a-df70-4e1e-a4b2-031c69f9d690	2026-12-14 23:45:53.504431+00	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	تحصيل | لغة عربية | أ/ يوسف عبد المنعم	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-14 23:45:53.504431+00	2026-12-14 23:45:53.50747+00
1fdd11df-743b-44c3-89f3-0c06ae96185d	PAY-2026-000013	10000005-dddd-4ddd-8ddd-dddddddddddd	100.00	EGP	Cash	Teacher	Completed	\N	\N	6b1c2cc7-367a-4964-a7ec-9062b28fbf73	2026-12-15 01:06:07.698727+00	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	تحصيل | كيمياء | أ/ يوسف عبد المنعم	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-15 01:06:07.698727+00	2026-12-15 01:06:07.77612+00
\.


--
-- Data for Name: receipts; Type: TABLE DATA; Schema: finance; Owner: -
--

COPY finance.receipts (id, payment_id, receipt_number, issued_at, issued_by_user_id, snapshot_json, tenant_id, created_at, updated_at) FROM stdin;
\.


--
-- Data for Name: reconciliation_records; Type: TABLE DATA; Schema: finance; Owner: -
--

COPY finance.reconciliation_records (id, provider, provider_event_id, payment_id, payment_attempt_id, status, details_json, resolved_at, resolved_by_user_id, tenant_id, created_at, updated_at) FROM stdin;
\.


--
-- Data for Name: reversal_allocations; Type: TABLE DATA; Schema: finance; Owner: -
--

COPY finance.reversal_allocations (id, reversal_id, payment_allocation_id, amount, tenant_id, created_at, updated_at) FROM stdin;
\.


--
-- Data for Name: reversals; Type: TABLE DATA; Schema: finance; Owner: -
--

COPY finance.reversals (id, payment_id, invoice_id, type, amount, currency, reason, provider_reference, created_by_user_id, tenant_id, created_at, updated_at, idempotency_key) FROM stdin;
\.


--
-- Data for Name: access_token_denials; Type: TABLE DATA; Schema: identity; Owner: -
--

COPY identity.access_token_denials (id, jti, user_id, session_id, expires_at, created_at, updated_at) FROM stdin;
88645c17-f7c2-483b-a8b3-a9673efecc7c	e726922fa7874de2a9054a0366e8c828	1293d365-cf45-491b-9cad-f058391087bb	39093ebc-67e7-4254-867e-4ac7fe19ddaa	2026-12-09 03:45:18.992833+00	2026-12-09 01:45:19.050385+00	2026-12-09 01:45:19.060929+00
\.


--
-- Data for Name: email_verification_tokens; Type: TABLE DATA; Schema: identity; Owner: -
--

COPY identity.email_verification_tokens (id, user_id, token_hash, expires_at, used_at, created_at, updated_at) FROM stdin;
\.


--
-- Data for Name: password_reset_tokens; Type: TABLE DATA; Schema: identity; Owner: -
--

COPY identity.password_reset_tokens (id, user_id, token_hash, expires_at, used_at, created_at, updated_at) FROM stdin;
\.


--
-- Data for Name: platform_operators; Type: TABLE DATA; Schema: identity; Owner: -
--

COPY identity.platform_operators (id, user_id, status, notes, created_at, updated_at) FROM stdin;
\.


--
-- Data for Name: refresh_tokens; Type: TABLE DATA; Schema: identity; Owner: -
--

COPY identity.refresh_tokens (id, user_id, session_id, token_hash, access_jti, family_id, expires_at, revoked_at, replaced_at, created_at, updated_at) FROM stdin;
4a75b5c0-bfe2-4614-b5e4-942b5336b3f1	b2acff6f-372c-4b7b-9764-b218b65cf281	bb4482a9-691e-43ca-bb9c-1a7bc6a130b1	83e645eba4c19ec32768a55dc2132510367b145f1646ed6baef99bf548edb3c2	cd5d570e82c644ea8c4480896fe77ac8	0019b541-15c8-4ecb-9b05-2f6f9952df47	2026-12-06 23:06:33.776525+00	\N	\N	2026-12-06 23:05:33.776525+00	2026-12-06 23:05:33.780141+00
ae014b4b-540b-4955-8424-7acf035370f5	b2acff6f-372c-4b7b-9764-b218b65cf281	099f062b-c137-4c44-8440-9c8dc5346f8c	462269864c0406de2f87d891db6182ec826a81cea1f158a20ac1af0d476c3a01	a1da078f13a5402ab6ad2c1dfd1fcb13	28b16321-aca0-413b-a37f-49133f318dcd	2026-12-06 23:08:32.662095+00	\N	\N	2026-12-06 23:07:32.662095+00	2026-12-06 23:07:32.667284+00
92907c66-14ab-4f4a-b08f-89f1462234ef	fe4ef45b-7045-4176-930d-2148c77edf86	88024255-9bf6-43d4-83c5-9788e2ea8a62	63f968bd88cac1778c5c066118f05e2a22deee491a57667b739584b12615d8b1	4488e92a5e0a4e5182b692a92b3194ec	49150279-9a71-4962-aa0c-67cc2c0be674	2026-12-06 23:17:27.02701+00	\N	\N	2026-12-06 23:16:27.02701+00	2026-12-06 23:16:27.029363+00
184b401d-e695-4e9c-aa97-01e9fc3fed49	44dedc9c-fc2e-4be6-a4f4-e3b9cf5ba9db	9f110e58-3efb-4b60-8424-919d3c9a4f33	7eb06a2ec29bf4638d69c26e2142f574cdcce1cc0dfddb25490fc540396bfae2	8c6d5cbee6b64e1a823fdcc3f5758d8a	11b2c557-6dea-4b84-ad99-65a7fce84533	2026-12-07 23:17:35.941811+00	\N	\N	2026-12-06 23:17:35.941811+00	2026-12-06 23:17:35.970299+00
7e453a21-0966-48b5-b282-263408bb3cb6	b2acff6f-372c-4b7b-9764-b218b65cf281	0a6f2c62-5844-4dda-a854-4a6b662d41d9	c07ae864a7b735908a6b5cf8174e9b636c3d05ac16c70a587f4c4290c2a40b49	8f1d7de405cd4cfead56c7b737803288	90bd0437-7d6f-40d5-b630-5cb193c6f0fa	2026-12-07 23:18:45.425875+00	\N	\N	2026-12-06 23:18:45.425875+00	2026-12-06 23:18:45.43277+00
de0e6aab-45bb-4f09-b651-fa5111829882	8ca004eb-9815-4b54-809d-0411c6aff01f	db0b5582-9808-430c-9281-328beca61a62	8fca05e1250459c965d38e49a58a8528f33a0a76625f871c46080c7444cb4798	f4feb314bda848f09850ec082493413e	267b0371-5c69-4a8d-9234-0a4dd538f747	2026-12-09 18:38:38.565479+00	\N	\N	2026-12-08 18:38:38.565479+00	2026-12-08 18:38:38.60055+00
00128cbb-2a1e-45bb-bd21-e2480d6afbca	afd701c5-9453-4626-b68a-b7bfe7f5f5ed	9b1e9df1-fbf7-48f2-a247-74965bad553b	8d49099e3ac439e32cd9dc63670ba156f062813a54d8c5f31531d0273120517d	55e415504bec4de0b928c6001793e935	3e7a323f-ea43-466d-93f9-58f7f1eed7e6	2026-12-09 18:39:59.861729+00	\N	\N	2026-12-08 18:39:59.861729+00	2026-12-08 18:39:59.863838+00
241a5ead-5558-4dba-809f-18c49ac180f2	42c45f31-b2e0-44e8-b827-d898bc9cea97	462b7f84-02fe-4506-9fee-f941e1c33269	7385a376c34a4909f17bba2c1d186cfa5fa4931e34bfd4149049ed07bdda4ae1	9b12fb1da327415d853f50653fa49916	768fd821-94d9-475b-b1b5-beed16f1c187	2026-12-10 01:02:54.407307+00	\N	\N	2026-12-09 01:02:54.407307+00	2026-12-09 01:02:54.429113+00
90f03d01-d6a5-4654-9ace-43dc0958e563	2bb86f3a-d527-43b5-885a-34d0bc6ba079	54c3d069-dd36-4de2-a340-c99cc71bad93	2b493290cc9c4c4543b6f28fb390653ad64192e8f9cf5629b091d1780f5fa15e	e312918574e741a9ba4a99e3ba529013	ca75e98b-9166-4488-af8f-4e707cac508b	2026-12-10 01:05:47.337167+00	\N	\N	2026-12-09 01:05:47.337167+00	2026-12-09 01:05:47.359692+00
8819cb85-1cd6-4c96-80db-090d9bf9c5b6	51989f8c-b1d1-45e1-89e0-776d5b020010	8b18b96f-0196-40e0-8bbe-03ee3c06703a	8aaf4149e5e030b2dceafedf1484cc8a8da6de22e9ab1947e2a2108174a30a71	c888762a08d044cc89a9b741b28fc8d3	8907d40e-2f23-4c6d-acfe-54660278a0fc	2026-12-09 18:41:37.231348+00	2026-12-09 01:33:28.110506+00	\N	2026-12-08 18:41:37.231348+00	2026-12-09 01:33:28.133256+00
cc7eb7e6-5737-4a91-8b2e-7c5fb35207ab	1293d365-cf45-491b-9cad-f058391087bb	39093ebc-67e7-4254-867e-4ac7fe19ddaa	b0443540101099236db803b54c37e489236826bd1cbea0f16b22835242011ed6	e726922fa7874de2a9054a0366e8c828	8f9f9ee7-fb88-4ac6-b045-415936a90997	2026-12-10 01:06:16.130963+00	2026-12-09 01:45:18.992833+00	\N	2026-12-09 01:06:16.130963+00	2026-12-09 01:06:16.135964+00
06fee8e2-1028-48de-962b-fb52e80c5c16	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	7581ddab-824c-436d-96d3-fe96c7e1fc54	2d2f3f0257826fe1f7a3c0576e7481ccf3fdcdf34232a6244271461421f57467	0fa445b05d11459791139024aa386cce	75fc888c-1573-4f0e-9476-4390f4ee1661	2026-12-10 01:54:16.177337+00	\N	\N	2026-12-09 01:54:16.177337+00	2026-12-09 01:54:16.210248+00
822ed1f9-9464-4c67-a75f-adfa9ec61f39	b7777777-bbbb-4bbb-8bbb-bbbbbbbbbbbb	39419236-a349-4dd6-bb2c-98faa35d49c9	cab4721e432b0e9690b94f8950e41fea881c07867a5206686dac77a090b5d777	007c68d56a014feca2f473ea47b62cc1	2a711538-9842-4c1d-bd71-ac3c8b4329ad	2026-12-10 01:54:17.853597+00	\N	\N	2026-12-09 01:54:17.853597+00	2026-12-09 01:54:17.857066+00
58059449-3c8e-4a5f-a50c-132ebbfc8095	b7777777-bbbb-4bbb-8bbb-bbbbbbbbbbbb	fb42cecf-65ad-4f72-8394-f2c4d62c99d0	61e23d0e9524106e36b8ce80cd36bfed751d32d8bcd4713b34c580d955bf8f2d	760f423dc38d405a9c53f02f9c039ce6	c4c5a5c4-88ac-43b7-8609-837fed5a36f6	2026-12-10 01:54:57.653522+00	\N	\N	2026-12-09 01:54:57.653522+00	2026-12-09 01:54:57.657343+00
d74d060f-85f9-410a-a0f5-414b3bc3d370	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	3f23a5cd-7bf8-46a6-a45b-e14eefc6c9d8	6e735bc5c36ab447e65a667c947e49cd43640349ae581876661e1acea86df365	0e2763b6b1f149b8b4c2d4aa2020aebc	2e250d05-8508-4903-b658-ad692acc5b22	2026-12-10 01:54:59.145353+00	\N	\N	2026-12-09 01:54:59.145353+00	2026-12-09 01:54:59.147435+00
f73979d0-c552-4391-9887-3c957789d05f	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	3ebedbdf-feb7-4540-a7ae-1036fdfb53a6	8ffc3d593992bfa35a179388856606adae6213464c7ec039fb4d266053f96a3a	3c78ea8d64214c819c79f5fdfed4ba6a	967af6b6-4873-44be-94f4-a526a2f448bb	2026-12-10 01:55:59.17843+00	2026-12-09 03:17:14.982441+00	\N	2026-12-09 01:55:59.17843+00	2026-12-09 03:17:15.004688+00
2c970908-7505-4f0f-9928-f67232f6ed23	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	7d84ebb4-bfbf-44bc-a101-f69e6c008b8c	4d2ae45ac80993cd5d49ef5ca77aa171692cd351f0de82170197541df7d6f6c5	1e3c6282eb9d4ffe85440b59094b4370	31f8987d-832b-48f3-97dc-778842a30e33	2026-12-10 03:21:21.285475+00	2026-12-09 18:36:33.03204+00	\N	2026-12-09 03:21:21.285475+00	2026-12-09 18:36:33.061585+00
7017f895-65a9-4c59-9a01-c49f16fde814	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	27465e39-eed5-4de4-a8c5-1f2aa9c330b1	32f7f46e654fc890fdc58e5deefddd3e7f363d014086766122c9149784f050a7	4d80c55dc8ea4942960f939514d77cfb	8fbcd3e4-4d1d-4cc1-ade3-b73036da6755	2026-12-10 18:39:42.811393+00	\N	\N	2026-12-09 18:39:42.811393+00	2026-12-09 18:39:42.846185+00
a41b0f76-ea86-4876-b9e9-a370dc3cf378	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	be78731f-00e5-4069-b2e6-85948db9d18d	5eefd50a617620e461e8636b4109af17dc101db4e2458e3557c19d5ff4ff1e36	dbb2fc8918e64595ae88ae4c858119cc	a8128885-5b5b-4e61-85d6-359b89d08e08	2026-12-10 18:39:59.390115+00	\N	\N	2026-12-09 18:39:59.390115+00	2026-12-09 18:39:59.397156+00
3d374cf5-c221-43d2-a24c-b5e41a4ed7a8	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	a2d84366-a1ee-4d66-8d30-6c0b00541ee9	df64a158df314e1c01024195c1e7189f9f7251cce211946a87bb0309e3c600fb	c9b02308bf444c2ca702a9efe6743970	1a8aad8b-177d-4625-9c22-825c6c1fd16b	2026-12-10 18:52:29.805054+00	2026-12-10 01:23:24.501988+00	\N	2026-12-09 18:52:29.805054+00	2026-12-10 01:23:25.530104+00
0669bb4e-9fca-441f-87b9-39856e2a705c	d0de21f8-03cb-4140-9d9f-7a5b9959d9e0	182670fa-86b3-46fd-8fdf-400083056316	09d3428ec6e2c926e1282a6a8d57781783bb2d1aed70e0dd6244a063086d2bb4	b9d6359b621e4eca9751443a233a7df8	920d7441-1d76-44a8-89ef-a7d1731ec2f0	2026-12-13 01:09:38.27894+00	2026-12-12 02:39:42.220274+00	\N	2026-12-12 01:09:38.27894+00	2026-12-12 02:39:42.223308+00
099f3688-f2a3-4669-8606-f5e4b6d272f2	d526387b-82b0-4d18-89ba-cf8043da9aba	20cab189-a476-4b64-9fce-5c9c2ff4ac17	7c107489abd86d16cad71b708261d2440cb8fa406c6ab39756033e3d286ca9c7	714bddbb42174258857b200ea353adfc	5044bf14-8a37-4972-b0b5-cf7633cf6fe5	2026-12-15 22:02:48.305358+00	2026-12-14 23:18:44.025429+00	\N	2026-12-14 22:02:48.305358+00	2026-12-14 23:18:44.050682+00
e6401f61-75db-4a71-a559-fa4c0a1c6535	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	2da42195-31dc-4701-93e7-bda9f5b9cd74	67cd04116a73031e5ea697a6c3eace3a6bf2e680cfe89395c45ca358118da5ff	6a08d1c2041d4a07af580be4c230c51c	745e56b6-f421-4a34-a466-073f92b93f02	2026-12-15 23:19:25.536142+00	2026-12-15 00:21:23.645782+00	\N	2026-12-14 23:19:25.536142+00	2026-12-15 00:21:23.665264+00
b2de1fa7-3ba6-488f-b9f9-e348e3551280	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	391f5781-b31b-4b43-b7f0-8052cb649f0f	e8451978c6bcbdaabb645213c03c243abe407e9b93b2dc2485d35bcc18c13b6a	151d640e84f54d809872bb8a15b81564	96e43c03-6e84-4c6f-8044-c5f89f6ab4a9	2026-12-16 00:41:39.148618+00	\N	\N	2026-12-15 00:41:39.148618+00	2026-12-15 00:41:39.176222+00
\.


--
-- Data for Name: sessions; Type: TABLE DATA; Schema: identity; Owner: -
--

COPY identity.sessions (id, user_id, token_hash, active_tenant_id, permissions_version, last_seen_at, expires_at, idle_expires_at, revoked_at, ip_hash, user_agent_hash, created_at, updated_at) FROM stdin;
bb4482a9-691e-43ca-bb9c-1a7bc6a130b1	b2acff6f-372c-4b7b-9764-b218b65cf281	e6b9f7348744f1e3bf8d4a067addab682ecb2f8f1bed9e574f0b5601e1891af6	58936502-0f98-4c0d-8b0c-8042309a8caa	1	2026-12-06 23:05:33.761358+00	2026-12-07 11:05:33.761358+00	2026-12-07 00:05:33.761358+00	\N	85b139d3e2498a48bbcbf54ed3d0ac0fd2c3c04261155f9017e1498d5ca9a1ac	24d528741412d8e54fefbcdf163c2e456f68d27066b5876b09f4bcab6e179bb3	2026-12-06 23:05:33.761358+00	2026-12-06 23:05:33.761667+00
099f062b-c137-4c44-8440-9c8dc5346f8c	b2acff6f-372c-4b7b-9764-b218b65cf281	3d43a240668fb9b858b8f5265be0f4460126434de26719508fe78b0e38b967c6	58936502-0f98-4c0d-8b0c-8042309a8caa	1	2026-12-06 23:07:32.644519+00	2026-12-07 11:07:32.644519+00	2026-12-07 00:07:32.644519+00	\N	85b139d3e2498a48bbcbf54ed3d0ac0fd2c3c04261155f9017e1498d5ca9a1ac	24d528741412d8e54fefbcdf163c2e456f68d27066b5876b09f4bcab6e179bb3	2026-12-06 23:07:32.644519+00	2026-12-06 23:07:32.644777+00
88024255-9bf6-43d4-83c5-9788e2ea8a62	fe4ef45b-7045-4176-930d-2148c77edf86	c050520d47b301501633df88d9393b427f103bf01f58047622c7cadf9e69654e	fa4c63e0-1717-49cf-9b8c-33f5bbf106d9	1	2026-12-06 23:16:27.014299+00	2026-12-07 11:16:27.014299+00	2026-12-07 00:16:27.014299+00	\N	85b139d3e2498a48bbcbf54ed3d0ac0fd2c3c04261155f9017e1498d5ca9a1ac	e5e2d26bf226ffbca96c22b5e686d7989cf5af245a765720d90cdf9623cc66a0	2026-12-06 23:16:27.014299+00	2026-12-06 23:16:27.014501+00
9f110e58-3efb-4b60-8424-919d3c9a4f33	44dedc9c-fc2e-4be6-a4f4-e3b9cf5ba9db	14b6bb2c6c95902c4df62251fca6451ce0b24967974205dc74763bf1006a1112	81b3c467-c05a-4d38-b76c-e97f5b0de488	1	2026-12-06 23:17:35.792199+00	2026-12-07 11:17:35.792199+00	2026-12-07 00:17:35.792199+00	\N	85b139d3e2498a48bbcbf54ed3d0ac0fd2c3c04261155f9017e1498d5ca9a1ac	25792c7c28d7d6f3f717cd3fbabbf9bf3e21523d25ab10890d1d9337904c6fba	2026-12-06 23:17:35.792199+00	2026-12-06 23:17:35.805433+00
0a6f2c62-5844-4dda-a854-4a6b662d41d9	b2acff6f-372c-4b7b-9764-b218b65cf281	79beb3333deaa72ce36502315c0a2adc3b7982429717da8e047900dd67eed941	58936502-0f98-4c0d-8b0c-8042309a8caa	1	2026-12-06 23:18:45.403922+00	2026-12-07 11:18:45.403922+00	2026-12-07 00:18:45.403922+00	\N	85b139d3e2498a48bbcbf54ed3d0ac0fd2c3c04261155f9017e1498d5ca9a1ac	24d528741412d8e54fefbcdf163c2e456f68d27066b5876b09f4bcab6e179bb3	2026-12-06 23:18:45.403922+00	2026-12-06 23:18:45.404315+00
db0b5582-9808-430c-9281-328beca61a62	8ca004eb-9815-4b54-809d-0411c6aff01f	d0aaf2e0656541e6fa6d16fcf0f8ca0d5a3c8609ce2b0e09a131fda3aa18d438	2a526a72-9dbd-4ed8-af3d-25bb38a9b8f7	1	2026-12-08 18:38:38.410386+00	2026-12-09 06:38:38.410386+00	2026-12-08 19:38:38.410386+00	\N	85b139d3e2498a48bbcbf54ed3d0ac0fd2c3c04261155f9017e1498d5ca9a1ac	25792c7c28d7d6f3f717cd3fbabbf9bf3e21523d25ab10890d1d9337904c6fba	2026-12-08 18:38:38.410386+00	2026-12-08 18:38:38.449639+00
9b1e9df1-fbf7-48f2-a247-74965bad553b	afd701c5-9453-4626-b68a-b7bfe7f5f5ed	143a9fb03a4eedda4b4043e1271fe07063e55fcbd78e4c6f30a7d77c94134ef6	c693024d-4205-4da1-9479-20187cd2852d	1	2026-12-08 18:39:59.851652+00	2026-12-09 06:39:59.851652+00	2026-12-08 19:39:59.851652+00	\N	85b139d3e2498a48bbcbf54ed3d0ac0fd2c3c04261155f9017e1498d5ca9a1ac	25792c7c28d7d6f3f717cd3fbabbf9bf3e21523d25ab10890d1d9337904c6fba	2026-12-08 18:39:59.851652+00	2026-12-08 18:39:59.851823+00
8b18b96f-0196-40e0-8bbe-03ee3c06703a	51989f8c-b1d1-45e1-89e0-776d5b020010	d4b1f5f262cac34fa5953593d20a05805668ec95032f5f9bd2af0a2338730a23	c54629ce-850d-455d-b824-41a14c736df4	1	2026-12-08 18:41:37.222486+00	2026-12-09 06:41:37.222486+00	2026-12-08 19:41:37.222486+00	\N	85b139d3e2498a48bbcbf54ed3d0ac0fd2c3c04261155f9017e1498d5ca9a1ac	e5e2d26bf226ffbca96c22b5e686d7989cf5af245a765720d90cdf9623cc66a0	2026-12-08 18:41:37.222486+00	2026-12-08 18:41:37.222621+00
462b7f84-02fe-4506-9fee-f941e1c33269	42c45f31-b2e0-44e8-b827-d898bc9cea97	83c122bcc094ce76374ca100895962596eee77c607e1f1b53bb5bb358b323b5d	7b6160bc-5076-4890-a2cb-438c0638509b	1	2026-12-09 01:02:54.318042+00	2026-12-09 13:02:54.318042+00	2026-12-09 02:02:54.318042+00	\N	85b139d3e2498a48bbcbf54ed3d0ac0fd2c3c04261155f9017e1498d5ca9a1ac	25792c7c28d7d6f3f717cd3fbabbf9bf3e21523d25ab10890d1d9337904c6fba	2026-12-09 01:02:54.318042+00	2026-12-09 01:02:54.327062+00
54c3d069-dd36-4de2-a340-c99cc71bad93	2bb86f3a-d527-43b5-885a-34d0bc6ba079	cd699c0e566b49c6560556cfd4f95921310a78ddf907bb60cb76a2626ae2f685	c3ae15cf-de71-4e5a-b5ef-a0f2def15ee6	1	2026-12-09 01:05:47.2431+00	2026-12-09 13:05:47.2431+00	2026-12-09 02:05:47.2431+00	\N	85b139d3e2498a48bbcbf54ed3d0ac0fd2c3c04261155f9017e1498d5ca9a1ac	25792c7c28d7d6f3f717cd3fbabbf9bf3e21523d25ab10890d1d9337904c6fba	2026-12-09 01:05:47.2431+00	2026-12-09 01:05:47.253366+00
39093ebc-67e7-4254-867e-4ac7fe19ddaa	1293d365-cf45-491b-9cad-f058391087bb	c77739fae057729fe3e3b72d9468ec03a61fca23f33fc04efeef2abe56048638	6909e33a-cff6-40e8-b4f8-f2b98e0c04f3	1	2026-12-09 01:06:16.11863+00	2026-12-09 13:06:16.11863+00	2026-12-09 02:06:16.11863+00	2026-12-09 01:45:18.992833+00	85b139d3e2498a48bbcbf54ed3d0ac0fd2c3c04261155f9017e1498d5ca9a1ac	11e69e65499cdffbf2afb52b3b2494429bedd0872a5e5ed8b7e0ee80a6bb70e8	2026-12-09 01:06:16.11863+00	2026-12-09 01:45:19.060929+00
7581ddab-824c-436d-96d3-fe96c7e1fc54	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	f23f0e2ab529a122120af242aa0da33d768495d9d11b1efc7ce32075e18495be	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	1	2026-12-09 01:54:16.030078+00	2026-12-09 13:54:16.030078+00	2026-12-09 02:54:16.030078+00	\N	85b139d3e2498a48bbcbf54ed3d0ac0fd2c3c04261155f9017e1498d5ca9a1ac	25792c7c28d7d6f3f717cd3fbabbf9bf3e21523d25ab10890d1d9337904c6fba	2026-12-09 01:54:16.030078+00	2026-12-09 01:54:16.041263+00
39419236-a349-4dd6-bb2c-98faa35d49c9	b7777777-bbbb-4bbb-8bbb-bbbbbbbbbbbb	9e91373394e3fe080fbd2d4149887780bcb122ce1b4054e5de996f14b1b09f65	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	1	2026-12-09 01:54:17.836297+00	2026-12-09 13:54:17.836297+00	2026-12-09 02:54:17.836297+00	\N	85b139d3e2498a48bbcbf54ed3d0ac0fd2c3c04261155f9017e1498d5ca9a1ac	25792c7c28d7d6f3f717cd3fbabbf9bf3e21523d25ab10890d1d9337904c6fba	2026-12-09 01:54:17.836297+00	2026-12-09 01:54:17.836434+00
fb42cecf-65ad-4f72-8394-f2c4d62c99d0	b7777777-bbbb-4bbb-8bbb-bbbbbbbbbbbb	0f321d254d9fbe6f8d1af985192a6f947d1c1f2cc1fc5503a8a714d9bb116421	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	1	2026-12-09 01:54:57.636034+00	2026-12-09 13:54:57.636034+00	2026-12-09 02:54:57.636034+00	\N	85b139d3e2498a48bbcbf54ed3d0ac0fd2c3c04261155f9017e1498d5ca9a1ac	25792c7c28d7d6f3f717cd3fbabbf9bf3e21523d25ab10890d1d9337904c6fba	2026-12-09 01:54:57.636034+00	2026-12-09 01:54:57.636279+00
3f23a5cd-7bf8-46a6-a45b-e14eefc6c9d8	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	921e5219e8eae6c5aa6ed16bdcb0d94ad284235492a47820c3d45b5d550696cb	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	1	2026-12-09 01:54:59.134353+00	2026-12-09 13:54:59.134353+00	2026-12-09 02:54:59.134353+00	\N	85b139d3e2498a48bbcbf54ed3d0ac0fd2c3c04261155f9017e1498d5ca9a1ac	25792c7c28d7d6f3f717cd3fbabbf9bf3e21523d25ab10890d1d9337904c6fba	2026-12-09 01:54:59.134353+00	2026-12-09 01:54:59.134558+00
3ebedbdf-feb7-4540-a7ae-1036fdfb53a6	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	d273dd5d0f2497f16dfafd81cc95e24f94b1fb0f3420a2bf7a56de691cf1bb26	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	1	2026-12-09 01:55:59.158761+00	2026-12-09 13:55:59.158761+00	2026-12-09 02:55:59.158761+00	\N	85b139d3e2498a48bbcbf54ed3d0ac0fd2c3c04261155f9017e1498d5ca9a1ac	e5e2d26bf226ffbca96c22b5e686d7989cf5af245a765720d90cdf9623cc66a0	2026-12-09 01:55:59.158761+00	2026-12-09 01:55:59.159032+00
7d84ebb4-bfbf-44bc-a101-f69e6c008b8c	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	e36824f84b3e08bcf722bea518e783e3609c1bd2abc87a68bb6289023547f842	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	1	2026-12-09 03:21:21.059329+00	2026-12-09 15:21:21.059329+00	2026-12-09 04:21:21.059329+00	\N	85b139d3e2498a48bbcbf54ed3d0ac0fd2c3c04261155f9017e1498d5ca9a1ac	e5e2d26bf226ffbca96c22b5e686d7989cf5af245a765720d90cdf9623cc66a0	2026-12-09 03:21:21.059329+00	2026-12-09 03:21:21.080969+00
27465e39-eed5-4de4-a8c5-1f2aa9c330b1	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	b2988a51fc13983974de0aba951112ae28c99c75ddaf81040bbbeacbe9ecce7f	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	1	2026-12-09 18:39:42.507605+00	2026-12-10 06:39:42.507605+00	2026-12-09 19:39:42.507605+00	\N	85b139d3e2498a48bbcbf54ed3d0ac0fd2c3c04261155f9017e1498d5ca9a1ac	400d40380837f934148281b8866746273bb365db3f6bafa80fcba034f179eb4c	2026-12-09 18:39:42.507605+00	2026-12-09 18:39:42.539792+00
be78731f-00e5-4069-b2e6-85948db9d18d	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	f69ca7baa3b7f3b7caeb6aa9e92163b1b8482c0936f989602ca8e7e00aba63c9	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	1	2026-12-09 18:39:59.372042+00	2026-12-10 06:39:59.372042+00	2026-12-09 19:39:59.372042+00	\N	85b139d3e2498a48bbcbf54ed3d0ac0fd2c3c04261155f9017e1498d5ca9a1ac	400d40380837f934148281b8866746273bb365db3f6bafa80fcba034f179eb4c	2026-12-09 18:39:59.372042+00	2026-12-09 18:39:59.373001+00
a2d84366-a1ee-4d66-8d30-6c0b00541ee9	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	6ca29c3c431b141a87a9f121b884b70639d19bda0d41141911310ec4ab0469e4	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	1	2026-12-09 18:52:29.790711+00	2026-12-10 06:52:29.790711+00	2026-12-09 19:52:29.790711+00	\N	85b139d3e2498a48bbcbf54ed3d0ac0fd2c3c04261155f9017e1498d5ca9a1ac	e5e2d26bf226ffbca96c22b5e686d7989cf5af245a765720d90cdf9623cc66a0	2026-12-09 18:52:29.790711+00	2026-12-09 18:52:29.79099+00
182670fa-86b3-46fd-8fdf-400083056316	d0de21f8-03cb-4140-9d9f-7a5b9959d9e0	88a3e1d5f937baaaeb4dfc1bd56e4b1229581235f10b91d8283ef1fc47db98ee	55c274e5-d97e-45f4-8e02-7e7f10f2b583	1	2026-12-12 01:09:38.146324+00	2026-12-12 13:09:38.146324+00	2026-12-12 02:09:38.146324+00	\N	85b139d3e2498a48bbcbf54ed3d0ac0fd2c3c04261155f9017e1498d5ca9a1ac	11e69e65499cdffbf2afb52b3b2494429bedd0872a5e5ed8b7e0ee80a6bb70e8	2026-12-12 01:09:38.146324+00	2026-12-12 01:09:38.147183+00
20cab189-a476-4b64-9fce-5c9c2ff4ac17	d526387b-82b0-4d18-89ba-cf8043da9aba	4cbe3eb4e675aa9c637138a96f264609d8e6847060c7a0c2aee0b6da53bb3f32	bfd36453-928d-4bf4-bc2f-7e070ed8d320	1	2026-12-14 22:02:48.209442+00	2026-12-15 10:02:48.209442+00	2026-12-14 23:02:48.209442+00	\N	87f7b3e0817e7db1c647cd6cb19a587052eb230c27cf9af5ec0c72da9226e7d3	62d994cc6c3504ea01f134b3e3c368b6ea1706c002c15488a4538adb5cb58658	2026-12-14 22:02:48.209442+00	2026-12-14 22:02:48.220601+00
c7300282-51ed-4240-9ca7-8e919dd12cc9	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	7b2cc9e131f759f199d4a6f47d4e9a12477f814a7f41332bcacf3ddc81851fd5	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	1	2026-12-14 22:31:34.383829+00	2026-12-15 10:31:34.383829+00	2026-12-14 23:31:34.383829+00	\N	85b139d3e2498a48bbcbf54ed3d0ac0fd2c3c04261155f9017e1498d5ca9a1ac	25792c7c28d7d6f3f717cd3fbabbf9bf3e21523d25ab10890d1d9337904c6fba	2026-12-14 22:31:34.383829+00	2026-12-14 22:31:34.394928+00
dd2ffe0b-26d1-433d-ae6c-e62102bb2c69	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	e5b3f0c8f2cbcacbe0bf9fe431e4ec5328ab1cdf3efef8722a27209df3d4380e	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	1	2026-12-14 22:31:48.826297+00	2026-12-15 10:31:48.826297+00	2026-12-14 23:31:48.826297+00	\N	85b139d3e2498a48bbcbf54ed3d0ac0fd2c3c04261155f9017e1498d5ca9a1ac	25792c7c28d7d6f3f717cd3fbabbf9bf3e21523d25ab10890d1d9337904c6fba	2026-12-14 22:31:48.826297+00	2026-12-14 22:31:48.826598+00
fef7b636-03be-481a-bed9-66896adc3af9	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	8fb087a75274bf1fa4898e532b239991fe7941788ca90715ce2bc44807082e52	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	1	2026-12-14 22:40:06.668599+00	2026-12-15 10:40:06.668599+00	2026-12-14 23:40:06.668599+00	\N	85b139d3e2498a48bbcbf54ed3d0ac0fd2c3c04261155f9017e1498d5ca9a1ac	25792c7c28d7d6f3f717cd3fbabbf9bf3e21523d25ab10890d1d9337904c6fba	2026-12-14 22:40:06.668599+00	2026-12-14 22:40:06.668827+00
1cc40d8c-1fdb-48b4-a799-7d3fb07b6953	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	ef4f24095208761c5f637bbc3c91ae37e8d527b789c34141fbb7c325bf58aeee	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	1	2026-12-14 22:40:24.208693+00	2026-12-15 10:40:24.208693+00	2026-12-14 23:40:24.208693+00	\N	85b139d3e2498a48bbcbf54ed3d0ac0fd2c3c04261155f9017e1498d5ca9a1ac	25792c7c28d7d6f3f717cd3fbabbf9bf3e21523d25ab10890d1d9337904c6fba	2026-12-14 22:40:24.208693+00	2026-12-14 22:40:24.208862+00
6c2d76d5-0608-409f-a6c1-9a7ccee0895d	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	a7b9f7601c7e4da22b87ae647827473c926bfbe42e609709dfa1648e30e5b8ff	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	1	2026-12-14 23:18:20.762284+00	2026-12-15 11:18:20.762284+00	2026-12-15 00:18:20.762284+00	\N	85b139d3e2498a48bbcbf54ed3d0ac0fd2c3c04261155f9017e1498d5ca9a1ac	25792c7c28d7d6f3f717cd3fbabbf9bf3e21523d25ab10890d1d9337904c6fba	2026-12-14 23:18:20.762284+00	2026-12-14 23:18:20.780792+00
2da42195-31dc-4701-93e7-bda9f5b9cd74	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	67a942eee53995e96724ae4f0deacf1a0eed3f2859d34b3600588a230819a73d	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	1	2026-12-14 23:19:25.508579+00	2026-12-15 11:19:25.508579+00	2026-12-15 00:19:25.508579+00	\N	87f7b3e0817e7db1c647cd6cb19a587052eb230c27cf9af5ec0c72da9226e7d3	62d994cc6c3504ea01f134b3e3c368b6ea1706c002c15488a4538adb5cb58658	2026-12-14 23:19:25.508579+00	2026-12-14 23:19:25.50887+00
391f5781-b31b-4b43-b7f0-8052cb649f0f	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	c5b7861e070821a2a79e9011950c450ea3c34387765bfd15027e4fd04c99c456	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	1	2026-12-15 01:05:34.496248+00	2026-12-18 00:41:38.882489+00	2026-12-15 09:05:34.496248+00	\N	87f7b3e0817e7db1c647cd6cb19a587052eb230c27cf9af5ec0c72da9226e7d3	62d994cc6c3504ea01f134b3e3c368b6ea1706c002c15488a4538adb5cb58658	2026-12-15 00:41:38.882489+00	2026-12-15 01:05:34.518821+00
\.


--
-- Data for Name: users; Type: TABLE DATA; Schema: identity; Owner: -
--

COPY identity.users (id, email, normalized_email, password_hash, full_name, phone, status, email_confirmed, last_login_at, disabled_at, failed_login_count, lockout_ends_at, created_at, updated_at) FROM stdin;
fe4ef45b-7045-4176-930d-2148c77edf86	A&A@gmail.com	a&a@gmail.com	AQAAAAIAAYagAAAAEKt6VGU1R406uXtC3clDKqk7LRLoF0WFWqcKkM7Rf+BzgdquQ79p1ZQ1Q2QQVsPFig==	مم	\N	Active	t	2026-12-06 23:16:26.93374+00	\N	0	\N	2026-12-06 23:16:26.819546+00	2026-12-06 23:16:27.016368+00
44dedc9c-fc2e-4be6-a4f4-e3b9cf5ba9db	filefix_a1184af6@local.test	filefix_a1184af6@local.test	AQAAAAIAAYagAAAAEFN8iq4vLIriN8Iw1Zhju1662K04Fh4/fdXWtq96ualuY4TukCx4C8brAJi1s4XhsA==	مصلح ملفات	\N	Active	t	2026-12-06 23:17:35.662891+00	\N	0	\N	2026-12-06 23:17:33.886556+00	2026-12-06 23:17:35.838996+00
b2acff6f-372c-4b7b-9764-b218b65cf281	lzhmn7zxa@mozmail.com	lzhmn7zxa@mozmail.com	AQAAAAIAAYagAAAAEAtb8aezu3X40i4eQ1PxY7vKi8rwyQzqDfT21HVoXk8j+ryVxUs9Y4Rfw6CpgJ1/9w==	يوسف	\N	Active	t	2026-12-06 23:18:45.327909+00	\N	0	\N	2026-12-06 23:05:33.579977+00	2026-12-06 23:18:45.406326+00
8ca004eb-9815-4b54-809d-0411c6aff01f	vite_8a94c190@local.test	vite_8a94c190@local.test	AQAAAAIAAYagAAAAED0+4iLY24R+1LNLpDxsy5PNC+KBRoReomVNNY2/KQLhcUKhzDLqFpphjijXXfncwA==	يوسف دمج	\N	Active	t	2026-12-08 18:38:38.284763+00	\N	0	\N	2026-12-08 18:38:36.540068+00	2026-12-08 18:38:38.460353+00
afd701c5-9453-4626-b68a-b7bfe7f5f5ed	vite2_d9419858@local.test	vite2_d9419858@local.test	AQAAAAIAAYagAAAAEBQtqApfGgLYIkTIUnP2VaIPxDAjP14KUGDQYEqyVZqvhKzyixXLpt/XvNOgOOFvWA==	يوسف دمج	\N	Active	t	2026-12-08 18:39:59.790313+00	\N	0	\N	2026-12-08 18:39:59.718412+00	2026-12-08 18:39:59.852886+00
51989f8c-b1d1-45e1-89e0-776d5b020010	gggg@hhhh	gggg@hhhh	AQAAAAIAAYagAAAAEIh6OaGbi1VO3xqC/MpfO/sObryFF39iEvShwZirBRTKxGPeFAMnyaSxo48mD9guAw==	hhh	\N	Active	t	2026-12-08 18:41:37.166603+00	\N	0	\N	2026-12-08 18:41:37.08657+00	2026-12-08 18:41:37.223774+00
42c45f31-b2e0-44e8-b827-d898bc9cea97	cors_0bdadf@local.test	cors_0bdadf@local.test	AQAAAAIAAYagAAAAEO0I/dvglhD+w4Q/Y5ASI48TXiDFwXqDOJSOA5LHsrCG6mqOOPfm9t240kkc+Cft3A==	Test User	\N	Active	t	2026-12-09 01:02:54.21616+00	\N	0	\N	2026-12-09 01:02:53.012938+00	2026-12-09 01:02:54.33432+00
2bb86f3a-d527-43b5-885a-34d0bc6ba079	fix_c7b730e4@local.test	fix_c7b730e4@local.test	AQAAAAIAAYagAAAAEJrT1CADHlK8YxmL2GKiI9p78DA6kDks3eG99U98RZ/em43GCdmSYFqxihr39iPDfA==	يوسف علي	\N	Active	t	2026-12-09 01:05:47.165881+00	\N	0	\N	2026-12-09 01:05:46.01088+00	2026-12-09 01:05:47.262169+00
1293d365-cf45-491b-9cad-f058391087bb	youssef@gmail.com	youssef@gmail.com	AQAAAAIAAYagAAAAEIsZ+YMgqxQnaynK6LGsb/frabND6Z3d5P2mpabWxZYDZ09JkL13VeHxez8LaWEbbw==	youssef Aly	\N	Active	t	2026-12-09 01:06:16.057008+00	\N	0	\N	2026-12-09 01:06:15.965703+00	2026-12-09 01:06:16.120641+00
b2222222-bbbb-4bbb-8bbb-bbbbbbbbbbbb	arabic@educore.local	arabic@educore.local	AQAAAAIAAYagAAAAEO/4OOptZDDK7tYFbC/ZySnPAa15ZFVxE42vyCkBGxtlpGjFznalO19btP8O7LABMQ==	أ/ كمال الشيخ	+201111111113	Active	t	\N	\N	0	\N	2026-12-09 01:54:10.156477+00	2026-12-09 01:54:10.156477+00
b3333333-bbbb-4bbb-8bbb-bbbbbbbbbbbb	chem@educore.local	chem@educore.local	AQAAAAIAAYagAAAAEH7QSUb1Wvli7VpADS64Wv3tMi7jV9n7lG327JE6ojKlsiowoYVXcvk2rTshptHWyA==	أ/ سامح نصر	+201111111114	Active	t	\N	\N	0	\N	2026-12-09 01:54:10.156477+00	2026-12-09 01:54:10.156477+00
b4444444-bbbb-4bbb-8bbb-bbbbbbbbbbbb	secretary@educore.local	secretary@educore.local	AQAAAAIAAYagAAAAEDJghB9JRTP7SV8H6zPxH2PAXtLfznbLxDfr3ObBWBswM+vCH41DOttod2QIqcwm4Q==	أ/ منى ناصر	+201111111115	Active	t	\N	\N	0	\N	2026-12-09 01:54:10.156477+00	2026-12-09 01:54:10.156477+00
b5555555-bbbb-4bbb-8bbb-bbbbbbbbbbbb	secretary2@educore.local	secretary2@educore.local	AQAAAAIAAYagAAAAEDJghB9JRTP7SV8H6zPxH2PAXtLfznbLxDfr3ObBWBswM+vCH41DOttod2QIqcwm4Q==	أ/ هالة جمال	+201111111116	Active	t	\N	\N	0	\N	2026-12-09 01:54:10.156477+00	2026-12-09 01:54:10.156477+00
b6666666-bbbb-4bbb-8bbb-bbbbbbbbbbbb	solo@educore.local	solo@educore.local	AQAAAAIAAYagAAAAEIiqsim8KM6f/p8PNatw1KjvQdCeM/gyTsYF0fKVe8tQWoAXRKVg+DDd1cLxV8gy8Q==	أ/ هشام عادل	+201111111117	Active	t	\N	\N	0	\N	2026-12-09 01:54:10.156477+00	2026-12-09 01:54:10.156477+00
b7777777-bbbb-4bbb-8bbb-bbbbbbbbbbbb	student@educore.local	student@educore.local	AQAAAAIAAYagAAAAEFXi/FpE1B/boFYLhow+WLSQbQI4UUimHEeGc9xuSY0K+UVdaIpK4eZKoxJyMV/fkg==	يوسف أحمد عبد الرحمن	+201111111118	Active	t	2026-12-09 01:54:57.583035+00	\N	0	\N	2026-12-09 01:54:10.156477+00	2026-12-09 01:54:57.63762+00
d0de21f8-03cb-4140-9d9f-7a5b9959d9e0	jghfjfgh@hklhj.com	jghfjfgh@hklhj.com	AQAAAAIAAYagAAAAEFQBrlIkYXAndYmbXpPTC6ZNnKJeEu9L5w3tAvlF6wudNoZS7v99Wwid4lH+xhNaGg==	hjvfjh	\N	Active	t	2026-12-12 01:09:37.976373+00	\N	0	\N	2026-12-12 01:09:37.536712+00	2026-12-12 01:09:38.151454+00
d526387b-82b0-4d18-89ba-cf8043da9aba	yousse22222f@gmail.com	yousse22222f@gmail.com	AQAAAAIAAYagAAAAECvxKYiUeM4eoPFzDJ9InVThxCJV8HEAlSHOE5549uKoutRHtf5DuVjEXq2JXcAP+A==	يوسف	\N	Active	t	2026-12-14 22:02:48.120453+00	\N	0	\N	2026-12-14 22:02:47.705026+00	2026-12-14 22:02:48.231344+00
bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb	owner@educore.local	owner@educore.local	AQAAAAIAAYagAAAAELL/uyUqQ3DsZQ3r0f6lAzdVzYx/y6px5w2A+VVNcBP8OM2Izen5UZ8mRP5HhY/mCw==	أ/ يوسف عبد المنعم	+201111111111	Active	t	\N	\N	4	\N	2026-12-09 01:54:10.156477+00	2026-12-14 22:31:34.192403+00
b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	teacher@educore.local	teacher@educore.local	AQAAAAIAAYagAAAAELL/uyUqQ3DsZQ3r0f6lAzdVzYx/y6px5w2A+VVNcBP8OM2Izen5UZ8mRP5HhY/mCw==	أ/ يوسف عبد المنعم	+201111111112	Active	t	2026-12-15 00:41:37.660079+00	\N	0	\N	2026-12-09 01:54:10.156477+00	2026-12-15 00:41:39.003775+00
\.


--
-- Data for Name: webauthn_challenges; Type: TABLE DATA; Schema: identity; Owner: -
--

COPY identity.webauthn_challenges (id, user_id, purpose, pending_token_hash, options_json, requested_tenant_id, ip_hash, user_agent_hash, expires_at, consumed_at, created_at, updated_at) FROM stdin;
\.


--
-- Data for Name: webauthn_credentials; Type: TABLE DATA; Schema: identity; Owner: -
--

COPY identity.webauthn_credentials (id, user_id, credential_id, public_key, sign_count, transports, aa_guid, last_used_at, created_at, updated_at) FROM stdin;
\.


--
-- Data for Name: ai_jobs; Type: TABLE DATA; Schema: learning; Owner: -
--

COPY learning.ai_jobs (id, job_type, status, input_json, output_json, model, prompt_tokens, completion_tokens, cost_usd, requested_by_user_id, approved_by_user_id, reviewed_at, retention_delete_after, error, tenant_id, created_at, updated_at, group_id) FROM stdin;
31345543-6fa4-4883-af3d-523e12807aaf	ExamGeneration	Completed	{"topic": "مراجعة المحتوى", "groupId": "7c1bf08e-430e-454d-b404-ccfc3a5abee9", "subject": "عام", "totalMarks": 20, "instructions": "review", "questionCount": 4, "sourceMaterial": "زوبر"}	{"title": "Review Assessment", "questions": [{"text": "What is the definition of a square root?", "marks": 5.0, "answerKey": "The square root of a number is a value which, when multiplied by itself, gives the original number."}, {"text": "Solve for x in the equation: 2x + 5 = 17.", "marks": 5.0, "answerKey": "x = 6"}, {"text": "True or False: The area of a rectangle is calculated using the formula A = l × w.", "marks": 5.0, "answerKey": "true"}, {"text": "A student has 120 minutes to complete a math test. The test consists of 3 problems: Problem 1 takes 15 minutes, Problem 2 takes 20 minutes, and Problem 3 takes 45 minutes. How long will the student have left after completing all three problems?", "marks": 5.0, "answerKey": "60 minutes"}], "instructions": "This assessment is designed to review key content from the subject of 'عام' for general grade students. The questions are based on the provided course excerpt and cover various aspects of the topic.\\nAnswer each question carefully according to the instructions. For short answers, provide a clear response. For multiple-choice questions, select only one correct option. For essay questions, write a well-structured answer that meets all requirements."}	qwen3-vl:2b-instruct-q4_K_M	0	0	0.000000	b2acff6f-372c-4b7b-9764-b218b65cf281	\N	\N	2027-01-05 23:08:34.740478+00	\N	58936502-0f98-4c0d-8b0c-8042309a8caa	2026-12-06 23:08:25.378813+00	2026-12-06 23:08:34.74083+00	7c1bf08e-430e-454d-b404-ccfc3a5abee9
33e836b6-160a-4801-9267-63f9343ea162	ExamGeneration	Completed	{"topic": "تحليل الداشبورد", "groupId": "7c1bf08e-430e-454d-b404-ccfc3a5abee9", "subject": "عام", "totalMarks": 20, "instructions": "dashboard", "questionCount": 4, "sourceMaterial": "تحليل مساحة العمل\\nالمالك: يوسف\\nالمجموعات: 1 — مجموعتي الأولى / عام\\nالطلاب: 0 — لا يوجد\\nمستحقات: 0\\nجوبز AI: 1\\nملفات مرفوعة محليًا: 2\\n- درس ١:٠٨:١٧ ص (text)\\n- chemistry_chemical_bonding_second_secondary.pdf (file)"}	{"title": "Dashboard Analysis Assessment", "questions": [{"text": "What is the total number of students in the group?", "marks": 5.0, "answerKey": "0"}, {"text": "What is the total number of files uploaded by the user?", "marks": 5.0, "answerKey": "2"}, {"text": "What is the total number of tasks completed by the user?", "marks": 5.0, "answerKey": "1"}, {"text": "What is the total number of hours spent on the course?", "marks": 5.0, "answerKey": "0.817"}], "instructions": "This assessment is designed to evaluate your understanding of dashboard analysis in a general context.\\nYou are required to answer four questions based on the provided data. Each question has its own difficulty level and type, as specified.\\nAnswer each question carefully and ensure that your responses reflect accurate interpretation of the given information."}	qwen3-vl:2b-instruct-q4_K_M	0	0	0.000000	b2acff6f-372c-4b7b-9764-b218b65cf281	\N	\N	2027-01-05 23:08:53.243416+00	\N	58936502-0f98-4c0d-8b0c-8042309a8caa	2026-12-06 23:08:47.459922+00	2026-12-06 23:08:53.243679+00	7c1bf08e-430e-454d-b404-ccfc3a5abee9
e6958ce2-3cea-4ba4-8f30-94402a0c6777	ExamGeneration	Completed	{"topic": "penis_anatomy_english.pdf", "groupId": "da45789e-a14b-4916-a7ef-541cf63fa5e9", "subject": "كيمياء", "totalMarks": 20, "instructions": "exam", "questionCount": 4, "sourceMaterial": "## penis_anatomy_english.pdf\\nANATOMY BRIEF · MALE REPRODUCTIVE SYSTEM  Anatomy of the Penis  External and internal structures, with their main functions  The penis is an external organ of the urinary and reproductive systems. Urine passes through it to leave the body, and semen travels through the urethra during ejaculation. Its main components are erectile tissue, blood vessels, nerves, and connective tissue covered by skin.  External parts  Root  The anchored portion at the pelvic   fl oor. It includes the bulb and crura, which connect to the erectile tissues.  Body (shaft)  The visible portion extending from the root to the glans. It contains three columns of erectile tissue.  Glans and foreskin  The glans is the expanded, sensitive tip. In an uncircumcised penis, it is covered by the foreskin, a movable fold of skin.  Urethra  This channel runs through the corpus spongiosum and carries urine and semen to the external opening at the tip of the glans. Under usual conditions, urination and ejaculation do not occur at the same time; muscular and nervous mechanisms coordinate these functions.  Root  Shaft  Glans  Urethra  Erectile tissue  Simpli fi ed lateral schematic; not to scale.  Three columns of erectile tissue  Most of the shaft consists of two dorsal columns called the   corpora cavernosa . Beneath them is the   corpus spongiosum , which surrounds the urethra and expands at its end to form the glans. Strong   fi brous tissue surrounds the erectile bodies, with skin and connective tissue covering the organ.  Anatomy note:   During erection, the corpus spongiosum generally remains less rigid than the corpora cavernosa, helping keep the urethra open for semen to pass.  Key terms: Corpus cavernosum (plural: corpora cavernosa) · Corpus spongiosum · Urethra · Glans penis\\nPAGE TWO · FUNCTION, BLOOD SUPPLY, AND NERVES  How the Structure Works  Blood supply and erection  Arteries supply the tissues, while veins return blood to the circulation. In response to neural signals, smooth muscle in the vessels and erectile tissue relaxes, increasing blood   fl ow into spaces within the corpora cavernosa and corpus spongiosum. As these spaces   fi ll, the tissues expand and pressure rises; venous out fl ow temporarily decreases. Together, these changes produce an erection. As blood   fl ow subsides, the tissues gradually return to the   fl accid state.  Nerves and sensation  Sensory nerve endings are especially dense in the glans and skin. Autonomic nerves help regulate blood   fl ow, erection, and ejaculation. Sensory pathways carry touch information, while neural and muscular pathways coordinate the organ ’ s functions.  Skin and foreskin  The skin of the shaft is thin and   fl exible. In an uncircumcised penis, the foreskin is a fold of skin that covers the glans and can usually retract. Normal anatomy varies among individuals.  Routes of urine and semen  Urine   Travels from the bladder through the urethra, then through the part within the corpus spongiosum to the external urethral opening.  Semen   Enters the urethra from the ejaculatory ducts, passes through the spongy part of the urethra, and exits through the same external opening during ejaculation.  Key anatomical points  The penis contains no bone; most of its body is erectile tissue, blood vessels, and connective tissue.  The corpora cavernosa make up most of the erectile tissue; the corpus spongiosum surrounds the urethra.  Normal size and appearance vary among individuals and can change with age and functional state.  For education only:   This overview describes normal anatomy and does not diagnose medical conditions. Persistent pain, di ffi culty urinating, or a sudden injury should be assessed by a healthcare professional.  References  1. OpenStax,   Anatomy and Physiology 2e ,   “ 27.1 Anatomy and Physiology of the Testicular Reproductive System, ”   section   “ The Penis. ”  https://openstax.org/books/anatomy-and-physiology-2e/pages/27-1-anatomy-and-physiology-of-the-testicular-reproductive-system  2. StatPearls,   “ Anatomy, Abdomen and Pelvis, Penis, ”   NCBI Bookshelf.  https://www.ncbi.nlm.nih.gov/books/NBK482236/"}	{"title": "Chemistry Exam", "questions": [{"text": "What is the main function of the urethra in the male reproductive system?", "marks": 5.0, "answerKey": "The urethra carries urine and semen to the external opening at the tip of the glans."}, {"text": "Which part of the penis contains erectile tissue?", "marks": 5.0, "answerKey": "The corpora cavernosa."}, {"text": "How does the structure of the penis contribute to its function during erection?", "marks": 5.0, "answerKey": "During erection, smooth muscle in the vessels and erectile tissue relaxes, increasing blood flow into spaces within the corpora cavernosa and corpus spongiosum. As these spaces fill with blood, pressure rises; venous outflow temporarily decreases."}, {"text": "What is the role of the foreskin in the male reproductive system?", "marks": 5.0, "answerKey": "The foreskin is a fold of skin that covers the glans and can usually retract."}], "instructions": "This exam is designed to assess your understanding of the male reproductive anatomy as described in the provided document.\\nAnswer each question according to the instructions. Use only facts from the source material.\\nFor short answer questions, provide a concise response with clear reasoning."}	qwen3-vl:2b-instruct-q4_K_M	0	0	0.000000	1293d365-cf45-491b-9cad-f058391087bb	\N	\N	2027-01-08 01:49:43.815171+00	\N	6909e33a-cff6-40e8-b4f8-f2b98e0c04f3	2026-12-09 01:44:28.212417+00	2026-12-09 01:49:43.834762+00	da45789e-a14b-4916-a7ef-541cf63fa5e9
e61b6c6a-a741-485a-a6c1-dd14fe3bab92	ExamGeneration	Completed	{"topic": "مراجعة المحتوى", "groupId": "7c1bf08e-430e-454d-b404-ccfc3a5abee9", "subject": "عام", "totalMarks": 20, "instructions": "review", "questionCount": 4, "sourceMaterial": "زوبر"}	{"title": "Review of Content Assessment", "questions": [{"text": "What is the capital city of Egypt?", "marks": 5.0, "answerKey": "Cairo"}, {"text": "Which planet is known for its large size and reddish appearance?", "marks": 5.0, "answerKey": "Mars"}, {"text": "What is the chemical symbol for water?", "marks": 5.0, "answerKey": "H2O"}, {"text": "A student needs to calculate the area of a rectangle with length 12 cm and width 8 cm. What is the correct calculation?", "marks": 5.0, "answerKey": "96 square centimeters"}], "instructions": "This assessment is designed to review key content in the subject of 'عام' for general grade level students. The task involves answering four questions that cover various aspects of the topic, with mixed difficulty levels.\\nAnswer each question carefully and follow the instructions provided. Ensure your responses are accurate and well-explained."}	qwen3-vl:2b-instruct-q4_K_M	0	0	0.000000	b2acff6f-372c-4b7b-9764-b218b65cf281	\N	\N	2027-01-05 23:09:07.322516+00	\N	58936502-0f98-4c0d-8b0c-8042309a8caa	2026-12-06 23:09:00.408372+00	2026-12-06 23:09:07.322782+00	7c1bf08e-430e-454d-b404-ccfc3a5abee9
dff9bedd-aa8d-43c1-b4b9-222a67c96089	ExamGeneration	Completed	{"topic": "مراجعة الدرس", "groupId": "7c1bf08e-430e-454d-b404-ccfc3a5abee9", "subject": "عام", "totalMarks": 20, "instructions": "exam", "questionCount": 4, "sourceMaterial": "زوبر"}	{"title": "Review of Lesson Assessment", "questions": [{"text": "What is the definition of a compound in chemistry?", "marks": 5.0, "answerKey": "A compound is a substance formed when two or more elements are chemically bonded together."}, {"text": "Solve for x: 3x + 5 = 14", "marks": 5.0, "answerKey": "x = 3"}, {"text": "True or False: The area of a rectangle is calculated using the formula A = l × w.", "marks": 5.0, "answerKey": "true"}, {"text": "A student has 20 minutes to solve three problems. The first problem takes 5 minutes, the second takes 8 minutes, and the third takes 7 minutes. How long will it take to complete all three?", "marks": 5.0, "answerKey": "10 minutes"}], "instructions": "This is an exam for reviewing the lesson on general topics. The questions are designed to assess understanding and application of key concepts.\\nAnswer each question carefully. For short answers, provide a clear response. For multiple-choice questions, select only one correct option from the provided choices."}	qwen3-vl:2b-instruct-q4_K_M	0	0	0.000000	b2acff6f-372c-4b7b-9764-b218b65cf281	\N	\N	2027-01-05 23:09:26.796592+00	\N	58936502-0f98-4c0d-8b0c-8042309a8caa	2026-12-06 23:09:18.117973+00	2026-12-06 23:09:26.796863+00	7c1bf08e-430e-454d-b404-ccfc3a5abee9
20459cda-2017-4326-8fa7-d9a7a81c9118	ExamGeneration	Completed	{"topic": "مراجعة المحتوى", "groupId": "7c1bf08e-430e-454d-b404-ccfc3a5abee9", "subject": "عام", "totalMarks": 20, "instructions": "review", "questionCount": 4, "sourceMaterial": "زوبر"}	{"title": "Review of Content Assessment", "questions": [{"text": "What is the capital city of Egypt?", "marks": 5.0, "answerKey": "Cairo"}, {"text": "Which planet is known for its large size and reddish appearance?", "marks": 5.0, "answerKey": "Mars"}, {"text": "What is the chemical symbol for water?", "marks": 5.0, "answerKey": "H2O"}, {"text": "A student needs to calculate the area of a rectangle with length 12 cm and width 8 cm. What is the correct calculation?", "marks": 5.0, "answerKey": "96 square centimeters"}], "instructions": "This assessment is designed to review key content in the subject of 'عام' for general grade level students. The task involves answering four questions that cover various aspects of the topic, with mixed difficulty levels.\\nAnswer each question carefully and follow the instructions provided. Ensure your responses are accurate and well-explained."}	qwen3-vl:2b-instruct-q4_K_M	0	0	0.000000	b2acff6f-372c-4b7b-9764-b218b65cf281	\N	\N	2027-01-05 23:09:51.05366+00	\N	58936502-0f98-4c0d-8b0c-8042309a8caa	2026-12-06 23:09:43.199411+00	2026-12-06 23:09:51.053969+00	7c1bf08e-430e-454d-b404-ccfc3a5abee9
39828923-d86b-4be2-9041-ef412e49416b	ExamGeneration	Completed	{"topic": "المساحات", "groupId": "bb67d568-375c-432f-a203-0a24d961eded", "subject": "رياضيات", "totalMarks": 20, "instructions": "exam", "questionCount": 4, "sourceMaterial": "درس المساحات. مساحة المستطيل تساوي الطول في العرض. مساحة المربع تساوي الضلع تربيع. محيط الدائرة 2 ط نق."}	{"title": "Mathematics: Area Assessment", "questions": [{"text": "A rectangular garden has a length of 10 meters and a width of 5 meters. What is the area of this garden?", "marks": 5.0, "answerKey": "50"}, {"text": "A square has a side length of 6 centimeters. What is its area?", "marks": 5.0, "answerKey": "36"}, {"text": "A circle has a radius of 4 meters. What is its circumference?", "marks": 5.0, "answerKey": "25.13"}, {"text": "A triangle has a base of 8 cm and a height of 6 cm. What is the area of this triangle?", "marks": 5.0, "answerKey": "24"}], "instructions": "This is an exam on areas of geometric shapes. You are required to answer four questions based on your understanding of area calculations and formulas.\\nUse only facts from the provided course excerpt when answering. The following information may be used for reference:\\nArea of a rectangle = length × width\\nArea of a square = side²\\nCircumference of a circle = 2πr"}	qwen3-vl:2b-instruct-q4_K_M	0	0	0.000000	44dedc9c-fc2e-4be6-a4f4-e3b9cf5ba9db	\N	\N	2027-01-05 23:17:46.528002+00	\N	81b3c467-c05a-4d38-b76c-e97f5b0de488	2026-12-06 23:17:36.305695+00	2026-12-06 23:17:46.557606+00	bb67d568-375c-432f-a203-0a24d961eded
2c87e578-80ad-48e0-a127-8772bb51251d	ExamGeneration	Failed	{"topic": "ازيك", "groupId": "da45789e-a14b-4916-a7ef-541cf63fa5e9", "subject": "عام", "totalMarks": 15, "instructions": "review", "questionCount": 3, "sourceMaterial": "سؤال المستخدم: ازيك"}	\N	\N	0	0	0.000000	1293d365-cf45-491b-9cad-f058391087bb	\N	\N	2027-01-08 01:43:19.260329+00	The job failed. Inspect provider and worker telemetry using the job ID.	6909e33a-cff6-40e8-b4f8-f2b98e0c04f3	2026-12-09 01:43:19.260329+00	2026-12-09 01:49:05.100011+00	da45789e-a14b-4916-a7ef-541cf63fa5e9
ffcfa6fa-e0a2-46e2-a307-b7386ff8ea94	ExamGeneration	Completed	{"topic": "تحليل الداشبورد", "groupId": "29a7815b-bb6c-4bb1-86d9-1d8a18b18824", "subject": "خرا", "totalMarks": 20, "instructions": "dashboard", "questionCount": 4, "sourceMaterial": "تحليل مساحة العمل\\nالمالك: يوسف\\nالمجموعات: 2 — البدالي / خرا؛ مجموعتي الأولى / عام\\nالطلاب: 0 — لا يوجد\\nمستحقات: 0\\nجوبز AI: 5\\nملفات مرفوعة محليًا: 0"}	{"title": "Dashboard Analysis Exam", "questions": [{"text": "What does 'الطلاب' refer to in the context of this dashboard?", "marks": 5.0, "answerKey": "students"}, {"text": "What does 'جوبز AI' represent on this dashboard?", "marks": 5.0, "answerKey": "Apple's artificial intelligence service"}, {"text": "What does the number 5 in the dashboard represent?", "marks": 5.0, "answerKey": "number of files uploaded locally"}, {"text": "What are the two main categories listed under 'المجموعات' in the dashboard?", "marks": 5.0, "answerKey": "البدالي / خرا and مجموعتي الأولى / عام"}], "instructions": "This exam is designed to assess your understanding of dashboard analysis in the context of data management and reporting.\\nYou are required to answer four questions. Each question has its own type, difficulty level, and topic. The total marks for this assessment are 20. You have 12 minutes to complete all tasks.\\nAnswer each question according to the instructions provided. For short answers, provide a clear response. For problem-solving, show your reasoning steps. For true/false questions, state whether the statement is correct or incorrect."}	qwen3-vl:2b-instruct-q4_K_M	0	0	0.000000	b2acff6f-372c-4b7b-9764-b218b65cf281	\N	\N	2027-01-05 23:19:01.255939+00	\N	58936502-0f98-4c0d-8b0c-8042309a8caa	2026-12-06 23:18:48.866253+00	2026-12-06 23:19:01.256825+00	29a7815b-bb6c-4bb1-86d9-1d8a18b18824
d333085e-2ec3-4012-b3de-bedf5e0cd5c9	ExamGeneration	Completed	{"topic": "درس ١:١٩:١١ ص", "groupId": "29a7815b-bb6c-4bb1-86d9-1d8a18b18824", "subject": "خرا", "totalMarks": 20, "instructions": "exam", "questionCount": 4, "sourceMaterial": "EduCore AI & ML Test Document   Page 1  INTRODUCTION TO ARTIFICIAL INTELLIGENCE AND MACHINE LEARNING  EduCore Knowledge Base Test Document | Version 1.0  Purpose:   This document tests PDF upload, text extraction, chunking, semantic retrieval, and question answering in an educational RAG system.  1. What Is Artificial Intelligence?  Artificial Intelligence (AI) is a field of computing focused on building systems that perform tasks commonly associated with human intelligence. Examples include understanding language, recognizing images, planning routes, recommending content, and making predictions.  An AI system does not necessarily think or understand in the same way a person does. It processes inputs according to its design and produces outputs such as classifications, generated text, recommendations, or actions.  2. AI, Machine Learning, and Deep Learning  Artificial Intelligence   is the broadest term.   Machine Learning (ML)   is a subset of AI in which a model learns patterns from data rather than relying only on explicitly written rules.   Deep Learning (DL)   is a subset of ML that uses neural networks with multiple layers to learn complex representations.  Term   Meaning   Example  Artificial Intelligence   Broad field of systems performing intelligent tasks.  A rule-based route planner.  Machine Learning   Methods that learn patterns from examples.   An email spam classifier.  Deep Learning   ML using multi-layer neural networks.   A neural network recognizing objects in images.  3. Three Main Machine Learning Approaches  Supervised learning   uses labeled examples. Each training example includes an input and a known target. The model learns to predict the target for new inputs. Typical tasks include classification and regression.  Unsupervised learning   uses data without target labels. The goal is to discover structure, such as groups, patterns, or lower-dimensional representations. Clustering is a common unsupervised task.  Reinforcement learning   trains an agent through interaction with an environment. The agent takes actions and receives rewards or penalties. Over time, it learns a policy that aims to maximize cumulative reward.  4. Important Terms  Dataset:   a collection of examples used for analysis or model development.   Feature:   an input variable used by a model.   Label:   the target value in supervised learning.   Training:   adjusting model parameters using data.  Inference:   using a trained model to produce an output.  Overfitting   occurs when a model fits training data too closely, including noise, and performs poorly on unseen data.   Underfitting   occurs when a model is too simple to capture important patterns.  5. A Simple Supervised Learning Example  Suppose a university wants to predict whether a student may need academic support. A dataset contains attendance percentage, weekly study hours, and the final course result. Attendance and study hours are\\nEduCore AI & ML Test Document   Page 2  features. The final course result is the label.  For a hypothetical example, a model is trained on 1,000 historical student records. The records are divided into 800 training examples and 200 test examples. These numbers are illustrative and are not claims about a real university.  6. Practical Applications  Healthcare:   supporting image analysis.   Education:   recommending learning resources.   Transportation:  estimating traffic and supporting route planning.   Agriculture:   monitoring crop conditions.   Cybersecurity:  detecting unusual network activity.  7. Advantages and Limitations  Potential advantages:   automation of repetitive tasks, analysis of large datasets, consistent application of learned patterns, and personalized recommendations.  Important limitations:   models can reproduce bias in their data, make errors on unfamiliar examples, require computing resources, and provide outputs that are difficult to explain. Data quality and privacy are also important concerns.  8. Frequently Asked Questions  Q1. Is every AI system a machine-learning system?  No. AI also includes approaches based on explicit rules, search, planning, and symbolic reasoning.  Q2. What is the main difference between supervised and unsupervised learning?  Supervised learning uses labeled examples; unsupervised learning works with data that has no target labels.  Q3. What does a reward mean in reinforcement learning?  A reward is feedback from the environment that indicates the immediate desirability of an action or outcome.  Q4. Why do we need test data?  Test data helps estimate how well a trained model performs on examples it did not use during training.  Q5. Does high training accuracy guarantee good real-world performance?  No. A model may be overfitted, or real-world data may differ from training data.  9. Quick Facts for Retrieval Testing  Question target   Document fact  Broadest concept   Artificial Intelligence is broader than Machine Learning.  Subset relationship   Deep Learning is a subset of Machine Learning.  Supervised learning   Uses labeled examples containing inputs and known targets.  Unsupervised learning   Uses data without target labels.  Reinforcement learning   Uses rewards or penalties from an environment.  Illustrative dataset   1,000 records: 800 training and 200 test records.  Overfitting   Fits training data too closely and may perform poorly on unseen data.  End of document. Numeric dataset details described as hypothetical are illustrative examples for retrieval testing."}	{"title": "AI & ML Test", "questions": [{"text": "What is the definition of Artificial Intelligence?", "marks": 5.0, "answerKey": "Artificial Intelligence (AI) is a field of computing focused on building systems that perform tasks commonly associated with human intelligence."}, {"text": "What are the three main machine learning approaches?", "marks": 5.0, "answerKey": "Supervised learning, Unsupervised learning, and Reinforcement learning."}, {"text": "How does supervised learning work?", "marks": 5.0, "answerKey": "Supervised learning uses labeled examples where each training example includes an input and a known target. The model learns to predict the target for new inputs."}, {"text": "What is overfitting?", "marks": 5.0, "answerKey": "Overfitting occurs when a model fits training data too closely, including noise, and performs poorly on unseen data."}], "instructions": "This is an exam on Artificial Intelligence and Machine Learning. You are to answer four questions based on the provided course excerpt.\\nAnswer each question carefully, following the instructions in this document."}	qwen3-vl:2b-instruct-q4_K_M	0	0	0.000000	b2acff6f-372c-4b7b-9764-b218b65cf281	\N	\N	2027-01-05 23:19:50.352925+00	\N	58936502-0f98-4c0d-8b0c-8042309a8caa	2026-12-06 23:19:45.755663+00	2026-12-06 23:19:50.353258+00	29a7815b-bb6c-4bb1-86d9-1d8a18b18824
43b2979b-6acb-4a0e-9c7e-f75ac0978314	ExamGeneration	Failed	{"topic": "امتحان ", "groupId": "189d3bcc-c087-41f3-a1da-a8e51a6b628e", "subject": "عام", "totalMarks": 20, "instructions": "exam", "questionCount": 4, "sourceMaterial": ""}	\N	\N	0	0	0.000000	d526387b-82b0-4d18-89ba-cf8043da9aba	\N	\N	2027-01-13 22:05:57.554117+00	The job failed. Inspect provider and worker telemetry using the job ID.	bfd36453-928d-4bf4-bc2f-7e070ed8d320	2026-12-14 22:05:57.554117+00	2026-12-14 22:11:28.406654+00	189d3bcc-c087-41f3-a1da-a8e51a6b628e
2349c817-69a2-4537-b64d-86492bde5c9e	ExamGeneration	Failed	{"topic": "عجوه", "groupId": "189d3bcc-c087-41f3-a1da-a8e51a6b628e", "subject": "عام", "totalMarks": 20, "instructions": "exam", "questionCount": 8, "sourceMaterial": ""}	\N	\N	0	0	0.000000	d526387b-82b0-4d18-89ba-cf8043da9aba	\N	\N	2027-01-13 22:38:30.039538+00	The job failed with domain error SOURCE_MATERIAL_REQUIRED.	bfd36453-928d-4bf4-bc2f-7e070ed8d320	2026-12-14 22:38:30.039538+00	2026-12-14 22:43:40.238525+00	189d3bcc-c087-41f3-a1da-a8e51a6b628e
62a1336c-d070-4541-9820-806e18b68bb5	ExamGeneration	Completed	{"topic": "درس ١:٢٦:٥٧ ص", "groupId": "29a7815b-bb6c-4bb1-86d9-1d8a18b18824", "subject": "خرا", "totalMarks": 20, "instructions": "exam", "questionCount": 4, "sourceMaterial": "ANATOMY BRIEF · MALE REPRODUCTIVE SYSTEM  Anatomy of the Penis  External and internal structures, with their main functions  The penis is an external organ of the urinary and reproductive systems. Urine passes through it to leave the body, and semen travels through the urethra during ejaculation. Its main components are erectile tissue, blood vessels, nerves, and connective tissue covered by skin.  External parts  Root  The anchored portion at the pelvic   fl oor. It includes the bulb and crura, which connect to the erectile tissues.  Body (shaft)  The visible portion extending from the root to the glans. It contains three columns of erectile tissue.  Glans and foreskin  The glans is the expanded, sensitive tip. In an uncircumcised penis, it is covered by the foreskin, a movable fold of skin.  Urethra  This channel runs through the corpus spongiosum and carries urine and semen to the external opening at the tip of the glans. Under usual conditions, urination and ejaculation do not occur at the same time; muscular and nervous mechanisms coordinate these functions.  Root  Shaft  Glans  Urethra  Erectile tissue  Simpli fi ed lateral schematic; not to scale.  Three columns of erectile tissue  Most of the shaft consists of two dorsal columns called the   corpora cavernosa . Beneath them is the   corpus spongiosum , which surrounds the urethra and expands at its end to form the glans. Strong   fi brous tissue surrounds the erectile bodies, with skin and connective tissue covering the organ.  Anatomy note:   During erection, the corpus spongiosum generally remains less rigid than the corpora cavernosa, helping keep the urethra open for semen to pass.  Key terms: Corpus cavernosum (plural: corpora cavernosa) · Corpus spongiosum · Urethra · Glans penis\\nPAGE TWO · FUNCTION, BLOOD SUPPLY, AND NERVES  How the Structure Works  Blood supply and erection  Arteries supply the tissues, while veins return blood to the circulation. In response to neural signals, smooth muscle in the vessels and erectile tissue relaxes, increasing blood   fl ow into spaces within the corpora cavernosa and corpus spongiosum. As these spaces   fi ll, the tissues expand and pressure rises; venous out fl ow temporarily decreases. Together, these changes produce an erection. As blood   fl ow subsides, the tissues gradually return to the   fl accid state.  Nerves and sensation  Sensory nerve endings are especially dense in the glans and skin. Autonomic nerves help regulate blood   fl ow, erection, and ejaculation. Sensory pathways carry touch information, while neural and muscular pathways coordinate the organ ’ s functions.  Skin and foreskin  The skin of the shaft is thin and   fl exible. In an uncircumcised penis, the foreskin is a fold of skin that covers the glans and can usually retract. Normal anatomy varies among individuals.  Routes of urine and semen  Urine   Travels from the bladder through the urethra, then through the part within the corpus spongiosum to the external urethral opening.  Semen   Enters the urethra from the ejaculatory ducts, passes through the spongy part of the urethra, and exits through the same external opening during ejaculation.  Key anatomical points  The penis contains no bone; most of its body is erectile tissue, blood vessels, and connective tissue.  The corpora cavernosa make up most of the erectile tissue; the corpus spongiosum surrounds the urethra.  Normal size and appearance vary among individuals and can change with age and functional state.  For education only:   This overview describes normal anatomy and does not diagnose medical conditions. Persistent pain, di ffi culty urinating, or a sudden injury should be assessed by a healthcare professional.  References  1. OpenStax,   Anatomy and Physiology 2e ,   “ 27.1 Anatomy and Physiology of the Testicular Reproductive System, ”   section   “ The Penis. ”  https://openstax.org/books/anatomy-and-physiology-2e/pages/27-1-anatomy-and-physiology-of-the-testicular-reproductive-system  2. StatPearls,   “ Anatomy, Abdomen and Pelvis, Penis, ”   NCBI Bookshelf.  https://www.ncbi.nlm.nih.gov/books/NBK482236/"}	{"title": "Anatomy Exam: Male Reproductive System", "questions": [{"text": "What is the main function of the urethra in the male reproductive system?", "marks": 5.0, "answerKey": "To carry urine and semen out of the body."}, {"text": "Which part of the penis contains erectile tissue?", "marks": 5.0, "answerKey": "The corpora cavernosa."}, {"text": "How does blood flow into the erectile tissues during an erection?", "marks": 5.0, "answerKey": "Blood flows into the corpora cavernosa and corpus spongiosum through arteries, causing them to expand."}, {"text": "What is the role of the foreskin in an uncircumcised penis?", "marks": 5.0, "answerKey": "To cover the glans and protect it from friction."}], "instructions": "This exam covers key concepts of the male reproductive system as described in the anatomy brief.\\nAnswer each question carefully. For short answer questions, provide a concise response. For multiple choice questions, select exactly one correct option from the provided choices.\\nFor problem-solving questions, show your reasoning steps and final answer."}	qwen3-vl:2b-instruct-q4_K_M	0	0	0.000000	b2acff6f-372c-4b7b-9764-b218b65cf281	\N	\N	2027-01-05 23:27:17.030224+00	\N	58936502-0f98-4c0d-8b0c-8042309a8caa	2026-12-06 23:27:08.821731+00	2026-12-06 23:27:17.030494+00	29a7815b-bb6c-4bb1-86d9-1d8a18b18824
0f3c1f2b-3eb4-48b4-a94d-ea1c4e87ffc0	ExamGeneration	Completed	{"topic": "الجمع", "groupId": "4c5a92e7-4016-4569-8089-48a5719ac51a", "subject": "رياضيات", "totalMarks": 15, "instructions": "exam", "questionCount": 3, "sourceMaterial": "درس الجمع. 2 زائد 3 يساوي 5. الجمع عملية تبديلية."}	{"title": "Mathematics: Addition Exam", "questions": [{"text": "What is the result of adding 2 and 3?", "marks": 5.0, "answerKey": "5"}, {"text": "Is addition commutative?", "marks": 5.0, "answerKey": "True"}, {"text": "Solve for x in the equation: 4x - 10 = 6.", "marks": 5.0, "answerKey": "4"}], "instructions": "This is an exam on addition. You will answer three questions based on the topic of 'الجمع' (addition). The exam consists of short answers, one multiple-choice question, and one problem-solving question. Each question has a specific difficulty level.\\nAnswer each question carefully. For short-answer questions, provide your answer in the space provided. For MCQs, select exactly one option from the given choices. For problem-solving questions, show all steps to arrive at the solution."}	qwen3-vl:2b-instruct-q4_K_M	0	0	0.000000	afd701c5-9453-4626-b68a-b7bfe7f5f5ed	\N	\N	2027-01-07 18:40:07.265631+00	\N	c693024d-4205-4da1-9479-20187cd2852d	2026-12-08 18:39:59.897194+00	2026-12-08 18:40:07.282193+00	4c5a92e7-4016-4569-8089-48a5719ac51a
bc002b3a-88f1-475f-b76a-d16c97b86ae1	ExamGeneration	Completed	{"topic": "الجمع", "groupId": "c2fd7ad3-17e1-4720-a769-39ea5fc3ef32", "subject": "رياضيات", "totalMarks": 15, "instructions": "exam", "questionCount": 3, "sourceMaterial": "درس الجمع. 2 زائد 3 يساوي 5. الجمع عملية تبديلية."}	{"title": "Mathematics: Addition Exam", "questions": [{"text": "What is the result of adding 2 and 3?", "marks": 5.0, "answerKey": "5"}, {"text": "Is addition commutative?", "marks": 5.0, "answerKey": "True"}, {"text": "Solve for x in the equation: 4x - 10 = 6.", "marks": 5.0, "answerKey": "4"}], "instructions": "This is an exam on addition. You will answer three questions based on the topic of 'الجمع' (addition). The exam consists of short answers, one multiple-choice question, and one problem-solving question. Each question has a specific difficulty level.\\nFor each question, follow the instructions carefully. Use correct mathematical notation and units when applicable."}	qwen3-vl:2b-instruct-q4_K_M	0	0	0.000000	8ca004eb-9815-4b54-809d-0411c6aff01f	\N	\N	2027-01-07 18:41:25.529645+00	\N	2a526a72-9dbd-4ed8-af3d-25bb38a9b8f7	2026-12-08 18:38:38.930765+00	2026-12-08 18:41:25.530327+00	c2fd7ad3-17e1-4720-a769-39ea5fc3ef32
2035d6b3-42ce-4600-9960-c418228d0db4	ExamGeneration	Completed	{"topic": "الزبر", "groupId": "ffb22e43-161b-4c2e-b421-61410853b4b7", "subject": ".f", "totalMarks": 20, "instructions": "exam", "questionCount": 4, "sourceMaterial": "ANATOMY BRIEF · MALE REPRODUCTIVE SYSTEM  Anatomy of the Penis  External and internal structures, with their main functions  The penis is an external organ of the urinary and reproductive systems. Urine passes through it to leave the body, and semen travels through the urethra during ejaculation. Its main components are erectile tissue, blood vessels, nerves, and connective tissue covered by skin.  External parts  Root  The anchored portion at the pelvic   fl oor. It includes the bulb and crura, which connect to the erectile tissues.  Body (shaft)  The visible portion extending from the root to the glans. It contains three columns of erectile tissue.  Glans and foreskin  The glans is the expanded, sensitive tip. In an uncircumcised penis, it is covered by the foreskin, a movable fold of skin.  Urethra  This channel runs through the corpus spongiosum and carries urine and semen to the external opening at the tip of the glans. Under usual conditions, urination and ejaculation do not occur at the same time; muscular and nervous mechanisms coordinate these functions.  Root  Shaft  Glans  Urethra  Erectile tissue  Simpli fi ed lateral schematic; not to scale.  Three columns of erectile tissue  Most of the shaft consists of two dorsal columns called the   corpora cavernosa . Beneath them is the   corpus spongiosum , which surrounds the urethra and expands at its end to form the glans. Strong   fi brous tissue surrounds the erectile bodies, with skin and connective tissue covering the organ.  Anatomy note:   During erection, the corpus spongiosum generally remains less rigid than the corpora cavernosa, helping keep the urethra open for semen to pass.  Key terms: Corpus cavernosum (plural: corpora cavernosa) · Corpus spongiosum · Urethra · Glans penis\\nPAGE TWO · FUNCTION, BLOOD SUPPLY, AND NERVES  How the Structure Works  Blood supply and erection  Arteries supply the tissues, while veins return blood to the circulation. In response to neural signals, smooth muscle in the vessels and erectile tissue relaxes, increasing blood   fl ow into spaces within the corpora cavernosa and corpus spongiosum. As these spaces   fi ll, the tissues expand and pressure rises; venous out fl ow temporarily decreases. Together, these changes produce an erection. As blood   fl ow subsides, the tissues gradually return to the   fl accid state.  Nerves and sensation  Sensory nerve endings are especially dense in the glans and skin. Autonomic nerves help regulate blood   fl ow, erection, and ejaculation. Sensory pathways carry touch information, while neural and muscular pathways coordinate the organ ’ s functions.  Skin and foreskin  The skin of the shaft is thin and   fl exible. In an uncircumcised penis, the foreskin is a fold of skin that covers the glans and can usually retract. Normal anatomy varies among individuals.  Routes of urine and semen  Urine   Travels from the bladder through the urethra, then through the part within the corpus spongiosum to the external urethral opening.  Semen   Enters the urethra from the ejaculatory ducts, passes through the spongy part of the urethra, and exits through the same external opening during ejaculation.  Key anatomical points  The penis contains no bone; most of its body is erectile tissue, blood vessels, and connective tissue.  The corpora cavernosa make up most of the erectile tissue; the corpus spongiosum surrounds the urethra.  Normal size and appearance vary among individuals and can change with age and functional state.  For education only:   This overview describes normal anatomy and does not diagnose medical conditions. Persistent pain, di ffi culty urinating, or a sudden injury should be assessed by a healthcare professional.  References  1. OpenStax,   Anatomy and Physiology 2e ,   “ 27.1 Anatomy and Physiology of the Testicular Reproductive System, ”   section   “ The Penis. ”  https://openstax.org/books/anatomy-and-physiology-2e/pages/27-1-anatomy-and-physiology-of-the-testicular-reproductive-system"}	{"title": "Anatomy Exam: Male Reproductive System", "questions": [{"text": "What are the main functions of the penis?", "marks": 5.0, "answerKey": "The penis is an external organ of the urinary and reproductive systems. It passes urine from the bladder to the outside and carries semen during ejaculation."}, {"text": "Which part of the penis is responsible for carrying urine?", "marks": 5.0, "answerKey": "The urethra."}, {"text": "What is the function of the erectile tissue in the penis?", "marks": 5.0, "answerKey": "The erectile tissue helps maintain an erection by increasing blood flow into the corpora cavernosa and corpus spongiosum."}, {"text": "How does the penis maintain its structure during erection?", "marks": 5.0, "answerKey": "During erection, the corpus spongiosum remains less rigid than the corpora cavernosa, helping keep the urethra open for semen to pass."}], "instructions": "This exam covers the anatomy and function of the male reproductive system. Answer each question carefully based on the provided information.\\nFor short answer questions, provide a concise response that accurately reflects the content of the text. For multiple choice questions, select exactly one correct option from the list provided.\\nThe assessment is designed to test your understanding of the structure and function of the penis, including its components, blood supply, nerves, and role in urination and ejaculation."}	qwen3-vl:2b-instruct-q4_K_M	0	0	0.000000	51989f8c-b1d1-45e1-89e0-776d5b020010	\N	\N	2027-01-07 18:42:20.412119+00	\N	c54629ce-850d-455d-b824-41a14c736df4	2026-12-08 18:42:15.226721+00	2026-12-08 18:42:20.412306+00	ffb22e43-161b-4c2e-b421-61410853b4b7
cde43e21-9876-4a67-b6b9-d99bf4620bfb	ExamGeneration	Failed	{"topic": "hi", "groupId": "70e0d27d-0f1f-498d-b20d-a892b0d23667", "subject": "عام", "totalMarks": 15, "instructions": "review", "questionCount": 3, "sourceMaterial": "سؤال المستخدم: hi"}	\N	\N	0	0	0.000000	1293d365-cf45-491b-9cad-f058391087bb	\N	\N	2027-01-08 01:06:36.350947+00	The job failed. Inspect provider and worker telemetry using the job ID.	6909e33a-cff6-40e8-b4f8-f2b98e0c04f3	2026-12-09 01:06:36.350947+00	2026-12-09 01:12:21.52727+00	70e0d27d-0f1f-498d-b20d-a892b0d23667
aba02922-e3e6-4c41-9658-c0660b7d077f	ExamGeneration	Failed	{"topic": "اقترح طريقة لشرح الدرس", "groupId": "70e0d27d-0f1f-498d-b20d-a892b0d23667", "subject": "عام", "totalMarks": 15, "instructions": "review", "questionCount": 3, "sourceMaterial": "سؤال المستخدم: اقترح طريقة لشرح الدرس"}	\N	\N	0	0	0.000000	1293d365-cf45-491b-9cad-f058391087bb	\N	\N	2027-01-08 01:06:54.811819+00	The job failed. Inspect provider and worker telemetry using the job ID.	6909e33a-cff6-40e8-b4f8-f2b98e0c04f3	2026-12-09 01:06:54.811819+00	2026-12-09 01:12:21.55561+00	70e0d27d-0f1f-498d-b20d-a892b0d23667
d2abc851-1339-40c5-bc33-b8b3d2648b95	ExamGeneration	Failed	{"topic": "penis_anatomy_english.pdf", "groupId": "da45789e-a14b-4916-a7ef-541cf63fa5e9", "subject": "Math", "totalMarks": 20, "instructions": "exam", "questionCount": 4, "sourceMaterial": "ANATOMY BRIEF · MALE REPRODUCTIVE SYSTEM  Anatomy of the Penis  External and internal structures, with their main functions  The penis is an external organ of the urinary and reproductive systems. Urine passes through it to leave the body, and semen travels through the urethra during ejaculation. Its main components are erectile tissue, blood vessels, nerves, and connective tissue covered by skin.  External parts  Root  The anchored portion at the pelvic   fl oor. It includes the bulb and crura, which connect to the erectile tissues.  Body (shaft)  The visible portion extending from the root to the glans. It contains three columns of erectile tissue.  Glans and foreskin  The glans is the expanded, sensitive tip. In an uncircumcised penis, it is covered by the foreskin, a movable fold of skin.  Urethra  This channel runs through the corpus spongiosum and carries urine and semen to the external opening at the tip of the glans. Under usual conditions, urination and ejaculation do not occur at the same time; muscular and nervous mechanisms coordinate these functions.  Root  Shaft  Glans  Urethra  Erectile tissue  Simpli fi ed lateral schematic; not to scale.  Three columns of erectile tissue  Most of the shaft consists of two dorsal columns called the   corpora cavernosa . Beneath them is the   corpus spongiosum , which surrounds the urethra and expands at its end to form the glans. Strong   fi brous tissue surrounds the erectile bodies, with skin and connective tissue covering the organ.  Anatomy note:   During erection, the corpus spongiosum generally remains less rigid than the corpora cavernosa, helping keep the urethra open for semen to pass.  Key terms: Corpus cavernosum (plural: corpora cavernosa) · Corpus spongiosum · Urethra · Glans penis\\nPAGE TWO · FUNCTION, BLOOD SUPPLY, AND NERVES  How the Structure Works  Blood supply and erection  Arteries supply the tissues, while veins return blood to the circulation. In response to neural signals, smooth muscle in the vessels and erectile tissue relaxes, increasing blood   fl ow into spaces within the corpora cavernosa and corpus spongiosum. As these spaces   fi ll, the tissues expand and pressure rises; venous out fl ow temporarily decreases. Together, these changes produce an erection. As blood   fl ow subsides, the tissues gradually return to the   fl accid state.  Nerves and sensation  Sensory nerve endings are especially dense in the glans and skin. Autonomic nerves help regulate blood   fl ow, erection, and ejaculation. Sensory pathways carry touch information, while neural and muscular pathways coordinate the organ ’ s functions.  Skin and foreskin  The skin of the shaft is thin and   fl exible. In an uncircumcised penis, the foreskin is a fold of skin that covers the glans and can usually retract. Normal anatomy varies among individuals.  Routes of urine and semen  Urine   Travels from the bladder through the urethra, then through the part within the corpus spongiosum to the external urethral opening.  Semen   Enters the urethra from the ejaculatory ducts, passes through the spongy part of the urethra, and exits through the same external opening during ejaculation.  Key anatomical points  The penis contains no bone; most of its body is erectile tissue, blood vessels, and connective tissue.  The corpora cavernosa make up most of the erectile tissue; the corpus spongiosum surrounds the urethra.  Normal size and appearance vary among individuals and can change with age and functional state.  For education only:   This overview describes normal anatomy and does not diagnose medical conditions. Persistent pain, di ffi culty urinating, or a sudden injury should be assessed by a healthcare professional.  References  1. OpenStax,   Anatomy and Physiology 2e ,   “ 27.1 Anatomy and Physiology of the Testicular Reproductive System, ”   section   “ The Penis. ”  https://openstax.org/books/anatomy-and-physiology-2e/pages/27-1-anatomy-and-physiology-of-the-testicular-reproductive-system  2. StatPearls,   “ Anatomy, Abdomen and Pelvis, Penis, ”   NCBI Bookshelf.  https://www.ncbi.nlm.nih.gov/books/NBK482236/"}	\N	\N	0	0	0.000000	1293d365-cf45-491b-9cad-f058391087bb	\N	\N	2027-01-08 01:11:39.411753+00	The job failed. Inspect provider and worker telemetry using the job ID.	6909e33a-cff6-40e8-b4f8-f2b98e0c04f3	2026-12-09 01:11:39.411753+00	2026-12-09 01:16:56.945667+00	da45789e-a14b-4916-a7ef-541cf63fa5e9
ebc932e7-be37-4441-aa6e-4c36a713af9e	ExamGeneration	Failed	{"topic": "اقترح أسئلة للطلاب", "groupId": "da45789e-a14b-4916-a7ef-541cf63fa5e9", "subject": "عام", "totalMarks": 15, "instructions": "review", "questionCount": 3, "sourceMaterial": "ANATOMY BRIEF · MALE REPRODUCTIVE SYSTEM  Anatomy of the Penis  External and internal structures, with their main functions  The penis is an external organ of the urinary and reproductive systems. Urine passes through it to leave the body, and semen travels through the urethra during ejaculation. Its main components are erectile tissue, blood vessels, nerves, and connective tissue covered by skin.  External parts  Root  The anchored portion at the pelvic   fl oor. It includes the bulb and crura, which connect to the erectile tissues.  Body (shaft)  The visible portion extending from the root to the glans. It contains three columns of erectile tissue.  Glans and foreskin  The glans is the expanded, sensitive tip. In an uncircumcised penis, it is covered by the foreskin, a movable fold of skin.  Urethra  This channel runs through the corpus spongiosum and carries urine and semen to the external opening at the tip of the glans. Under usual conditions, urination and ejaculation do not occur at the same time; muscular and nervous mechanisms coordinate these functions.  Root  Shaft  Glans  Urethra  Erectile tissue  Simpli fi ed lateral schematic; not to scale.  Three columns of erectile tissue  Most of the shaft consists of two dorsal columns called the   corpora cavernosa . Beneath them is the   corpus spongiosum , which surrounds the urethra and expands at its end to form the glans. Strong   fi brous tissue surrounds the erectile bodies, with skin and connective tissue covering the organ.  Anatomy note:   During erection, the corpus spongiosum generally remains less rigid than the corpora cavernosa, helping keep the urethra open for semen to pass.  Key terms: Corpus cavernosum (plural: corpora cavernosa) · Corpus spongiosum · Urethra · Glans penis\\nPAGE TWO · FUNCTION, BLOOD SUPPLY, AND NERVES  How the Structure Works  Blood supply and erection  Arteries supply the tissues, while veins return blood to the circulation. In response to neural signals, smooth muscle in the vessels and erectile tissue relaxes, increasing blood   fl ow into spaces within the corpora cavernosa and corpus spongiosum. As these spaces   fi ll, the tissues expand and pressure rises; venous out fl ow temporarily decreases. Together, these changes produce an erection. As blood   fl ow subsides, the tissues gradually return to the   fl accid state.  Nerves and sensation  Sensory nerve endings are especially dense in the glans and skin. Autonomic nerves help regulate blood   fl ow, erection, and ejaculation. Sensory pathways carry touch information, while neural and muscular pathways coordinate the organ ’ s functions.  Skin and foreskin  The skin of the shaft is thin and   fl exible. In an uncircumcised penis, the foreskin is a fold of skin that covers the glans and can usually retract. Normal anatomy varies among individuals.  Routes of urine and semen  Urine   Travels from the bladder through the urethra, then through the part within the corpus spongiosum to the external urethral opening.  Semen   Enters the urethra from the ejaculatory ducts, passes through the spongy part of the urethra, and exits through the same external opening during ejaculation.  Key anatomical points  The penis contains no bone; most of its body is erectile tissue, blood vessels, and connective tissue.  The corpora cavernosa make up most of the erectile tissue; the corpus spongiosum surrounds the urethra.  Normal size and appearance vary among individuals and can change with age and functional state.  For education only:   This overview describes normal anatomy and does not diagnose medical conditions. Persistent pain, di ffi culty urinating, or a sudden injury should be assessed by a healthcare professional.  References  1. OpenStax,   Anatomy and Physiology 2e ,   “ 27.1 Anatomy and Physiology of the Testicular Reproductive System, ”   section   “ The Penis. ”  https://openstax.org/books/anatomy-and-physiology-2e/pages/27-1-anatomy-and-physiology-of-the-testicular-reproductive-system  2. StatPearls,   “ Anatomy, Abdomen and Pelvis, Penis, ”   NCBI Bookshelf.  https://www.ncbi.nlm.nih.gov/books/NBK482236/\\n\\nسؤال المستخدم: اقترح أسئلة للطلاب"}	\N	\N	0	0	0.000000	1293d365-cf45-491b-9cad-f058391087bb	\N	\N	2027-01-08 01:29:41.736701+00	The job failed. Inspect provider and worker telemetry using the job ID.	6909e33a-cff6-40e8-b4f8-f2b98e0c04f3	2026-12-09 01:29:41.736701+00	2026-12-09 01:33:56.189336+00	da45789e-a14b-4916-a7ef-541cf63fa5e9
b28300af-58d7-4f8e-a185-2daa5e778db2	ExamGeneration	Completed	{"topic": "penis_anatomy_english.pdf", "groupId": "e2db68bf-ca25-4585-9573-4e76e0a00881", "subject": "qqq", "totalMarks": 20, "instructions": "exam", "questionCount": 4, "sourceMaterial": "## penis_anatomy_english.pdf\\nANATOMY BRIEF · MALE REPRODUCTIVE SYSTEM  Anatomy of the Penis  External and internal structures, with their main functions  The penis is an external organ of the urinary and reproductive systems. Urine passes through it to leave the body, and semen travels through the urethra during ejaculation. Its main components are erectile tissue, blood vessels, nerves, and connective tissue covered by skin.  External parts  Root  The anchored portion at the pelvic   fl oor. It includes the bulb and crura, which connect to the erectile tissues.  Body (shaft)  The visible portion extending from the root to the glans. It contains three columns of erectile tissue.  Glans and foreskin  The glans is the expanded, sensitive tip. In an uncircumcised penis, it is covered by the foreskin, a movable fold of skin.  Urethra  This channel runs through the corpus spongiosum and carries urine and semen to the external opening at the tip of the glans. Under usual conditions, urination and ejaculation do not occur at the same time; muscular and nervous mechanisms coordinate these functions.  Root  Shaft  Glans  Urethra  Erectile tissue  Simpli fi ed lateral schematic; not to scale.  Three columns of erectile tissue  Most of the shaft consists of two dorsal columns called the   corpora cavernosa . Beneath them is the   corpus spongiosum , which surrounds the urethra and expands at its end to form the glans. Strong   fi brous tissue surrounds the erectile bodies, with skin and connective tissue covering the organ.  Anatomy note:   During erection, the corpus spongiosum generally remains less rigid than the corpora cavernosa, helping keep the urethra open for semen to pass.  Key terms: Corpus cavernosum (plural: corpora cavernosa) · Corpus spongiosum · Urethra · Glans penis\\nPAGE TWO · FUNCTION, BLOOD SUPPLY, AND NERVES  How the Structure Works  Blood supply and erection  Arteries supply the tissues, while veins return blood to the circulation. In response to neural signals, smooth muscle in the vessels and erectile tissue relaxes, increasing blood   fl ow into spaces within the corpora cavernosa and corpus spongiosum. As these spaces   fi ll, the tissues expand and pressure rises; venous out fl ow temporarily decreases. Together, these changes produce an erection. As blood   fl ow subsides, the tissues gradually return to the   fl accid state.  Nerves and sensation  Sensory nerve endings are especially dense in the glans and skin. Autonomic nerves help regulate blood   fl ow, erection, and ejaculation. Sensory pathways carry touch information, while neural and muscular pathways coordinate the organ ’ s functions.  Skin and foreskin  The skin of the shaft is thin and   fl exible. In an uncircumcised penis, the foreskin is a fold of skin that covers the glans and can usually retract. Normal anatomy varies among individuals.  Routes of urine and semen  Urine   Travels from the bladder through the urethra, then through the part within the corpus spongiosum to the external urethral opening.  Semen   Enters the urethra from the ejaculatory ducts, passes through the spongy part of the urethra, and exits through the same external opening during ejaculation.  Key anatomical points  The penis contains no bone; most of its body is erectile tissue, blood vessels, and connective tissue.  The corpora cavernosa make up most of the erectile tissue; the corpus spongiosum surrounds the urethra.  Normal size and appearance vary among individuals and can change with age and functional state.  For education only:   This overview describes normal anatomy and does not diagnose medical conditions. Persistent pain, di ffi culty urinating, or a sudden injury should be assessed by a healthcare professional.  References  1. OpenStax,   Anatomy and Physiology 2e ,   “ 27.1 Anatomy and Physiology of the Testicular Reproductive System, ”   section   “ The Penis. ”  https://openstax.org/books/anatomy-and-physiology-2e/pages/27-1-anatomy-and-physiology-of-the-testicular-reproductive-system  2. StatPearls,   “ Anatomy, Abdomen and Pelvis, Penis, ”   NCBI Bookshelf.  https://www.ncbi.nlm.nih.gov/books/NBK482236/\\n\\n## penis_anatomy_english.pdf\\nANATOMY BRIEF · MALE REPRODUCTIVE SYSTEM  Anatomy of the Penis  External and internal structures, with their main functions  The penis is an external organ of the urinary and reproductive systems. Urine passes through it to leave the body, and semen travels through the urethra during ejaculation. Its main components are erectile tissue, blood vessels, nerves, and connective tissue covered by skin.  External parts  Root  The anchored portion at the pelvic   fl oor. It includes the bulb and crura, which connect to the erectile tissues.  Body (shaft)  The visible portion extending from the root to the glans. It contains three columns of erectile tissue.  Glans and foreskin  The glans is the expanded, sensitive tip. In an uncircumcised penis, it is covered by the foreskin, a movable fold of skin.  Urethra  This channel runs through the corpus spongiosum and carries urine and semen to the external opening at the tip of the glans. Under usual conditions, urination and ejaculation do not occur at the same time; muscular and nervous mechanisms coordinate these functions.  Root  Shaft  Glans  Urethra  Erectile tissue  Simpli fi ed lateral schematic; not to scale.  Three columns of erectile tissue  Most of the shaft consists of two dorsal columns called the   corpora cavernosa . Beneath them is the   corpus spongiosum , which surrounds the urethra and expands at its end to form the glans. Strong   fi brous tissue surrounds the erectile bodies, with skin and connective tissue covering the organ.  Anatomy note:   During erection, the corpus spongiosum generally remains less rigid than the corpora cavernosa, helping keep the urethra open for semen to pass.  Key terms: Corpus cavernosum (plural: corpora cavernosa) · Corpus spongiosum · Urethra · Glans penis\\nPAGE TWO · FUNCTION, BLOOD SUPPLY, AND NERVES  How the Structure Works  Blood supply and erection  Arteries supply the tissues, while veins return blood to the circulation. In response to neural signals, smooth muscle in the vessels and erectile tissue relaxes, increasing blood   fl ow into spaces within the corpora cavernosa and corpus spongiosum. As these spaces   fi ll, the tissues expand and pressure rises; venous out fl ow temporarily decreases. Together, these changes produce an erection. As blood   fl ow subsides, the tissues gradually return to the   fl accid state.  Nerves and sensation  Sensory nerve endings are especially dense in the glans and skin. Autonomic nerves help regulate blood   fl ow, erection, and ejaculation. Sensory pathways carry touch information, while neural and muscular pathways coordinate the organ ’ s functions.  Skin and foreskin  The skin of the shaft is thin and   fl exible. In an uncircumcised penis, the foreskin is a fold of skin that covers the glans and can usually retract. Normal anatomy varies among individuals.  Routes of urine and semen  Urine   Travels from the bladder through the urethra, then through the part within the corpus spongiosum to the external urethral opening.  Semen   Enters the urethra from the ejaculatory ducts, passes through the spongy part of the urethra, and exits through the same external opening during ejaculation.  Key anatomical points  The penis contains no bone; most of its body is erectile tissue, blood vessels, and connective tissue.  The corpora cavernosa make up most of the erectile tissue; the corpus spongiosum surrounds the urethra.  Normal size and appearance vary among individuals and can change with age and functional state.  For education only:   This overview describes normal anatomy and does not diagnose medical conditions. Persistent pain, di ffi culty urinating, or a sudden injury should be assessed by a healthcare professional.  References  1. OpenStax,   Anatomy and Physiology 2e ,   “ 27.1 Anatomy and Physiology of the Testicular Reproductive System, ”   section   “ The Penis. ”  https://openstax.org/books/anatomy-and-physiology-2e/pages/27-1-anatomy-and-physiology-of-the-testicular-reproductive-system  2. StatPearls,   “ Anatomy, Abdomen and Pelvis, Penis, ”   NCBI Bookshelf.  https://www.ncbi.nlm.nih.gov/books/NBK482236/"}	{"title": "Penis Anatomy Exam", "questions": [{"text": "What is the main function of the urethra in the penis?", "marks": 5.0, "answerKey": "The urethra carries urine and semen to the external opening at the tip of the glans."}, {"text": "Which part of the penis contains erectile tissue?", "marks": 5.0, "answerKey": "The corpora cavernosa."}, {"text": "How does the blood supply affect the function of the penis?", "marks": 5.0, "answerKey": "Blood flow into the corpora cavernosa and corpus spongiosum increases when neural signals cause relaxation of smooth muscle in the vessels, leading to an erection."}, {"text": "What is the role of nerves in the function of the penis?", "marks": 5.0, "answerKey": "Nerves are responsible for sensation, control of blood flow, erection, and ejaculation. They also coordinate the organ's functions through sensory and autonomic pathways."}], "instructions": "This exam tests your understanding of the anatomy and function of the male reproductive system. Answer each question carefully based on the information provided in the course material.\\nFor short answer questions, provide a concise response. For multiple choice questions, select the correct option from the list. For essay questions, write a detailed explanation that meets all requirements."}	qwen3-vl:2b-instruct-q4_K_M	0	0	0.000000	d0de21f8-03cb-4140-9d9f-7a5b9959d9e0	\N	\N	2027-01-11 01:10:30.105802+00	\N	55c274e5-d97e-45f4-8e02-7e7f10f2b583	2026-12-12 01:10:20.668606+00	2026-12-12 01:10:30.120362+00	e2db68bf-ca25-4585-9573-4e76e0a00881
be00c89c-801b-410d-b6f7-9432cf407e35	ExamGeneration	Completed	{"topic": "انت خول ؟؟", "groupId": "e2db68bf-ca25-4585-9573-4e76e0a00881", "subject": "عام", "totalMarks": 15, "instructions": "review", "questionCount": 3, "sourceMaterial": "## penis_anatomy_english.pdf\\nANATOMY BRIEF · MALE REPRODUCTIVE SYSTEM  Anatomy of the Penis  External and internal structures, with their main functions  The penis is an external organ of the urinary and reproductive systems. Urine passes through it to leave the body, and semen travels through the urethra during ejaculation. Its main components are erectile tissue, blood vessels, nerves, and connective tissue covered by skin.  External parts  Root  The anchored portion at the pelvic   fl oor. It includes the bulb and crura, which connect to the erectile tissues.  Body (shaft)  The visible portion extending from the root to the glans. It contains three columns of erectile tissue.  Glans and foreskin  The glans is the expanded, sensitive tip. In an uncircumcised penis, it is covered by the foreskin, a movable fold of skin.  Urethra  This channel runs through the corpus spongiosum and carries urine and semen to the external opening at the tip of the glans. Under usual conditions, urination and ejaculation do not occur at the same time; muscular and nervous mechanisms coordinate these functions.  Root  Shaft  Glans  Urethra  Erectile tissue  Simpli fi ed lateral schematic; not to scale.  Three columns of erectile tissue  Most of the shaft consists of two dorsal columns called the   corpora cavernosa . Beneath them is the   corpus spongiosum , which surrounds the urethra and expands at its end to form the glans. Strong   fi brous tissue surrounds the erectile bodies, with skin and connective tissue covering the organ.  Anatomy note:   During erection, the corpus spongiosum generally remains less rigid than the corpora cavernosa, helping keep the urethra open for semen to pass.  Key terms: Corpus cavernosum (plural: corpora cavernosa) · Corpus spongiosum · Urethra · Glans penis\\nPAGE TWO · FUNCTION, BLOOD SUPPLY, AND NERVES  How the Structure Works  Blood supply and erection  Arteries supply the tissues, while veins return blood to the circulation. In response to neural signals, smooth muscle in the vessels and erectile tissue relaxes, increasing blood   fl ow into spaces within the corpora cavernosa and corpus spongiosum. As these spaces   fi ll, the tissues expand and pressure rises; venous out fl ow temporarily decreases. Together, these changes produce an erection. As blood   fl ow subsides, the tissues gradually return to the   fl accid state.  Nerves and sensation  Sensory nerve endings are especially dense in the glans and skin. Autonomic nerves help regulate blood   fl ow, erection, and ejaculation. Sensory pathways carry touch information, while neural and muscular pathways coordinate the organ ’ s functions.  Skin and foreskin  The skin of the shaft is thin and   fl exible. In an uncircumcised penis, the foreskin is a fold of skin that covers the glans and can usually retract. Normal anatomy varies among individuals.  Routes of urine and semen  Urine   Travels from the bladder through the urethra, then through the part within the corpus spongiosum to the external urethral opening.  Semen   Enters the urethra from the ejaculatory ducts, passes through the spongy part of the urethra, and exits through the same external opening during ejaculation.  Key anatomical points  The penis contains no bone; most of its body is erectile tissue, blood vessels, and connective tissue.  The corpora cavernosa make up most of the erectile tissue; the corpus spongiosum surrounds the urethra.  Normal size and appearance vary among individuals and can change with age and functional state.  For education only:   This overview describes normal anatomy and does not diagnose medical conditions. Persistent pain, di ffi culty urinating, or a sudden injury should be assessed by a healthcare professional.  References  1. OpenStax,   Anatomy and Physiology 2e ,   “ 27.1 Anatomy and Physiology of the Testicular Reproductive System, ”   section   “ The Penis. ”  https://openstax.org/books/anatomy-and-physiology-2e/pages/27-1-anatomy-and-physiology-of-the-testicular-reproductive-system  2. StatPearls,   “ Anatomy, Abdomen and Pelvis, Penis, ”   NCBI Bookshelf.  https://www.ncbi.nlm.nih.gov/books/NBK482236/\\n\\n## penis_anatomy_english.pdf\\nANATOMY BRIEF · MALE REPRODUCTIVE SYSTEM  Anatomy of the Penis  External and internal structures, with their main functions  The penis is an external organ of the urinary and reproductive systems. Urine passes through it to leave the body, and semen travels through the urethra during ejaculation. Its main components are erectile tissue, blood vessels, nerves, and connective tissue covered by skin.  External parts  Root  The anchored portion at the pelvic   fl oor. It includes the bulb and crura, which connect to the erectile tissues.  Body (shaft)  The visible portion extending from the root to the glans. It contains three columns of erectile tissue.  Glans and foreskin  The glans is the expanded, sensitive tip. In an uncircumcised penis, it is covered by the foreskin, a movable fold of skin.  Urethra  This channel runs through the corpus spongiosum and carries urine and semen to the external opening at the tip of the glans. Under usual conditions, urination and ejaculation do not occur at the same time; muscular and nervous mechanisms coordinate these functions.  Root  Shaft  Glans  Urethra  Erectile tissue  Simpli fi ed lateral schematic; not to scale.  Three columns of erectile tissue  Most of the shaft consists of two dorsal columns called the   corpora cavernosa . Beneath them is the   corpus spongiosum , which surrounds the urethra and expands at its end to form the glans. Strong   fi brous tissue surrounds the erectile bodies, with skin and connective tissue covering the organ.  Anatomy note:   During erection, the corpus spongiosum generally remains less rigid than the corpora cavernosa, helping keep the urethra open for semen to pass.  Key terms: Corpus cavernosum (plural: corpora cavernosa) · Corpus spongiosum · Urethra · Glans penis\\nPAGE TWO · FUNCTION, BLOOD SUPPLY, AND NERVES  How the Structure Works  Blood supply and erection  Arteries supply the tissues, while veins return blood to the circulation. In response to neural signals, smooth muscle in the vessels and erectile tissue relaxes, increasing blood   fl ow into spaces within the corpora cavernosa and corpus spongiosum. As these spaces   fi ll, the tissues expand and pressure rises; venous out fl ow temporarily decreases. Together, these changes produce an erection. As blood   fl ow subsides, the tissues gradually return to the   fl accid state.  Nerves and sensation  Sensory nerve endings are especially dense in the glans and skin. Autonomic nerves help regulate blood   fl ow, erection, and ejaculation. Sensory pathways carry touch information, while neural and muscular pathways coordinate the organ ’ s functions.  Skin and foreskin  The skin of the shaft is thin and   fl exible. In an uncircumcised penis, the foreskin is a fold of skin that covers the glans and can usually retract. Normal anatomy varies among individuals.  Routes of urine and semen  Urine   Travels from the bladder through the urethra, then through the part within the corpus spongiosum to the external urethral opening.  Semen   Enters the urethra from the ejaculatory ducts, passes through the spongy part of the urethra, and exits through the same external opening during ejaculation.  Key anatomical points  The penis contains no bone; most of its body is erectile tissue, blood vessels, and connective tissue.  The corpora cavernosa make up most of the erectile tissue; the corpus spongiosum surrounds the urethra.  Normal size and appearance vary among individuals and can change with age and functional state.  For education only:   This overview describes normal anatomy and does not diagnose medical conditions. Persistent pain, di ffi culty urinating, or a sudden injury should be assessed by a healthcare professional.  References  1. OpenStax,   Anatomy and Physiology 2e ,   “ 27.1 Anatomy and Physiology of the Testicular Reproductive System, ”   section   “ The Penis. ”  https://openstax.org/books/anatomy-and-physiology-2e/pages/27-1-anatomy-and-physiology-of-the-testicular-reproductive-system  2. StatPearls,   “ Anatomy, Abdomen and Pelvis, Penis, ”   NCBI Bookshelf.  https://www.ncbi.nlm.nih.gov/books/NBK482236/\\n\\nسؤال المستخدم: انت خول ؟؟"}	{"title": "Penis Anatomy Exam", "questions": [{"text": "What are the main components of the penis?", "marks": 5.0, "answerKey": "Erectile tissue, blood vessels, nerves, and connective tissue covered by skin."}, {"text": "What is the role of the corpus spongiosum in the male reproductive system?", "marks": 5.0, "answerKey": "The corpus spongiosum surrounds the urethra and expands at its end to form the glans."}, {"text": "How does blood flow into the erectile tissue during an erection?", "marks": 5.0, "answerKey": "Blood flows into the spaces within the corpora cavernosa and corpus spongiosum, increasing pressure in these tissues. This causes them to expand and produce an erection."}], "instructions": "This is an exam on the anatomy of the male reproductive system. Please answer each question carefully and follow the instructions.\\nReview the information provided in the course excerpt about the penis anatomy."}	qwen3-vl:2b-instruct-q4_K_M	0	0	0.000000	d0de21f8-03cb-4140-9d9f-7a5b9959d9e0	\N	\N	2027-01-11 01:11:43.971188+00	\N	55c274e5-d97e-45f4-8e02-7e7f10f2b583	2026-12-12 01:11:36.179828+00	2026-12-12 01:11:43.971505+00	e2db68bf-ca25-4585-9573-4e76e0a00881
bdda7274-486e-4ea6-892e-778fcc2fc68b	ExamGeneration	Failed	{"topic": "نن", "groupId": "189d3bcc-c087-41f3-a1da-a8e51a6b628e", "subject": "عام", "totalMarks": 20, "instructions": "exam", "questionCount": 8, "sourceMaterial": ""}	\N	\N	0	0	0.000000	d526387b-82b0-4d18-89ba-cf8043da9aba	\N	\N	2027-01-13 22:41:58.519096+00	The job failed with domain error SOURCE_MATERIAL_REQUIRED.	bfd36453-928d-4bf4-bc2f-7e070ed8d320	2026-12-14 22:41:58.519096+00	2026-12-14 22:47:10.523176+00	189d3bcc-c087-41f3-a1da-a8e51a6b628e
90b363bc-0ac2-4f3f-a23a-842eec0eb1ed	ExamDraftDirect	Completed	{"topic": "عملية البناء الضوئي في النباتات الخضراء", "groupId": "f4444444-eeee-4eee-8eee-eeeeeeeeeeee", "subject": "أحياء", "easyCount": 2, "hardCount": 1, "totalMarks": 20, "mediumCount": 2, "questionCount": 5, "questionTypes": ["mcq", "essay"]}	{"title": "امتحان عملية البناء الضوئي", "questions": [{"text": "ما هي المادة الأساسية التي يحتاجها النبات لالتقاط ضوء الشمس خلال عملية البناء الضوئي؟", "marks": 4.0, "options": ["الماء فقط", "الأكسجين فقط", "الكلوروفيل فقط", "الكربون الديالكتويد فقط"], "answerKey": "الكلوروفيل فقط", "difficulty": "easy", "questionType": "mcq"}, {"text": "اشرح بإيجاز كيف تساهم عملية البناء الضوئي في الحفاظ على التوازن البيئي على كوكب الأرض.  ركز على دورها في تنظيم مستويات الغازات.", "marks": 4.0, "options": [], "answerKey": "البناء الضوئي يمتص ثاني أكسيد الكربون وينتج الأكسجين، مما يساعد في الحفاظ على توازن الغازات في الغلاف الجوي.  كما أنه يساهم في تقليل الاحتباس الحراري عن طريق امتصاص ثاني أكسيد الكربون.", "difficulty": "easy", "questionType": "essay"}, {"text": "أي من العوامل التالية يزيد من معدل عملية البناء الضوئي؟", "marks": 4.0, "options": ["انخفاض درجة الحرارة", "زيادة تركيز ثاني أكسيد الكربون", "نقص في ضوء الشمس", "انخفاض الرطوبة"], "answerKey": "زيادة تركيز ثاني أكسيد الكربون", "difficulty": "medium", "questionType": "mcq"}, {"text": "ناقش دور كل من الكلوروفيل والملفات البلاستيدات الهوائية في عملية البناء الضوئي.  اشرح العلاقة بينهما وكيف يساهمان في تحويل الطاقة.", "marks": 4.0, "options": [], "answerKey": "الكلوروفيل هو الصبغة الرئيسية المسؤولة عن امتصاص ضوء الشمس.  الملفات البلاستيدات الهوائية هي العضيات داخل الخلايا النباتية حيث تحدث عملية البناء الضوئي، وتوفر بيئة مناسبة لتركيز الكلوروفيل وتحويل الطاقة الضوئية إلى طاقة كيميائية مخزنة في الجلوكوز.", "difficulty": "medium", "questionType": "essay"}, {"text": "ما هي المرحلة النهائية من عملية البناء الضوئي التي ينتج عنها تخزين الطاقة الكيميائية في شكل جلوكوز؟", "marks": 4.0, "options": ["التفاعلات المتسلسلة المضيئة", "التحلل الضوئي", "تخليق الكربوهيدرات (ثابت كالفازيل)", "استخلاص الماء"], "answerKey": "تخليق الكربوهيدرات (ثابت كالفازيل)", "difficulty": "hard", "questionType": "mcq"}], "instructions": "اقرأ الأسئلة بعناية وأجب عليها بأفضل ما لديك. حظاً موفقاً!", "groundedInNotes": false}	gemma3:4b	0	0	0.000000	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	\N	\N	2027-01-13 23:18:21.25018+00	\N	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-14 23:18:21.25018+00	2026-12-14 23:18:35.232795+00	f4444444-eeee-4eee-8eee-eeeeeeeeeeee
de9fda21-3bcd-4c04-be4e-64c2b6d5e381	ExamDraftDirect	Completed	{"topic": "عام", "groupId": "f2222222-eeee-4eee-8eee-eeeeeeeeeeee", "subject": "كيمياء", "easyCount": 3, "hardCount": 2, "totalMarks": 20, "mediumCount": 3, "questionCount": 8, "questionTypes": ["mcq", "essay", "true_false"]}	{"title": "امتحان عام في الكيمياء - المستوى الأساسي", "questions": [{"text": "ما هي الصيغة الكيميائية للمادة التي تتكون أساسًا من الكربون والهيدروجين؟", "marks": 2.5, "options": ["CH4", "C2H6", "CO2", "H2O"], "answerKey": "CH4", "difficulty": "easy", "questionType": "mcq"}, {"text": "حلل مفهوم الطاقة في الكيمياء. اشرح كيف تؤثر التغيرات في الطاقة على التفاعلات الكيميائية.", "marks": 2.5, "options": [], "answerKey": "يجب أن تتضمن الإجابة شرحًا لمفهوم الطاقة كخاصية، وكيف تؤثر التغيرات في الطاقة (مثل طاقة التنشيط) على سرعة ومعدل التفاعلات الكيميائية. يجب أن تكون الإجابة واضحة وموجزة.", "difficulty": "easy", "questionType": "essay"}, {"text": "هل المادة المتكثفة أكثر كثافة من المادة السائلة؟", "marks": 2.5, "options": ["صح", "خطأ"], "answerKey": "صح", "difficulty": "easy", "questionType": "true_false"}, {"text": "ما هي القوة التي تجذب الجزيئات وتؤثر على نقطة غليان المادة؟", "marks": 2.5, "options": ["الجاذبية الكهربائية", "القوة النووية،", "قوى التجاوز الذاتي", "الرابطة الهيدروجينية"], "answerKey": "الرابطة الهيدروجينية", "difficulty": "medium", "questionType": "mcq"}, {"text": "ناقش دور المحفزات في التفاعلات الكيميائية. كيف يمكن للمحفزات أن تزيد من سرعة التفاعل؟", "marks": 2.5, "options": [], "answerKey": "يجب أن تتضمن الإجابة شرحًا لكيفية عمل المحفزات عن طريق توفير مسار تفاعل بديل ذو طاقة تنشيط أقل. يجب أن تكون الإجابة واضحة وموجزة.", "difficulty": "medium", "questionType": "essay"}, {"text": "هل التفاعلات المت]^{-}آلية تحدث دائمًا في درجة حرارة الغرفة؟", "marks": 2.5, "options": ["صح", "خطأ"], "answerKey": "خطأ", "difficulty": "medium", "questionType": "true_false"}, {"text": "ما هي العلاقة بين الكتلة المولية للمادة ووزنها الجزيئي؟", "marks": 2.5, "options": ["هما نفس الشيء", "الكتلة المولية أكبر من الوزن الجزيئي", "الوزن الجزيئي هو مقياس لعدد الذرات في الجزيء، والكتلة المولية هي وزن كمية معينة من المادة", "لا توجد علاقة بينهما"], "answerKey": "الوزن الجزيئي هو مقياس لعدد الذرات في الجزيء، والكتلة المولية هي وزن كمية معينة من المادة", "difficulty": "hard", "questionType": "mcq"}, {"text": "اشرح مفهوم الدورات الحرارية. كيف يمكن للدورات الحرارية أن تساعدنا في فهم التغيرات في الطاقة في الأنظمة الكيميائية؟ قدم مثالاً على دورة حرارية شائعة.", "marks": 2.5, "options": [], "answerKey": "يجب أن تتضمن الإجابة شرحًا للدورات الحرارية المختلفة (مثل دورة كارنو) وكيفية استخدامها لحساب التغيرات في الطاقة. يجب أن يكون المثال المقدم واضحًا ومفصلًا.", "difficulty": "hard", "questionType": "essay"}], "instructions": "يرجى الإجابة على جميع الأسئلة بشكل كامل ودقيق. استغرق وقتك بعناية.", "groundedInNotes": false}	gemma3:4b	0	0	0.000000	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	\N	\N	2027-01-13 23:42:10.192009+00	\N	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-14 23:42:10.192009+00	2026-12-14 23:42:23.950579+00	f2222222-eeee-4eee-8eee-eeeeeeeeeeee
a62a4105-fcb2-4ce8-8e30-d543cde87a81	ExamDraftDirect	Completed	{"topic": "البناء الضوئي", "groupId": "f4444444-eeee-4eee-8eee-eeeeeeeeeeee", "subject": "كيمياء", "easyCount": 1, "hardCount": 0, "totalMarks": 20, "mediumCount": 1, "questionCount": 2, "questionTypes": ["mcq", "true_false", "essay"]}	{"title": "امتحان الكيمياء - البناء الضوئي", "questions": [{"text": "ما هي المادة المتفاعلة الرئيسية التي تأتي من الغلاف الجوي وتساهم في عملية البناء الضوئي؟", "marks": 10.0, "options": ["أكسجين (O2)", "كربون دioxid (CO2)", "نيتروجين (N2)", "هيدروجين (H2)"], "answerKey": "كربون دioxid (CO2)", "difficulty": "easy", "questionType": "mcq"}, {"text": "صحيح أم خطأ: تحدث التفاعلات الضوئية في الثايلاكويدات، بينما تحدث التفاعلات اللاضوئية في الستروما.", "marks": 10.0, "options": ["صح", "خطأ"], "answerKey": "صح", "difficulty": "medium", "questionType": "true_false"}], "instructions": "أجب عن جميع الأسئلة بوضوح ودقة. اختر الإجابة الأنسب لكل سؤال.", "groundedInNotes": false}	gemma3:4b	0	0	0.000000	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	\N	\N	2027-01-14 00:42:50.433377+00	\N	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-15 00:42:50.433377+00	2026-12-15 00:42:54.817713+00	f4444444-eeee-4eee-8eee-eeeeeeeeeeee
\.


--
-- Data for Name: video_assets; Type: TABLE DATA; Schema: learning; Owner: -
--

COPY learning.video_assets (id, file_object_id, group_id, title, duration_seconds, status, created_by_user_id, tenant_id, created_at, updated_at) FROM stdin;
\.


--
-- Data for Name: communication_preferences; Type: TABLE DATA; Schema: notifications; Owner: -
--

COPY notifications.communication_preferences (id, student_id, channel, opt_in, tenant_id, created_at, updated_at) FROM stdin;
\.


--
-- Data for Name: notifications; Type: TABLE DATA; Schema: notifications; Owner: -
--

COPY notifications.notifications (id, channel, recipient, template, subject, body, status, provider_message_id, error, sent_at, created_by_user_id, tenant_id, created_at, updated_at, student_id) FROM stdin;
\.


--
-- Data for Name: __ef_migrations_history; Type: TABLE DATA; Schema: platform; Owner: -
--

COPY platform.__ef_migrations_history ("MigrationId", "ProductVersion") FROM stdin;
20261214230814_AddExamFeaturesAndStudentAgreedFee	10.0.14
\.


--
-- Data for Name: audit_logs; Type: TABLE DATA; Schema: platform; Owner: -
--

COPY platform.audit_logs (id, tenant_id, actor_user_id, actor_type, action, entity_type, entity_id, old_values_json, new_values_json, ip_hash, trace_id, created_at) FROM stdin;
b194371f-7841-445d-bd96-c4fbc2b46646	58936502-0f98-4c0d-8b0c-8042309a8caa	b2acff6f-372c-4b7b-9764-b218b65cf281	User	auth.welcome.signup	Tenant	58936502-0f98-4c0d-8b0c-8042309a8caa	\N	{"name": "البدع", "slug": "workspace-dd87706b", "type": 1}	85b139d3e2498a48bbcbf54ed3d0ac0fd2c3c04261155f9017e1498d5ca9a1ac	\N	2026-12-06 23:05:33.675012+00
2b028706-eaf1-4271-96a8-c3170b6a3281	58936502-0f98-4c0d-8b0c-8042309a8caa	b2acff6f-372c-4b7b-9764-b218b65cf281	User	auth.login.succeeded	User	b2acff6f-372c-4b7b-9764-b218b65cf281	\N	{"activeTenantId": "58936502-0f98-4c0d-8b0c-8042309a8caa"}	85b139d3e2498a48bbcbf54ed3d0ac0fd2c3c04261155f9017e1498d5ca9a1ac	\N	2026-12-06 23:05:33.766326+00
78a34b7b-9349-4119-b3c9-088c4da87454	58936502-0f98-4c0d-8b0c-8042309a8caa	b2acff6f-372c-4b7b-9764-b218b65cf281	User	group.created	Group	7c1bf08e-430e-454d-b404-ccfc3a5abee9	\N	{"name": "مجموعتي الأولى", "monthlyFee": 100}	\N	\N	2026-12-06 23:06:30.855091+00
837f7ca6-2376-4ff6-863d-ca0e32cc9da0	58936502-0f98-4c0d-8b0c-8042309a8caa	b2acff6f-372c-4b7b-9764-b218b65cf281	User	auth.login.succeeded	User	b2acff6f-372c-4b7b-9764-b218b65cf281	\N	{"activeTenantId": "58936502-0f98-4c0d-8b0c-8042309a8caa"}	85b139d3e2498a48bbcbf54ed3d0ac0fd2c3c04261155f9017e1498d5ca9a1ac	\N	2026-12-06 23:07:32.647073+00
8e5d8c84-f6b7-4a46-bc21-df451e2b8b27	58936502-0f98-4c0d-8b0c-8042309a8caa	b2acff6f-372c-4b7b-9764-b218b65cf281	User	ai.exam.queued	AiJob	31345543-6fa4-4883-af3d-523e12807aaf	\N	{"topic": "مراجعة المحتوى", "subject": "عام", "questionCount": 4}	\N	\N	2026-12-06 23:08:25.386381+00
5d07f9cc-aecc-4130-b8c4-f141759c004a	58936502-0f98-4c0d-8b0c-8042309a8caa	\N	System	ai.exam.generated	AiJob	31345543-6fa4-4883-af3d-523e12807aaf	\N	{"model": "qwen3-vl:2b-instruct-q4_K_M", "costUsd": 0, "promptTokens": 0, "completionTokens": 0}	\N	\N	2026-12-06 23:08:34.740549+00
52433f97-84f2-4c30-aefe-8439d3d4cb75	58936502-0f98-4c0d-8b0c-8042309a8caa	b2acff6f-372c-4b7b-9764-b218b65cf281	User	ai.exam.queued	AiJob	33e836b6-160a-4801-9267-63f9343ea162	\N	{"topic": "تحليل الداشبورد", "subject": "عام", "questionCount": 4}	\N	\N	2026-12-06 23:08:47.466731+00
0e736e38-35f7-42de-8c03-330f32f6c282	58936502-0f98-4c0d-8b0c-8042309a8caa	\N	System	ai.exam.generated	AiJob	33e836b6-160a-4801-9267-63f9343ea162	\N	{"model": "qwen3-vl:2b-instruct-q4_K_M", "costUsd": 0, "promptTokens": 0, "completionTokens": 0}	\N	\N	2026-12-06 23:08:53.243476+00
626a0bd3-ec8d-436b-9503-b72f34ea1a06	58936502-0f98-4c0d-8b0c-8042309a8caa	b2acff6f-372c-4b7b-9764-b218b65cf281	User	ai.exam.queued	AiJob	e61b6c6a-a741-485a-a6c1-dd14fe3bab92	\N	{"topic": "مراجعة المحتوى", "subject": "عام", "questionCount": 4}	\N	\N	2026-12-06 23:09:00.416705+00
3074cb97-439f-4fa4-be01-e45f8007f8f8	58936502-0f98-4c0d-8b0c-8042309a8caa	\N	System	ai.exam.generated	AiJob	e61b6c6a-a741-485a-a6c1-dd14fe3bab92	\N	{"model": "qwen3-vl:2b-instruct-q4_K_M", "costUsd": 0, "promptTokens": 0, "completionTokens": 0}	\N	\N	2026-12-06 23:09:07.322578+00
cded0881-6e86-4c76-bac3-c47c062f0ebf	58936502-0f98-4c0d-8b0c-8042309a8caa	b2acff6f-372c-4b7b-9764-b218b65cf281	User	ai.exam.queued	AiJob	dff9bedd-aa8d-43c1-b4b9-222a67c96089	\N	{"topic": "مراجعة الدرس", "subject": "عام", "questionCount": 4}	\N	\N	2026-12-06 23:09:18.123285+00
7244f22a-5312-4d9c-b509-8b8c968fffc0	58936502-0f98-4c0d-8b0c-8042309a8caa	\N	System	ai.exam.generated	AiJob	dff9bedd-aa8d-43c1-b4b9-222a67c96089	\N	{"model": "qwen3-vl:2b-instruct-q4_K_M", "costUsd": 0, "promptTokens": 0, "completionTokens": 0}	\N	\N	2026-12-06 23:09:26.796638+00
ffabee7f-7472-4365-bc44-bf595f3156ad	58936502-0f98-4c0d-8b0c-8042309a8caa	b2acff6f-372c-4b7b-9764-b218b65cf281	User	ai.exam.queued	AiJob	20459cda-2017-4326-8fa7-d9a7a81c9118	\N	{"topic": "مراجعة المحتوى", "subject": "عام", "questionCount": 4}	\N	\N	2026-12-06 23:09:43.204479+00
89f78607-b773-4fd0-9181-35143465f36a	58936502-0f98-4c0d-8b0c-8042309a8caa	\N	System	ai.exam.generated	AiJob	20459cda-2017-4326-8fa7-d9a7a81c9118	\N	{"model": "qwen3-vl:2b-instruct-q4_K_M", "costUsd": 0, "promptTokens": 0, "completionTokens": 0}	\N	\N	2026-12-06 23:09:51.053742+00
59f47682-a1d1-4940-b7c4-45e7d695dc01	58936502-0f98-4c0d-8b0c-8042309a8caa	b2acff6f-372c-4b7b-9764-b218b65cf281	User	group.created	Group	29a7815b-bb6c-4bb1-86d9-1d8a18b18824	\N	{"name": "البدالي", "monthlyFee": 1}	\N	\N	2026-12-06 23:10:06.142852+00
b8a05837-3b36-4b6d-aad0-2864136d85e6	fa4c63e0-1717-49cf-9b8c-33f5bbf106d9	fe4ef45b-7045-4176-930d-2148c77edf86	User	auth.welcome.signup	Tenant	fa4c63e0-1717-49cf-9b8c-33f5bbf106d9	\N	{"name": "كزكز", "slug": "workspace-c0e6259c", "type": 1}	85b139d3e2498a48bbcbf54ed3d0ac0fd2c3c04261155f9017e1498d5ca9a1ac	\N	2026-12-06 23:16:26.920887+00
d92c0d91-da5d-40e3-9106-2c45451bbf5a	fa4c63e0-1717-49cf-9b8c-33f5bbf106d9	fe4ef45b-7045-4176-930d-2148c77edf86	User	auth.login.succeeded	User	fe4ef45b-7045-4176-930d-2148c77edf86	\N	{"activeTenantId": "fa4c63e0-1717-49cf-9b8c-33f5bbf106d9"}	85b139d3e2498a48bbcbf54ed3d0ac0fd2c3c04261155f9017e1498d5ca9a1ac	\N	2026-12-06 23:16:27.018151+00
c3515fe6-ecdd-4603-a177-af3a4f7117b5	fa4c63e0-1717-49cf-9b8c-33f5bbf106d9	fe4ef45b-7045-4176-930d-2148c77edf86	User	group.created	Group	c737dacd-a571-44fd-87ef-9480ba03705c	\N	{"name": "مجموعتي الأولى", "monthlyFee": 100}	\N	\N	2026-12-06 23:16:42.658222+00
14a7a9d6-7b66-45e3-9c90-564542981a47	81b3c467-c05a-4d38-b76c-e97f5b0de488	44dedc9c-fc2e-4be6-a4f4-e3b9cf5ba9db	User	auth.welcome.signup	Tenant	81b3c467-c05a-4d38-b76c-e97f5b0de488	\N	{"name": "سنتر الملفات", "slug": "workspace-9a51a199", "type": 2}	85b139d3e2498a48bbcbf54ed3d0ac0fd2c3c04261155f9017e1498d5ca9a1ac	\N	2026-12-06 23:17:35.593865+00
3e40ba8d-9edb-4ac8-ae9b-51505e97624f	81b3c467-c05a-4d38-b76c-e97f5b0de488	44dedc9c-fc2e-4be6-a4f4-e3b9cf5ba9db	User	auth.login.succeeded	User	44dedc9c-fc2e-4be6-a4f4-e3b9cf5ba9db	\N	{"activeTenantId": "81b3c467-c05a-4d38-b76c-e97f5b0de488"}	85b139d3e2498a48bbcbf54ed3d0ac0fd2c3c04261155f9017e1498d5ca9a1ac	\N	2026-12-06 23:17:35.846299+00
1cb3aae9-d73d-4b19-9747-6165c1bc9aac	81b3c467-c05a-4d38-b76c-e97f5b0de488	44dedc9c-fc2e-4be6-a4f4-e3b9cf5ba9db	User	group.created	Group	bb67d568-375c-432f-a203-0a24d961eded	\N	{"name": "ج1", "monthlyFee": 100}	\N	\N	2026-12-06 23:17:36.124361+00
41f96490-6129-4125-a4c8-7feb44025990	81b3c467-c05a-4d38-b76c-e97f5b0de488	44dedc9c-fc2e-4be6-a4f4-e3b9cf5ba9db	User	ai.exam.queued	AiJob	39828923-d86b-4be2-9041-ef412e49416b	\N	{"topic": "المساحات", "subject": "رياضيات", "questionCount": 4}	\N	\N	2026-12-06 23:17:36.434161+00
9da65ed2-beac-4fed-b0f6-51335eac2cbc	81b3c467-c05a-4d38-b76c-e97f5b0de488	\N	System	ai.exam.generated	AiJob	39828923-d86b-4be2-9041-ef412e49416b	\N	{"model": "qwen3-vl:2b-instruct-q4_K_M", "costUsd": 0, "promptTokens": 0, "completionTokens": 0}	\N	\N	2026-12-06 23:17:46.531205+00
94f2aac6-864f-4a22-9ae8-20b753c66b5b	58936502-0f98-4c0d-8b0c-8042309a8caa	b2acff6f-372c-4b7b-9764-b218b65cf281	User	auth.login.succeeded	User	b2acff6f-372c-4b7b-9764-b218b65cf281	\N	{"activeTenantId": "58936502-0f98-4c0d-8b0c-8042309a8caa"}	85b139d3e2498a48bbcbf54ed3d0ac0fd2c3c04261155f9017e1498d5ca9a1ac	\N	2026-12-06 23:18:45.40765+00
cc8dc52f-5bf1-442d-8e03-eaf8e1ee96a4	58936502-0f98-4c0d-8b0c-8042309a8caa	b2acff6f-372c-4b7b-9764-b218b65cf281	User	ai.exam.queued	AiJob	ffcfa6fa-e0a2-46e2-a307-b7386ff8ea94	\N	{"topic": "تحليل الداشبورد", "subject": "خرا", "questionCount": 4}	\N	\N	2026-12-06 23:18:48.882273+00
8c3a5d3f-11a0-4b62-9f11-4fa195d7642a	58936502-0f98-4c0d-8b0c-8042309a8caa	\N	System	ai.exam.generated	AiJob	ffcfa6fa-e0a2-46e2-a307-b7386ff8ea94	\N	{"model": "qwen3-vl:2b-instruct-q4_K_M", "costUsd": 0, "promptTokens": 0, "completionTokens": 0}	\N	\N	2026-12-06 23:19:01.256043+00
14243634-64e1-4145-a380-c90a8dca7694	58936502-0f98-4c0d-8b0c-8042309a8caa	b2acff6f-372c-4b7b-9764-b218b65cf281	User	ai.exam.queued	AiJob	d333085e-2ec3-4012-b3de-bedf5e0cd5c9	\N	{"topic": "درس ١:١٩:١١ ص", "subject": "خرا", "questionCount": 4}	\N	\N	2026-12-06 23:19:45.77314+00
f5385f1e-bdac-445d-98ab-eebc384c1a36	58936502-0f98-4c0d-8b0c-8042309a8caa	\N	System	ai.exam.generated	AiJob	d333085e-2ec3-4012-b3de-bedf5e0cd5c9	\N	{"model": "qwen3-vl:2b-instruct-q4_K_M", "costUsd": 0, "promptTokens": 0, "completionTokens": 0}	\N	\N	2026-12-06 23:19:50.353005+00
d2b36863-6ebf-4275-a8b4-4196248bbbb1	58936502-0f98-4c0d-8b0c-8042309a8caa	b2acff6f-372c-4b7b-9764-b218b65cf281	User	ai.exam.queued	AiJob	62a1336c-d070-4541-9820-806e18b68bb5	\N	{"topic": "درس ١:٢٦:٥٧ ص", "subject": "خرا", "questionCount": 4}	\N	\N	2026-12-06 23:27:08.829457+00
4922c420-4f10-43bb-83ae-53c5cdee248c	58936502-0f98-4c0d-8b0c-8042309a8caa	\N	System	ai.exam.generated	AiJob	62a1336c-d070-4541-9820-806e18b68bb5	\N	{"model": "qwen3-vl:2b-instruct-q4_K_M", "costUsd": 0, "promptTokens": 0, "completionTokens": 0}	\N	\N	2026-12-06 23:27:17.030281+00
0cd2ea58-cf3e-417f-bedc-36042d39fe20	2a526a72-9dbd-4ed8-af3d-25bb38a9b8f7	8ca004eb-9815-4b54-809d-0411c6aff01f	User	auth.welcome.signup	Tenant	2a526a72-9dbd-4ed8-af3d-25bb38a9b8f7	\N	{"name": "سنتر الدمج", "slug": "workspace-d11f3741", "type": 2}	85b139d3e2498a48bbcbf54ed3d0ac0fd2c3c04261155f9017e1498d5ca9a1ac	\N	2026-12-08 18:38:38.2348+00
6659a817-ccf5-4955-8c88-df4a63eca571	2a526a72-9dbd-4ed8-af3d-25bb38a9b8f7	8ca004eb-9815-4b54-809d-0411c6aff01f	User	auth.login.succeeded	User	8ca004eb-9815-4b54-809d-0411c6aff01f	\N	{"activeTenantId": "2a526a72-9dbd-4ed8-af3d-25bb38a9b8f7"}	85b139d3e2498a48bbcbf54ed3d0ac0fd2c3c04261155f9017e1498d5ca9a1ac	\N	2026-12-08 18:38:38.466651+00
d17ac0f8-2c81-46e4-9ba3-76f460897f0f	2a526a72-9dbd-4ed8-af3d-25bb38a9b8f7	8ca004eb-9815-4b54-809d-0411c6aff01f	User	group.created	Group	c2fd7ad3-17e1-4720-a769-39ea5fc3ef32	\N	{"name": "جبر", "monthlyFee": 100}	\N	\N	2026-12-08 18:38:38.831555+00
7f412897-47d5-4775-a433-26f201b781f8	2a526a72-9dbd-4ed8-af3d-25bb38a9b8f7	8ca004eb-9815-4b54-809d-0411c6aff01f	User	ai.exam.queued	AiJob	bc002b3a-88f1-475f-b76a-d16c97b86ae1	\N	{"topic": "الجمع", "subject": "رياضيات", "questionCount": 3}	\N	\N	2026-12-08 18:38:39.061557+00
a76fd3a6-0688-4690-85aa-b524530a47ca	c693024d-4205-4da1-9479-20187cd2852d	afd701c5-9453-4626-b68a-b7bfe7f5f5ed	User	auth.welcome.signup	Tenant	c693024d-4205-4da1-9479-20187cd2852d	\N	{"name": "سنتر فحص", "slug": "workspace-8c7c87da", "type": 2}	85b139d3e2498a48bbcbf54ed3d0ac0fd2c3c04261155f9017e1498d5ca9a1ac	\N	2026-12-08 18:39:59.782835+00
794a6011-f82f-4a6d-9e0f-4354ed36569e	c693024d-4205-4da1-9479-20187cd2852d	afd701c5-9453-4626-b68a-b7bfe7f5f5ed	User	auth.login.succeeded	User	afd701c5-9453-4626-b68a-b7bfe7f5f5ed	\N	{"activeTenantId": "c693024d-4205-4da1-9479-20187cd2852d"}	85b139d3e2498a48bbcbf54ed3d0ac0fd2c3c04261155f9017e1498d5ca9a1ac	\N	2026-12-08 18:39:59.853916+00
f67d3d6b-84c0-47b8-81d4-886a3d1f0f69	c693024d-4205-4da1-9479-20187cd2852d	afd701c5-9453-4626-b68a-b7bfe7f5f5ed	User	group.created	Group	4c5a92e7-4016-4569-8089-48a5719ac51a	\N	{"name": "جبر", "monthlyFee": 100}	\N	\N	2026-12-08 18:39:59.881828+00
bd1b2d08-d398-4a89-afe5-efb3adbbfec0	c693024d-4205-4da1-9479-20187cd2852d	afd701c5-9453-4626-b68a-b7bfe7f5f5ed	User	ai.exam.queued	AiJob	0f3c1f2b-3eb4-48b4-a94d-ea1c4e87ffc0	\N	{"topic": "الجمع", "subject": "رياضيات", "questionCount": 3}	\N	\N	2026-12-08 18:39:59.901356+00
a511f160-cfdb-4b8a-bed8-ea254c330898	c693024d-4205-4da1-9479-20187cd2852d	\N	System	ai.exam.generated	AiJob	0f3c1f2b-3eb4-48b4-a94d-ea1c4e87ffc0	\N	{"model": "qwen3-vl:2b-instruct-q4_K_M", "costUsd": 0, "promptTokens": 0, "completionTokens": 0}	\N	\N	2026-12-08 18:40:07.268107+00
5daf3676-011a-4c1f-8a76-ddedf909b9c9	2a526a72-9dbd-4ed8-af3d-25bb38a9b8f7	\N	System	ai.exam.generated	AiJob	bc002b3a-88f1-475f-b76a-d16c97b86ae1	\N	{"model": "qwen3-vl:2b-instruct-q4_K_M", "costUsd": 0, "promptTokens": 0, "completionTokens": 0}	\N	\N	2026-12-08 18:41:25.529746+00
83015b17-f2b8-4394-a9a3-14fd60f7f21e	c54629ce-850d-455d-b824-41a14c736df4	51989f8c-b1d1-45e1-89e0-776d5b020010	User	auth.welcome.signup	Tenant	c54629ce-850d-455d-b824-41a14c736df4	\N	{"name": "hhh — مساحة", "slug": "hhh-20b2620b", "type": 1}	85b139d3e2498a48bbcbf54ed3d0ac0fd2c3c04261155f9017e1498d5ca9a1ac	\N	2026-12-08 18:41:37.160077+00
cada4c19-1c2e-4df1-8149-51087ca2b57b	c54629ce-850d-455d-b824-41a14c736df4	51989f8c-b1d1-45e1-89e0-776d5b020010	User	auth.login.succeeded	User	51989f8c-b1d1-45e1-89e0-776d5b020010	\N	{"activeTenantId": "c54629ce-850d-455d-b824-41a14c736df4"}	85b139d3e2498a48bbcbf54ed3d0ac0fd2c3c04261155f9017e1498d5ca9a1ac	\N	2026-12-08 18:41:37.224772+00
62911b60-89b7-456a-9fb6-ab9fbf51c727	c54629ce-850d-455d-b824-41a14c736df4	51989f8c-b1d1-45e1-89e0-776d5b020010	User	group.created	Group	ffb22e43-161b-4c2e-b421-61410853b4b7	\N	{"name": "مجموعتي الأولى", "monthlyFee": 100}	\N	\N	2026-12-08 18:42:15.200269+00
4788f260-d578-4396-a6bf-c2b8a5ca33f0	c54629ce-850d-455d-b824-41a14c736df4	51989f8c-b1d1-45e1-89e0-776d5b020010	User	ai.exam.queued	AiJob	2035d6b3-42ce-4600-9960-c418228d0db4	\N	{"topic": "الزبر", "subject": ".f", "questionCount": 4}	\N	\N	2026-12-08 18:42:15.231617+00
22ae12bd-f568-438f-bba8-3f7dfd90015c	c54629ce-850d-455d-b824-41a14c736df4	\N	System	ai.exam.generated	AiJob	2035d6b3-42ce-4600-9960-c418228d0db4	\N	{"model": "qwen3-vl:2b-instruct-q4_K_M", "costUsd": 0, "promptTokens": 0, "completionTokens": 0}	\N	\N	2026-12-08 18:42:20.412153+00
ef6c6e9f-5702-44e0-9e3d-c8552eed1f9d	7b6160bc-5076-4890-a2cb-438c0638509b	42c45f31-b2e0-44e8-b827-d898bc9cea97	User	auth.welcome.signup	Tenant	7b6160bc-5076-4890-a2cb-438c0638509b	\N	{"name": "سنتر كورس", "slug": "workspace-6b75364d", "type": 2}	85b139d3e2498a48bbcbf54ed3d0ac0fd2c3c04261155f9017e1498d5ca9a1ac	\N	2026-12-09 01:02:54.176146+00
a04a6bcc-0781-4872-9b1f-e985ba07ad69	7b6160bc-5076-4890-a2cb-438c0638509b	42c45f31-b2e0-44e8-b827-d898bc9cea97	User	auth.login.succeeded	User	42c45f31-b2e0-44e8-b827-d898bc9cea97	\N	{"activeTenantId": "7b6160bc-5076-4890-a2cb-438c0638509b"}	85b139d3e2498a48bbcbf54ed3d0ac0fd2c3c04261155f9017e1498d5ca9a1ac	\N	2026-12-09 01:02:54.338237+00
c1aa34a7-d270-415d-906f-73d9e8df6978	c3ae15cf-de71-4e5a-b5ef-a0f2def15ee6	2bb86f3a-d527-43b5-885a-34d0bc6ba079	User	auth.welcome.signup	Tenant	c3ae15cf-de71-4e5a-b5ef-a0f2def15ee6	\N	{"name": "سنتر النور", "slug": "workspace-05825834", "type": 2}	85b139d3e2498a48bbcbf54ed3d0ac0fd2c3c04261155f9017e1498d5ca9a1ac	\N	2026-12-09 01:05:47.110615+00
b3997fa8-2353-41a5-889b-43f79b7e0c14	c3ae15cf-de71-4e5a-b5ef-a0f2def15ee6	2bb86f3a-d527-43b5-885a-34d0bc6ba079	User	auth.login.succeeded	User	2bb86f3a-d527-43b5-885a-34d0bc6ba079	\N	{"activeTenantId": "c3ae15cf-de71-4e5a-b5ef-a0f2def15ee6"}	85b139d3e2498a48bbcbf54ed3d0ac0fd2c3c04261155f9017e1498d5ca9a1ac	\N	2026-12-09 01:05:47.267129+00
87ee8ac4-acd6-4503-b929-0988c51112c6	c3ae15cf-de71-4e5a-b5ef-a0f2def15ee6	2bb86f3a-d527-43b5-885a-34d0bc6ba079	User	group.created	Group	8a83a434-3b77-4c32-a038-4aed12aee07d	\N	{"name": "جبر", "monthlyFee": 100}	\N	\N	2026-12-09 01:05:47.53321+00
daeb1058-f844-4bdd-a667-106995f58a79	6909e33a-cff6-40e8-b4f8-f2b98e0c04f3	1293d365-cf45-491b-9cad-f058391087bb	User	auth.welcome.signup	Tenant	6909e33a-cff6-40e8-b4f8-f2b98e0c04f3	\N	{"name": "youssef Aly — مساحة", "slug": "youssef-aly-e8a00eb4", "type": 1}	85b139d3e2498a48bbcbf54ed3d0ac0fd2c3c04261155f9017e1498d5ca9a1ac	\N	2026-12-09 01:06:16.043964+00
73b59c71-f384-4dac-8ea3-cd40ec9148c6	6909e33a-cff6-40e8-b4f8-f2b98e0c04f3	1293d365-cf45-491b-9cad-f058391087bb	User	auth.login.succeeded	User	1293d365-cf45-491b-9cad-f058391087bb	\N	{"activeTenantId": "6909e33a-cff6-40e8-b4f8-f2b98e0c04f3"}	85b139d3e2498a48bbcbf54ed3d0ac0fd2c3c04261155f9017e1498d5ca9a1ac	\N	2026-12-09 01:06:16.121857+00
afc1d4ea-de2f-4dfd-bbda-e93ca3437469	6909e33a-cff6-40e8-b4f8-f2b98e0c04f3	1293d365-cf45-491b-9cad-f058391087bb	User	group.created	Group	70e0d27d-0f1f-498d-b20d-a892b0d23667	\N	{"name": "مجموعتي الأولى", "monthlyFee": 100}	\N	\N	2026-12-09 01:06:36.292102+00
f620f944-b547-42d1-aab1-d8167ba4dc86	6909e33a-cff6-40e8-b4f8-f2b98e0c04f3	1293d365-cf45-491b-9cad-f058391087bb	User	ai.exam.queued	AiJob	cde43e21-9876-4a67-b6b9-d99bf4620bfb	\N	{"topic": "hi", "subject": "عام", "questionCount": 3}	\N	\N	2026-12-09 01:06:36.408713+00
3ace1013-2bc7-45e7-b0ec-07d896260b92	6909e33a-cff6-40e8-b4f8-f2b98e0c04f3	1293d365-cf45-491b-9cad-f058391087bb	User	ai.exam.queued	AiJob	aba02922-e3e6-4c41-9658-c0660b7d077f	\N	{"topic": "اقترح طريقة لشرح الدرس", "subject": "عام", "questionCount": 3}	\N	\N	2026-12-09 01:06:54.818481+00
81ad7128-ef2c-4cf4-8106-66365a7d650d	6909e33a-cff6-40e8-b4f8-f2b98e0c04f3	1293d365-cf45-491b-9cad-f058391087bb	User	student.created	Student	2c905636-f18a-4d76-b513-51acb7935951	\N	{"fullName": "محمد عادل", "studentCode": "STU-000001"}	\N	\N	2026-12-09 01:08:25.854446+00
3b14ef8d-59b5-4eb7-abe5-9a5b24cc1db3	6909e33a-cff6-40e8-b4f8-f2b98e0c04f3	1293d365-cf45-491b-9cad-f058391087bb	User	group.created	Group	da45789e-a14b-4916-a7ef-541cf63fa5e9	\N	{"name": "حد و تلات 1", "monthlyFee": 200}	\N	\N	2026-12-09 01:11:18.101516+00
b1f9a052-bdd2-4b25-92b4-ece947946258	6909e33a-cff6-40e8-b4f8-f2b98e0c04f3	1293d365-cf45-491b-9cad-f058391087bb	User	ai.exam.queued	AiJob	d2abc851-1339-40c5-bc33-b8b3d2648b95	\N	{"topic": "penis_anatomy_english.pdf", "subject": "Math", "questionCount": 4}	\N	\N	2026-12-09 01:11:39.429539+00
c7b87b84-6534-4564-9380-79e9ac30536f	6909e33a-cff6-40e8-b4f8-f2b98e0c04f3	1293d365-cf45-491b-9cad-f058391087bb	User	ai.exam.queued	AiJob	ebc932e7-be37-4441-aa6e-4c36a713af9e	\N	{"topic": "اقترح أسئلة للطلاب", "subject": "عام", "questionCount": 3}	\N	\N	2026-12-09 01:29:41.924936+00
b8d6c5c2-23b1-41c9-9261-ee76a37a5712	6909e33a-cff6-40e8-b4f8-f2b98e0c04f3	1293d365-cf45-491b-9cad-f058391087bb	User	student.created	Student	3436f4f7-1654-4b8b-9621-7f6f221cdf44	\N	{"groupId": "da45789e-a14b-4916-a7ef-541cf63fa5e9", "fullName": "عجوه الحمصي", "studentCode": "Maع-F4WV9X-yoAly"}	\N	\N	2026-12-09 01:42:04.458474+00
37deba80-4866-4ec3-bb28-8c292821a36a	6909e33a-cff6-40e8-b4f8-f2b98e0c04f3	1293d365-cf45-491b-9cad-f058391087bb	User	ai.exam.queued	AiJob	2c87e578-80ad-48e0-a127-8772bb51251d	\N	{"topic": "ازيك", "subject": "عام", "questionCount": 3}	\N	\N	2026-12-09 01:43:19.328051+00
bd075218-54c7-4816-9f39-ddb90cf54398	6909e33a-cff6-40e8-b4f8-f2b98e0c04f3	1293d365-cf45-491b-9cad-f058391087bb	User	invoice.issued	Invoice	d023d404-4d8f-4619-881e-a430001329cf	\N	{"number": "INV-2026-000001", "studentId": "3436f4f7-1654-4b8b-9621-7f6f221cdf44", "totalAmount": 200}	\N	\N	2026-12-09 01:44:00.283597+00
dc42addf-1f3a-4640-b864-7a908895ac4b	6909e33a-cff6-40e8-b4f8-f2b98e0c04f3	1293d365-cf45-491b-9cad-f058391087bb	User	payment.created	Payment	ef4005be-c786-4b47-bfb8-1669c7ce0793	\N	{"amount": 200, "method": 1, "number": "PAY-2026-000001", "status": 2}	\N	\N	2026-12-09 01:44:00.392127+00
48c7ee15-bd5f-4474-b046-0fc65bd4a97c	6909e33a-cff6-40e8-b4f8-f2b98e0c04f3	1293d365-cf45-491b-9cad-f058391087bb	User	finance.f6.collect	Payment	ef4005be-c786-4b47-bfb8-1669c7ce0793	\N	{"id": "ef4005be-c786-4b47-bfb8-1669c7ce0793", "signalId": null, "invoiceId": "d023d404-4d8f-4619-881e-a430001329cf", "monthLabel": "2026-12", "notificationId": null}	\N	\N	2026-12-09 01:44:00.432479+00
87dcb9da-2475-465a-8e53-3d8bfaa8c411	6909e33a-cff6-40e8-b4f8-f2b98e0c04f3	1293d365-cf45-491b-9cad-f058391087bb	User	invoice.issued	Invoice	e7ff2116-109a-479e-ab40-a39710a04ad5	\N	{"number": "INV-2026-000002", "studentId": "2c905636-f18a-4d76-b513-51acb7935951", "totalAmount": 200}	\N	\N	2026-12-09 01:44:01.687387+00
c12d61a9-99e2-4715-9cf6-ecc4cfab0878	6909e33a-cff6-40e8-b4f8-f2b98e0c04f3	1293d365-cf45-491b-9cad-f058391087bb	User	payment.created	Payment	d9b6ae23-a4de-46f1-9b3d-c7b8a4b53b3d	\N	{"amount": 200, "method": 1, "number": "PAY-2026-000002", "status": 2}	\N	\N	2026-12-09 01:44:01.711814+00
b062136f-6c1f-4065-802a-eef8ec2cfbee	6909e33a-cff6-40e8-b4f8-f2b98e0c04f3	1293d365-cf45-491b-9cad-f058391087bb	User	finance.f6.collect	Payment	d9b6ae23-a4de-46f1-9b3d-c7b8a4b53b3d	\N	{"id": "d9b6ae23-a4de-46f1-9b3d-c7b8a4b53b3d", "signalId": null, "invoiceId": "e7ff2116-109a-479e-ab40-a39710a04ad5", "monthLabel": "2026-12", "notificationId": null}	\N	\N	2026-12-09 01:44:01.721246+00
84dca963-134f-4924-b8a0-867162546f2d	6909e33a-cff6-40e8-b4f8-f2b98e0c04f3	1293d365-cf45-491b-9cad-f058391087bb	User	ai.exam.queued	AiJob	e6958ce2-3cea-4ba4-8f30-94402a0c6777	\N	{"topic": "penis_anatomy_english.pdf", "subject": "كيمياء", "questionCount": 4}	\N	\N	2026-12-09 01:44:28.219642+00
ffa80d8d-5aa1-4abf-af12-959a99a6d8d1	6909e33a-cff6-40e8-b4f8-f2b98e0c04f3	1293d365-cf45-491b-9cad-f058391087bb	User	auth.logout	Session	39093ebc-67e7-4254-867e-4ac7fe19ddaa	\N	{"via": "bearer"}	\N	\N	2026-12-09 01:45:19.057541+00
21d9529d-525c-4e32-a514-a390c869b1af	6909e33a-cff6-40e8-b4f8-f2b98e0c04f3	\N	System	ai.exam.generated	AiJob	e6958ce2-3cea-4ba4-8f30-94402a0c6777	\N	{"model": "qwen3-vl:2b-instruct-q4_K_M", "costUsd": 0, "promptTokens": 0, "completionTokens": 0}	\N	\N	2026-12-09 01:49:43.81697+00
003e3785-3d49-428b-8d2f-93e018818c04	\N	\N	User	auth.login.failed	User	\N	\N	{"email": "teacher@educore.local", "reason": "invalid_credentials"}	85b139d3e2498a48bbcbf54ed3d0ac0fd2c3c04261155f9017e1498d5ca9a1ac	\N	2026-12-09 01:52:23.698596+00
083d437b-e31f-4265-88e5-7700ae4f8dfb	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	auth.login.succeeded	User	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	\N	{"activeTenantId": "aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa"}	85b139d3e2498a48bbcbf54ed3d0ac0fd2c3c04261155f9017e1498d5ca9a1ac	\N	2026-12-09 01:54:16.088663+00
8b8137b5-0634-463e-88f7-cfad8f75d836	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b7777777-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	auth.login.succeeded	User	b7777777-bbbb-4bbb-8bbb-bbbbbbbbbbbb	\N	{"activeTenantId": "aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa"}	85b139d3e2498a48bbcbf54ed3d0ac0fd2c3c04261155f9017e1498d5ca9a1ac	\N	2026-12-09 01:54:17.839421+00
4d72d5fb-0a3b-417d-8b6d-6880c8ea68f3	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b7777777-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	auth.login.succeeded	User	b7777777-bbbb-4bbb-8bbb-bbbbbbbbbbbb	\N	{"activeTenantId": "aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa"}	85b139d3e2498a48bbcbf54ed3d0ac0fd2c3c04261155f9017e1498d5ca9a1ac	\N	2026-12-09 01:54:57.638615+00
3b84b1d8-e28a-4f93-9a1f-c08a22ae7618	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	auth.login.succeeded	User	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	\N	{"activeTenantId": "aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa"}	85b139d3e2498a48bbcbf54ed3d0ac0fd2c3c04261155f9017e1498d5ca9a1ac	\N	2026-12-09 01:54:59.137268+00
94ca841d-0ddf-4f9b-b524-5a97b18321f4	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	auth.login.succeeded	User	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	\N	{"activeTenantId": "aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa"}	85b139d3e2498a48bbcbf54ed3d0ac0fd2c3c04261155f9017e1498d5ca9a1ac	\N	2026-12-09 01:55:59.16362+00
4a7ae684-74ec-4a76-829a-b294ebaef42d	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	student.created	Student	69713b67-e7cc-4dda-930f-fa9b48e74bdf	\N	{"groupId": "f4444444-eeee-4eee-8eee-eeeeeeeeeeee", "fullName": "طالب تجريبي RAG", "studentCode": "كيط-B54F4Q-يوأحمدعبدالرحم"}	\N	\N	2026-12-09 01:57:28.18335+00
ec7bf6e8-b516-474b-a91d-5c3b12c0337d	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	payment.created	Payment	39427021-ee90-47bc-b1f6-6034e3d3669f	\N	{"amount": 200, "method": 1, "number": "PAY-2026-000001", "status": 2}	\N	\N	2026-12-09 01:57:59.546426+00
4b66a778-2646-4307-972a-5a57a5dff98e	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	finance.f6.collect	Payment	39427021-ee90-47bc-b1f6-6034e3d3669f	\N	{"id": "39427021-ee90-47bc-b1f6-6034e3d3669f", "signalId": null, "invoiceId": "a0000008-ffff-4fff-8fff-ffffffffffff", "monthLabel": "2026-12", "notificationId": null}	\N	\N	2026-12-09 01:57:59.63234+00
8b3d16fc-ba2f-43ef-858f-aa67eb41c087	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	\N	System	invoice.paid_amount.drift_corrected	Invoice	a0000002-ffff-4fff-8fff-ffffffffffff	{"status": "Paid", "paidAmount": 450.00}	{"source": "scheduled_repair", "status": "Issued", "paidAmount": 0.0}	\N	\N	2026-12-09 02:51:14.665184+00
be892728-2bdd-4c31-b409-c1646874b2d7	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	\N	System	invoice.paid_amount.drift_corrected	Invoice	a0000005-ffff-4fff-8fff-ffffffffffff	{"status": "Paid", "paidAmount": 600.00}	{"source": "scheduled_repair", "status": "Issued", "paidAmount": 0.0}	\N	\N	2026-12-09 02:51:14.743497+00
dc23e6de-8e09-4c97-8d4b-9d2f70985b27	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	auth.login.succeeded	User	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	\N	{"activeTenantId": "aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa"}	85b139d3e2498a48bbcbf54ed3d0ac0fd2c3c04261155f9017e1498d5ca9a1ac	\N	2026-12-09 03:21:21.166258+00
5af79b21-c05c-4fe5-927d-456a54d730bd	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	student.created	Student	4a656774-425d-48eb-bc2d-211e0c0a9053	\N	{"groupId": "f4444444-eeee-4eee-8eee-eeeeeeeeeeee", "fullName": "مسعد", "studentCode": "ST-YZ5P65-YA"}	\N	\N	2026-12-09 03:23:49.476228+00
15bff1ca-c1e6-41c9-a7c8-2350080513dc	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	payment.created	Payment	fe1bd0a4-8fd4-4d8c-9dd2-39f9348f8910	\N	{"amount": 200, "method": 1, "number": "PAY-2026-000002", "status": 2}	\N	\N	2026-12-09 03:32:16.986992+00
025885cc-ed0b-48da-a1ca-2871dea6c9c2	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	finance.f6.collect	Payment	fe1bd0a4-8fd4-4d8c-9dd2-39f9348f8910	\N	{"id": "fe1bd0a4-8fd4-4d8c-9dd2-39f9348f8910", "signalId": null, "invoiceId": "a0000006-ffff-4fff-8fff-ffffffffffff", "monthLabel": "2026-12", "notificationId": null}	\N	\N	2026-12-09 03:32:17.058726+00
0195579d-c06f-4053-9378-d882981e0342	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	payment.created	Payment	974a389c-6e1e-4f3c-9f39-99cdc50577c8	\N	{"amount": 200, "method": 1, "number": "PAY-2026-000003", "status": 2}	\N	\N	2026-12-09 03:32:21.544021+00
ed77bd46-ba5d-42d5-9eb8-aa9654b1204c	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	finance.f6.collect	Payment	974a389c-6e1e-4f3c-9f39-99cdc50577c8	\N	{"id": "974a389c-6e1e-4f3c-9f39-99cdc50577c8", "signalId": null, "invoiceId": "a0000006-ffff-4fff-8fff-ffffffffffff", "monthLabel": "2026-12", "notificationId": null}	\N	\N	2026-12-09 03:32:21.561995+00
3dc9ea45-646d-4176-a1dd-ffda8cfe061a	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	invoice.issued	Invoice	b7f7a6c7-7666-43e9-a121-dc8a1d367d18	\N	{"number": "INV-2026-000001", "studentId": "69713b67-e7cc-4dda-930f-fa9b48e74bdf", "totalAmount": 194}	\N	\N	2026-12-09 03:35:40.9256+00
6040ce35-e744-4654-a144-d32c3fe5a7fa	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	payment.created	Payment	f36810f1-eaa4-4e6a-862a-96782ec1aa45	\N	{"amount": 194, "method": 1, "number": "PAY-2026-000004", "status": 2}	\N	\N	2026-12-09 03:35:40.952064+00
2e0f661a-bbbf-4315-97f4-33a630b6a839	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	finance.f6.collect	Payment	f36810f1-eaa4-4e6a-862a-96782ec1aa45	\N	{"id": "f36810f1-eaa4-4e6a-862a-96782ec1aa45", "signalId": null, "invoiceId": "b7f7a6c7-7666-43e9-a121-dc8a1d367d18", "monthLabel": "2026-12", "notificationId": null}	\N	\N	2026-12-09 03:35:40.959757+00
2e9fb74a-f667-4490-b86f-edb7a6469edd	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	payment.created	Payment	ea354cb4-a1aa-479b-af68-3f4e14848393	\N	{"amount": 400, "method": 1, "number": "PAY-2026-000005", "status": 2}	\N	\N	2026-12-09 03:39:17.876482+00
2c9fdc4e-9493-4d36-951f-e60602527b52	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	finance.f6.collect	Payment	ea354cb4-a1aa-479b-af68-3f4e14848393	\N	{"id": "ea354cb4-a1aa-479b-af68-3f4e14848393", "signalId": null, "invoiceId": "a0000008-ffff-4fff-8fff-ffffffffffff", "monthLabel": "2026-12", "notificationId": null}	\N	\N	2026-12-09 03:39:18.054926+00
4fd6d634-6099-4c89-bae1-583b6a904d8a	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	invoice.issued	Invoice	7a3b967e-507d-4de1-bc5f-24c07b8e5305	\N	{"number": "INV-2026-000002", "studentId": "10000008-dddd-4ddd-8ddd-dddddddddddd", "totalAmount": 200}	\N	\N	2026-12-09 03:39:54.249991+00
3e07ae74-c779-4192-85f1-ae7f7e9a75a1	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	payment.created	Payment	57d34a68-4a91-4706-ac01-0fb60645f163	\N	{"amount": 200, "method": 1, "number": "PAY-2026-000006", "status": 2}	\N	\N	2026-12-09 03:39:54.27468+00
13352d97-5235-4d51-bd03-54964139e557	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	finance.f6.collect	Payment	57d34a68-4a91-4706-ac01-0fb60645f163	\N	{"id": "57d34a68-4a91-4706-ac01-0fb60645f163", "signalId": null, "invoiceId": "7a3b967e-507d-4de1-bc5f-24c07b8e5305", "monthLabel": "2026-12", "notificationId": null}	\N	\N	2026-12-09 03:39:54.285351+00
62ea229e-6a68-4aae-8b84-e48535482c8e	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	payment.created	Payment	d73176b8-1b2e-400f-8d2c-99cc3a432378	\N	{"amount": 600, "method": 1, "number": "PAY-2026-000007", "status": 2}	\N	\N	2026-12-09 03:39:56.837156+00
5443a644-ed78-4010-984a-ca125791fe1c	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	finance.f6.collect	Payment	d73176b8-1b2e-400f-8d2c-99cc3a432378	\N	{"id": "d73176b8-1b2e-400f-8d2c-99cc3a432378", "signalId": null, "invoiceId": "a0000003-ffff-4fff-8fff-ffffffffffff", "monthLabel": "2026-12", "notificationId": null}	\N	\N	2026-12-09 03:39:56.85512+00
4943c5f6-ddf0-42f2-bbad-93f898bf3e4e	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	payment.created	Payment	7e277a47-f176-4c82-9ff2-97e0edb2cdf8	\N	{"amount": 500, "method": 1, "number": "PAY-2026-000008", "status": 2}	\N	\N	2026-12-09 03:40:23.742217+00
00aec1d4-e458-4eb5-8a33-9cd40cf13402	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	finance.f6.collect	Payment	7e277a47-f176-4c82-9ff2-97e0edb2cdf8	\N	{"id": "7e277a47-f176-4c82-9ff2-97e0edb2cdf8", "signalId": null, "invoiceId": "a0000005-ffff-4fff-8fff-ffffffffffff", "monthLabel": "2026-12", "notificationId": null}	\N	\N	2026-12-09 03:40:23.758925+00
bdd431ca-2b43-444b-91c5-7edce1bbcf04	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	auth.login.succeeded	User	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	\N	{"activeTenantId": "aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa"}	85b139d3e2498a48bbcbf54ed3d0ac0fd2c3c04261155f9017e1498d5ca9a1ac	\N	2026-12-09 18:39:42.660782+00
21a151bc-7581-4d48-bab1-7d61c4bc1919	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	auth.login.succeeded	User	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	\N	{"activeTenantId": "aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa"}	85b139d3e2498a48bbcbf54ed3d0ac0fd2c3c04261155f9017e1498d5ca9a1ac	\N	2026-12-09 18:39:59.377802+00
3be63f66-d31b-4b30-9560-e236ab16cee7	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	auth.login.succeeded	User	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	\N	{"activeTenantId": "aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa"}	85b139d3e2498a48bbcbf54ed3d0ac0fd2c3c04261155f9017e1498d5ca9a1ac	\N	2026-12-09 18:52:29.795082+00
6c4b2241-43c3-4ad5-9133-4bec2a147d1b	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	file.upload_ticket.created	FileObject	4957411f-6b35-4f18-931f-1ea3ffef41a3	\N	{"fileName": "penis_anatomy_english.pdf", "sizeBytes": 96060, "contentType": "application/pdf"}	\N	\N	2026-12-09 19:05:52.090146+00
f3106807-c280-4feb-91ac-54c4863ffff4	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	file.upload_ticket.created	FileObject	15a18606-3837-48fc-ac45-e463bbac428b	\N	{"fileName": "penis_anatomy_english.pdf", "sizeBytes": 96060, "contentType": "application/pdf"}	\N	\N	2026-12-09 19:05:57.6786+00
0b3f92f5-32bc-4080-877d-a94c9c61c039	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	file.upload_ticket.created	FileObject	f9911b0e-13fa-4123-9b49-c8130627e460	\N	{"fileName": "penis_anatomy_english.pdf", "sizeBytes": 96060, "contentType": "application/pdf"}	\N	\N	2026-12-09 19:06:01.608312+00
aa0b12f5-e1c6-4d6a-9748-8bebf1efd8fe	55c274e5-d97e-45f4-8e02-7e7f10f2b583	d0de21f8-03cb-4140-9d9f-7a5b9959d9e0	User	auth.welcome.signup	Tenant	55c274e5-d97e-45f4-8e02-7e7f10f2b583	\N	{"name": "kjgkj", "slug": "kjgkj-d6034e7d", "type": 2}	85b139d3e2498a48bbcbf54ed3d0ac0fd2c3c04261155f9017e1498d5ca9a1ac	\N	2026-12-12 01:09:37.912579+00
5118ee14-adb9-4b7d-8b78-eb3cbf545b73	55c274e5-d97e-45f4-8e02-7e7f10f2b583	d0de21f8-03cb-4140-9d9f-7a5b9959d9e0	User	auth.login.succeeded	User	d0de21f8-03cb-4140-9d9f-7a5b9959d9e0	\N	{"activeTenantId": "55c274e5-d97e-45f4-8e02-7e7f10f2b583"}	85b139d3e2498a48bbcbf54ed3d0ac0fd2c3c04261155f9017e1498d5ca9a1ac	\N	2026-12-12 01:09:38.158569+00
b2fd9235-5486-48ea-84e6-7a5e80dd4a5f	55c274e5-d97e-45f4-8e02-7e7f10f2b583	d0de21f8-03cb-4140-9d9f-7a5b9959d9e0	User	group.created	Group	e2db68bf-ca25-4585-9573-4e76e0a00881	\N	{"name": "aaa", "monthlyFee": 200}	\N	\N	2026-12-12 01:09:55.378445+00
196210b2-22b8-4a02-8361-db5ebd63bb96	55c274e5-d97e-45f4-8e02-7e7f10f2b583	d0de21f8-03cb-4140-9d9f-7a5b9959d9e0	User	ai.exam.queued	AiJob	b28300af-58d7-4f8e-a185-2daa5e778db2	\N	{"topic": "penis_anatomy_english.pdf", "subject": "qqq", "questionCount": 4}	\N	\N	2026-12-12 01:10:20.744013+00
c479539b-cb34-4359-80c9-8e4d7e2b2a9b	55c274e5-d97e-45f4-8e02-7e7f10f2b583	\N	System	ai.exam.generated	AiJob	b28300af-58d7-4f8e-a185-2daa5e778db2	\N	{"model": "qwen3-vl:2b-instruct-q4_K_M", "costUsd": 0, "promptTokens": 0, "completionTokens": 0}	\N	\N	2026-12-12 01:10:30.107745+00
797aa060-01d3-4886-b201-d07c2b0617d0	55c274e5-d97e-45f4-8e02-7e7f10f2b583	d0de21f8-03cb-4140-9d9f-7a5b9959d9e0	User	ai.exam.queued	AiJob	be00c89c-801b-410d-b6f7-9432cf407e35	\N	{"topic": "انت خول ؟؟", "subject": "عام", "questionCount": 3}	\N	\N	2026-12-12 01:11:36.187505+00
114b500a-b267-4d7d-8111-685c4a7238bc	55c274e5-d97e-45f4-8e02-7e7f10f2b583	\N	System	ai.exam.generated	AiJob	be00c89c-801b-410d-b6f7-9432cf407e35	\N	{"model": "qwen3-vl:2b-instruct-q4_K_M", "costUsd": 0, "promptTokens": 0, "completionTokens": 0}	\N	\N	2026-12-12 01:11:43.971316+00
8799304e-99b4-4bb8-a1cb-a072b2355f2b	bfd36453-928d-4bf4-bc2f-7e070ed8d320	d526387b-82b0-4d18-89ba-cf8043da9aba	User	auth.welcome.signup	Tenant	bfd36453-928d-4bf4-bc2f-7e070ed8d320	\N	{"name": "عجوه", "slug": "workspace-e3ee3778", "type": 2}	87f7b3e0817e7db1c647cd6cb19a587052eb230c27cf9af5ec0c72da9226e7d3	\N	2026-12-14 22:02:48.087743+00
96ef2686-7a8a-4342-a309-267bc50b8782	bfd36453-928d-4bf4-bc2f-7e070ed8d320	d526387b-82b0-4d18-89ba-cf8043da9aba	User	auth.login.succeeded	User	d526387b-82b0-4d18-89ba-cf8043da9aba	\N	{"activeTenantId": "bfd36453-928d-4bf4-bc2f-7e070ed8d320"}	87f7b3e0817e7db1c647cd6cb19a587052eb230c27cf9af5ec0c72da9226e7d3	\N	2026-12-14 22:02:48.235849+00
553cfcb9-db46-4340-a71e-f48002a6b205	bfd36453-928d-4bf4-bc2f-7e070ed8d320	d526387b-82b0-4d18-89ba-cf8043da9aba	User	group.created	Group	7c2b1816-0a34-46c2-8a29-eb8591f7c67d	\N	{"name": "حد -1", "monthlyFee": 200}	\N	\N	2026-12-14 22:03:23.456072+00
01b2c1e5-70f5-4860-bb4b-920f59357857	bfd36453-928d-4bf4-bc2f-7e070ed8d320	d526387b-82b0-4d18-89ba-cf8043da9aba	User	group.created	Group	189d3bcc-c087-41f3-a1da-a8e51a6b628e	\N	{"name": "اتنين", "monthlyFee": 200}	\N	\N	2026-12-14 22:03:35.219199+00
35735413-63bb-4e50-97c1-b974dd02c8a2	bfd36453-928d-4bf4-bc2f-7e070ed8d320	d526387b-82b0-4d18-89ba-cf8043da9aba	User	student.created	Student	9960d8d2-c310-49da-a87f-9bfe0c5e55ee	\N	{"groupId": "189d3bcc-c087-41f3-a1da-a8e51a6b628e", "fullName": "خالد", "studentCode": "ST-NHL5DN-YE"}	\N	\N	2026-12-14 22:03:57.196934+00
464c3e38-a647-4e04-8513-ca89e03e4e39	bfd36453-928d-4bf4-bc2f-7e070ed8d320	d526387b-82b0-4d18-89ba-cf8043da9aba	User	student.created	Student	6710e39a-66f1-4a4f-b66a-0fc624cf3a5e	\N	{"groupId": "189d3bcc-c087-41f3-a1da-a8e51a6b628e", "fullName": "عادل", "studentCode": "ST-GQL4GG-YE"}	\N	\N	2026-12-14 22:04:05.22545+00
835a273c-1359-40ee-a48c-d62c10524f51	bfd36453-928d-4bf4-bc2f-7e070ed8d320	d526387b-82b0-4d18-89ba-cf8043da9aba	User	file.upload_ticket.created	FileObject	a4be0965-aa5c-4529-897f-5ea01752dd2f	\N	{"fileName": "penis_anatomy_english.pdf", "sizeBytes": 96060, "contentType": "application/pdf"}	\N	\N	2026-12-14 22:04:43.293215+00
e6f82dd6-1f36-47db-85d4-f9b7ff1c0e38	bfd36453-928d-4bf4-bc2f-7e070ed8d320	d526387b-82b0-4d18-89ba-cf8043da9aba	User	file.uploaded	FileObject	a4be0965-aa5c-4529-897f-5ea01752dd2f	\N	{"checksum": "\\"9ac9de40f0fcfd32b68b0ad2c6e6b752\\"", "sizeBytes": 96060}	\N	\N	2026-12-14 22:04:43.489696+00
4aeb5657-e066-420f-8315-f0269b954893	bfd36453-928d-4bf4-bc2f-7e070ed8d320	d526387b-82b0-4d18-89ba-cf8043da9aba	User	invoice.issued	Invoice	ae960fee-8cf4-484d-9faa-b32233b2c11b	\N	{"number": "INV-2026-000001", "studentId": "9960d8d2-c310-49da-a87f-9bfe0c5e55ee", "totalAmount": 200}	\N	\N	2026-12-14 22:04:55.049685+00
1ff1eb50-c451-44e1-8f8f-5ada959b4b44	bfd36453-928d-4bf4-bc2f-7e070ed8d320	d526387b-82b0-4d18-89ba-cf8043da9aba	User	payment.created	Payment	f94aba3f-5288-4e01-8810-051908606904	\N	{"amount": 200, "method": 1, "number": "PAY-2026-000001", "status": 2}	\N	\N	2026-12-14 22:04:55.171431+00
9bc24c1f-8ea3-4724-83c1-36f1ccf972a7	bfd36453-928d-4bf4-bc2f-7e070ed8d320	d526387b-82b0-4d18-89ba-cf8043da9aba	User	finance.f6.collect	Payment	f94aba3f-5288-4e01-8810-051908606904	\N	{"id": "f94aba3f-5288-4e01-8810-051908606904", "signalId": null, "invoiceId": "ae960fee-8cf4-484d-9faa-b32233b2c11b", "monthLabel": "2026-12", "notificationId": null}	\N	\N	2026-12-14 22:04:55.220504+00
cfbb26c6-546e-472b-b7a9-87b90dd4a4ae	bfd36453-928d-4bf4-bc2f-7e070ed8d320	d526387b-82b0-4d18-89ba-cf8043da9aba	User	ai.exam.queued	AiJob	43b2979b-6acb-4a0e-9c7e-f75ac0978314	\N	{"topic": "امتحان ", "subject": "عام", "questionCount": 4}	\N	\N	2026-12-14 22:05:57.612077+00
42df4ab1-c58e-47e2-ac97-2247b3158126	\N	bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	auth.login.failed	User	bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb	\N	{"email": "owner@educore.local", "reason": "invalid_credentials"}	85b139d3e2498a48bbcbf54ed3d0ac0fd2c3c04261155f9017e1498d5ca9a1ac	\N	2026-12-14 22:31:33.734021+00
a029dc00-295e-4b7f-9c6b-5b32d12da2a8	\N	bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	auth.login.failed	User	bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb	\N	{"email": "owner@educore.local", "reason": "invalid_credentials"}	85b139d3e2498a48bbcbf54ed3d0ac0fd2c3c04261155f9017e1498d5ca9a1ac	\N	2026-12-14 22:31:33.979744+00
f4a03b16-ccd0-4408-9950-31cfdbc40076	\N	bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	auth.login.failed	User	bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb	\N	{"email": "owner@educore.local", "reason": "invalid_credentials"}	85b139d3e2498a48bbcbf54ed3d0ac0fd2c3c04261155f9017e1498d5ca9a1ac	\N	2026-12-14 22:31:34.115857+00
333f928d-171d-4960-a2e4-eb2315005a08	\N	bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	auth.login.failed	User	bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb	\N	{"email": "owner@educore.local", "reason": "invalid_credentials"}	85b139d3e2498a48bbcbf54ed3d0ac0fd2c3c04261155f9017e1498d5ca9a1ac	\N	2026-12-14 22:31:34.192224+00
7def0955-f4d0-4315-a250-a4830a2773dd	\N	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	auth.login.failed	User	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	\N	{"email": "teacher@educore.local", "reason": "invalid_credentials"}	85b139d3e2498a48bbcbf54ed3d0ac0fd2c3c04261155f9017e1498d5ca9a1ac	\N	2026-12-14 22:31:34.25781+00
636e311a-38c9-4c95-b19b-4e0abae98735	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	auth.login.succeeded	User	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	\N	{"activeTenantId": "aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa"}	85b139d3e2498a48bbcbf54ed3d0ac0fd2c3c04261155f9017e1498d5ca9a1ac	\N	2026-12-14 22:31:34.418864+00
e9279dc9-899d-4efa-88c7-e6e5a1eece92	\N	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	auth.login.failed	User	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	\N	{"email": "teacher@educore.local", "reason": "invalid_credentials"}	85b139d3e2498a48bbcbf54ed3d0ac0fd2c3c04261155f9017e1498d5ca9a1ac	\N	2026-12-14 22:31:42.530374+00
915a57ad-940c-423c-a09d-f7d73921ed4c	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	auth.login.succeeded	User	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	\N	{"activeTenantId": "aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa"}	85b139d3e2498a48bbcbf54ed3d0ac0fd2c3c04261155f9017e1498d5ca9a1ac	\N	2026-12-14 22:31:48.829564+00
99b8f344-8fcb-4793-95f2-ecac3cdc5059	bfd36453-928d-4bf4-bc2f-7e070ed8d320	d526387b-82b0-4d18-89ba-cf8043da9aba	User	ai.exam.queued	AiJob	2349c817-69a2-4537-b64d-86492bde5c9e	\N	{"topic": "عجوه", "subject": "عام", "questionCount": 8}	\N	\N	2026-12-14 22:38:30.170078+00
41f0c8a3-5827-4127-b582-9f228563b68b	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	auth.login.succeeded	User	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	\N	{"activeTenantId": "aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa"}	85b139d3e2498a48bbcbf54ed3d0ac0fd2c3c04261155f9017e1498d5ca9a1ac	\N	2026-12-14 22:40:06.671483+00
5c9b6d08-b6ea-486a-9261-37dd292333b7	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	auth.login.succeeded	User	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	\N	{"activeTenantId": "aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa"}	85b139d3e2498a48bbcbf54ed3d0ac0fd2c3c04261155f9017e1498d5ca9a1ac	\N	2026-12-14 22:40:24.211451+00
919c3857-3cf5-4301-b95a-e3ed348fb14a	bfd36453-928d-4bf4-bc2f-7e070ed8d320	d526387b-82b0-4d18-89ba-cf8043da9aba	User	ai.exam.queued	AiJob	bdda7274-486e-4ea6-892e-778fcc2fc68b	\N	{"topic": "نن", "subject": "عام", "questionCount": 8}	\N	\N	2026-12-14 22:41:58.527148+00
9d3df504-ee97-4552-8688-3b32ef814557	bfd36453-928d-4bf4-bc2f-7e070ed8d320	d526387b-82b0-4d18-89ba-cf8043da9aba	User	invoice.issued	Invoice	3bc425e5-3187-4875-bd96-ce837bf95164	\N	{"number": "INV-2026-000002", "studentId": "6710e39a-66f1-4a4f-b66a-0fc624cf3a5e", "totalAmount": 200}	\N	\N	2026-12-14 22:42:35.45394+00
c12bf42c-b8cf-4988-a504-f3c76573d278	bfd36453-928d-4bf4-bc2f-7e070ed8d320	d526387b-82b0-4d18-89ba-cf8043da9aba	User	payment.created	Payment	5afcdf2d-9b1b-4362-9e95-23a151a7c9cd	\N	{"amount": 200, "method": 1, "number": "PAY-2026-000002", "status": 2}	\N	\N	2026-12-14 22:42:35.557776+00
1832ca58-9581-49aa-8e68-74bd7de1c1d8	bfd36453-928d-4bf4-bc2f-7e070ed8d320	d526387b-82b0-4d18-89ba-cf8043da9aba	User	finance.f6.collect	Payment	5afcdf2d-9b1b-4362-9e95-23a151a7c9cd	\N	{"id": "5afcdf2d-9b1b-4362-9e95-23a151a7c9cd", "signalId": null, "invoiceId": "3bc425e5-3187-4875-bd96-ce837bf95164", "monthLabel": "2026-12", "notificationId": null}	\N	\N	2026-12-14 22:42:35.590345+00
52c9f7fc-6e01-4881-9986-e17cca39bdb8	bfd36453-928d-4bf4-bc2f-7e070ed8d320	d526387b-82b0-4d18-89ba-cf8043da9aba	User	student.invite.reissued	Student	9960d8d2-c310-49da-a87f-9bfe0c5e55ee	\N	{"studentCode": "ST-NHL5DN-YE"}	\N	\N	2026-12-14 22:46:13.23888+00
efa882ef-00dd-4755-b776-6900b9d9d7f7	bfd36453-928d-4bf4-bc2f-7e070ed8d320	d526387b-82b0-4d18-89ba-cf8043da9aba	User	invoice.issued	Invoice	7cdf5dea-ff61-4fd5-b6c7-07f262522469	\N	{"number": "INV-2026-000003", "studentId": "6710e39a-66f1-4a4f-b66a-0fc624cf3a5e", "totalAmount": 200}	\N	\N	2026-12-14 22:54:03.042597+00
ccb33059-f2ea-42be-aa46-5f90eba48045	bfd36453-928d-4bf4-bc2f-7e070ed8d320	d526387b-82b0-4d18-89ba-cf8043da9aba	User	payment.created	Payment	682506ed-b609-41e4-836a-d742cfc5154d	\N	{"amount": 200, "method": 1, "number": "PAY-2026-000003", "status": 2}	\N	\N	2026-12-14 22:54:03.073224+00
846ddd94-1f1a-4a7c-87e7-5d1a29e2a852	bfd36453-928d-4bf4-bc2f-7e070ed8d320	d526387b-82b0-4d18-89ba-cf8043da9aba	User	finance.f6.collect	Payment	682506ed-b609-41e4-836a-d742cfc5154d	\N	{"id": "682506ed-b609-41e4-836a-d742cfc5154d", "signalId": null, "invoiceId": "7cdf5dea-ff61-4fd5-b6c7-07f262522469", "monthLabel": "2026-12", "notificationId": null}	\N	\N	2026-12-14 22:54:03.082956+00
a03c82ed-6af3-49ca-b046-3edd8c4b1698	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	auth.login.succeeded	User	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	\N	{"activeTenantId": "aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa"}	85b139d3e2498a48bbcbf54ed3d0ac0fd2c3c04261155f9017e1498d5ca9a1ac	\N	2026-12-14 23:18:20.865803+00
0076229a-a25c-4efa-8ef4-4160438b6668	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	ai.exam.drafted	AiJob	90b363bc-0ac2-4f3f-a23a-842eec0eb1ed	\N	{"topic": "عملية البناء الضوئي في النباتات الخضراء", "subject": "أحياء", "effectiveCount": 5, "groundedInNotes": false}	\N	\N	2026-12-14 23:18:35.232422+00
d166e33f-f873-4294-b681-d211e7e7d036	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	auth.login.succeeded	User	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	\N	{"activeTenantId": "aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa"}	87f7b3e0817e7db1c647cd6cb19a587052eb230c27cf9af5ec0c72da9226e7d3	\N	2026-12-14 23:19:25.511372+00
0f502fab-1d25-49b1-9f2e-b5e148563237	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	file.upload_ticket.created	FileObject	f83f702f-ae73-4399-baae-e256f62f0ad3	\N	{"fileName": "penis_anatomy_english.pdf", "sizeBytes": 96060, "contentType": "application/pdf"}	\N	\N	2026-12-14 23:39:47.053682+00
9bcd5f8b-5d11-4ef3-8ae2-6db7ad0120bd	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	file.uploaded	FileObject	f83f702f-ae73-4399-baae-e256f62f0ad3	\N	{"checksum": "\\"9ac9de40f0fcfd32b68b0ad2c6e6b752\\"", "sizeBytes": 96060}	\N	\N	2026-12-14 23:39:47.185505+00
01da505f-c2b9-4aa6-bc0f-8c9fc3bbd7d1	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	file.upload_ticket.created	FileObject	b0d0edd2-eb25-43b8-ac30-97263dc56e5e	\N	{"fileName": "EduCore_AI_ML_Test_Document.pdf", "sizeBytes": 31800, "contentType": "application/pdf"}	\N	\N	2026-12-14 23:39:47.253252+00
c601d356-3c8e-4d2f-bf40-7882392b89ce	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	file.uploaded	FileObject	b0d0edd2-eb25-43b8-ac30-97263dc56e5e	\N	{"checksum": "\\"f0ac84ab8cafc93056719ee66a1d1e2b\\"", "sizeBytes": 31800}	\N	\N	2026-12-14 23:39:47.296659+00
33354244-bf87-47b2-b3ef-35bc4c88dc1e	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	invoice.issued	Invoice	8638802f-2e08-4fa5-bf21-b99ed13f52f2	\N	{"number": "INV-2026-000003", "studentId": "10000008-dddd-4ddd-8ddd-dddddddddddd", "totalAmount": 600}	\N	\N	2026-12-14 23:39:58.028289+00
30f6089d-78bd-4c0d-b15f-a383e903d865	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	payment.created	Payment	f85c782c-0d39-4f58-98ac-99d9c5149ef0	\N	{"amount": 600, "method": 1, "number": "PAY-2026-000009", "status": 2}	\N	\N	2026-12-14 23:39:58.147675+00
8cd2c3fe-82b8-4a5e-a33b-b17c78b0d038	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	finance.f6.collect	Payment	f85c782c-0d39-4f58-98ac-99d9c5149ef0	\N	{"id": "f85c782c-0d39-4f58-98ac-99d9c5149ef0", "signalId": null, "invoiceId": "8638802f-2e08-4fa5-bf21-b99ed13f52f2", "monthLabel": "2026-12", "notificationId": null}	\N	\N	2026-12-14 23:39:58.187619+00
17185d6d-b929-4b0f-951f-380109845c13	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	invoice.issued	Invoice	d3819689-d489-4cc7-9eea-1314c9ed3535	\N	{"number": "INV-2026-000004", "studentId": "10000008-dddd-4ddd-8ddd-dddddddddddd", "totalAmount": 600}	\N	\N	2026-12-14 23:40:28.451695+00
bf607560-1896-48f1-b0ef-fc12a1403274	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	payment.created	Payment	24025af0-b73c-4377-a73a-46c05524355f	\N	{"amount": 600, "method": 1, "number": "PAY-2026-000010", "status": 2}	\N	\N	2026-12-14 23:40:28.476557+00
b9e58c7c-7daf-4353-beae-db745b0b80c1	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	finance.f6.collect	Payment	24025af0-b73c-4377-a73a-46c05524355f	\N	{"id": "24025af0-b73c-4377-a73a-46c05524355f", "signalId": null, "invoiceId": "d3819689-d489-4cc7-9eea-1314c9ed3535", "monthLabel": "2026-12", "notificationId": null}	\N	\N	2026-12-14 23:40:28.48383+00
88677641-b1bf-455b-937f-7482c1218162	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	invoice.issued	Invoice	f8f4a4b5-2618-49c7-ad3d-e530b31d3911	\N	{"number": "INV-2026-000005", "studentId": "4a656774-425d-48eb-bc2d-211e0c0a9053", "totalAmount": 1}	\N	\N	2026-12-14 23:40:40.398883+00
dcd7536b-6b85-415d-82e8-095232612a2e	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	payment.created	Payment	42f537ea-1fd8-4a95-8135-e2a9bb36cbcb	\N	{"amount": 1, "method": 1, "number": "PAY-2026-000011", "status": 2}	\N	\N	2026-12-14 23:40:40.419695+00
5b60cd7c-16f7-44e2-a930-fedf12d614d6	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	finance.f6.collect	Payment	42f537ea-1fd8-4a95-8135-e2a9bb36cbcb	\N	{"id": "42f537ea-1fd8-4a95-8135-e2a9bb36cbcb", "signalId": null, "invoiceId": "f8f4a4b5-2618-49c7-ad3d-e530b31d3911", "monthLabel": "2026-12", "notificationId": null}	\N	\N	2026-12-14 23:40:40.427465+00
cdce387c-464f-4ba6-9653-236d3d064387	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	file.upload_ticket.created	FileObject	5386f527-5ff1-4340-8db2-d9c8aab8abf9	\N	{"fileName": "penis_anatomy_english.pdf", "sizeBytes": 96060, "contentType": "application/pdf"}	\N	\N	2026-12-14 23:42:01.658235+00
f5e63773-8d33-4a16-b1fc-675993c7af96	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	file.uploaded	FileObject	5386f527-5ff1-4340-8db2-d9c8aab8abf9	\N	{"checksum": "\\"9ac9de40f0fcfd32b68b0ad2c6e6b752\\"", "sizeBytes": 96060}	\N	\N	2026-12-14 23:42:01.710921+00
ab4f2f65-ea66-4eb7-bc7f-897b4558f9ab	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	ai.exam.drafted	AiJob	de9fda21-3bcd-4c04-be4e-64c2b6d5e381	\N	{"topic": "عام", "subject": "كيمياء", "effectiveCount": 8, "groundedInNotes": false}	\N	\N	2026-12-14 23:42:23.950538+00
e16372eb-1ca0-4f2f-aad3-d9185ed2dd65	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	student.updated	Student	4a656774-425d-48eb-bc2d-211e0c0a9053	\N	{"status": 1, "fullName": "مسعد"}	\N	\N	2026-12-14 23:45:41.593164+00
594cc2b1-c1a0-4178-9db0-ca15cfba1368	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	payment.created	Payment	4e385752-1f4d-4df4-b604-78db29c36f5f	\N	{"amount": 450, "method": 1, "number": "PAY-2026-000012", "status": 2}	\N	\N	2026-12-14 23:45:53.507361+00
a0c0c2aa-7597-4db3-b6f6-22898f88a1a2	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	finance.f6.collect	Payment	4e385752-1f4d-4df4-b604-78db29c36f5f	\N	{"id": "4e385752-1f4d-4df4-b604-78db29c36f5f", "signalId": null, "invoiceId": "a0000002-ffff-4fff-8fff-ffffffffffff", "monthLabel": "2026-12", "notificationId": null}	\N	\N	2026-12-14 23:45:53.5258+00
cfc7c54e-0c01-4ee2-820c-0c42b3a29b9a	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	auth.act_as	User	b2222222-bbbb-4bbb-8bbb-bbbbbbbbbbbb	\N	{"email": "arabic@educore.local", "realUserId": "b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb", "actingAsUserId": "b2222222-bbbb-4bbb-8bbb-bbbbbbbbbbbb"}	\N	\N	2026-12-15 00:08:00.538929+00
b3b891c7-db29-4f70-a6fd-fbe58b7c6448	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	auth.act_as	User	b2222222-bbbb-4bbb-8bbb-bbbbbbbbbbbb	\N	{"email": "arabic@educore.local", "realUserId": "b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb", "actingAsUserId": "b2222222-bbbb-4bbb-8bbb-bbbbbbbbbbbb"}	\N	\N	2026-12-15 00:08:01.120451+00
c8b44e1f-b05b-4eca-86d4-cee56c951f2f	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	auth.act_as	User	b2222222-bbbb-4bbb-8bbb-bbbbbbbbbbbb	\N	{"email": "arabic@educore.local", "realUserId": "b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb", "actingAsUserId": "b2222222-bbbb-4bbb-8bbb-bbbbbbbbbbbb"}	\N	\N	2026-12-15 00:08:01.119701+00
484ee029-30e3-4be5-aa2e-4fc84a43e813	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	auth.act_as	User	b2222222-bbbb-4bbb-8bbb-bbbbbbbbbbbb	\N	{"email": "arabic@educore.local", "realUserId": "b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb", "actingAsUserId": "b2222222-bbbb-4bbb-8bbb-bbbbbbbbbbbb"}	\N	\N	2026-12-15 00:08:01.119656+00
9bb57a66-c729-428d-ad71-0fdf2a63bd48	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	auth.act_as	User	b2222222-bbbb-4bbb-8bbb-bbbbbbbbbbbb	\N	{"email": "arabic@educore.local", "realUserId": "b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb", "actingAsUserId": "b2222222-bbbb-4bbb-8bbb-bbbbbbbbbbbb"}	\N	\N	2026-12-15 00:08:01.122112+00
88cfe567-53b4-4edb-a22b-0365854dfb27	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	auth.act_as	User	b2222222-bbbb-4bbb-8bbb-bbbbbbbbbbbb	\N	{"email": "arabic@educore.local", "realUserId": "b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb", "actingAsUserId": "b2222222-bbbb-4bbb-8bbb-bbbbbbbbbbbb"}	\N	\N	2026-12-15 00:08:01.120805+00
16cd06cd-e6a4-4f07-9d32-2fc811bb88c2	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	auth.act_as	User	b2222222-bbbb-4bbb-8bbb-bbbbbbbbbbbb	\N	{"email": "arabic@educore.local", "realUserId": "b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb", "actingAsUserId": "b2222222-bbbb-4bbb-8bbb-bbbbbbbbbbbb"}	\N	\N	2026-12-15 00:08:01.1226+00
156d8d6f-8d4a-48de-acc5-1ac5a3bdd881	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	auth.act_as	User	b2222222-bbbb-4bbb-8bbb-bbbbbbbbbbbb	\N	{"email": "arabic@educore.local", "realUserId": "b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb", "actingAsUserId": "b2222222-bbbb-4bbb-8bbb-bbbbbbbbbbbb"}	\N	\N	2026-12-15 00:12:10.881851+00
25175f11-c726-468e-8860-2e9cd2ebbcde	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	auth.act_as	User	b2222222-bbbb-4bbb-8bbb-bbbbbbbbbbbb	\N	{"email": "arabic@educore.local", "realUserId": "b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb", "actingAsUserId": "b2222222-bbbb-4bbb-8bbb-bbbbbbbbbbbb"}	\N	\N	2026-12-15 00:12:10.917662+00
ca2532cd-97de-4d27-abb2-951fa6e8ebfd	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	auth.act_as	User	b2222222-bbbb-4bbb-8bbb-bbbbbbbbbbbb	\N	{"email": "arabic@educore.local", "realUserId": "b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb", "actingAsUserId": "b2222222-bbbb-4bbb-8bbb-bbbbbbbbbbbb"}	\N	\N	2026-12-15 00:12:10.927428+00
2aaae128-d2b1-448d-a0c2-e1c4d8eb9f77	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	auth.act_as	User	b2222222-bbbb-4bbb-8bbb-bbbbbbbbbbbb	\N	{"email": "arabic@educore.local", "realUserId": "b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb", "actingAsUserId": "b2222222-bbbb-4bbb-8bbb-bbbbbbbbbbbb"}	\N	\N	2026-12-15 00:12:10.928706+00
81345063-d4dd-4e47-9ef2-f4760f775830	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	auth.act_as	User	b2222222-bbbb-4bbb-8bbb-bbbbbbbbbbbb	\N	{"email": "arabic@educore.local", "realUserId": "b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb", "actingAsUserId": "b2222222-bbbb-4bbb-8bbb-bbbbbbbbbbbb"}	\N	\N	2026-12-15 00:12:10.950268+00
18710361-fc24-4675-a1d3-66de6d43b55a	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	auth.act_as	User	b2222222-bbbb-4bbb-8bbb-bbbbbbbbbbbb	\N	{"email": "arabic@educore.local", "realUserId": "b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb", "actingAsUserId": "b2222222-bbbb-4bbb-8bbb-bbbbbbbbbbbb"}	\N	\N	2026-12-15 00:12:10.950353+00
e0a805e2-6a65-47b7-8761-0b42ece6acea	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	auth.act_as	User	b2222222-bbbb-4bbb-8bbb-bbbbbbbbbbbb	\N	{"email": "arabic@educore.local", "realUserId": "b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb", "actingAsUserId": "b2222222-bbbb-4bbb-8bbb-bbbbbbbbbbbb"}	\N	\N	2026-12-15 00:12:10.962455+00
d00c82e8-9fbd-4008-bd71-80c761fdb5af	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	exam.created	Exam	3f75177c-2ef7-42a2-af2a-5426eca287a2	\N	{"title": "اختبار تجريبي سريع", "questions": 1, "totalMarks": 2}	\N	\N	2026-12-15 00:12:57.945041+00
cba87433-60a4-4c46-9c66-b1f4e7779eeb	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	exam.updated	Exam	3f75177c-2ef7-42a2-af2a-5426eca287a2	\N	{"title": "اختبار تجريبي سريع", "published": true, "questions": 2, "totalMarks": 4}	\N	\N	2026-12-15 00:13:16.524698+00
02ccf32a-44aa-483e-bc1a-409b5b3b4723	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	student.created	Student	a38f3c7d-be80-46b8-af98-2d32ae16f3c4	\N	{"groupId": "f4444444-eeee-4eee-8eee-eeeeeeeeeeee", "fullName": "يوسف", "studentCode": "ST-S26JET-YA"}	\N	\N	2026-12-15 00:16:38.208353+00
33607057-ce4c-4819-9a79-4198b1fc98f3	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	auth.login.succeeded	User	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	\N	{"activeTenantId": "aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa"}	87f7b3e0817e7db1c647cd6cb19a587052eb230c27cf9af5ec0c72da9226e7d3	\N	2026-12-15 00:41:39.012625+00
df35ac42-7f0d-48aa-baa8-702b55bf25bd	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	ai.exam.drafted	AiJob	a62a4105-fcb2-4ce8-8e30-d543cde87a81	\N	{"topic": "البناء الضوئي", "subject": "كيمياء", "effectiveCount": 2, "groundedInNotes": false}	\N	\N	2026-12-15 00:42:54.817438+00
eb4e6203-6622-49ee-8d78-c7425745eee8	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	expense.recorded	Expense	0bd2a07e-4077-48ae-81a4-86d7ee4bbc90	\N	{"amount": 1000, "category": "إيجار / مرافق"}	\N	\N	2026-12-15 01:05:54.17046+00
6b36302a-a3cd-4736-9261-0734070a366d	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	payment.created	Payment	1fdd11df-743b-44c3-89f3-0c06ae96185d	\N	{"amount": 100, "method": 1, "number": "PAY-2026-000013", "status": 2}	\N	\N	2026-12-15 01:06:07.766658+00
48840d2c-92be-490e-b77f-afdead069519	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	User	finance.f6.collect	Payment	1fdd11df-743b-44c3-89f3-0c06ae96185d	\N	{"id": "1fdd11df-743b-44c3-89f3-0c06ae96185d", "signalId": null, "invoiceId": "a0000005-ffff-4fff-8fff-ffffffffffff", "monthLabel": "2026-12", "notificationId": null}	\N	\N	2026-12-15 01:06:07.845221+00
\.


--
-- Data for Name: background_jobs; Type: TABLE DATA; Schema: platform; Owner: -
--

COPY platform.background_jobs (id, tenant_id, job_type, payload_json, status, attempts, max_attempts, scheduled_at, next_attempt_at, locked_until, lease_owner, last_error, idempotency_key, created_at, completed_at) FROM stdin;
0526a813-f6c7-458e-9011-11642a0d16d4	\N	platform.retention.cleanup	{}	Succeeded	1	5	2026-12-06 23:05:39.465523+00	2026-12-06 23:05:39.465523+00	\N	\N	\N	platform-retention:20261206	2026-12-06 23:05:39.465523+00	2026-12-06 23:05:39.509756+00
69f0c745-3c7d-49ba-8d7c-4605ef519876	58936502-0f98-4c0d-8b0c-8042309a8caa	ai.exam.generate	{"aiJobId": "31345543-6fa4-4883-af3d-523e12807aaf"}	Succeeded	1	5	2026-12-06 23:08:25.386064+00	2026-12-06 23:08:25.386064+00	\N	\N	\N	ai.exam.generate:31345543-6fa4-4883-af3d-523e12807aaf	2026-12-06 23:08:25.386064+00	2026-12-06 23:08:29.723648+00
a43548d7-c9e8-4bcb-9841-661534fac378	58936502-0f98-4c0d-8b0c-8042309a8caa	ai.exam.generate	{"aiJobId": "33e836b6-160a-4801-9267-63f9343ea162"}	Succeeded	1	5	2026-12-06 23:08:47.466621+00	2026-12-06 23:08:47.466621+00	\N	\N	\N	ai.exam.generate:33e836b6-160a-4801-9267-63f9343ea162	2026-12-06 23:08:47.466621+00	2026-12-06 23:08:49.794527+00
17d08061-9128-43f0-bb18-2ca9cfbbf100	6909e33a-cff6-40e8-b4f8-f2b98e0c04f3	ai.exam.generate	{"aiJobId": "2c87e578-80ad-48e0-a127-8772bb51251d"}	DeadLettered	5	5	2026-12-09 01:43:19.315307+00	\N	\N	\N	The job failed. Inspect provider and worker telemetry using the job ID.	ai.exam.generate:2c87e578-80ad-48e0-a127-8772bb51251d	2026-12-09 01:43:19.315307+00	2026-12-09 01:49:05.100011+00
4c4da3df-7299-436a-8345-7864d0359d0f	58936502-0f98-4c0d-8b0c-8042309a8caa	ai.exam.generate	{"aiJobId": "e61b6c6a-a741-485a-a6c1-dd14fe3bab92"}	Succeeded	1	5	2026-12-06 23:09:00.416566+00	2026-12-06 23:09:00.416566+00	\N	\N	\N	ai.exam.generate:e61b6c6a-a741-485a-a6c1-dd14fe3bab92	2026-12-06 23:09:00.416566+00	2026-12-06 23:09:03.293346+00
7da26b80-0e81-45c6-bf5b-7bc3576fe4d2	6909e33a-cff6-40e8-b4f8-f2b98e0c04f3	ai.exam.generate	{"aiJobId": "e6958ce2-3cea-4ba4-8f30-94402a0c6777"}	Succeeded	5	5	2026-12-09 01:44:28.219522+00	2026-12-09 01:49:34.878252+00	\N	\N	\N	ai.exam.generate:e6958ce2-3cea-4ba4-8f30-94402a0c6777	2026-12-09 01:44:28.219522+00	2026-12-09 01:49:35.148528+00
1c864ab4-0f43-49f1-9eda-28ced0e2779a	58936502-0f98-4c0d-8b0c-8042309a8caa	ai.exam.generate	{"aiJobId": "dff9bedd-aa8d-43c1-b4b9-222a67c96089"}	Succeeded	1	5	2026-12-06 23:09:18.123145+00	2026-12-06 23:09:18.123145+00	\N	\N	\N	ai.exam.generate:dff9bedd-aa8d-43c1-b4b9-222a67c96089	2026-12-06 23:09:18.123145+00	2026-12-06 23:09:22.371081+00
587c6f01-3b78-4a8b-93e8-daf2ff376277	58936502-0f98-4c0d-8b0c-8042309a8caa	ai.exam.generate	{"aiJobId": "20459cda-2017-4326-8fa7-d9a7a81c9118"}	Succeeded	1	5	2026-12-06 23:09:43.204385+00	2026-12-06 23:09:43.204385+00	\N	\N	\N	ai.exam.generate:20459cda-2017-4326-8fa7-d9a7a81c9118	2026-12-06 23:09:43.204385+00	2026-12-06 23:09:46.850511+00
6fdfd7ba-6dee-4098-b40d-649e48064704	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	finance.invoice.paid_amount.repair	{"invoiceId": "a0000002-ffff-4fff-8fff-ffffffffffff", "cachedPaid": 450.00, "derivedPaid": 0}	Succeeded	1	5	2026-12-09 02:51:14.232117+00	2026-12-09 02:51:14.232117+00	\N	\N	\N	paid-amount-repair:20261209:a0000002-ffff-4fff-8fff-ffffffffffff	2026-12-09 02:51:14.232117+00	2026-12-09 02:51:14.719995+00
8831bb4c-9511-4c84-923c-9cd5235f92dc	81b3c467-c05a-4d38-b76c-e97f5b0de488	ai.exam.generate	{"aiJobId": "39828923-d86b-4be2-9041-ef412e49416b"}	Succeeded	1	5	2026-12-06 23:17:36.410762+00	2026-12-06 23:17:36.410762+00	\N	\N	\N	ai.exam.generate:39828923-d86b-4be2-9041-ef412e49416b	2026-12-06 23:17:36.410762+00	2026-12-06 23:17:39.160808+00
e192730d-f41d-4149-835f-a9489d89a042	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	finance.invoice.paid_amount.repair	{"invoiceId": "a0000005-ffff-4fff-8fff-ffffffffffff", "cachedPaid": 600.00, "derivedPaid": 0}	Succeeded	1	5	2026-12-09 02:51:14.232117+00	2026-12-09 02:51:14.232117+00	\N	\N	\N	paid-amount-repair:20261209:a0000005-ffff-4fff-8fff-ffffffffffff	2026-12-09 02:51:14.232117+00	2026-12-09 02:51:14.748619+00
50b0ab84-7e60-4056-b27e-e697976c35de	58936502-0f98-4c0d-8b0c-8042309a8caa	ai.exam.generate	{"aiJobId": "ffcfa6fa-e0a2-46e2-a307-b7386ff8ea94"}	Succeeded	1	5	2026-12-06 23:18:48.882041+00	2026-12-06 23:18:48.882041+00	\N	\N	\N	ai.exam.generate:ffcfa6fa-e0a2-46e2-a307-b7386ff8ea94	2026-12-06 23:18:48.882041+00	2026-12-06 23:18:51.71897+00
4691762e-0074-4739-b413-abb2dac3eb50	58936502-0f98-4c0d-8b0c-8042309a8caa	ai.exam.generate	{"aiJobId": "d333085e-2ec3-4012-b3de-bedf5e0cd5c9"}	Succeeded	1	5	2026-12-06 23:19:45.772898+00	2026-12-06 23:19:45.772898+00	\N	\N	\N	ai.exam.generate:d333085e-2ec3-4012-b3de-bedf5e0cd5c9	2026-12-06 23:19:45.772898+00	2026-12-06 23:19:46.358442+00
67593951-2d1f-4ea1-ab94-802aa7db43e9	\N	platform.retention.cleanup	{}	Succeeded	1	5	2026-12-10 00:08:06.831969+00	2026-12-10 00:08:06.831969+00	\N	\N	\N	platform-retention:20261210	2026-12-10 00:08:06.831969+00	2026-12-10 00:08:06.970877+00
12766c1f-7a37-468a-8757-8cd6e5ca410a	58936502-0f98-4c0d-8b0c-8042309a8caa	ai.exam.generate	{"aiJobId": "62a1336c-d070-4541-9820-806e18b68bb5"}	Succeeded	1	5	2026-12-06 23:27:08.829381+00	2026-12-06 23:27:08.829381+00	\N	\N	\N	ai.exam.generate:62a1336c-d070-4541-9820-806e18b68bb5	2026-12-06 23:27:08.829381+00	2026-12-06 23:27:10.877056+00
8e6fdafe-fa1c-4adb-96d4-355e62b2d5de	\N	platform.retention.cleanup	{}	Succeeded	1	5	2026-12-11 16:07:51.53836+00	2026-12-11 16:07:51.53836+00	\N	\N	\N	platform-retention:20261211	2026-12-11 16:07:51.53836+00	2026-12-11 16:07:51.558664+00
4a22df4a-e5b7-497e-8969-d66258e4d0dc	\N	platform.retention.cleanup	{}	Succeeded	1	5	2026-12-07 04:35:51.380006+00	2026-12-07 04:35:51.380006+00	\N	\N	\N	platform-retention:20261207	2026-12-07 04:35:51.380006+00	2026-12-07 04:35:51.468996+00
df83eca4-c0af-4f17-b1f1-36cf3cbee39e	\N	platform.retention.cleanup	{}	Succeeded	1	5	2026-12-08 18:38:19.799812+00	2026-12-08 18:38:19.799812+00	\N	\N	\N	platform-retention:20261208	2026-12-08 18:38:19.799812+00	2026-12-08 18:38:20.005594+00
3f4e72ba-fe10-43ab-b3ef-bcd9459ae37a	\N	platform.retention.cleanup	{}	Succeeded	1	5	2026-12-12 00:33:10.333474+00	2026-12-12 00:33:10.333474+00	\N	\N	\N	platform-retention:20261212	2026-12-12 00:33:10.333474+00	2026-12-12 00:33:10.350902+00
5e680a15-767f-4e10-96d1-228e6d2573c2	55c274e5-d97e-45f4-8e02-7e7f10f2b583	ai.exam.generate	{"aiJobId": "b28300af-58d7-4f8e-a185-2daa5e778db2"}	Succeeded	1	5	2026-12-12 01:10:20.731338+00	2026-12-12 01:10:20.731338+00	\N	\N	\N	ai.exam.generate:b28300af-58d7-4f8e-a185-2daa5e778db2	2026-12-12 01:10:20.731338+00	2026-12-12 01:10:22.445545+00
f8e58989-f83e-4579-ade1-236e100587dc	55c274e5-d97e-45f4-8e02-7e7f10f2b583	ai.exam.generate	{"aiJobId": "be00c89c-801b-410d-b6f7-9432cf407e35"}	Succeeded	1	5	2026-12-12 01:11:36.187388+00	2026-12-12 01:11:36.187388+00	\N	\N	\N	ai.exam.generate:be00c89c-801b-410d-b6f7-9432cf407e35	2026-12-12 01:11:36.187388+00	2026-12-12 01:11:40.23558+00
5911070d-b15b-449e-9603-d5540bbb16ac	c693024d-4205-4da1-9479-20187cd2852d	ai.exam.generate	{"aiJobId": "0f3c1f2b-3eb4-48b4-a94d-ea1c4e87ffc0"}	Succeeded	1	5	2026-12-08 18:39:59.901251+00	2026-12-08 18:39:59.901251+00	\N	\N	\N	ai.exam.generate:0f3c1f2b-3eb4-48b4-a94d-ea1c4e87ffc0	2026-12-08 18:39:59.901251+00	2026-12-08 18:40:00.651563+00
1f646adc-8480-42c9-8fa8-42d4aa7ea248	\N	platform.retention.cleanup	{}	Succeeded	1	5	2026-12-13 22:40:47.133018+00	2026-12-13 22:40:47.133018+00	\N	\N	\N	platform-retention:20261213	2026-12-13 22:40:47.133018+00	2026-12-13 22:40:47.361135+00
b108eabd-bc61-4c26-be36-772ac3302588	2a526a72-9dbd-4ed8-af3d-25bb38a9b8f7	ai.exam.generate	{"aiJobId": "bc002b3a-88f1-475f-b76a-d16c97b86ae1"}	Succeeded	4	5	2026-12-08 18:38:39.044515+00	2026-12-08 18:41:18.61175+00	\N	\N	\N	ai.exam.generate:bc002b3a-88f1-475f-b76a-d16c97b86ae1	2026-12-08 18:38:39.044515+00	2026-12-08 18:41:22.404331+00
cac34214-bc18-49bb-9432-507f3995704f	c54629ce-850d-455d-b824-41a14c736df4	ai.exam.generate	{"aiJobId": "2035d6b3-42ce-4600-9960-c418228d0db4"}	Succeeded	1	5	2026-12-08 18:42:15.231539+00	2026-12-08 18:42:15.231539+00	\N	\N	\N	ai.exam.generate:2035d6b3-42ce-4600-9960-c418228d0db4	2026-12-08 18:42:15.231539+00	2026-12-08 18:42:15.603841+00
6644d2d0-2a72-4718-a998-3f5a0fe4b3f4	\N	platform.retention.cleanup	{}	Succeeded	1	5	2026-12-14 00:40:48.929231+00	2026-12-14 00:40:48.929231+00	\N	\N	\N	platform-retention:20261214	2026-12-14 00:40:48.929231+00	2026-12-14 00:40:48.949002+00
3374278e-b14d-4ff6-aa14-99676cb24368	\N	platform.retention.cleanup	{}	Succeeded	1	5	2026-12-09 00:56:34.648874+00	2026-12-09 00:56:34.648874+00	\N	\N	\N	platform-retention:20261209	2026-12-09 00:56:34.648874+00	2026-12-09 00:56:34.85864+00
27b721c5-e802-48c1-8a5a-2817f5af9acc	6909e33a-cff6-40e8-b4f8-f2b98e0c04f3	ai.exam.generate	{"aiJobId": "cde43e21-9876-4a67-b6b9-d99bf4620bfb"}	DeadLettered	5	5	2026-12-09 01:06:36.39685+00	\N	\N	\N	The job failed. Inspect provider and worker telemetry using the job ID.	ai.exam.generate:cde43e21-9876-4a67-b6b9-d99bf4620bfb	2026-12-09 01:06:36.39685+00	2026-12-09 01:12:21.52727+00
73936f3c-4e13-494f-86d7-c1742266adc2	6909e33a-cff6-40e8-b4f8-f2b98e0c04f3	ai.exam.generate	{"aiJobId": "aba02922-e3e6-4c41-9658-c0660b7d077f"}	DeadLettered	5	5	2026-12-09 01:06:54.818359+00	\N	\N	\N	The job failed. Inspect provider and worker telemetry using the job ID.	ai.exam.generate:aba02922-e3e6-4c41-9658-c0660b7d077f	2026-12-09 01:06:54.818359+00	2026-12-09 01:12:21.55561+00
e617f57b-5c01-4d70-919c-68b97ba4a597	6909e33a-cff6-40e8-b4f8-f2b98e0c04f3	ai.exam.generate	{"aiJobId": "d2abc851-1339-40c5-bc33-b8b3d2648b95"}	DeadLettered	5	5	2026-12-09 01:11:39.42939+00	\N	\N	\N	The job failed. Inspect provider and worker telemetry using the job ID.	ai.exam.generate:d2abc851-1339-40c5-bc33-b8b3d2648b95	2026-12-09 01:11:39.42939+00	2026-12-09 01:16:56.945667+00
d45d84da-56dc-45cb-873f-03e13d2aec8f	6909e33a-cff6-40e8-b4f8-f2b98e0c04f3	ai.exam.generate	{"aiJobId": "ebc932e7-be37-4441-aa6e-4c36a713af9e"}	DeadLettered	5	5	2026-12-09 01:29:41.910038+00	\N	\N	\N	The job failed. Inspect provider and worker telemetry using the job ID.	ai.exam.generate:ebc932e7-be37-4441-aa6e-4c36a713af9e	2026-12-09 01:29:41.910038+00	2026-12-09 01:33:56.189336+00
ff1ad03f-ba32-4ac4-958d-145ea07c40fe	bfd36453-928d-4bf4-bc2f-7e070ed8d320	ai.exam.generate	{"aiJobId": "43b2979b-6acb-4a0e-9c7e-f75ac0978314"}	DeadLettered	5	5	2026-12-14 22:05:57.600337+00	\N	\N	\N	The job failed. Inspect provider and worker telemetry using the job ID.	ai.exam.generate:43b2979b-6acb-4a0e-9c7e-f75ac0978314	2026-12-14 22:05:57.600337+00	2026-12-14 22:11:28.406654+00
d9fef221-46cc-4eab-80ed-2067010fda79	bfd36453-928d-4bf4-bc2f-7e070ed8d320	ai.exam.generate	{"aiJobId": "2349c817-69a2-4537-b64d-86492bde5c9e"}	DeadLettered	5	5	2026-12-14 22:38:30.154269+00	\N	\N	\N	The job failed with domain error SOURCE_MATERIAL_REQUIRED.	ai.exam.generate:2349c817-69a2-4537-b64d-86492bde5c9e	2026-12-14 22:38:30.154269+00	2026-12-14 22:43:40.238525+00
72679fa5-11b7-41ab-a0c5-8bc3c911d8eb	bfd36453-928d-4bf4-bc2f-7e070ed8d320	ai.exam.generate	{"aiJobId": "bdda7274-486e-4ea6-892e-778fcc2fc68b"}	DeadLettered	5	5	2026-12-14 22:41:58.527037+00	\N	\N	\N	The job failed with domain error SOURCE_MATERIAL_REQUIRED.	ai.exam.generate:bdda7274-486e-4ea6-892e-778fcc2fc68b	2026-12-14 22:41:58.527037+00	2026-12-14 22:47:10.523176+00
1483e406-9027-4e00-b27a-cea28bda702b	\N	platform.retention.cleanup	{}	Succeeded	1	5	2026-12-15 00:06:17.021585+00	2026-12-15 00:06:17.021585+00	\N	\N	\N	platform-retention:20261215	2026-12-15 00:06:17.021585+00	2026-12-15 00:06:17.223641+00
\.


--
-- Data for Name: file_objects; Type: TABLE DATA; Schema: platform; Owner: -
--

COPY platform.file_objects (id, bucket, object_key, file_name, content_type, size_bytes, checksum, status, created_by_user_id, deleted_at, tenant_id, created_at, updated_at, group_id, extracted_text) FROM stdin;
4957411f-6b35-4f18-931f-1ea3ffef41a3	educore-private	tenants/aaaaaaaaaaaa4aaa8aaaaaaaaaaaaaaa/files/4957411f6b354f18931f1ea3ffef41a3/penis_anatomy_english.pdf	penis_anatomy_english.pdf	application/pdf	96060	\N	Pending	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	\N	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 19:05:51.910828+00	2026-12-09 19:05:52.061413+00	\N	\N
15a18606-3837-48fc-ac45-e463bbac428b	educore-private	tenants/aaaaaaaaaaaa4aaa8aaaaaaaaaaaaaaa/files/15a18606383748fcac45e463bbac428b/penis_anatomy_english.pdf	penis_anatomy_english.pdf	application/pdf	96060	\N	Pending	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	\N	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 19:05:57.67334+00	2026-12-09 19:05:57.676255+00	\N	\N
f9911b0e-13fa-4123-9b49-c8130627e460	educore-private	tenants/aaaaaaaaaaaa4aaa8aaaaaaaaaaaaaaa/files/f9911b0e13fa41239b49c8130627e460/penis_anatomy_english.pdf	penis_anatomy_english.pdf	application/pdf	96060	\N	Pending	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	\N	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 19:06:01.604025+00	2026-12-09 19:06:01.605703+00	\N	\N
a4be0965-aa5c-4529-897f-5ea01752dd2f	educore-private	tenants/bfd36453928d4bf4bc2f7e070ed8d320/files/a4be0965aa5c4529897f5ea01752dd2f/penis_anatomy_english.pdf	penis_anatomy_english.pdf	application/pdf	96060	"9ac9de40f0fcfd32b68b0ad2c6e6b752"	Uploaded	d526387b-82b0-4d18-89ba-cf8043da9aba	\N	bfd36453-928d-4bf4-bc2f-7e070ed8d320	2026-12-14 22:04:43.106876+00	2026-12-14 22:04:43.473696+00	189d3bcc-c087-41f3-a1da-a8e51a6b628e	\N
f83f702f-ae73-4399-baae-e256f62f0ad3	educore-private	tenants/aaaaaaaaaaaa4aaa8aaaaaaaaaaaaaaa/files/f83f702fae734399baaee256f62f0ad3/penis_anatomy_english.pdf	penis_anatomy_english.pdf	application/pdf	96060	"9ac9de40f0fcfd32b68b0ad2c6e6b752"	Uploaded	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	\N	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-14 23:39:46.922541+00	2026-12-14 23:39:47.177494+00	f1111111-eeee-4eee-8eee-eeeeeeeeeeee	\N
b0d0edd2-eb25-43b8-ac30-97263dc56e5e	educore-private	tenants/aaaaaaaaaaaa4aaa8aaaaaaaaaaaaaaa/files/b0d0edd2eb2543b8ac3097263dc56e5e/EduCore_AI_ML_Test_Document.pdf	EduCore_AI_ML_Test_Document.pdf	application/pdf	31800	"f0ac84ab8cafc93056719ee66a1d1e2b"	Uploaded	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	\N	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-14 23:39:47.249578+00	2026-12-14 23:39:47.290554+00	f1111111-eeee-4eee-8eee-eeeeeeeeeeee	\N
5386f527-5ff1-4340-8db2-d9c8aab8abf9	educore-private	tenants/aaaaaaaaaaaa4aaa8aaaaaaaaaaaaaaa/files/5386f5275ff143408db2d9c8aab8abf9/penis_anatomy_english.pdf	penis_anatomy_english.pdf	application/pdf	96060	"9ac9de40f0fcfd32b68b0ad2c6e6b752"	Uploaded	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	\N	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-14 23:42:01.653414+00	2026-12-14 23:42:01.705838+00	f2222222-eeee-4eee-8eee-eeeeeeeeeeee	\N
\.


--
-- Data for Name: idempotency_records; Type: TABLE DATA; Schema: platform; Owner: -
--

COPY platform.idempotency_records (id, tenant_id, key, endpoint, request_hash, status, response_status_code, response_json, created_at, expires_at) FROM stdin;
23123040-291b-4dd1-8547-d34cab2f8bd0	6909e33a-cff6-40e8-b4f8-f2b98e0c04f3	17714e34-6a5a-465c-84be-839be5ccfdf7	finance.payments.create	a8886d8c7e1c27c5b2973b4abe56c93b610331f4aeff4d6ec866d95a5f0b2593	Completed	201	{"id": "ef4005be-c786-4b47-bfb8-1669c7ce0793", "amount": 200, "method": "Cash", "number": "PAY-2026-000001", "paidAt": "2026-12-09T01:44:00.3389234+00:00", "source": "Teacher", "status": "Completed", "currency": "EGP", "studentId": "3436f4f7-1654-4b8b-9621-7f6f221cdf44", "allocations": [{"amount": 200, "invoiceId": "d023d404-4d8f-4619-881e-a430001329cf", "invoiceNumber": "INV-2026-000001"}], "checkoutUrl": null, "studentName": "عجوه الحمصي", "checkoutExpiresAt": null}	2026-12-09 01:44:00.338923+00	2026-12-16 01:44:00.338923+00
adb9e592-2b64-44fb-ba78-07033805bf0d	6909e33a-cff6-40e8-b4f8-f2b98e0c04f3	0ca477fb-da7a-44e5-93d9-81a6818ffd07	finance.payments.create	538cc86f871472e4e1f07c3cb518f9ff2cb286918c7e9a708a712939c7366625	Completed	201	{"id": "d9b6ae23-a4de-46f1-9b3d-c7b8a4b53b3d", "amount": 200, "method": "Cash", "number": "PAY-2026-000002", "paidAt": "2026-12-09T01:44:01.7094581+00:00", "source": "Teacher", "status": "Completed", "currency": "EGP", "studentId": "2c905636-f18a-4d76-b513-51acb7935951", "allocations": [{"amount": 200, "invoiceId": "e7ff2116-109a-479e-ab40-a39710a04ad5", "invoiceNumber": "INV-2026-000002"}], "checkoutUrl": null, "studentName": "محمد عادل", "checkoutExpiresAt": null}	2026-12-09 01:44:01.709458+00	2026-12-16 01:44:01.709458+00
b96d8ca1-ebd0-40ed-9a5d-82b791f69b7f	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	cfc924fe-a2da-4e30-b2b5-d8332e852107	finance.payments.create	d32101594aaaaf7f04b9e1a611858e697e0dee22a736aef6f73e4c57211271e3	Completed	201	{"id": "39427021-ee90-47bc-b1f6-6034e3d3669f", "amount": 200, "method": "Cash", "number": "PAY-2026-000001", "paidAt": "2026-12-09T01:57:59.481111+00:00", "source": "Teacher", "status": "Completed", "currency": "EGP", "studentId": "10000008-dddd-4ddd-8ddd-dddddddddddd", "allocations": [{"amount": 200, "invoiceId": "a0000008-ffff-4fff-8fff-ffffffffffff", "invoiceNumber": "INV-1008"}], "checkoutUrl": null, "studentName": "آدم رمضان", "checkoutExpiresAt": null}	2026-12-09 01:57:59.481111+00	2026-12-16 01:57:59.481111+00
5dcd17e3-69fa-4967-a39d-2cd58c06a17d	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	7b9a215a-4f81-45aa-9c90-29587130965e	finance.payments.create	0a80f765791521ef0602a8a64e3db8a10fcc6018b2a8d6e1e60be597748d0f02	Completed	201	{"id": "fe1bd0a4-8fd4-4d8c-9dd2-39f9348f8910", "amount": 200, "method": "Cash", "number": "PAY-2026-000002", "paidAt": "2026-12-09T03:32:16.9144669+00:00", "source": "Teacher", "status": "Completed", "currency": "EGP", "studentId": "10000006-dddd-4ddd-8ddd-dddddddddddd", "allocations": [{"amount": 200, "invoiceId": "a0000006-ffff-4fff-8fff-ffffffffffff", "invoiceNumber": "INV-1006"}], "checkoutUrl": null, "studentName": "أحمد طارق", "checkoutExpiresAt": null}	2026-12-09 03:32:16.914466+00	2026-12-16 03:32:16.914466+00
4189f344-ec5e-4e89-9cec-fd34fc50b353	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	f88ebe29-7ab2-4c7a-9c8b-57bd2faf3af9	finance.payments.create	0a80f765791521ef0602a8a64e3db8a10fcc6018b2a8d6e1e60be597748d0f02	Completed	201	{"id": "974a389c-6e1e-4f3c-9f39-99cdc50577c8", "amount": 200, "method": "Cash", "number": "PAY-2026-000003", "paidAt": "2026-12-09T03:32:21.5406563+00:00", "source": "Teacher", "status": "Completed", "currency": "EGP", "studentId": "10000006-dddd-4ddd-8ddd-dddddddddddd", "allocations": [{"amount": 200, "invoiceId": "a0000006-ffff-4fff-8fff-ffffffffffff", "invoiceNumber": "INV-1006"}], "checkoutUrl": null, "studentName": "أحمد طارق", "checkoutExpiresAt": null}	2026-12-09 03:32:21.540656+00	2026-12-16 03:32:21.540656+00
73b0c68a-e59c-4671-835e-36dab78f0113	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	1fd2fab1-6f76-40e9-85a6-d89824b825de	finance.payments.create	7f6d560787c166d197bf44d21c734e0179967a3268583852746b87f30c3ea368	Completed	201	{"id": "f36810f1-eaa4-4e6a-862a-96782ec1aa45", "amount": 194, "method": "Cash", "number": "PAY-2026-000004", "paidAt": "2026-12-09T03:35:40.9498732+00:00", "source": "Teacher", "status": "Completed", "currency": "EGP", "studentId": "69713b67-e7cc-4dda-930f-fa9b48e74bdf", "allocations": [{"amount": 194, "invoiceId": "b7f7a6c7-7666-43e9-a121-dc8a1d367d18", "invoiceNumber": "INV-2026-000001"}], "checkoutUrl": null, "studentName": "طالب تجريبي RAG", "checkoutExpiresAt": null}	2026-12-09 03:35:40.949873+00	2026-12-16 03:35:40.949873+00
d4eee06f-098a-4dc4-8fd8-fbcfcdf04752	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	f7a0b5ff-2d2a-4f12-be8f-5e566692c0cd	finance.payments.create	bf7d39684c67141cb78b24efdb8f91edb6948b562d523e77828d7891275fd36a	Completed	201	{"id": "ea354cb4-a1aa-479b-af68-3f4e14848393", "amount": 400, "method": "Cash", "number": "PAY-2026-000005", "paidAt": "2026-12-09T03:39:17.7445094+00:00", "source": "Teacher", "status": "Completed", "currency": "EGP", "studentId": "10000008-dddd-4ddd-8ddd-dddddddddddd", "allocations": [{"amount": 400, "invoiceId": "a0000008-ffff-4fff-8fff-ffffffffffff", "invoiceNumber": "INV-1008"}], "checkoutUrl": null, "studentName": "آدم رمضان", "checkoutExpiresAt": null}	2026-12-09 03:39:17.744509+00	2026-12-16 03:39:17.744509+00
a538d09c-bbdf-4614-939d-a07975063ff2	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	4e5a2aa5-1b66-485f-88d5-4bdedabec986	finance.payments.create	4f984fee3e0333d3577f30374f2f02637586598c34b97055ed73f9a25c835525	Completed	201	{"id": "57d34a68-4a91-4706-ac01-0fb60645f163", "amount": 200, "method": "Cash", "number": "PAY-2026-000006", "paidAt": "2026-12-09T03:39:54.2727544+00:00", "source": "Teacher", "status": "Completed", "currency": "EGP", "studentId": "10000008-dddd-4ddd-8ddd-dddddddddddd", "allocations": [{"amount": 200, "invoiceId": "7a3b967e-507d-4de1-bc5f-24c07b8e5305", "invoiceNumber": "INV-2026-000002"}], "checkoutUrl": null, "studentName": "آدم رمضان", "checkoutExpiresAt": null}	2026-12-09 03:39:54.272754+00	2026-12-16 03:39:54.272754+00
eec398a4-3df2-43e9-9bca-65b2142ab318	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	7134f8a3-8e81-4fae-bf49-a0fd7669e1f4	finance.payments.create	2500721a3ba7ec70ab72ea96c293e6913d3c74bf98de8d72bdb67e817970bb04	Completed	201	{"id": "d73176b8-1b2e-400f-8d2c-99cc3a432378", "amount": 600, "method": "Cash", "number": "PAY-2026-000007", "paidAt": "2026-12-09T03:39:56.8344119+00:00", "source": "Teacher", "status": "Completed", "currency": "EGP", "studentId": "10000003-dddd-4ddd-8ddd-dddddddddddd", "allocations": [{"amount": 600, "invoiceId": "a0000003-ffff-4fff-8fff-ffffffffffff", "invoiceNumber": "INV-1003"}], "checkoutUrl": null, "studentName": "كريم سعيد", "checkoutExpiresAt": null}	2026-12-09 03:39:56.834411+00	2026-12-16 03:39:56.834411+00
71b99c8f-66c3-445d-be99-d80b7cf9ac08	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	8fc6bb30-8fba-4b21-aeb7-4711926564d3	finance.payments.create	2bdf3d8e15e1947d195d96caace5f78d3ad9f3e4be1dbb6dcfc6eacd9b3bdab7	Completed	201	{"id": "7e277a47-f176-4c82-9ff2-97e0edb2cdf8", "amount": 500, "method": "Cash", "number": "PAY-2026-000008", "paidAt": "2026-12-09T03:40:23.7395618+00:00", "source": "Teacher", "status": "Completed", "currency": "EGP", "studentId": "10000005-dddd-4ddd-8ddd-dddddddddddd", "allocations": [{"amount": 500, "invoiceId": "a0000005-ffff-4fff-8fff-ffffffffffff", "invoiceNumber": "INV-1005"}], "checkoutUrl": null, "studentName": "مريم أشرف", "checkoutExpiresAt": null}	2026-12-09 03:40:23.739561+00	2026-12-16 03:40:23.739561+00
f276d480-61f6-424f-b1d9-519a23ed54f4	bfd36453-928d-4bf4-bc2f-7e070ed8d320	a5a3052b-dfbb-4d15-bc82-66add4763bab	finance.payments.create	24e4934fc803af322039dcf79bbdd9a1db9e7c43212de83dce59cb531060fe66	Completed	201	{"id": "f94aba3f-5288-4e01-8810-051908606904", "amount": 200, "method": "Cash", "number": "PAY-2026-000001", "paidAt": "2026-12-14T22:04:55.1201812+00:00", "source": "Teacher", "status": "Completed", "currency": "EGP", "studentId": "9960d8d2-c310-49da-a87f-9bfe0c5e55ee", "allocations": [{"amount": 200, "invoiceId": "ae960fee-8cf4-484d-9faa-b32233b2c11b", "invoiceNumber": "INV-2026-000001"}], "checkoutUrl": null, "studentName": "خالد", "checkoutExpiresAt": null}	2026-12-14 22:04:55.120181+00	2026-12-21 22:04:55.120181+00
d9753727-608e-437d-bd47-2dbf315b318c	bfd36453-928d-4bf4-bc2f-7e070ed8d320	753538c3-579a-4b34-8080-3dcce6a56323	finance.payments.create	0265c94fcd1205ec0ed1f5f12d77d343f5ef27c6afe27e3044ee57060fddb291	Completed	201	{"id": "5afcdf2d-9b1b-4362-9e95-23a151a7c9cd", "amount": 200, "method": "Cash", "number": "PAY-2026-000002", "paidAt": "2026-12-14T22:42:35.5019947+00:00", "source": "Teacher", "status": "Completed", "currency": "EGP", "studentId": "6710e39a-66f1-4a4f-b66a-0fc624cf3a5e", "allocations": [{"amount": 200, "invoiceId": "3bc425e5-3187-4875-bd96-ce837bf95164", "invoiceNumber": "INV-2026-000002"}], "checkoutUrl": null, "studentName": "عادل", "checkoutExpiresAt": null}	2026-12-14 22:42:35.501994+00	2026-12-21 22:42:35.501994+00
292ba953-d37a-4c35-8e33-760a006f3c2f	bfd36453-928d-4bf4-bc2f-7e070ed8d320	c3cb1420-ed4f-4831-9f77-0243a811c6de	finance.payments.create	20afd02313a8bcbee8c1bdbb7294ab916acd72130210c1741368706fb27ca36f	Completed	201	{"id": "682506ed-b609-41e4-836a-d742cfc5154d", "amount": 200, "method": "Cash", "number": "PAY-2026-000003", "paidAt": "2026-12-14T22:54:03.0691385+00:00", "source": "Teacher", "status": "Completed", "currency": "EGP", "studentId": "6710e39a-66f1-4a4f-b66a-0fc624cf3a5e", "allocations": [{"amount": 200, "invoiceId": "7cdf5dea-ff61-4fd5-b6c7-07f262522469", "invoiceNumber": "INV-2026-000003"}], "checkoutUrl": null, "studentName": "عادل", "checkoutExpiresAt": null}	2026-12-14 22:54:03.069138+00	2026-12-21 22:54:03.069138+00
887836c8-6aef-461a-b942-46e5fe688474	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	834fa284-dfbf-4a9b-bffa-e095cc3bca26	finance.payments.create	9daeee680c497f2fa553b0fb5bf1abbad4aa8cbd6c8d21b873784fe9ac9e1cc3	Completed	201	{"id": "f85c782c-0d39-4f58-98ac-99d9c5149ef0", "amount": 600, "method": "Cash", "number": "PAY-2026-000009", "paidAt": "2026-12-14T23:39:58.0945925+00:00", "source": "Teacher", "status": "Completed", "currency": "EGP", "studentId": "10000008-dddd-4ddd-8ddd-dddddddddddd", "allocations": [{"amount": 600, "invoiceId": "8638802f-2e08-4fa5-bf21-b99ed13f52f2", "invoiceNumber": "INV-2026-000003"}], "checkoutUrl": null, "studentName": "آدم رمضان", "checkoutExpiresAt": null}	2026-12-14 23:39:58.094592+00	2026-12-21 23:39:58.094592+00
66dea1fb-c6c0-4a4b-8666-bceff2cdb243	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	be85146b-9e21-42dd-92b9-effb661dc48c	finance.payments.create	1a28019fb62b93a6fa2cb320ebbcbd50b2583e2a0bec2dcd79ded423d4088318	Completed	201	{"id": "24025af0-b73c-4377-a73a-46c05524355f", "amount": 600, "method": "Cash", "number": "PAY-2026-000010", "paidAt": "2026-12-14T23:40:28.4742322+00:00", "source": "Teacher", "status": "Completed", "currency": "EGP", "studentId": "10000008-dddd-4ddd-8ddd-dddddddddddd", "allocations": [{"amount": 600, "invoiceId": "d3819689-d489-4cc7-9eea-1314c9ed3535", "invoiceNumber": "INV-2026-000004"}], "checkoutUrl": null, "studentName": "آدم رمضان", "checkoutExpiresAt": null}	2026-12-14 23:40:28.474232+00	2026-12-21 23:40:28.474232+00
a896c957-10e6-424d-98a8-125c584ffcc5	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	cc52c41e-f75a-429e-889c-0cbf6967b9e3	finance.payments.create	b879adc4a922d3718c05d36ffea84f851993fe37574f8bf18882aeec166e1c12	Completed	201	{"id": "42f537ea-1fd8-4a95-8135-e2a9bb36cbcb", "amount": 1, "method": "Cash", "number": "PAY-2026-000011", "paidAt": "2026-12-14T23:40:40.4178825+00:00", "source": "Teacher", "status": "Completed", "currency": "EGP", "studentId": "4a656774-425d-48eb-bc2d-211e0c0a9053", "allocations": [{"amount": 1, "invoiceId": "f8f4a4b5-2618-49c7-ad3d-e530b31d3911", "invoiceNumber": "INV-2026-000005"}], "checkoutUrl": null, "studentName": "مسعد", "checkoutExpiresAt": null}	2026-12-14 23:40:40.417882+00	2026-12-21 23:40:40.417882+00
6c8f96f2-5c82-47cf-a773-70d9b5b212b1	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	0c2e2a2a-df70-4e1e-a4b2-031c69f9d690	finance.payments.create	432267b2daa18a426ee3a70494d05a24cee4d036192e8708f657c2e69b4255b9	Completed	201	{"id": "4e385752-1f4d-4df4-b604-78db29c36f5f", "amount": 450, "method": "Cash", "number": "PAY-2026-000012", "paidAt": "2026-12-14T23:45:53.5044318+00:00", "source": "Teacher", "status": "Completed", "currency": "EGP", "studentId": "10000002-dddd-4ddd-8ddd-dddddddddddd", "allocations": [{"amount": 450, "invoiceId": "a0000002-ffff-4fff-8fff-ffffffffffff", "invoiceNumber": "INV-1002"}], "checkoutUrl": null, "studentName": "ملك حسام", "checkoutExpiresAt": null}	2026-12-14 23:45:53.504431+00	2026-12-21 23:45:53.504431+00
04556e2d-3839-4359-9969-3a96349b6e58	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	6b1c2cc7-367a-4964-a7ec-9062b28fbf73	finance.payments.create	ce76d25e0624ec6ed36d5ec56346d9428364e505e59c1fa2e91b0f4444f88157	Completed	201	{"id": "1fdd11df-743b-44c3-89f3-0c06ae96185d", "amount": 100, "method": "Cash", "number": "PAY-2026-000013", "paidAt": "2026-12-15T01:06:07.6987274+00:00", "source": "Teacher", "status": "Completed", "currency": "EGP", "studentId": "10000005-dddd-4ddd-8ddd-dddddddddddd", "allocations": [{"amount": 100, "invoiceId": "a0000005-ffff-4fff-8fff-ffffffffffff", "invoiceNumber": "INV-1005"}], "checkoutUrl": null, "studentName": "مريم أشرف", "checkoutExpiresAt": null}	2026-12-15 01:06:07.698727+00	2026-12-22 01:06:07.698727+00
\.


--
-- Data for Name: legal_holds; Type: TABLE DATA; Schema: platform; Owner: -
--

COPY platform.legal_holds (id, tenant_id, entity_type, entity_id, reason, applied_by_user_id, applied_at, released_by_user_id, released_at) FROM stdin;
\.


--
-- Data for Name: outbox_events; Type: TABLE DATA; Schema: platform; Owner: -
--

COPY platform.outbox_events (id, tenant_id, event_type, aggregate_type, aggregate_id, payload_json, occurred_at, published_at, attempts, status, last_error) FROM stdin;
af641f49-196e-44db-a93a-1f9e57937cdd	58936502-0f98-4c0d-8b0c-8042309a8caa	AiExamQueued	AiJob	31345543-6fa4-4883-af3d-523e12807aaf	{"id": "31345543-6fa4-4883-af3d-523e12807aaf"}	2026-12-06 23:08:25.386507+00	2026-12-06 23:08:34.760272+00	1	Published	\N
d6f1dbc8-816d-4748-b994-7936adaee564	58936502-0f98-4c0d-8b0c-8042309a8caa	AiExamQueued	AiJob	33e836b6-160a-4801-9267-63f9343ea162	{"id": "33e836b6-160a-4801-9267-63f9343ea162"}	2026-12-06 23:08:47.466759+00	2026-12-06 23:08:53.265039+00	1	Published	\N
bbb36ab7-6c19-47b6-b8e0-85c03df875e4	58936502-0f98-4c0d-8b0c-8042309a8caa	AiExamQueued	AiJob	e61b6c6a-a741-485a-a6c1-dd14fe3bab92	{"id": "e61b6c6a-a741-485a-a6c1-dd14fe3bab92"}	2026-12-06 23:09:00.416747+00	2026-12-06 23:09:07.341564+00	1	Published	\N
aaedf7f4-cf12-4756-b8b9-237f7f449038	58936502-0f98-4c0d-8b0c-8042309a8caa	AiExamQueued	AiJob	dff9bedd-aa8d-43c1-b4b9-222a67c96089	{"id": "dff9bedd-aa8d-43c1-b4b9-222a67c96089"}	2026-12-06 23:09:18.123321+00	2026-12-06 23:09:26.814335+00	1	Published	\N
1355d11b-1c48-4520-bad5-fd626bc92764	58936502-0f98-4c0d-8b0c-8042309a8caa	AiExamQueued	AiJob	20459cda-2017-4326-8fa7-d9a7a81c9118	{"id": "20459cda-2017-4326-8fa7-d9a7a81c9118"}	2026-12-06 23:09:43.204508+00	2026-12-06 23:09:51.072795+00	1	Published	\N
e530496c-61d8-45c6-b87d-c812309a8687	81b3c467-c05a-4d38-b76c-e97f5b0de488	AiExamQueued	AiJob	39828923-d86b-4be2-9041-ef412e49416b	{"id": "39828923-d86b-4be2-9041-ef412e49416b"}	2026-12-06 23:17:36.435445+00	2026-12-06 23:17:46.612241+00	1	Published	\N
77024d0e-5968-48e6-8466-f09798862a1f	58936502-0f98-4c0d-8b0c-8042309a8caa	AiExamQueued	AiJob	ffcfa6fa-e0a2-46e2-a307-b7386ff8ea94	{"id": "ffcfa6fa-e0a2-46e2-a307-b7386ff8ea94"}	2026-12-06 23:18:48.882376+00	2026-12-06 23:19:01.278757+00	1	Published	\N
c2c884a8-9794-4ceb-a4d7-c26f83db35bf	58936502-0f98-4c0d-8b0c-8042309a8caa	AiExamQueued	AiJob	d333085e-2ec3-4012-b3de-bedf5e0cd5c9	{"id": "d333085e-2ec3-4012-b3de-bedf5e0cd5c9"}	2026-12-06 23:19:45.773192+00	2026-12-06 23:19:50.373753+00	1	Published	\N
cd102c5c-2ed1-4500-ba25-d1cc7db6f0f4	58936502-0f98-4c0d-8b0c-8042309a8caa	AiExamQueued	AiJob	62a1336c-d070-4541-9820-806e18b68bb5	{"id": "62a1336c-d070-4541-9820-806e18b68bb5"}	2026-12-06 23:27:08.829493+00	2026-12-06 23:27:17.044664+00	1	Published	\N
38824990-2c54-46cc-97ab-dc20f2b714e8	2a526a72-9dbd-4ed8-af3d-25bb38a9b8f7	AiExamQueued	AiJob	bc002b3a-88f1-475f-b76a-d16c97b86ae1	{"id": "bc002b3a-88f1-475f-b76a-d16c97b86ae1"}	2026-12-08 18:38:39.062556+00	2026-12-08 18:38:40.467787+00	1	Published	\N
344f4457-add3-4430-b669-2142affc78cd	c693024d-4205-4da1-9479-20187cd2852d	AiExamQueued	AiJob	0f3c1f2b-3eb4-48b4-a94d-ea1c4e87ffc0	{"id": "0f3c1f2b-3eb4-48b4-a94d-ea1c4e87ffc0"}	2026-12-08 18:39:59.90139+00	2026-12-08 18:40:07.306561+00	1	Published	\N
b02f51bd-df92-40a7-9ebd-c3c133c60238	c54629ce-850d-455d-b824-41a14c736df4	AiExamQueued	AiJob	2035d6b3-42ce-4600-9960-c418228d0db4	{"id": "2035d6b3-42ce-4600-9960-c418228d0db4"}	2026-12-08 18:42:15.231638+00	2026-12-08 18:42:20.43164+00	1	Published	\N
f9b7884d-ab32-4834-9c72-9e23ab2e7705	6909e33a-cff6-40e8-b4f8-f2b98e0c04f3	AiExamQueued	AiJob	cde43e21-9876-4a67-b6b9-d99bf4620bfb	{"id": "cde43e21-9876-4a67-b6b9-d99bf4620bfb"}	2026-12-09 01:06:36.4094+00	2026-12-09 01:06:40.844889+00	1	Published	\N
20da3184-4d35-48b0-b65a-405627bfa3f2	6909e33a-cff6-40e8-b4f8-f2b98e0c04f3	AiExamQueued	AiJob	aba02922-e3e6-4c41-9658-c0660b7d077f	{"id": "aba02922-e3e6-4c41-9658-c0660b7d077f"}	2026-12-09 01:06:54.818519+00	2026-12-09 01:06:55.899364+00	1	Published	\N
d8a7719f-863b-49cf-acd5-6c8b338dbeb7	6909e33a-cff6-40e8-b4f8-f2b98e0c04f3	AiExamQueued	AiJob	d2abc851-1339-40c5-bc33-b8b3d2648b95	{"id": "d2abc851-1339-40c5-bc33-b8b3d2648b95"}	2026-12-09 01:11:39.429562+00	2026-12-09 01:11:41.432182+00	1	Published	\N
b2f4fb01-f3af-477a-a492-3a721b93b8d0	6909e33a-cff6-40e8-b4f8-f2b98e0c04f3	AiExamQueued	AiJob	ebc932e7-be37-4441-aa6e-4c36a713af9e	{"id": "ebc932e7-be37-4441-aa6e-4c36a713af9e"}	2026-12-09 01:29:41.936483+00	2026-12-09 01:29:45.633413+00	1	Published	\N
60834622-06d2-40b5-80bd-fed09064d554	6909e33a-cff6-40e8-b4f8-f2b98e0c04f3	AiExamQueued	AiJob	2c87e578-80ad-48e0-a127-8772bb51251d	{"id": "2c87e578-80ad-48e0-a127-8772bb51251d"}	2026-12-09 01:43:19.328863+00	2026-12-09 01:43:24.47836+00	1	Published	\N
44de94b4-b4e9-467e-a7f4-5822d7e22bcf	6909e33a-cff6-40e8-b4f8-f2b98e0c04f3	InvoiceIssued	Invoice	d023d404-4d8f-4619-881e-a430001329cf	{"id": "d023d404-4d8f-4619-881e-a430001329cf", "number": "INV-2026-000001", "totalAmount": 200}	2026-12-09 01:44:00.284545+00	2026-12-09 01:44:04.563467+00	1	Published	\N
883fa362-d919-4f81-b6b8-393984ec6fb2	6909e33a-cff6-40e8-b4f8-f2b98e0c04f3	PaymentCreated	Payment	ef4005be-c786-4b47-bfb8-1669c7ce0793	{"id": "ef4005be-c786-4b47-bfb8-1669c7ce0793", "amount": 200, "number": "PAY-2026-000001", "status": 2}	2026-12-09 01:44:00.393061+00	2026-12-09 01:44:04.563467+00	1	Published	\N
2cdd3022-6857-442a-9931-51f19b226ea6	6909e33a-cff6-40e8-b4f8-f2b98e0c04f3	InvoiceIssued	Invoice	e7ff2116-109a-479e-ab40-a39710a04ad5	{"id": "e7ff2116-109a-479e-ab40-a39710a04ad5", "number": "INV-2026-000002", "totalAmount": 200}	2026-12-09 01:44:01.687438+00	2026-12-09 01:44:04.563467+00	1	Published	\N
48533e77-da84-4d8b-9957-70a277d0074d	6909e33a-cff6-40e8-b4f8-f2b98e0c04f3	PaymentCreated	Payment	d9b6ae23-a4de-46f1-9b3d-c7b8a4b53b3d	{"id": "d9b6ae23-a4de-46f1-9b3d-c7b8a4b53b3d", "amount": 200, "number": "PAY-2026-000002", "status": 2}	2026-12-09 01:44:01.71185+00	2026-12-09 01:44:04.563467+00	1	Published	\N
e0122f59-f2db-45a5-a3f5-aee379004bd7	6909e33a-cff6-40e8-b4f8-f2b98e0c04f3	AiExamQueued	AiJob	e6958ce2-3cea-4ba4-8f30-94402a0c6777	{"id": "e6958ce2-3cea-4ba4-8f30-94402a0c6777"}	2026-12-09 01:44:28.219693+00	2026-12-09 01:44:29.662375+00	1	Published	\N
537d2413-7610-4d61-bf0d-ff7feccadcf8	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	PaymentCreated	Payment	39427021-ee90-47bc-b1f6-6034e3d3669f	{"id": "39427021-ee90-47bc-b1f6-6034e3d3669f", "amount": 200, "number": "PAY-2026-000001", "status": 2}	2026-12-09 01:57:59.547705+00	2026-12-09 01:58:01.266282+00	1	Published	\N
22451f09-8e09-475c-ace7-2c3b8141e293	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	PaymentCreated	Payment	fe1bd0a4-8fd4-4d8c-9dd2-39f9348f8910	{"id": "fe1bd0a4-8fd4-4d8c-9dd2-39f9348f8910", "amount": 200, "number": "PAY-2026-000002", "status": 2}	2026-12-09 03:32:16.988258+00	2026-12-09 03:32:18.906937+00	1	Published	\N
8e54138c-822c-4e29-bf68-7fdd3bcb78a1	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	PaymentCreated	Payment	974a389c-6e1e-4f3c-9f39-99cdc50577c8	{"id": "974a389c-6e1e-4f3c-9f39-99cdc50577c8", "amount": 200, "number": "PAY-2026-000003", "status": 2}	2026-12-09 03:32:21.544106+00	2026-12-09 03:32:23.93542+00	1	Published	\N
f13e40fb-1f0b-4794-b6c3-0fa1fae3d018	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	InvoiceIssued	Invoice	b7f7a6c7-7666-43e9-a121-dc8a1d367d18	{"id": "b7f7a6c7-7666-43e9-a121-dc8a1d367d18", "number": "INV-2026-000001", "totalAmount": 194}	2026-12-09 03:35:40.926484+00	2026-12-09 03:35:44.120589+00	1	Published	\N
09d64a9b-1c8e-4c19-b233-21441a7d5d4c	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	PaymentCreated	Payment	f36810f1-eaa4-4e6a-862a-96782ec1aa45	{"id": "f36810f1-eaa4-4e6a-862a-96782ec1aa45", "amount": 194, "number": "PAY-2026-000004", "status": 2}	2026-12-09 03:35:40.952093+00	2026-12-09 03:35:44.120589+00	1	Published	\N
19ac649d-ed84-4ebd-9c61-a2aff59414ca	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	PaymentCreated	Payment	ea354cb4-a1aa-479b-af68-3f4e14848393	{"id": "ea354cb4-a1aa-479b-af68-3f4e14848393", "amount": 400, "number": "PAY-2026-000005", "status": 2}	2026-12-09 03:39:17.888714+00	2026-12-09 03:39:19.32843+00	1	Published	\N
dbb36af8-79df-4bf9-959a-1185ef4d6586	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	InvoiceIssued	Invoice	7a3b967e-507d-4de1-bc5f-24c07b8e5305	{"id": "7a3b967e-507d-4de1-bc5f-24c07b8e5305", "number": "INV-2026-000002", "totalAmount": 200}	2026-12-09 03:39:54.250635+00	2026-12-09 03:39:54.378051+00	1	Published	\N
7744dcc0-0344-459b-8ddd-bba5b0e3b3c0	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	PaymentCreated	Payment	57d34a68-4a91-4706-ac01-0fb60645f163	{"id": "57d34a68-4a91-4706-ac01-0fb60645f163", "amount": 200, "number": "PAY-2026-000006", "status": 2}	2026-12-09 03:39:54.274734+00	2026-12-09 03:39:54.378051+00	1	Published	\N
d7147d32-8fb0-405d-878b-b906bf85494b	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	PaymentCreated	Payment	d73176b8-1b2e-400f-8d2c-99cc3a432378	{"id": "d73176b8-1b2e-400f-8d2c-99cc3a432378", "amount": 600, "number": "PAY-2026-000007", "status": 2}	2026-12-09 03:39:56.83719+00	2026-12-09 03:39:59.392909+00	1	Published	\N
cecb26ee-1094-4c37-869b-2e4c2a35722f	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	PaymentCreated	Payment	7e277a47-f176-4c82-9ff2-97e0edb2cdf8	{"id": "7e277a47-f176-4c82-9ff2-97e0edb2cdf8", "amount": 500, "number": "PAY-2026-000008", "status": 2}	2026-12-09 03:40:23.742241+00	2026-12-09 03:40:24.435782+00	1	Published	\N
8dd0e8e3-8bd7-4d6d-bd94-df712131d287	55c274e5-d97e-45f4-8e02-7e7f10f2b583	AiExamQueued	AiJob	b28300af-58d7-4f8e-a185-2daa5e778db2	{"id": "b28300af-58d7-4f8e-a185-2daa5e778db2"}	2026-12-12 01:10:20.744834+00	2026-12-12 01:10:30.151892+00	1	Published	\N
95fbf38d-6f11-4f78-95e4-3a6f737c087e	55c274e5-d97e-45f4-8e02-7e7f10f2b583	AiExamQueued	AiJob	be00c89c-801b-410d-b6f7-9432cf407e35	{"id": "be00c89c-801b-410d-b6f7-9432cf407e35"}	2026-12-12 01:11:36.187559+00	2026-12-12 01:11:43.988969+00	1	Published	\N
094c1e3c-9bf8-48c5-a486-058d57a35bc9	bfd36453-928d-4bf4-bc2f-7e070ed8d320	InvoiceIssued	Invoice	ae960fee-8cf4-484d-9faa-b32233b2c11b	{"id": "ae960fee-8cf4-484d-9faa-b32233b2c11b", "number": "INV-2026-000001", "totalAmount": 200}	2026-12-14 22:04:55.05104+00	2026-12-14 22:04:57.444739+00	1	Published	\N
7d97ed34-d7df-4f07-af41-0060d7b1745f	bfd36453-928d-4bf4-bc2f-7e070ed8d320	PaymentCreated	Payment	f94aba3f-5288-4e01-8810-051908606904	{"id": "f94aba3f-5288-4e01-8810-051908606904", "amount": 200, "number": "PAY-2026-000001", "status": 2}	2026-12-14 22:04:55.172357+00	2026-12-14 22:04:57.444739+00	1	Published	\N
aaf5895e-f90a-4309-b3bb-41623f124095	bfd36453-928d-4bf4-bc2f-7e070ed8d320	AiExamQueued	AiJob	43b2979b-6acb-4a0e-9c7e-f75ac0978314	{"id": "43b2979b-6acb-4a0e-9c7e-f75ac0978314"}	2026-12-14 22:05:57.61243+00	2026-12-14 22:06:02.942891+00	1	Published	\N
e7e71474-31d7-413c-97f1-3efe24c5a488	bfd36453-928d-4bf4-bc2f-7e070ed8d320	AiExamQueued	AiJob	2349c817-69a2-4537-b64d-86492bde5c9e	{"id": "2349c817-69a2-4537-b64d-86492bde5c9e"}	2026-12-14 22:38:30.171144+00	2026-12-14 22:38:34.518269+00	1	Published	\N
333542b1-e936-42df-a175-b956ac093708	bfd36453-928d-4bf4-bc2f-7e070ed8d320	AiExamQueued	AiJob	bdda7274-486e-4ea6-892e-778fcc2fc68b	{"id": "bdda7274-486e-4ea6-892e-778fcc2fc68b"}	2026-12-14 22:41:58.527188+00	2026-12-14 22:41:59.881428+00	1	Published	\N
b93682d2-b31a-4ad8-9206-0cb7cec9cde9	bfd36453-928d-4bf4-bc2f-7e070ed8d320	InvoiceIssued	Invoice	3bc425e5-3187-4875-bd96-ce837bf95164	{"id": "3bc425e5-3187-4875-bd96-ce837bf95164", "number": "INV-2026-000002", "totalAmount": 200}	2026-12-14 22:42:35.454719+00	2026-12-14 22:42:39.949763+00	1	Published	\N
b24024bc-3bd2-4610-9b87-fd69f796f889	bfd36453-928d-4bf4-bc2f-7e070ed8d320	PaymentCreated	Payment	5afcdf2d-9b1b-4362-9e95-23a151a7c9cd	{"id": "5afcdf2d-9b1b-4362-9e95-23a151a7c9cd", "amount": 200, "number": "PAY-2026-000002", "status": 2}	2026-12-14 22:42:35.558639+00	2026-12-14 22:42:39.949763+00	1	Published	\N
b2fc7f2c-9cc6-474a-ab83-735e1fca53bb	bfd36453-928d-4bf4-bc2f-7e070ed8d320	InvoiceIssued	Invoice	7cdf5dea-ff61-4fd5-b6c7-07f262522469	{"id": "7cdf5dea-ff61-4fd5-b6c7-07f262522469", "number": "INV-2026-000003", "totalAmount": 200}	2026-12-14 22:54:03.04267+00	2026-12-14 22:54:05.897728+00	1	Published	\N
4025cd79-6e34-487e-b037-d0528fb446bd	bfd36453-928d-4bf4-bc2f-7e070ed8d320	PaymentCreated	Payment	682506ed-b609-41e4-836a-d742cfc5154d	{"id": "682506ed-b609-41e4-836a-d742cfc5154d", "amount": 200, "number": "PAY-2026-000003", "status": 2}	2026-12-14 22:54:03.073267+00	2026-12-14 22:54:05.897728+00	1	Published	\N
4cb82711-1214-41e2-9d87-3f8658b62c77	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	InvoiceIssued	Invoice	8638802f-2e08-4fa5-bf21-b99ed13f52f2	{"id": "8638802f-2e08-4fa5-bf21-b99ed13f52f2", "number": "INV-2026-000003", "totalAmount": 600}	2026-12-14 23:39:58.029393+00	2026-12-14 23:40:02.635872+00	1	Published	\N
b3a271e9-2958-4066-80c1-a37b84f351ab	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	PaymentCreated	Payment	f85c782c-0d39-4f58-98ac-99d9c5149ef0	{"id": "f85c782c-0d39-4f58-98ac-99d9c5149ef0", "amount": 600, "number": "PAY-2026-000009", "status": 2}	2026-12-14 23:39:58.14886+00	2026-12-14 23:40:02.635872+00	1	Published	\N
8bcd7617-9d10-44b4-a812-a9032bd8afb3	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	InvoiceIssued	Invoice	d3819689-d489-4cc7-9eea-1314c9ed3535	{"id": "d3819689-d489-4cc7-9eea-1314c9ed3535", "number": "INV-2026-000004", "totalAmount": 600}	2026-12-14 23:40:28.451773+00	2026-12-14 23:40:32.690098+00	1	Published	\N
c273a8fd-91b9-4565-97ef-1dd2c089791b	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	PaymentCreated	Payment	24025af0-b73c-4377-a73a-46c05524355f	{"id": "24025af0-b73c-4377-a73a-46c05524355f", "amount": 600, "number": "PAY-2026-000010", "status": 2}	2026-12-14 23:40:28.476574+00	2026-12-14 23:40:32.690098+00	1	Published	\N
c27e6cdf-4427-49ce-886f-8a094257dc78	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	InvoiceIssued	Invoice	f8f4a4b5-2618-49c7-ad3d-e530b31d3911	{"id": "f8f4a4b5-2618-49c7-ad3d-e530b31d3911", "number": "INV-2026-000005", "totalAmount": 1}	2026-12-14 23:40:40.39894+00	2026-12-14 23:40:42.716181+00	1	Published	\N
d35a21e0-ced3-46fd-abcb-b673b6a92704	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	PaymentCreated	Payment	42f537ea-1fd8-4a95-8135-e2a9bb36cbcb	{"id": "42f537ea-1fd8-4a95-8135-e2a9bb36cbcb", "amount": 1, "number": "PAY-2026-000011", "status": 2}	2026-12-14 23:40:40.419715+00	2026-12-14 23:40:42.716181+00	1	Published	\N
6228f846-88b2-41fb-9296-77d1a246056f	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	PaymentCreated	Payment	4e385752-1f4d-4df4-b604-78db29c36f5f	{"id": "4e385752-1f4d-4df4-b604-78db29c36f5f", "amount": 450, "number": "PAY-2026-000012", "status": 2}	2026-12-14 23:45:53.507439+00	2026-12-14 23:45:58.045789+00	1	Published	\N
e4add401-7d05-4fab-80b2-f6feadf564f7	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	ExamApproved	Exam	3f75177c-2ef7-42a2-af2a-5426eca287a2	{"id": "3f75177c-2ef7-42a2-af2a-5426eca287a2", "title": "اختبار تجريبي سريع"}	2026-12-15 00:13:16.526015+00	2026-12-15 00:13:17.809318+00	1	Published	\N
e8521672-dbfa-4633-8a39-4fc3d8224f46	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	PaymentCreated	Payment	1fdd11df-743b-44c3-89f3-0c06ae96185d	{"id": "1fdd11df-743b-44c3-89f3-0c06ae96185d", "amount": 100, "number": "PAY-2026-000013", "status": 2}	2026-12-15 01:06:07.768082+00	\N	0	Pending	\N
\.


--
-- Data for Name: retention_policies; Type: TABLE DATA; Schema: platform; Owner: -
--

COPY platform.retention_policies (id, tenant_id, data_class, retention_months, enabled, created_at, updated_at) FROM stdin;
\.


--
-- Data for Name: retention_runs; Type: TABLE DATA; Schema: platform; Owner: -
--

COPY platform.retention_runs (id, tenant_id, data_class, dry_run, status, cutoff_at, affected_count, details_json, started_at, completed_at, run_by_user_id) FROM stdin;
\.


--
-- Data for Name: invoices; Type: TABLE DATA; Schema: subscriptions; Owner: -
--

COPY subscriptions.invoices (id, subscription_id, number, period_start, period_end, amount, currency, due_date, status, paid_at, provider_reference, tenant_id, created_at, updated_at) FROM stdin;
\.


--
-- Data for Name: plans; Type: TABLE DATA; Schema: subscriptions; Owner: -
--

COPY subscriptions.plans (id, code, name, monthly_price, currency, ai_monthly_quota, max_students, max_staff, is_active, created_at, updated_at) FROM stdin;
10000000-0000-0000-0000-000000000001	starter	Starter	0.00	EGP	50	200	2	t	2026-10-27 00:00:00+00	2026-10-27 00:00:00+00
10000000-0000-0000-0000-000000000002	center	Education Center	0.00	EGP	500	5000	25	t	2026-10-27 00:00:00+00	2026-10-27 00:00:00+00
\.


--
-- Data for Name: tenant_subscriptions; Type: TABLE DATA; Schema: subscriptions; Owner: -
--

COPY subscriptions.tenant_subscriptions (id, plan_id, status, current_period_start, current_period_end, grace_ends_at, next_billing_date, tenant_id, created_at, updated_at) FROM stdin;
ed003d2b-6531-41ef-a079-befdf155f8c3	10000000-0000-0000-0000-000000000001	Active	2026-12-06	2027-01-06	\N	2027-01-06	58936502-0f98-4c0d-8b0c-8042309a8caa	2026-12-06 23:05:33.579977+00	2026-12-06 23:05:33.667252+00
9d3eb019-3f3f-4a1c-bf25-4d8e2e8444d3	10000000-0000-0000-0000-000000000001	Active	2026-12-06	2027-01-06	\N	2027-01-06	fa4c63e0-1717-49cf-9b8c-33f5bbf106d9	2026-12-06 23:16:26.819546+00	2026-12-06 23:16:26.917278+00
d46ffd70-7629-4043-aa9b-5691a86bcf03	10000000-0000-0000-0000-000000000001	Active	2026-12-06	2027-01-06	\N	2027-01-06	81b3c467-c05a-4d38-b76c-e97f5b0de488	2026-12-06 23:17:33.886556+00	2026-12-06 23:17:35.515567+00
4b82464d-35b5-4434-92b7-4d4b684f97d1	10000000-0000-0000-0000-000000000001	Active	2026-12-08	2027-01-08	\N	2027-01-08	2a526a72-9dbd-4ed8-af3d-25bb38a9b8f7	2026-12-08 18:38:36.540068+00	2026-12-08 18:38:38.158222+00
1322b63c-33cd-4f41-bafb-33a8396a127b	10000000-0000-0000-0000-000000000001	Active	2026-12-08	2027-01-08	\N	2027-01-08	c693024d-4205-4da1-9479-20187cd2852d	2026-12-08 18:39:59.718412+00	2026-12-08 18:39:59.779895+00
fe48f182-08f0-4f04-89b2-174bff964aae	10000000-0000-0000-0000-000000000001	Active	2026-12-08	2027-01-08	\N	2027-01-08	c54629ce-850d-455d-b824-41a14c736df4	2026-12-08 18:41:37.08657+00	2026-12-08 18:41:37.15836+00
5462c9e5-62ce-42dd-956e-24a2fc75aa24	10000000-0000-0000-0000-000000000001	Active	2026-12-09	2027-01-09	\N	2027-01-09	7b6160bc-5076-4890-a2cb-438c0638509b	2026-12-09 01:02:53.012938+00	2026-12-09 01:02:54.118623+00
98641278-0c46-4b93-88f6-0cdd72fc3c94	10000000-0000-0000-0000-000000000001	Active	2026-12-09	2027-01-09	\N	2027-01-09	c3ae15cf-de71-4e5a-b5ef-a0f2def15ee6	2026-12-09 01:05:46.01088+00	2026-12-09 01:05:47.055602+00
dbaf7058-34a7-4957-b0fc-a63ac0c03297	10000000-0000-0000-0000-000000000001	Active	2026-12-09	2027-01-09	\N	2027-01-09	6909e33a-cff6-40e8-b4f8-f2b98e0c04f3	2026-12-09 01:06:15.965703+00	2026-12-09 01:06:16.04144+00
d0000000-dddd-4ddd-8ddd-dddddddddddd	10000000-0000-0000-0000-000000000001	Active	2026-12-09	2027-01-08	\N	2027-01-08	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 01:54:10.156477+00	2026-12-09 01:54:10.156477+00
d1111111-dddd-4ddd-8ddd-dddddddddddd	10000000-0000-0000-0000-000000000001	Active	2026-12-09	2027-01-08	\N	2027-01-08	a1111111-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 01:54:10.156477+00	2026-12-09 01:54:10.156477+00
1aaafb0d-0037-41b1-9194-0b4118ef4180	10000000-0000-0000-0000-000000000001	Active	2026-12-12	2027-01-12	\N	2027-01-12	55c274e5-d97e-45f4-8e02-7e7f10f2b583	2026-12-12 01:09:37.536712+00	2026-12-12 01:09:37.839949+00
1682ab68-16b0-4528-a80a-5067e608c205	10000000-0000-0000-0000-000000000001	Active	2026-12-14	2027-01-14	\N	2027-01-14	bfd36453-928d-4bf4-bc2f-7e070ed8d320	2026-12-14 22:02:47.705026+00	2026-12-14 22:02:48.032752+00
\.


--
-- Data for Name: invitations; Type: TABLE DATA; Schema: tenancy; Owner: -
--

COPY tenancy.invitations (id, email, normalized_email, token_hash, role, permissions, status, expires_at, invited_by_user_id, accepted_at, tenant_id, created_at, updated_at) FROM stdin;
\.


--
-- Data for Name: memberships; Type: TABLE DATA; Schema: tenancy; Owner: -
--

COPY tenancy.memberships (id, user_id, role, status, permissions_version, permissions, accepted_at, tenant_id, created_at, updated_at) FROM stdin;
a88b2dfb-2423-4d90-a33a-f68bc2674148	b2acff6f-372c-4b7b-9764-b218b65cf281	Owner	Active	1	["students.read", "students.roster.read", "students.parents.read", "students.write", "groups.read", "groups.write", "attendance.read", "attendance.write", "exams.read", "exams.write", "exams.grade", "exams.approve", "finance.read", "finance.write", "reports.read", "files.upload", "files.read", "content.read", "content.write", "alerts.read", "alerts.write", "ai.generate", "users.manage", "settings.manage", "notifications.send", "subscriptions.read"]	2026-12-06 23:05:33.579977+00	58936502-0f98-4c0d-8b0c-8042309a8caa	2026-12-06 23:05:33.579977+00	2026-12-06 23:05:33.667252+00
3ff2c2d7-a2f7-4069-94a1-315e70e5cb1d	fe4ef45b-7045-4176-930d-2148c77edf86	Owner	Active	1	["students.read", "students.roster.read", "students.parents.read", "students.write", "groups.read", "groups.write", "attendance.read", "attendance.write", "exams.read", "exams.write", "exams.grade", "exams.approve", "finance.read", "finance.write", "reports.read", "files.upload", "files.read", "content.read", "content.write", "alerts.read", "alerts.write", "ai.generate", "users.manage", "settings.manage", "notifications.send", "subscriptions.read"]	2026-12-06 23:16:26.819546+00	fa4c63e0-1717-49cf-9b8c-33f5bbf106d9	2026-12-06 23:16:26.819546+00	2026-12-06 23:16:26.917278+00
28b1e519-e0b7-43a7-bd08-f2daedb00bb8	44dedc9c-fc2e-4be6-a4f4-e3b9cf5ba9db	Owner	Active	1	["students.read", "students.roster.read", "students.parents.read", "students.write", "groups.read", "groups.write", "attendance.read", "attendance.write", "exams.read", "exams.write", "exams.grade", "exams.approve", "finance.read", "finance.write", "reports.read", "files.upload", "files.read", "content.read", "content.write", "alerts.read", "alerts.write", "ai.generate", "users.manage", "settings.manage", "notifications.send", "subscriptions.read"]	2026-12-06 23:17:33.886556+00	81b3c467-c05a-4d38-b76c-e97f5b0de488	2026-12-06 23:17:33.886556+00	2026-12-06 23:17:35.515567+00
2301dd91-634e-4ae9-9816-1b2a1e5f55c2	8ca004eb-9815-4b54-809d-0411c6aff01f	Owner	Active	1	["students.read", "students.roster.read", "students.parents.read", "students.write", "groups.read", "groups.write", "attendance.read", "attendance.write", "exams.read", "exams.write", "exams.grade", "exams.approve", "finance.read", "finance.write", "reports.read", "files.upload", "files.read", "content.read", "content.write", "alerts.read", "alerts.write", "ai.generate", "users.manage", "settings.manage", "notifications.send", "subscriptions.read"]	2026-12-08 18:38:36.540068+00	2a526a72-9dbd-4ed8-af3d-25bb38a9b8f7	2026-12-08 18:38:36.540068+00	2026-12-08 18:38:38.158222+00
9ad99b73-70a7-4363-b2c4-bc41cc3fb43b	afd701c5-9453-4626-b68a-b7bfe7f5f5ed	Owner	Active	1	["students.read", "students.roster.read", "students.parents.read", "students.write", "groups.read", "groups.write", "attendance.read", "attendance.write", "exams.read", "exams.write", "exams.grade", "exams.approve", "finance.read", "finance.write", "reports.read", "files.upload", "files.read", "content.read", "content.write", "alerts.read", "alerts.write", "ai.generate", "users.manage", "settings.manage", "notifications.send", "subscriptions.read"]	2026-12-08 18:39:59.718412+00	c693024d-4205-4da1-9479-20187cd2852d	2026-12-08 18:39:59.718412+00	2026-12-08 18:39:59.779895+00
9bb3a1b2-091d-4a66-a6ab-0bcbdcb8eba6	51989f8c-b1d1-45e1-89e0-776d5b020010	Owner	Active	1	["students.read", "students.roster.read", "students.parents.read", "students.write", "groups.read", "groups.write", "attendance.read", "attendance.write", "exams.read", "exams.write", "exams.grade", "exams.approve", "finance.read", "finance.write", "reports.read", "files.upload", "files.read", "content.read", "content.write", "alerts.read", "alerts.write", "ai.generate", "users.manage", "settings.manage", "notifications.send", "subscriptions.read"]	2026-12-08 18:41:37.08657+00	c54629ce-850d-455d-b824-41a14c736df4	2026-12-08 18:41:37.08657+00	2026-12-08 18:41:37.15836+00
855a4552-569e-49b0-8a15-4e8337babaec	42c45f31-b2e0-44e8-b827-d898bc9cea97	Owner	Active	1	["students.read", "students.roster.read", "students.parents.read", "students.write", "groups.read", "groups.write", "attendance.read", "attendance.write", "exams.read", "exams.write", "exams.grade", "exams.approve", "finance.read", "finance.write", "reports.read", "files.upload", "files.read", "content.read", "content.write", "alerts.read", "alerts.write", "ai.generate", "users.manage", "settings.manage", "notifications.send", "subscriptions.read"]	2026-12-09 01:02:53.012938+00	7b6160bc-5076-4890-a2cb-438c0638509b	2026-12-09 01:02:53.012938+00	2026-12-09 01:02:54.118623+00
22a2fd9d-9cfe-435a-9937-3bf0dd7af31b	2bb86f3a-d527-43b5-885a-34d0bc6ba079	Owner	Active	1	["students.read", "students.roster.read", "students.parents.read", "students.write", "groups.read", "groups.write", "attendance.read", "attendance.write", "exams.read", "exams.write", "exams.grade", "exams.approve", "finance.read", "finance.write", "reports.read", "files.upload", "files.read", "content.read", "content.write", "alerts.read", "alerts.write", "ai.generate", "users.manage", "settings.manage", "notifications.send", "subscriptions.read"]	2026-12-09 01:05:46.01088+00	c3ae15cf-de71-4e5a-b5ef-a0f2def15ee6	2026-12-09 01:05:46.01088+00	2026-12-09 01:05:47.055602+00
c9cc3c06-ecec-40f2-887b-2af4a2c2a006	1293d365-cf45-491b-9cad-f058391087bb	Owner	Active	1	["students.read", "students.roster.read", "students.parents.read", "students.write", "groups.read", "groups.write", "attendance.read", "attendance.write", "exams.read", "exams.write", "exams.grade", "exams.approve", "finance.read", "finance.write", "reports.read", "files.upload", "files.read", "content.read", "content.write", "alerts.read", "alerts.write", "ai.generate", "users.manage", "settings.manage", "notifications.send", "subscriptions.read"]	2026-12-09 01:06:15.965703+00	6909e33a-cff6-40e8-b4f8-f2b98e0c04f3	2026-12-09 01:06:15.965703+00	2026-12-09 01:06:16.04144+00
c1111111-cccc-4ccc-8ccc-cccccccccccc	b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb	Owner	Active	1	[]	2026-12-09 01:54:10.156477+00	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 01:54:10.156477+00	2026-12-09 01:54:10.156477+00
c2222222-cccc-4ccc-8ccc-cccccccccccc	b2222222-bbbb-4bbb-8bbb-bbbbbbbbbbbb	Teacher	Active	1	["groups.read", "students.roster.read", "attendance.read", "attendance.write", "exams.read", "exams.write", "exams.grade", "exams.approve", "files.read", "files.upload", "content.read", "content.write", "alerts.read", "alerts.write", "ai.generate"]	2026-12-09 01:54:10.156477+00	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 01:54:10.156477+00	2026-12-09 01:54:10.156477+00
c3333333-cccc-4ccc-8ccc-cccccccccccc	b3333333-bbbb-4bbb-8bbb-bbbbbbbbbbbb	Teacher	Active	1	["groups.read", "students.roster.read", "attendance.read", "attendance.write", "exams.read", "exams.write", "exams.grade", "exams.approve", "files.read", "files.upload", "content.read", "content.write", "alerts.read", "alerts.write", "ai.generate"]	2026-12-09 01:54:10.156477+00	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 01:54:10.156477+00	2026-12-09 01:54:10.156477+00
c6666666-cccc-4ccc-8ccc-cccccccccccc	b6666666-bbbb-4bbb-8bbb-bbbbbbbbbbbb	Owner	Active	1	[]	2026-12-09 01:54:10.156477+00	a1111111-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 01:54:10.156477+00	2026-12-09 01:54:10.156477+00
c7777777-cccc-4ccc-8ccc-cccccccccccc	b7777777-bbbb-4bbb-8bbb-bbbbbbbbbbbb	Student	Active	1	["groups.read", "content.read", "files.read", "files.upload", "exams.read", "ai.generate"]	2026-12-09 01:54:10.156477+00	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 01:54:10.156477+00	2026-12-09 01:54:10.156477+00
bd4fef94-4ced-495a-bc23-f082662ac02d	d0de21f8-03cb-4140-9d9f-7a5b9959d9e0	Owner	Active	1	["students.read", "students.roster.read", "students.parents.read", "students.write", "groups.read", "groups.write", "attendance.read", "attendance.write", "exams.read", "exams.write", "exams.grade", "exams.approve", "finance.read", "finance.write", "reports.read", "files.upload", "files.read", "content.read", "content.write", "alerts.read", "alerts.write", "ai.generate", "users.manage", "settings.manage", "notifications.send", "subscriptions.read"]	2026-12-12 01:09:37.536712+00	55c274e5-d97e-45f4-8e02-7e7f10f2b583	2026-12-12 01:09:37.536712+00	2026-12-12 01:09:37.839949+00
8610f7da-f454-4d7c-9367-114da237815f	d526387b-82b0-4d18-89ba-cf8043da9aba	Owner	Active	1	["students.read", "students.roster.read", "students.parents.read", "students.write", "groups.read", "groups.write", "attendance.read", "attendance.write", "exams.read", "exams.write", "exams.grade", "exams.approve", "finance.read", "finance.write", "reports.read", "files.upload", "files.read", "content.read", "content.write", "alerts.read", "alerts.write", "ai.generate", "users.manage", "settings.manage", "notifications.send", "subscriptions.read"]	2026-12-14 22:02:47.705026+00	bfd36453-928d-4bf4-bc2f-7e070ed8d320	2026-12-14 22:02:47.705026+00	2026-12-14 22:02:48.032752+00
c4444444-cccc-4ccc-8ccc-cccccccccccc	b4444444-bbbb-4bbb-8bbb-bbbbbbbbbbbb	Secretary	Active	1	["finance.read", "finance.write", "reports.read", "notifications.send", "alerts.read", "students.roster.read", "students.write", "groups.read"]	2026-12-09 01:54:10.156477+00	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 01:54:10.156477+00	2026-12-14 22:25:02.652013+00
c5555555-cccc-4ccc-8ccc-cccccccccccc	b5555555-bbbb-4bbb-8bbb-bbbbbbbbbbbb	Secretary	Active	1	["finance.read", "finance.write", "reports.read", "notifications.send", "alerts.read", "students.roster.read", "students.write", "groups.read"]	2026-12-09 01:54:10.156477+00	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 01:54:10.156477+00	2026-12-14 22:25:02.652013+00
\.


--
-- Data for Name: tenant_sequences; Type: TABLE DATA; Schema: tenancy; Owner: -
--

COPY tenancy.tenant_sequences (id, name, next_value, tenant_id, created_at, updated_at) FROM stdin;
0937f316-6a95-4125-b019-d84d1d1a859c	student	2	6909e33a-cff6-40e8-b4f8-f2b98e0c04f3	2026-12-09 01:08:25.793252+00	2026-12-09 01:08:25.793252+00
35c20805-f090-4280-b915-290c62e675a3	invoice	3	6909e33a-cff6-40e8-b4f8-f2b98e0c04f3	2026-12-09 01:44:00.231892+00	2026-12-09 01:44:01.683476+00
00262824-9e81-433f-ab80-5645eb984243	payment	3	6909e33a-cff6-40e8-b4f8-f2b98e0c04f3	2026-12-09 01:44:00.327911+00	2026-12-09 01:44:01.707417+00
561a8db2-a7fa-4ab5-9ff0-3b01b6acf357	invoice	4	bfd36453-928d-4bf4-bc2f-7e070ed8d320	2026-12-14 22:04:54.992689+00	2026-12-14 22:54:03.037938+00
cf22803b-427c-42d2-aecc-e8b7c6db5b30	payment	4	bfd36453-928d-4bf4-bc2f-7e070ed8d320	2026-12-14 22:04:55.108535+00	2026-12-14 22:54:03.065459+00
50beacb5-eb3d-4889-bb36-dafbbc75151f	invoice	6	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 03:35:40.900249+00	2026-12-14 23:40:40.395456+00
37542af3-5848-43e5-9f2e-3bc1489da56b	payment	14	aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	2026-12-09 01:57:59.437836+00	2026-12-15 01:06:07.655166+00
\.


--
-- Data for Name: tenants; Type: TABLE DATA; Schema: tenancy; Owner: -
--

COPY tenancy.tenants (id, name, slug, type, status, time_zone_id, academic_year_start_month, academic_year_start_day, created_at, updated_at) FROM stdin;
58936502-0f98-4c0d-8b0c-8042309a8caa	البدع	workspace-dd87706b	PrivateTeacher	Active	Africa/Cairo	9	1	2026-12-06 23:05:33.579977+00	2026-12-06 23:05:33.664515+00
fa4c63e0-1717-49cf-9b8c-33f5bbf106d9	كزكز	workspace-c0e6259c	PrivateTeacher	Active	Africa/Cairo	9	1	2026-12-06 23:16:26.819546+00	2026-12-06 23:16:26.914227+00
81b3c467-c05a-4d38-b76c-e97f5b0de488	سنتر الملفات	workspace-9a51a199	EducationCenter	Active	Africa/Cairo	9	1	2026-12-06 23:17:33.886556+00	2026-12-06 23:17:35.404866+00
2a526a72-9dbd-4ed8-af3d-25bb38a9b8f7	سنتر الدمج	workspace-d11f3741	EducationCenter	Active	Africa/Cairo	9	1	2026-12-08 18:38:36.540068+00	2026-12-08 18:38:38.041095+00
c693024d-4205-4da1-9479-20187cd2852d	سنتر فحص	workspace-8c7c87da	EducationCenter	Active	Africa/Cairo	9	1	2026-12-08 18:39:59.718412+00	2026-12-08 18:39:59.777446+00
c54629ce-850d-455d-b824-41a14c736df4	hhh — مساحة	hhh-20b2620b	PrivateTeacher	Active	Africa/Cairo	9	1	2026-12-08 18:41:37.08657+00	2026-12-08 18:41:37.156892+00
7b6160bc-5076-4890-a2cb-438c0638509b	سنتر كورس	workspace-6b75364d	EducationCenter	Active	Africa/Cairo	9	1	2026-12-09 01:02:53.012938+00	2026-12-09 01:02:54.030422+00
c3ae15cf-de71-4e5a-b5ef-a0f2def15ee6	سنتر النور	workspace-05825834	EducationCenter	Active	Africa/Cairo	9	1	2026-12-09 01:05:46.01088+00	2026-12-09 01:05:46.981496+00
6909e33a-cff6-40e8-b4f8-f2b98e0c04f3	youssef Aly — مساحة	youssef-aly-e8a00eb4	PrivateTeacher	Active	Africa/Cairo	9	1	2026-12-09 01:06:15.965703+00	2026-12-09 01:06:16.037337+00
aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa	سنتر الفاتح التعليمي	demo1-center	EducationCenter	Active	Africa/Cairo	9	1	2026-12-09 01:54:10.156477+00	2026-12-09 01:54:10.156477+00
a1111111-aaaa-4aaa-8aaa-aaaaaaaaaaaa	هشام عادل — معلم مستقل	demo1-solo	PrivateTeacher	Active	Africa/Cairo	9	1	2026-12-09 01:54:10.156477+00	2026-12-09 01:54:10.156477+00
55c274e5-d97e-45f4-8e02-7e7f10f2b583	kjgkj	kjgkj-d6034e7d	EducationCenter	Active	Africa/Cairo	9	1	2026-12-12 01:09:37.536712+00	2026-12-12 01:09:37.772356+00
bfd36453-928d-4bf4-bc2f-7e070ed8d320	عجوه	workspace-e3ee3778	EducationCenter	Active	Africa/Cairo	9	1	2026-12-14 22:02:47.705026+00	2026-12-14 22:02:47.917458+00
\.


--
-- Name: class_sessions a_k_class_sessions_tenant_id_id; Type: CONSTRAINT; Schema: academic; Owner: -
--

ALTER TABLE ONLY academic.class_sessions
    ADD CONSTRAINT a_k_class_sessions_tenant_id_id UNIQUE (tenant_id, id);


--
-- Name: groups a_k_groups_tenant_id_id; Type: CONSTRAINT; Schema: academic; Owner: -
--

ALTER TABLE ONLY academic.groups
    ADD CONSTRAINT a_k_groups_tenant_id_id UNIQUE (tenant_id, id);


--
-- Name: students a_k_students_tenant_id_id; Type: CONSTRAINT; Schema: academic; Owner: -
--

ALTER TABLE ONLY academic.students
    ADD CONSTRAINT a_k_students_tenant_id_id UNIQUE (tenant_id, id);


--
-- Name: assignment_submissions assignment_submissions_pkey; Type: CONSTRAINT; Schema: academic; Owner: -
--

ALTER TABLE ONLY academic.assignment_submissions
    ADD CONSTRAINT assignment_submissions_pkey PRIMARY KEY (id);


--
-- Name: class_sessions p_k_class_sessions; Type: CONSTRAINT; Schema: academic; Owner: -
--

ALTER TABLE ONLY academic.class_sessions
    ADD CONSTRAINT p_k_class_sessions PRIMARY KEY (id);


--
-- Name: enrollments p_k_enrollments; Type: CONSTRAINT; Schema: academic; Owner: -
--

ALTER TABLE ONLY academic.enrollments
    ADD CONSTRAINT p_k_enrollments PRIMARY KEY (id);


--
-- Name: group_announcements p_k_group_announcements; Type: CONSTRAINT; Schema: academic; Owner: -
--

ALTER TABLE ONLY academic.group_announcements
    ADD CONSTRAINT p_k_group_announcements PRIMARY KEY (id);


--
-- Name: group_assignments p_k_group_assignments; Type: CONSTRAINT; Schema: academic; Owner: -
--

ALTER TABLE ONLY academic.group_assignments
    ADD CONSTRAINT p_k_group_assignments PRIMARY KEY (id);


--
-- Name: group_operational_signals p_k_group_operational_signals; Type: CONSTRAINT; Schema: academic; Owner: -
--

ALTER TABLE ONLY academic.group_operational_signals
    ADD CONSTRAINT p_k_group_operational_signals PRIMARY KEY (id);


--
-- Name: groups p_k_groups; Type: CONSTRAINT; Schema: academic; Owner: -
--

ALTER TABLE ONLY academic.groups
    ADD CONSTRAINT p_k_groups PRIMARY KEY (id);


--
-- Name: students p_k_students; Type: CONSTRAINT; Schema: academic; Owner: -
--

ALTER TABLE ONLY academic.students
    ADD CONSTRAINT p_k_students PRIMARY KEY (id);


--
-- Name: attendance_records p_k_attendance_records; Type: CONSTRAINT; Schema: attendance; Owner: -
--

ALTER TABLE ONLY attendance.attendance_records
    ADD CONSTRAINT p_k_attendance_records PRIMARY KEY (id);


--
-- Name: exams a_k_exams_tenant_id_id; Type: CONSTRAINT; Schema: exams; Owner: -
--

ALTER TABLE ONLY exams.exams
    ADD CONSTRAINT a_k_exams_tenant_id_id UNIQUE (tenant_id, id);


--
-- Name: exam_marks p_k_exam_marks; Type: CONSTRAINT; Schema: exams; Owner: -
--

ALTER TABLE ONLY exams.exam_marks
    ADD CONSTRAINT p_k_exam_marks PRIMARY KEY (id);


--
-- Name: exam_print_assignments p_k_exam_print_assignments; Type: CONSTRAINT; Schema: exams; Owner: -
--

ALTER TABLE ONLY exams.exam_print_assignments
    ADD CONSTRAINT p_k_exam_print_assignments PRIMARY KEY (id);


--
-- Name: exam_questions p_k_exam_questions; Type: CONSTRAINT; Schema: exams; Owner: -
--

ALTER TABLE ONLY exams.exam_questions
    ADD CONSTRAINT p_k_exam_questions PRIMARY KEY (id);


--
-- Name: exam_submissions p_k_exam_submissions; Type: CONSTRAINT; Schema: exams; Owner: -
--

ALTER TABLE ONLY exams.exam_submissions
    ADD CONSTRAINT p_k_exam_submissions PRIMARY KEY (id);


--
-- Name: exams p_k_exams; Type: CONSTRAINT; Schema: exams; Owner: -
--

ALTER TABLE ONLY exams.exams
    ADD CONSTRAINT p_k_exams PRIMARY KEY (id);


--
-- Name: invoices a_k_invoices_tenant_id_id; Type: CONSTRAINT; Schema: finance; Owner: -
--

ALTER TABLE ONLY finance.invoices
    ADD CONSTRAINT a_k_invoices_tenant_id_id UNIQUE (tenant_id, id);


--
-- Name: payment_attempts a_k_payment_attempts_tenant_id_id; Type: CONSTRAINT; Schema: finance; Owner: -
--

ALTER TABLE ONLY finance.payment_attempts
    ADD CONSTRAINT a_k_payment_attempts_tenant_id_id UNIQUE (tenant_id, id);


--
-- Name: payments a_k_payments_tenant_id_id; Type: CONSTRAINT; Schema: finance; Owner: -
--

ALTER TABLE ONLY finance.payments
    ADD CONSTRAINT a_k_payments_tenant_id_id UNIQUE (tenant_id, id);


--
-- Name: expenses p_k_expenses; Type: CONSTRAINT; Schema: finance; Owner: -
--

ALTER TABLE ONLY finance.expenses
    ADD CONSTRAINT p_k_expenses PRIMARY KEY (id);


--
-- Name: invoice_lines p_k_invoice_lines; Type: CONSTRAINT; Schema: finance; Owner: -
--

ALTER TABLE ONLY finance.invoice_lines
    ADD CONSTRAINT p_k_invoice_lines PRIMARY KEY (id);


--
-- Name: invoices p_k_invoices; Type: CONSTRAINT; Schema: finance; Owner: -
--

ALTER TABLE ONLY finance.invoices
    ADD CONSTRAINT p_k_invoices PRIMARY KEY (id);


--
-- Name: payment_allocations p_k_payment_allocations; Type: CONSTRAINT; Schema: finance; Owner: -
--

ALTER TABLE ONLY finance.payment_allocations
    ADD CONSTRAINT p_k_payment_allocations PRIMARY KEY (id);


--
-- Name: payment_attempts p_k_payment_attempts; Type: CONSTRAINT; Schema: finance; Owner: -
--

ALTER TABLE ONLY finance.payment_attempts
    ADD CONSTRAINT p_k_payment_attempts PRIMARY KEY (id);


--
-- Name: payments p_k_payments; Type: CONSTRAINT; Schema: finance; Owner: -
--

ALTER TABLE ONLY finance.payments
    ADD CONSTRAINT p_k_payments PRIMARY KEY (id);


--
-- Name: receipts p_k_receipts; Type: CONSTRAINT; Schema: finance; Owner: -
--

ALTER TABLE ONLY finance.receipts
    ADD CONSTRAINT p_k_receipts PRIMARY KEY (id);


--
-- Name: reconciliation_records p_k_reconciliation_records; Type: CONSTRAINT; Schema: finance; Owner: -
--

ALTER TABLE ONLY finance.reconciliation_records
    ADD CONSTRAINT p_k_reconciliation_records PRIMARY KEY (id);


--
-- Name: reversal_allocations p_k_reversal_allocations; Type: CONSTRAINT; Schema: finance; Owner: -
--

ALTER TABLE ONLY finance.reversal_allocations
    ADD CONSTRAINT p_k_reversal_allocations PRIMARY KEY (id);


--
-- Name: reversals p_k_reversals; Type: CONSTRAINT; Schema: finance; Owner: -
--

ALTER TABLE ONLY finance.reversals
    ADD CONSTRAINT p_k_reversals PRIMARY KEY (id);


--
-- Name: access_token_denials p_k_access_token_denials; Type: CONSTRAINT; Schema: identity; Owner: -
--

ALTER TABLE ONLY identity.access_token_denials
    ADD CONSTRAINT p_k_access_token_denials PRIMARY KEY (id);


--
-- Name: email_verification_tokens p_k_email_verification_tokens; Type: CONSTRAINT; Schema: identity; Owner: -
--

ALTER TABLE ONLY identity.email_verification_tokens
    ADD CONSTRAINT p_k_email_verification_tokens PRIMARY KEY (id);


--
-- Name: password_reset_tokens p_k_password_reset_tokens; Type: CONSTRAINT; Schema: identity; Owner: -
--

ALTER TABLE ONLY identity.password_reset_tokens
    ADD CONSTRAINT p_k_password_reset_tokens PRIMARY KEY (id);


--
-- Name: platform_operators p_k_platform_operators; Type: CONSTRAINT; Schema: identity; Owner: -
--

ALTER TABLE ONLY identity.platform_operators
    ADD CONSTRAINT p_k_platform_operators PRIMARY KEY (id);


--
-- Name: refresh_tokens p_k_refresh_tokens; Type: CONSTRAINT; Schema: identity; Owner: -
--

ALTER TABLE ONLY identity.refresh_tokens
    ADD CONSTRAINT p_k_refresh_tokens PRIMARY KEY (id);


--
-- Name: sessions p_k_sessions; Type: CONSTRAINT; Schema: identity; Owner: -
--

ALTER TABLE ONLY identity.sessions
    ADD CONSTRAINT p_k_sessions PRIMARY KEY (id);


--
-- Name: users p_k_users; Type: CONSTRAINT; Schema: identity; Owner: -
--

ALTER TABLE ONLY identity.users
    ADD CONSTRAINT p_k_users PRIMARY KEY (id);


--
-- Name: webauthn_challenges p_k_webauthn_challenges; Type: CONSTRAINT; Schema: identity; Owner: -
--

ALTER TABLE ONLY identity.webauthn_challenges
    ADD CONSTRAINT p_k_webauthn_challenges PRIMARY KEY (id);


--
-- Name: webauthn_credentials p_k_webauthn_credentials; Type: CONSTRAINT; Schema: identity; Owner: -
--

ALTER TABLE ONLY identity.webauthn_credentials
    ADD CONSTRAINT p_k_webauthn_credentials PRIMARY KEY (id);


--
-- Name: ai_jobs a_k_ai_jobs_tenant_id_id; Type: CONSTRAINT; Schema: learning; Owner: -
--

ALTER TABLE ONLY learning.ai_jobs
    ADD CONSTRAINT a_k_ai_jobs_tenant_id_id UNIQUE (tenant_id, id);


--
-- Name: ai_jobs p_k_ai_jobs; Type: CONSTRAINT; Schema: learning; Owner: -
--

ALTER TABLE ONLY learning.ai_jobs
    ADD CONSTRAINT p_k_ai_jobs PRIMARY KEY (id);


--
-- Name: video_assets p_k_video_assets; Type: CONSTRAINT; Schema: learning; Owner: -
--

ALTER TABLE ONLY learning.video_assets
    ADD CONSTRAINT p_k_video_assets PRIMARY KEY (id);


--
-- Name: communication_preferences p_k_communication_preferences; Type: CONSTRAINT; Schema: notifications; Owner: -
--

ALTER TABLE ONLY notifications.communication_preferences
    ADD CONSTRAINT p_k_communication_preferences PRIMARY KEY (id);


--
-- Name: notifications p_k_notifications; Type: CONSTRAINT; Schema: notifications; Owner: -
--

ALTER TABLE ONLY notifications.notifications
    ADD CONSTRAINT p_k_notifications PRIMARY KEY (id);


--
-- Name: __ef_migrations_history PK___ef_migrations_history; Type: CONSTRAINT; Schema: platform; Owner: -
--

ALTER TABLE ONLY platform.__ef_migrations_history
    ADD CONSTRAINT "PK___ef_migrations_history" PRIMARY KEY ("MigrationId");


--
-- Name: file_objects a_k_file_objects_tenant_id_id; Type: CONSTRAINT; Schema: platform; Owner: -
--

ALTER TABLE ONLY platform.file_objects
    ADD CONSTRAINT a_k_file_objects_tenant_id_id UNIQUE (tenant_id, id);


--
-- Name: audit_logs p_k_audit_logs; Type: CONSTRAINT; Schema: platform; Owner: -
--

ALTER TABLE ONLY platform.audit_logs
    ADD CONSTRAINT p_k_audit_logs PRIMARY KEY (id);


--
-- Name: background_jobs p_k_background_jobs; Type: CONSTRAINT; Schema: platform; Owner: -
--

ALTER TABLE ONLY platform.background_jobs
    ADD CONSTRAINT p_k_background_jobs PRIMARY KEY (id);


--
-- Name: file_objects p_k_file_objects; Type: CONSTRAINT; Schema: platform; Owner: -
--

ALTER TABLE ONLY platform.file_objects
    ADD CONSTRAINT p_k_file_objects PRIMARY KEY (id);


--
-- Name: idempotency_records p_k_idempotency_records; Type: CONSTRAINT; Schema: platform; Owner: -
--

ALTER TABLE ONLY platform.idempotency_records
    ADD CONSTRAINT p_k_idempotency_records PRIMARY KEY (id);


--
-- Name: legal_holds p_k_legal_holds; Type: CONSTRAINT; Schema: platform; Owner: -
--

ALTER TABLE ONLY platform.legal_holds
    ADD CONSTRAINT p_k_legal_holds PRIMARY KEY (id);


--
-- Name: outbox_events p_k_outbox_events; Type: CONSTRAINT; Schema: platform; Owner: -
--

ALTER TABLE ONLY platform.outbox_events
    ADD CONSTRAINT p_k_outbox_events PRIMARY KEY (id);


--
-- Name: retention_policies p_k_retention_policies; Type: CONSTRAINT; Schema: platform; Owner: -
--

ALTER TABLE ONLY platform.retention_policies
    ADD CONSTRAINT p_k_retention_policies PRIMARY KEY (id);


--
-- Name: retention_runs p_k_retention_runs; Type: CONSTRAINT; Schema: platform; Owner: -
--

ALTER TABLE ONLY platform.retention_runs
    ADD CONSTRAINT p_k_retention_runs PRIMARY KEY (id);


--
-- Name: tenant_subscriptions a_k_tenant_subscriptions_tenant_id_id; Type: CONSTRAINT; Schema: subscriptions; Owner: -
--

ALTER TABLE ONLY subscriptions.tenant_subscriptions
    ADD CONSTRAINT a_k_tenant_subscriptions_tenant_id_id UNIQUE (tenant_id, id);


--
-- Name: invoices p_k_invoices; Type: CONSTRAINT; Schema: subscriptions; Owner: -
--

ALTER TABLE ONLY subscriptions.invoices
    ADD CONSTRAINT p_k_invoices PRIMARY KEY (id);


--
-- Name: plans p_k_plans; Type: CONSTRAINT; Schema: subscriptions; Owner: -
--

ALTER TABLE ONLY subscriptions.plans
    ADD CONSTRAINT p_k_plans PRIMARY KEY (id);


--
-- Name: tenant_subscriptions p_k_tenant_subscriptions; Type: CONSTRAINT; Schema: subscriptions; Owner: -
--

ALTER TABLE ONLY subscriptions.tenant_subscriptions
    ADD CONSTRAINT p_k_tenant_subscriptions PRIMARY KEY (id);


--
-- Name: memberships a_k_memberships_tenant_id_user_id; Type: CONSTRAINT; Schema: tenancy; Owner: -
--

ALTER TABLE ONLY tenancy.memberships
    ADD CONSTRAINT a_k_memberships_tenant_id_user_id UNIQUE (tenant_id, user_id);


--
-- Name: invitations p_k_invitations; Type: CONSTRAINT; Schema: tenancy; Owner: -
--

ALTER TABLE ONLY tenancy.invitations
    ADD CONSTRAINT p_k_invitations PRIMARY KEY (id);


--
-- Name: memberships p_k_memberships; Type: CONSTRAINT; Schema: tenancy; Owner: -
--

ALTER TABLE ONLY tenancy.memberships
    ADD CONSTRAINT p_k_memberships PRIMARY KEY (id);


--
-- Name: tenant_sequences p_k_tenant_sequences; Type: CONSTRAINT; Schema: tenancy; Owner: -
--

ALTER TABLE ONLY tenancy.tenant_sequences
    ADD CONSTRAINT p_k_tenant_sequences PRIMARY KEY (id);


--
-- Name: tenants p_k_tenants; Type: CONSTRAINT; Schema: tenancy; Owner: -
--

ALTER TABLE ONLY tenancy.tenants
    ADD CONSTRAINT p_k_tenants PRIMARY KEY (id);


--
-- Name: i_x_assignment_submissions_tenant_assignment_student; Type: INDEX; Schema: academic; Owner: -
--

CREATE UNIQUE INDEX i_x_assignment_submissions_tenant_assignment_student ON academic.assignment_submissions USING btree (tenant_id, assignment_id, student_id);


--
-- Name: i_x_class_sessions_tenant_id_group_id_starts_at; Type: INDEX; Schema: academic; Owner: -
--

CREATE INDEX i_x_class_sessions_tenant_id_group_id_starts_at ON academic.class_sessions USING btree (tenant_id, group_id, starts_at);


--
-- Name: i_x_enrollments_tenant_id_group_id_status; Type: INDEX; Schema: academic; Owner: -
--

CREATE INDEX i_x_enrollments_tenant_id_group_id_status ON academic.enrollments USING btree (tenant_id, group_id, status);


--
-- Name: i_x_enrollments_tenant_id_id; Type: INDEX; Schema: academic; Owner: -
--

CREATE UNIQUE INDEX i_x_enrollments_tenant_id_id ON academic.enrollments USING btree (tenant_id, id);


--
-- Name: i_x_enrollments_tenant_id_student_id_group_id; Type: INDEX; Schema: academic; Owner: -
--

CREATE UNIQUE INDEX i_x_enrollments_tenant_id_student_id_group_id ON academic.enrollments USING btree (tenant_id, student_id, group_id);


--
-- Name: i_x_group_announcements_tenant_id_group_id_published_at; Type: INDEX; Schema: academic; Owner: -
--

CREATE INDEX i_x_group_announcements_tenant_id_group_id_published_at ON academic.group_announcements USING btree (tenant_id, group_id, published_at);


--
-- Name: i_x_group_assignments_tenant_id_attachment_file_id; Type: INDEX; Schema: academic; Owner: -
--

CREATE INDEX i_x_group_assignments_tenant_id_attachment_file_id ON academic.group_assignments USING btree (tenant_id, attachment_file_id);


--
-- Name: i_x_group_assignments_tenant_id_group_id_due_on; Type: INDEX; Schema: academic; Owner: -
--

CREATE INDEX i_x_group_assignments_tenant_id_group_id_due_on ON academic.group_assignments USING btree (tenant_id, group_id, due_on);


--
-- Name: i_x_group_assignments_tenant_id_id; Type: INDEX; Schema: academic; Owner: -
--

CREATE UNIQUE INDEX i_x_group_assignments_tenant_id_id ON academic.group_assignments USING btree (tenant_id, id);


--
-- Name: i_x_group_assignments_tenant_id_linked_exam_id; Type: INDEX; Schema: academic; Owner: -
--

CREATE INDEX i_x_group_assignments_tenant_id_linked_exam_id ON academic.group_assignments USING btree (tenant_id, linked_exam_id);


--
-- Name: i_x_group_operational_signals_tenant_id_group_id_created_at; Type: INDEX; Schema: academic; Owner: -
--

CREATE INDEX i_x_group_operational_signals_tenant_id_group_id_created_at ON academic.group_operational_signals USING btree (tenant_id, group_id, created_at);


--
-- Name: i_x_group_operational_signals_tenant_id_student_id_resolved_at; Type: INDEX; Schema: academic; Owner: -
--

CREATE INDEX i_x_group_operational_signals_tenant_id_student_id_resolved_at ON academic.group_operational_signals USING btree (tenant_id, student_id, resolved_at);


--
-- Name: i_x_groups_tenant_id_status_name; Type: INDEX; Schema: academic; Owner: -
--

CREATE INDEX i_x_groups_tenant_id_status_name ON academic.groups USING btree (tenant_id, status, name);


--
-- Name: i_x_groups_tenant_id_teacher_id_status; Type: INDEX; Schema: academic; Owner: -
--

CREATE INDEX i_x_groups_tenant_id_teacher_id_status ON academic.groups USING btree (tenant_id, teacher_id, status);


--
-- Name: i_x_students_tenant_id_status_full_name; Type: INDEX; Schema: academic; Owner: -
--

CREATE INDEX i_x_students_tenant_id_status_full_name ON academic.students USING btree (tenant_id, status, full_name);


--
-- Name: i_x_students_tenant_id_student_code; Type: INDEX; Schema: academic; Owner: -
--

CREATE UNIQUE INDEX i_x_students_tenant_id_student_code ON academic.students USING btree (tenant_id, student_code);


--
-- Name: i_x_attendance_records_tenant_id_class_session_id_student_id; Type: INDEX; Schema: attendance; Owner: -
--

CREATE UNIQUE INDEX i_x_attendance_records_tenant_id_class_session_id_student_id ON attendance.attendance_records USING btree (tenant_id, class_session_id, student_id);


--
-- Name: i_x_attendance_records_tenant_id_id; Type: INDEX; Schema: attendance; Owner: -
--

CREATE UNIQUE INDEX i_x_attendance_records_tenant_id_id ON attendance.attendance_records USING btree (tenant_id, id);


--
-- Name: i_x_attendance_records_tenant_id_student_id_recorded_at; Type: INDEX; Schema: attendance; Owner: -
--

CREATE INDEX i_x_attendance_records_tenant_id_student_id_recorded_at ON attendance.attendance_records USING btree (tenant_id, student_id, recorded_at);


--
-- Name: i_x_exam_marks_tenant_id_exam_id_student_id; Type: INDEX; Schema: exams; Owner: -
--

CREATE UNIQUE INDEX i_x_exam_marks_tenant_id_exam_id_student_id ON exams.exam_marks USING btree (tenant_id, exam_id, student_id);


--
-- Name: i_x_exam_marks_tenant_id_id; Type: INDEX; Schema: exams; Owner: -
--

CREATE UNIQUE INDEX i_x_exam_marks_tenant_id_id ON exams.exam_marks USING btree (tenant_id, id);


--
-- Name: i_x_exam_marks_tenant_id_student_id; Type: INDEX; Schema: exams; Owner: -
--

CREATE INDEX i_x_exam_marks_tenant_id_student_id ON exams.exam_marks USING btree (tenant_id, student_id);


--
-- Name: i_x_exam_print_assignments_tenant_id_exam_id_student_id; Type: INDEX; Schema: exams; Owner: -
--

CREATE UNIQUE INDEX i_x_exam_print_assignments_tenant_id_exam_id_student_id ON exams.exam_print_assignments USING btree (tenant_id, exam_id, student_id);


--
-- Name: i_x_exam_print_assignments_tenant_id_id; Type: INDEX; Schema: exams; Owner: -
--

CREATE UNIQUE INDEX i_x_exam_print_assignments_tenant_id_id ON exams.exam_print_assignments USING btree (tenant_id, id);


--
-- Name: i_x_exam_print_assignments_tenant_id_student_id; Type: INDEX; Schema: exams; Owner: -
--

CREATE INDEX i_x_exam_print_assignments_tenant_id_student_id ON exams.exam_print_assignments USING btree (tenant_id, student_id);


--
-- Name: i_x_exam_print_assignments_token_hash; Type: INDEX; Schema: exams; Owner: -
--

CREATE UNIQUE INDEX i_x_exam_print_assignments_token_hash ON exams.exam_print_assignments USING btree (token_hash);


--
-- Name: i_x_exam_questions_tenant_id_exam_id_sort_order; Type: INDEX; Schema: exams; Owner: -
--

CREATE UNIQUE INDEX i_x_exam_questions_tenant_id_exam_id_sort_order ON exams.exam_questions USING btree (tenant_id, exam_id, sort_order);


--
-- Name: i_x_exam_questions_tenant_id_id; Type: INDEX; Schema: exams; Owner: -
--

CREATE UNIQUE INDEX i_x_exam_questions_tenant_id_id ON exams.exam_questions USING btree (tenant_id, id);


--
-- Name: i_x_exam_submissions_tenant_id_exam_id_student_id; Type: INDEX; Schema: exams; Owner: -
--

CREATE UNIQUE INDEX i_x_exam_submissions_tenant_id_exam_id_student_id ON exams.exam_submissions USING btree (tenant_id, exam_id, student_id);


--
-- Name: i_x_exam_submissions_tenant_id_id; Type: INDEX; Schema: exams; Owner: -
--

CREATE UNIQUE INDEX i_x_exam_submissions_tenant_id_id ON exams.exam_submissions USING btree (tenant_id, id);


--
-- Name: i_x_exam_submissions_tenant_id_student_id; Type: INDEX; Schema: exams; Owner: -
--

CREATE INDEX i_x_exam_submissions_tenant_id_student_id ON exams.exam_submissions USING btree (tenant_id, student_id);


--
-- Name: i_x_exams_tenant_id_ai_job_id; Type: INDEX; Schema: exams; Owner: -
--

CREATE INDEX i_x_exams_tenant_id_ai_job_id ON exams.exams USING btree (tenant_id, ai_job_id);


--
-- Name: i_x_exams_tenant_id_group_id_status; Type: INDEX; Schema: exams; Owner: -
--

CREATE INDEX i_x_exams_tenant_id_group_id_status ON exams.exams USING btree (tenant_id, group_id, status);


--
-- Name: i_x_expenses_tenant_id_expense_date; Type: INDEX; Schema: finance; Owner: -
--

CREATE INDEX i_x_expenses_tenant_id_expense_date ON finance.expenses USING btree (tenant_id, expense_date);


--
-- Name: i_x_expenses_tenant_id_id; Type: INDEX; Schema: finance; Owner: -
--

CREATE UNIQUE INDEX i_x_expenses_tenant_id_id ON finance.expenses USING btree (tenant_id, id);


--
-- Name: i_x_invoice_lines_tenant_id_id; Type: INDEX; Schema: finance; Owner: -
--

CREATE UNIQUE INDEX i_x_invoice_lines_tenant_id_id ON finance.invoice_lines USING btree (tenant_id, id);


--
-- Name: i_x_invoice_lines_tenant_id_invoice_id_sort_order; Type: INDEX; Schema: finance; Owner: -
--

CREATE UNIQUE INDEX i_x_invoice_lines_tenant_id_invoice_id_sort_order ON finance.invoice_lines USING btree (tenant_id, invoice_id, sort_order);


--
-- Name: i_x_invoices_tenant_id_due_date; Type: INDEX; Schema: finance; Owner: -
--

CREATE INDEX i_x_invoices_tenant_id_due_date ON finance.invoices USING btree (tenant_id, due_date);


--
-- Name: i_x_invoices_tenant_id_group_id; Type: INDEX; Schema: finance; Owner: -
--

CREATE INDEX i_x_invoices_tenant_id_group_id ON finance.invoices USING btree (tenant_id, group_id);


--
-- Name: i_x_invoices_tenant_id_issue_date; Type: INDEX; Schema: finance; Owner: -
--

CREATE INDEX i_x_invoices_tenant_id_issue_date ON finance.invoices USING btree (tenant_id, issue_date);


--
-- Name: i_x_invoices_tenant_id_number; Type: INDEX; Schema: finance; Owner: -
--

CREATE UNIQUE INDEX i_x_invoices_tenant_id_number ON finance.invoices USING btree (tenant_id, number);


--
-- Name: i_x_invoices_tenant_id_status_due_date; Type: INDEX; Schema: finance; Owner: -
--

CREATE INDEX i_x_invoices_tenant_id_status_due_date ON finance.invoices USING btree (tenant_id, status, due_date);


--
-- Name: i_x_invoices_tenant_id_student_id_status; Type: INDEX; Schema: finance; Owner: -
--

CREATE INDEX i_x_invoices_tenant_id_student_id_status ON finance.invoices USING btree (tenant_id, student_id, status);


--
-- Name: i_x_payment_allocations_tenant_id_id; Type: INDEX; Schema: finance; Owner: -
--

CREATE UNIQUE INDEX i_x_payment_allocations_tenant_id_id ON finance.payment_allocations USING btree (tenant_id, id);


--
-- Name: i_x_payment_allocations_tenant_id_invoice_id; Type: INDEX; Schema: finance; Owner: -
--

CREATE INDEX i_x_payment_allocations_tenant_id_invoice_id ON finance.payment_allocations USING btree (tenant_id, invoice_id);


--
-- Name: i_x_payment_allocations_tenant_id_payment_id_invoice_id; Type: INDEX; Schema: finance; Owner: -
--

CREATE UNIQUE INDEX i_x_payment_allocations_tenant_id_payment_id_invoice_id ON finance.payment_allocations USING btree (tenant_id, payment_id, invoice_id);


--
-- Name: i_x_payment_attempts_provider_provider_order_id; Type: INDEX; Schema: finance; Owner: -
--

CREATE INDEX i_x_payment_attempts_provider_provider_order_id ON finance.payment_attempts USING btree (provider, provider_order_id);


--
-- Name: i_x_payment_attempts_provider_status_updated_at; Type: INDEX; Schema: finance; Owner: -
--

CREATE INDEX i_x_payment_attempts_provider_status_updated_at ON finance.payment_attempts USING btree (provider, status, updated_at);


--
-- Name: i_x_payment_attempts_tenant_id_payment_id; Type: INDEX; Schema: finance; Owner: -
--

CREATE INDEX i_x_payment_attempts_tenant_id_payment_id ON finance.payment_attempts USING btree (tenant_id, payment_id);


--
-- Name: i_x_payment_attempts_tenant_id_provider_provider_order_id; Type: INDEX; Schema: finance; Owner: -
--

CREATE UNIQUE INDEX i_x_payment_attempts_tenant_id_provider_provider_order_id ON finance.payment_attempts USING btree (tenant_id, provider, provider_order_id);


--
-- Name: i_x_payments_tenant_id_idempotency_key; Type: INDEX; Schema: finance; Owner: -
--

CREATE UNIQUE INDEX i_x_payments_tenant_id_idempotency_key ON finance.payments USING btree (tenant_id, idempotency_key);


--
-- Name: i_x_payments_tenant_id_number; Type: INDEX; Schema: finance; Owner: -
--

CREATE UNIQUE INDEX i_x_payments_tenant_id_number ON finance.payments USING btree (tenant_id, number);


--
-- Name: i_x_payments_tenant_id_paid_at; Type: INDEX; Schema: finance; Owner: -
--

CREATE INDEX i_x_payments_tenant_id_paid_at ON finance.payments USING btree (tenant_id, paid_at);


--
-- Name: i_x_payments_tenant_id_student_id_status; Type: INDEX; Schema: finance; Owner: -
--

CREATE INDEX i_x_payments_tenant_id_student_id_status ON finance.payments USING btree (tenant_id, student_id, status);


--
-- Name: i_x_receipts_tenant_id_id; Type: INDEX; Schema: finance; Owner: -
--

CREATE UNIQUE INDEX i_x_receipts_tenant_id_id ON finance.receipts USING btree (tenant_id, id);


--
-- Name: i_x_receipts_tenant_id_payment_id; Type: INDEX; Schema: finance; Owner: -
--

CREATE UNIQUE INDEX i_x_receipts_tenant_id_payment_id ON finance.receipts USING btree (tenant_id, payment_id);


--
-- Name: i_x_receipts_tenant_id_receipt_number; Type: INDEX; Schema: finance; Owner: -
--

CREATE UNIQUE INDEX i_x_receipts_tenant_id_receipt_number ON finance.receipts USING btree (tenant_id, receipt_number);


--
-- Name: i_x_reconciliation_records_tenant_id_id; Type: INDEX; Schema: finance; Owner: -
--

CREATE UNIQUE INDEX i_x_reconciliation_records_tenant_id_id ON finance.reconciliation_records USING btree (tenant_id, id);


--
-- Name: i_x_reconciliation_records_tenant_id_payment_attempt_id; Type: INDEX; Schema: finance; Owner: -
--

CREATE INDEX i_x_reconciliation_records_tenant_id_payment_attempt_id ON finance.reconciliation_records USING btree (tenant_id, payment_attempt_id);


--
-- Name: i_x_reconciliation_records_tenant_id_payment_id; Type: INDEX; Schema: finance; Owner: -
--

CREATE INDEX i_x_reconciliation_records_tenant_id_payment_id ON finance.reconciliation_records USING btree (tenant_id, payment_id);


--
-- Name: i_x_reconciliation_records_tenant_id_provider_provider_event_id; Type: INDEX; Schema: finance; Owner: -
--

CREATE UNIQUE INDEX i_x_reconciliation_records_tenant_id_provider_provider_event_id ON finance.reconciliation_records USING btree (tenant_id, provider, provider_event_id);


--
-- Name: i_x_reversal_allocations_payment_allocation_id; Type: INDEX; Schema: finance; Owner: -
--

CREATE INDEX i_x_reversal_allocations_payment_allocation_id ON finance.reversal_allocations USING btree (payment_allocation_id);


--
-- Name: i_x_reversal_allocations_reversal_id; Type: INDEX; Schema: finance; Owner: -
--

CREATE INDEX i_x_reversal_allocations_reversal_id ON finance.reversal_allocations USING btree (reversal_id);


--
-- Name: i_x_reversal_allocations_tenant_id_reversal_id_payment_allocati; Type: INDEX; Schema: finance; Owner: -
--

CREATE UNIQUE INDEX i_x_reversal_allocations_tenant_id_reversal_id_payment_allocati ON finance.reversal_allocations USING btree (tenant_id, reversal_id, payment_allocation_id);


--
-- Name: i_x_reversals_tenant_id_created_at; Type: INDEX; Schema: finance; Owner: -
--

CREATE INDEX i_x_reversals_tenant_id_created_at ON finance.reversals USING btree (tenant_id, created_at);


--
-- Name: i_x_reversals_tenant_id_id; Type: INDEX; Schema: finance; Owner: -
--

CREATE UNIQUE INDEX i_x_reversals_tenant_id_id ON finance.reversals USING btree (tenant_id, id);


--
-- Name: i_x_reversals_tenant_id_idempotency_key; Type: INDEX; Schema: finance; Owner: -
--

CREATE UNIQUE INDEX i_x_reversals_tenant_id_idempotency_key ON finance.reversals USING btree (tenant_id, idempotency_key) WHERE (idempotency_key IS NOT NULL);


--
-- Name: i_x_reversals_tenant_id_invoice_id; Type: INDEX; Schema: finance; Owner: -
--

CREATE INDEX i_x_reversals_tenant_id_invoice_id ON finance.reversals USING btree (tenant_id, invoice_id);


--
-- Name: i_x_reversals_tenant_id_payment_id; Type: INDEX; Schema: finance; Owner: -
--

CREATE INDEX i_x_reversals_tenant_id_payment_id ON finance.reversals USING btree (tenant_id, payment_id);


--
-- Name: i_x_access_token_denials_expires_at; Type: INDEX; Schema: identity; Owner: -
--

CREATE INDEX i_x_access_token_denials_expires_at ON identity.access_token_denials USING btree (expires_at);


--
-- Name: i_x_access_token_denials_jti; Type: INDEX; Schema: identity; Owner: -
--

CREATE UNIQUE INDEX i_x_access_token_denials_jti ON identity.access_token_denials USING btree (jti);


--
-- Name: i_x_access_token_denials_user_id; Type: INDEX; Schema: identity; Owner: -
--

CREATE INDEX i_x_access_token_denials_user_id ON identity.access_token_denials USING btree (user_id);


--
-- Name: i_x_email_verification_tokens_token_hash; Type: INDEX; Schema: identity; Owner: -
--

CREATE UNIQUE INDEX i_x_email_verification_tokens_token_hash ON identity.email_verification_tokens USING btree (token_hash);


--
-- Name: i_x_password_reset_tokens_token_hash; Type: INDEX; Schema: identity; Owner: -
--

CREATE UNIQUE INDEX i_x_password_reset_tokens_token_hash ON identity.password_reset_tokens USING btree (token_hash);


--
-- Name: i_x_password_reset_tokens_user_id; Type: INDEX; Schema: identity; Owner: -
--

CREATE INDEX i_x_password_reset_tokens_user_id ON identity.password_reset_tokens USING btree (user_id);


--
-- Name: i_x_platform_operators_user_id; Type: INDEX; Schema: identity; Owner: -
--

CREATE UNIQUE INDEX i_x_platform_operators_user_id ON identity.platform_operators USING btree (user_id);


--
-- Name: i_x_refresh_tokens_expires_at; Type: INDEX; Schema: identity; Owner: -
--

CREATE INDEX i_x_refresh_tokens_expires_at ON identity.refresh_tokens USING btree (expires_at);


--
-- Name: i_x_refresh_tokens_session_id; Type: INDEX; Schema: identity; Owner: -
--

CREATE INDEX i_x_refresh_tokens_session_id ON identity.refresh_tokens USING btree (session_id);


--
-- Name: i_x_refresh_tokens_token_hash; Type: INDEX; Schema: identity; Owner: -
--

CREATE UNIQUE INDEX i_x_refresh_tokens_token_hash ON identity.refresh_tokens USING btree (token_hash);


--
-- Name: i_x_refresh_tokens_user_id; Type: INDEX; Schema: identity; Owner: -
--

CREATE INDEX i_x_refresh_tokens_user_id ON identity.refresh_tokens USING btree (user_id);


--
-- Name: i_x_sessions_active_tenant_id; Type: INDEX; Schema: identity; Owner: -
--

CREATE INDEX i_x_sessions_active_tenant_id ON identity.sessions USING btree (active_tenant_id);


--
-- Name: i_x_sessions_expires_at; Type: INDEX; Schema: identity; Owner: -
--

CREATE INDEX i_x_sessions_expires_at ON identity.sessions USING btree (expires_at);


--
-- Name: i_x_sessions_token_hash; Type: INDEX; Schema: identity; Owner: -
--

CREATE UNIQUE INDEX i_x_sessions_token_hash ON identity.sessions USING btree (token_hash);


--
-- Name: i_x_sessions_user_id; Type: INDEX; Schema: identity; Owner: -
--

CREATE INDEX i_x_sessions_user_id ON identity.sessions USING btree (user_id);


--
-- Name: i_x_users_normalized_email; Type: INDEX; Schema: identity; Owner: -
--

CREATE UNIQUE INDEX i_x_users_normalized_email ON identity.users USING btree (normalized_email);


--
-- Name: i_x_webauthn_challenges_expires_at; Type: INDEX; Schema: identity; Owner: -
--

CREATE INDEX i_x_webauthn_challenges_expires_at ON identity.webauthn_challenges USING btree (expires_at);


--
-- Name: i_x_webauthn_challenges_pending_token_hash; Type: INDEX; Schema: identity; Owner: -
--

CREATE UNIQUE INDEX i_x_webauthn_challenges_pending_token_hash ON identity.webauthn_challenges USING btree (pending_token_hash);


--
-- Name: i_x_webauthn_challenges_user_id; Type: INDEX; Schema: identity; Owner: -
--

CREATE INDEX i_x_webauthn_challenges_user_id ON identity.webauthn_challenges USING btree (user_id);


--
-- Name: i_x_webauthn_credentials_credential_id; Type: INDEX; Schema: identity; Owner: -
--

CREATE UNIQUE INDEX i_x_webauthn_credentials_credential_id ON identity.webauthn_credentials USING btree (credential_id);


--
-- Name: i_x_webauthn_credentials_user_id; Type: INDEX; Schema: identity; Owner: -
--

CREATE INDEX i_x_webauthn_credentials_user_id ON identity.webauthn_credentials USING btree (user_id);


--
-- Name: i_x_ai_jobs_tenant_id_group_id_created_at; Type: INDEX; Schema: learning; Owner: -
--

CREATE INDEX i_x_ai_jobs_tenant_id_group_id_created_at ON learning.ai_jobs USING btree (tenant_id, group_id, created_at);


--
-- Name: i_x_ai_jobs_tenant_id_retention_delete_after; Type: INDEX; Schema: learning; Owner: -
--

CREATE INDEX i_x_ai_jobs_tenant_id_retention_delete_after ON learning.ai_jobs USING btree (tenant_id, retention_delete_after);


--
-- Name: i_x_ai_jobs_tenant_id_status_created_at; Type: INDEX; Schema: learning; Owner: -
--

CREATE INDEX i_x_ai_jobs_tenant_id_status_created_at ON learning.ai_jobs USING btree (tenant_id, status, created_at);


--
-- Name: i_x_video_assets_tenant_id_file_object_id; Type: INDEX; Schema: learning; Owner: -
--

CREATE INDEX i_x_video_assets_tenant_id_file_object_id ON learning.video_assets USING btree (tenant_id, file_object_id);


--
-- Name: i_x_video_assets_tenant_id_group_id; Type: INDEX; Schema: learning; Owner: -
--

CREATE INDEX i_x_video_assets_tenant_id_group_id ON learning.video_assets USING btree (tenant_id, group_id);


--
-- Name: i_x_video_assets_tenant_id_id; Type: INDEX; Schema: learning; Owner: -
--

CREATE UNIQUE INDEX i_x_video_assets_tenant_id_id ON learning.video_assets USING btree (tenant_id, id);


--
-- Name: i_x_communication_preferences_tenant_id_id; Type: INDEX; Schema: notifications; Owner: -
--

CREATE UNIQUE INDEX i_x_communication_preferences_tenant_id_id ON notifications.communication_preferences USING btree (tenant_id, id);


--
-- Name: i_x_communication_preferences_tenant_id_student_id_channel; Type: INDEX; Schema: notifications; Owner: -
--

CREATE UNIQUE INDEX i_x_communication_preferences_tenant_id_student_id_channel ON notifications.communication_preferences USING btree (tenant_id, student_id, channel);


--
-- Name: i_x_notifications_tenant_id_id; Type: INDEX; Schema: notifications; Owner: -
--

CREATE UNIQUE INDEX i_x_notifications_tenant_id_id ON notifications.notifications USING btree (tenant_id, id);


--
-- Name: i_x_notifications_tenant_id_status_created_at; Type: INDEX; Schema: notifications; Owner: -
--

CREATE INDEX i_x_notifications_tenant_id_status_created_at ON notifications.notifications USING btree (tenant_id, status, created_at);


--
-- Name: i_x_notifications_tenant_id_student_id_channel_created_at; Type: INDEX; Schema: notifications; Owner: -
--

CREATE INDEX i_x_notifications_tenant_id_student_id_channel_created_at ON notifications.notifications USING btree (tenant_id, student_id, channel, created_at);


--
-- Name: i_x_audit_logs_actor_user_id_created_at; Type: INDEX; Schema: platform; Owner: -
--

CREATE INDEX i_x_audit_logs_actor_user_id_created_at ON platform.audit_logs USING btree (actor_user_id, created_at);


--
-- Name: i_x_audit_logs_tenant_id_created_at; Type: INDEX; Schema: platform; Owner: -
--

CREATE INDEX i_x_audit_logs_tenant_id_created_at ON platform.audit_logs USING btree (tenant_id, created_at);


--
-- Name: i_x_background_jobs_status_locked_until; Type: INDEX; Schema: platform; Owner: -
--

CREATE INDEX i_x_background_jobs_status_locked_until ON platform.background_jobs USING btree (status, locked_until);


--
-- Name: i_x_background_jobs_status_scheduled_at_next_attempt_at; Type: INDEX; Schema: platform; Owner: -
--

CREATE INDEX i_x_background_jobs_status_scheduled_at_next_attempt_at ON platform.background_jobs USING btree (status, scheduled_at, next_attempt_at);


--
-- Name: i_x_background_jobs_tenant_id_id; Type: INDEX; Schema: platform; Owner: -
--

CREATE INDEX i_x_background_jobs_tenant_id_id ON platform.background_jobs USING btree (tenant_id, id);


--
-- Name: i_x_background_jobs_tenant_id_idempotency_key; Type: INDEX; Schema: platform; Owner: -
--

CREATE INDEX i_x_background_jobs_tenant_id_idempotency_key ON platform.background_jobs USING btree (tenant_id, idempotency_key);


--
-- Name: i_x_file_objects_tenant_id_bucket_object_key; Type: INDEX; Schema: platform; Owner: -
--

CREATE UNIQUE INDEX i_x_file_objects_tenant_id_bucket_object_key ON platform.file_objects USING btree (tenant_id, bucket, object_key);


--
-- Name: i_x_file_objects_tenant_id_group_id; Type: INDEX; Schema: platform; Owner: -
--

CREATE INDEX i_x_file_objects_tenant_id_group_id ON platform.file_objects USING btree (tenant_id, group_id);


--
-- Name: i_x_idempotency_records_expires_at; Type: INDEX; Schema: platform; Owner: -
--

CREATE INDEX i_x_idempotency_records_expires_at ON platform.idempotency_records USING btree (expires_at);


--
-- Name: i_x_idempotency_records_tenant_id_key_endpoint; Type: INDEX; Schema: platform; Owner: -
--

CREATE UNIQUE INDEX i_x_idempotency_records_tenant_id_key_endpoint ON platform.idempotency_records USING btree (tenant_id, key, endpoint);


--
-- Name: i_x_legal_holds_tenant_id_entity_type_entity_id; Type: INDEX; Schema: platform; Owner: -
--

CREATE INDEX i_x_legal_holds_tenant_id_entity_type_entity_id ON platform.legal_holds USING btree (tenant_id, entity_type, entity_id);


--
-- Name: i_x_outbox_events_status_occurred_at; Type: INDEX; Schema: platform; Owner: -
--

CREATE INDEX i_x_outbox_events_status_occurred_at ON platform.outbox_events USING btree (status, occurred_at);


--
-- Name: i_x_outbox_events_tenant_id_occurred_at; Type: INDEX; Schema: platform; Owner: -
--

CREATE INDEX i_x_outbox_events_tenant_id_occurred_at ON platform.outbox_events USING btree (tenant_id, occurred_at);


--
-- Name: i_x_retention_policies_tenant_id_data_class; Type: INDEX; Schema: platform; Owner: -
--

CREATE INDEX i_x_retention_policies_tenant_id_data_class ON platform.retention_policies USING btree (tenant_id, data_class);


--
-- Name: i_x_retention_runs_tenant_id_started_at; Type: INDEX; Schema: platform; Owner: -
--

CREATE INDEX i_x_retention_runs_tenant_id_started_at ON platform.retention_runs USING btree (tenant_id, started_at);


--
-- Name: i_x_invoices_tenant_id_id; Type: INDEX; Schema: subscriptions; Owner: -
--

CREATE UNIQUE INDEX i_x_invoices_tenant_id_id ON subscriptions.invoices USING btree (tenant_id, id);


--
-- Name: i_x_invoices_tenant_id_number; Type: INDEX; Schema: subscriptions; Owner: -
--

CREATE UNIQUE INDEX i_x_invoices_tenant_id_number ON subscriptions.invoices USING btree (tenant_id, number);


--
-- Name: i_x_invoices_tenant_id_subscription_id; Type: INDEX; Schema: subscriptions; Owner: -
--

CREATE INDEX i_x_invoices_tenant_id_subscription_id ON subscriptions.invoices USING btree (tenant_id, subscription_id);


--
-- Name: i_x_plans_code; Type: INDEX; Schema: subscriptions; Owner: -
--

CREATE UNIQUE INDEX i_x_plans_code ON subscriptions.plans USING btree (code);


--
-- Name: i_x_tenant_subscriptions_plan_id; Type: INDEX; Schema: subscriptions; Owner: -
--

CREATE INDEX i_x_tenant_subscriptions_plan_id ON subscriptions.tenant_subscriptions USING btree (plan_id);


--
-- Name: i_x_tenant_subscriptions_tenant_id; Type: INDEX; Schema: subscriptions; Owner: -
--

CREATE UNIQUE INDEX i_x_tenant_subscriptions_tenant_id ON subscriptions.tenant_subscriptions USING btree (tenant_id);


--
-- Name: i_x_invitations_tenant_id_normalized_email; Type: INDEX; Schema: tenancy; Owner: -
--

CREATE UNIQUE INDEX i_x_invitations_tenant_id_normalized_email ON tenancy.invitations USING btree (tenant_id, normalized_email) WHERE ((status)::text = 'Pending'::text);


--
-- Name: i_x_invitations_tenant_id_status; Type: INDEX; Schema: tenancy; Owner: -
--

CREATE INDEX i_x_invitations_tenant_id_status ON tenancy.invitations USING btree (tenant_id, status);


--
-- Name: i_x_invitations_token_hash; Type: INDEX; Schema: tenancy; Owner: -
--

CREATE UNIQUE INDEX i_x_invitations_token_hash ON tenancy.invitations USING btree (token_hash);


--
-- Name: i_x_memberships_tenant_id_id; Type: INDEX; Schema: tenancy; Owner: -
--

CREATE UNIQUE INDEX i_x_memberships_tenant_id_id ON tenancy.memberships USING btree (tenant_id, id);


--
-- Name: i_x_memberships_tenant_id_status; Type: INDEX; Schema: tenancy; Owner: -
--

CREATE INDEX i_x_memberships_tenant_id_status ON tenancy.memberships USING btree (tenant_id, status);


--
-- Name: i_x_memberships_user_id; Type: INDEX; Schema: tenancy; Owner: -
--

CREATE INDEX i_x_memberships_user_id ON tenancy.memberships USING btree (user_id);


--
-- Name: i_x_tenant_sequences_tenant_id_name; Type: INDEX; Schema: tenancy; Owner: -
--

CREATE UNIQUE INDEX i_x_tenant_sequences_tenant_id_name ON tenancy.tenant_sequences USING btree (tenant_id, name);


--
-- Name: i_x_tenants_slug; Type: INDEX; Schema: tenancy; Owner: -
--

CREATE UNIQUE INDEX i_x_tenants_slug ON tenancy.tenants USING btree (slug);


--
-- Name: reversal_allocations prevent_reversal_allocation_mutation; Type: TRIGGER; Schema: finance; Owner: -
--

CREATE TRIGGER prevent_reversal_allocation_mutation BEFORE DELETE OR UPDATE ON finance.reversal_allocations FOR EACH ROW EXECUTE FUNCTION finance.reject_reversal_allocation_mutation();


--
-- Name: reversals prevent_reversal_mutation; Type: TRIGGER; Schema: finance; Owner: -
--

CREATE TRIGGER prevent_reversal_mutation BEFORE DELETE OR UPDATE ON finance.reversals FOR EACH ROW EXECUTE FUNCTION finance.reject_reversal_mutation();


--
-- Name: assignment_submissions f_k_assignment_submissions_assignments; Type: FK CONSTRAINT; Schema: academic; Owner: -
--

ALTER TABLE ONLY academic.assignment_submissions
    ADD CONSTRAINT f_k_assignment_submissions_assignments FOREIGN KEY (tenant_id, assignment_id) REFERENCES academic.group_assignments(tenant_id, id) ON DELETE CASCADE;


--
-- Name: assignment_submissions f_k_assignment_submissions_students; Type: FK CONSTRAINT; Schema: academic; Owner: -
--

ALTER TABLE ONLY academic.assignment_submissions
    ADD CONSTRAINT f_k_assignment_submissions_students FOREIGN KEY (tenant_id, student_id) REFERENCES academic.students(tenant_id, id) ON DELETE RESTRICT;


--
-- Name: class_sessions f_k_class_sessions_groups_tenant_id_group_id; Type: FK CONSTRAINT; Schema: academic; Owner: -
--

ALTER TABLE ONLY academic.class_sessions
    ADD CONSTRAINT f_k_class_sessions_groups_tenant_id_group_id FOREIGN KEY (tenant_id, group_id) REFERENCES academic.groups(tenant_id, id) ON DELETE RESTRICT;


--
-- Name: enrollments f_k_enrollments_groups_tenant_id_group_id; Type: FK CONSTRAINT; Schema: academic; Owner: -
--

ALTER TABLE ONLY academic.enrollments
    ADD CONSTRAINT f_k_enrollments_groups_tenant_id_group_id FOREIGN KEY (tenant_id, group_id) REFERENCES academic.groups(tenant_id, id) ON DELETE RESTRICT;


--
-- Name: enrollments f_k_enrollments_students_tenant_id_student_id; Type: FK CONSTRAINT; Schema: academic; Owner: -
--

ALTER TABLE ONLY academic.enrollments
    ADD CONSTRAINT f_k_enrollments_students_tenant_id_student_id FOREIGN KEY (tenant_id, student_id) REFERENCES academic.students(tenant_id, id) ON DELETE RESTRICT;


--
-- Name: group_announcements f_k_group_announcements_groups_tenant_id_group_id; Type: FK CONSTRAINT; Schema: academic; Owner: -
--

ALTER TABLE ONLY academic.group_announcements
    ADD CONSTRAINT f_k_group_announcements_groups_tenant_id_group_id FOREIGN KEY (tenant_id, group_id) REFERENCES academic.groups(tenant_id, id) ON DELETE CASCADE;


--
-- Name: group_assignments f_k_group_assignments_exams_tenant_id_linked_exam_id; Type: FK CONSTRAINT; Schema: academic; Owner: -
--

ALTER TABLE ONLY academic.group_assignments
    ADD CONSTRAINT f_k_group_assignments_exams_tenant_id_linked_exam_id FOREIGN KEY (tenant_id, linked_exam_id) REFERENCES exams.exams(tenant_id, id) ON DELETE RESTRICT;


--
-- Name: group_assignments f_k_group_assignments_file_objects_tenant_id_attachment_file_id; Type: FK CONSTRAINT; Schema: academic; Owner: -
--

ALTER TABLE ONLY academic.group_assignments
    ADD CONSTRAINT f_k_group_assignments_file_objects_tenant_id_attachment_file_id FOREIGN KEY (tenant_id, attachment_file_id) REFERENCES platform.file_objects(tenant_id, id) ON DELETE RESTRICT;


--
-- Name: group_assignments f_k_group_assignments_groups_tenant_id_group_id; Type: FK CONSTRAINT; Schema: academic; Owner: -
--

ALTER TABLE ONLY academic.group_assignments
    ADD CONSTRAINT f_k_group_assignments_groups_tenant_id_group_id FOREIGN KEY (tenant_id, group_id) REFERENCES academic.groups(tenant_id, id) ON DELETE CASCADE;


--
-- Name: group_operational_signals f_k_group_operational_signals_groups_tenant_id_group_id; Type: FK CONSTRAINT; Schema: academic; Owner: -
--

ALTER TABLE ONLY academic.group_operational_signals
    ADD CONSTRAINT f_k_group_operational_signals_groups_tenant_id_group_id FOREIGN KEY (tenant_id, group_id) REFERENCES academic.groups(tenant_id, id) ON DELETE CASCADE;


--
-- Name: group_operational_signals f_k_group_operational_signals_students_tenant_id_student_id; Type: FK CONSTRAINT; Schema: academic; Owner: -
--

ALTER TABLE ONLY academic.group_operational_signals
    ADD CONSTRAINT f_k_group_operational_signals_students_tenant_id_student_id FOREIGN KEY (tenant_id, student_id) REFERENCES academic.students(tenant_id, id) ON DELETE RESTRICT;


--
-- Name: groups f_k_groups_memberships_tenant_id_teacher_id; Type: FK CONSTRAINT; Schema: academic; Owner: -
--

ALTER TABLE ONLY academic.groups
    ADD CONSTRAINT f_k_groups_memberships_tenant_id_teacher_id FOREIGN KEY (tenant_id, teacher_id) REFERENCES tenancy.memberships(tenant_id, user_id) ON DELETE RESTRICT;


--
-- Name: groups f_k_groups_tenants_tenant_id; Type: FK CONSTRAINT; Schema: academic; Owner: -
--

ALTER TABLE ONLY academic.groups
    ADD CONSTRAINT f_k_groups_tenants_tenant_id FOREIGN KEY (tenant_id) REFERENCES tenancy.tenants(id) ON DELETE CASCADE;


--
-- Name: students f_k_students_tenants_tenant_id; Type: FK CONSTRAINT; Schema: academic; Owner: -
--

ALTER TABLE ONLY academic.students
    ADD CONSTRAINT f_k_students_tenants_tenant_id FOREIGN KEY (tenant_id) REFERENCES tenancy.tenants(id) ON DELETE CASCADE;


--
-- Name: attendance_records f_k_attendance_records_class_sessions_tenant_id_class_session_i; Type: FK CONSTRAINT; Schema: attendance; Owner: -
--

ALTER TABLE ONLY attendance.attendance_records
    ADD CONSTRAINT f_k_attendance_records_class_sessions_tenant_id_class_session_i FOREIGN KEY (tenant_id, class_session_id) REFERENCES academic.class_sessions(tenant_id, id) ON DELETE RESTRICT;


--
-- Name: attendance_records f_k_attendance_records_students_tenant_id_student_id; Type: FK CONSTRAINT; Schema: attendance; Owner: -
--

ALTER TABLE ONLY attendance.attendance_records
    ADD CONSTRAINT f_k_attendance_records_students_tenant_id_student_id FOREIGN KEY (tenant_id, student_id) REFERENCES academic.students(tenant_id, id) ON DELETE RESTRICT;


--
-- Name: exam_marks f_k_exam_marks_exams_tenant_id_exam_id; Type: FK CONSTRAINT; Schema: exams; Owner: -
--

ALTER TABLE ONLY exams.exam_marks
    ADD CONSTRAINT f_k_exam_marks_exams_tenant_id_exam_id FOREIGN KEY (tenant_id, exam_id) REFERENCES exams.exams(tenant_id, id) ON DELETE CASCADE;


--
-- Name: exam_marks f_k_exam_marks_students_tenant_id_student_id; Type: FK CONSTRAINT; Schema: exams; Owner: -
--

ALTER TABLE ONLY exams.exam_marks
    ADD CONSTRAINT f_k_exam_marks_students_tenant_id_student_id FOREIGN KEY (tenant_id, student_id) REFERENCES academic.students(tenant_id, id) ON DELETE RESTRICT;


--
-- Name: exam_print_assignments f_k_exam_print_assignments_exams_tenant_id_exam_id; Type: FK CONSTRAINT; Schema: exams; Owner: -
--

ALTER TABLE ONLY exams.exam_print_assignments
    ADD CONSTRAINT f_k_exam_print_assignments_exams_tenant_id_exam_id FOREIGN KEY (tenant_id, exam_id) REFERENCES exams.exams(tenant_id, id) ON DELETE CASCADE;


--
-- Name: exam_print_assignments f_k_exam_print_assignments_students_tenant_id_student_id; Type: FK CONSTRAINT; Schema: exams; Owner: -
--

ALTER TABLE ONLY exams.exam_print_assignments
    ADD CONSTRAINT f_k_exam_print_assignments_students_tenant_id_student_id FOREIGN KEY (tenant_id, student_id) REFERENCES academic.students(tenant_id, id) ON DELETE RESTRICT;


--
-- Name: exam_questions f_k_exam_questions_exams_tenant_id_exam_id; Type: FK CONSTRAINT; Schema: exams; Owner: -
--

ALTER TABLE ONLY exams.exam_questions
    ADD CONSTRAINT f_k_exam_questions_exams_tenant_id_exam_id FOREIGN KEY (tenant_id, exam_id) REFERENCES exams.exams(tenant_id, id) ON DELETE CASCADE;


--
-- Name: exam_submissions f_k_exam_submissions_exams_tenant_id_exam_id; Type: FK CONSTRAINT; Schema: exams; Owner: -
--

ALTER TABLE ONLY exams.exam_submissions
    ADD CONSTRAINT f_k_exam_submissions_exams_tenant_id_exam_id FOREIGN KEY (tenant_id, exam_id) REFERENCES exams.exams(tenant_id, id) ON DELETE CASCADE;


--
-- Name: exam_submissions f_k_exam_submissions_students_tenant_id_student_id; Type: FK CONSTRAINT; Schema: exams; Owner: -
--

ALTER TABLE ONLY exams.exam_submissions
    ADD CONSTRAINT f_k_exam_submissions_students_tenant_id_student_id FOREIGN KEY (tenant_id, student_id) REFERENCES academic.students(tenant_id, id) ON DELETE RESTRICT;


--
-- Name: exams f_k_exams_ai_jobs_tenant_id_ai_job_id; Type: FK CONSTRAINT; Schema: exams; Owner: -
--

ALTER TABLE ONLY exams.exams
    ADD CONSTRAINT f_k_exams_ai_jobs_tenant_id_ai_job_id FOREIGN KEY (tenant_id, ai_job_id) REFERENCES learning.ai_jobs(tenant_id, id) ON DELETE RESTRICT;


--
-- Name: exams f_k_exams_groups_tenant_id_group_id; Type: FK CONSTRAINT; Schema: exams; Owner: -
--

ALTER TABLE ONLY exams.exams
    ADD CONSTRAINT f_k_exams_groups_tenant_id_group_id FOREIGN KEY (tenant_id, group_id) REFERENCES academic.groups(tenant_id, id) ON DELETE RESTRICT;


--
-- Name: invoice_lines f_k_invoice_lines_invoices_tenant_id_invoice_id; Type: FK CONSTRAINT; Schema: finance; Owner: -
--

ALTER TABLE ONLY finance.invoice_lines
    ADD CONSTRAINT f_k_invoice_lines_invoices_tenant_id_invoice_id FOREIGN KEY (tenant_id, invoice_id) REFERENCES finance.invoices(tenant_id, id) ON DELETE CASCADE;


--
-- Name: invoices f_k_invoices_groups_tenant_id_group_id; Type: FK CONSTRAINT; Schema: finance; Owner: -
--

ALTER TABLE ONLY finance.invoices
    ADD CONSTRAINT f_k_invoices_groups_tenant_id_group_id FOREIGN KEY (tenant_id, group_id) REFERENCES academic.groups(tenant_id, id) ON DELETE RESTRICT;


--
-- Name: invoices f_k_invoices_students_tenant_id_student_id; Type: FK CONSTRAINT; Schema: finance; Owner: -
--

ALTER TABLE ONLY finance.invoices
    ADD CONSTRAINT f_k_invoices_students_tenant_id_student_id FOREIGN KEY (tenant_id, student_id) REFERENCES academic.students(tenant_id, id) ON DELETE RESTRICT;


--
-- Name: payment_allocations f_k_payment_allocations_invoices_tenant_id_invoice_id; Type: FK CONSTRAINT; Schema: finance; Owner: -
--

ALTER TABLE ONLY finance.payment_allocations
    ADD CONSTRAINT f_k_payment_allocations_invoices_tenant_id_invoice_id FOREIGN KEY (tenant_id, invoice_id) REFERENCES finance.invoices(tenant_id, id) ON DELETE RESTRICT;


--
-- Name: payment_allocations f_k_payment_allocations_payments_tenant_id_payment_id; Type: FK CONSTRAINT; Schema: finance; Owner: -
--

ALTER TABLE ONLY finance.payment_allocations
    ADD CONSTRAINT f_k_payment_allocations_payments_tenant_id_payment_id FOREIGN KEY (tenant_id, payment_id) REFERENCES finance.payments(tenant_id, id) ON DELETE RESTRICT;


--
-- Name: payment_attempts f_k_payment_attempts_payments_tenant_id_payment_id; Type: FK CONSTRAINT; Schema: finance; Owner: -
--

ALTER TABLE ONLY finance.payment_attempts
    ADD CONSTRAINT f_k_payment_attempts_payments_tenant_id_payment_id FOREIGN KEY (tenant_id, payment_id) REFERENCES finance.payments(tenant_id, id) ON DELETE RESTRICT;


--
-- Name: payments f_k_payments_students_tenant_id_student_id; Type: FK CONSTRAINT; Schema: finance; Owner: -
--

ALTER TABLE ONLY finance.payments
    ADD CONSTRAINT f_k_payments_students_tenant_id_student_id FOREIGN KEY (tenant_id, student_id) REFERENCES academic.students(tenant_id, id) ON DELETE RESTRICT;


--
-- Name: receipts f_k_receipts_payments_tenant_id_payment_id; Type: FK CONSTRAINT; Schema: finance; Owner: -
--

ALTER TABLE ONLY finance.receipts
    ADD CONSTRAINT f_k_receipts_payments_tenant_id_payment_id FOREIGN KEY (tenant_id, payment_id) REFERENCES finance.payments(tenant_id, id) ON DELETE RESTRICT;


--
-- Name: reconciliation_records f_k_reconciliation_records_payment_attempts_tenant_id_payment_a; Type: FK CONSTRAINT; Schema: finance; Owner: -
--

ALTER TABLE ONLY finance.reconciliation_records
    ADD CONSTRAINT f_k_reconciliation_records_payment_attempts_tenant_id_payment_a FOREIGN KEY (tenant_id, payment_attempt_id) REFERENCES finance.payment_attempts(tenant_id, id) ON DELETE RESTRICT;


--
-- Name: reconciliation_records f_k_reconciliation_records_payments_tenant_id_payment_id; Type: FK CONSTRAINT; Schema: finance; Owner: -
--

ALTER TABLE ONLY finance.reconciliation_records
    ADD CONSTRAINT f_k_reconciliation_records_payments_tenant_id_payment_id FOREIGN KEY (tenant_id, payment_id) REFERENCES finance.payments(tenant_id, id) ON DELETE RESTRICT;


--
-- Name: reversal_allocations f_k_reversal_allocations_payment_allocations_payment_allocation; Type: FK CONSTRAINT; Schema: finance; Owner: -
--

ALTER TABLE ONLY finance.reversal_allocations
    ADD CONSTRAINT f_k_reversal_allocations_payment_allocations_payment_allocation FOREIGN KEY (payment_allocation_id) REFERENCES finance.payment_allocations(id) ON DELETE RESTRICT;


--
-- Name: reversal_allocations f_k_reversal_allocations_reversals_reversal_id; Type: FK CONSTRAINT; Schema: finance; Owner: -
--

ALTER TABLE ONLY finance.reversal_allocations
    ADD CONSTRAINT f_k_reversal_allocations_reversals_reversal_id FOREIGN KEY (reversal_id) REFERENCES finance.reversals(id) ON DELETE RESTRICT;


--
-- Name: reversals f_k_reversals_invoices_tenant_id_invoice_id; Type: FK CONSTRAINT; Schema: finance; Owner: -
--

ALTER TABLE ONLY finance.reversals
    ADD CONSTRAINT f_k_reversals_invoices_tenant_id_invoice_id FOREIGN KEY (tenant_id, invoice_id) REFERENCES finance.invoices(tenant_id, id) ON DELETE RESTRICT;


--
-- Name: reversals f_k_reversals_payments_tenant_id_payment_id; Type: FK CONSTRAINT; Schema: finance; Owner: -
--

ALTER TABLE ONLY finance.reversals
    ADD CONSTRAINT f_k_reversals_payments_tenant_id_payment_id FOREIGN KEY (tenant_id, payment_id) REFERENCES finance.payments(tenant_id, id) ON DELETE RESTRICT;


--
-- Name: ai_jobs f_k_ai_jobs_groups_tenant_id_group_id; Type: FK CONSTRAINT; Schema: learning; Owner: -
--

ALTER TABLE ONLY learning.ai_jobs
    ADD CONSTRAINT f_k_ai_jobs_groups_tenant_id_group_id FOREIGN KEY (tenant_id, group_id) REFERENCES academic.groups(tenant_id, id) ON DELETE RESTRICT;


--
-- Name: video_assets f_k_video_assets_file_objects_tenant_id_file_object_id; Type: FK CONSTRAINT; Schema: learning; Owner: -
--

ALTER TABLE ONLY learning.video_assets
    ADD CONSTRAINT f_k_video_assets_file_objects_tenant_id_file_object_id FOREIGN KEY (tenant_id, file_object_id) REFERENCES platform.file_objects(tenant_id, id) ON DELETE RESTRICT;


--
-- Name: video_assets f_k_video_assets_groups_tenant_id_group_id; Type: FK CONSTRAINT; Schema: learning; Owner: -
--

ALTER TABLE ONLY learning.video_assets
    ADD CONSTRAINT f_k_video_assets_groups_tenant_id_group_id FOREIGN KEY (tenant_id, group_id) REFERENCES academic.groups(tenant_id, id) ON DELETE RESTRICT;


--
-- Name: communication_preferences f_k_communication_preferences_students_tenant_id_student_id; Type: FK CONSTRAINT; Schema: notifications; Owner: -
--

ALTER TABLE ONLY notifications.communication_preferences
    ADD CONSTRAINT f_k_communication_preferences_students_tenant_id_student_id FOREIGN KEY (tenant_id, student_id) REFERENCES academic.students(tenant_id, id) ON DELETE CASCADE;


--
-- Name: notifications f_k_notifications_students_tenant_id_student_id; Type: FK CONSTRAINT; Schema: notifications; Owner: -
--

ALTER TABLE ONLY notifications.notifications
    ADD CONSTRAINT f_k_notifications_students_tenant_id_student_id FOREIGN KEY (tenant_id, student_id) REFERENCES academic.students(tenant_id, id) ON DELETE RESTRICT;


--
-- Name: file_objects f_k_file_objects_groups_tenant_id_group_id; Type: FK CONSTRAINT; Schema: platform; Owner: -
--

ALTER TABLE ONLY platform.file_objects
    ADD CONSTRAINT f_k_file_objects_groups_tenant_id_group_id FOREIGN KEY (tenant_id, group_id) REFERENCES academic.groups(tenant_id, id) ON DELETE RESTRICT;


--
-- Name: invoices f_k_invoices_tenant_subscriptions_tenant_id_subscription_id; Type: FK CONSTRAINT; Schema: subscriptions; Owner: -
--

ALTER TABLE ONLY subscriptions.invoices
    ADD CONSTRAINT f_k_invoices_tenant_subscriptions_tenant_id_subscription_id FOREIGN KEY (tenant_id, subscription_id) REFERENCES subscriptions.tenant_subscriptions(tenant_id, id) ON DELETE RESTRICT;


--
-- Name: tenant_subscriptions f_k_tenant_subscriptions_plans_plan_id; Type: FK CONSTRAINT; Schema: subscriptions; Owner: -
--

ALTER TABLE ONLY subscriptions.tenant_subscriptions
    ADD CONSTRAINT f_k_tenant_subscriptions_plans_plan_id FOREIGN KEY (plan_id) REFERENCES subscriptions.plans(id) ON DELETE RESTRICT;


--
-- Name: invitations f_k_invitations_tenants_tenant_id; Type: FK CONSTRAINT; Schema: tenancy; Owner: -
--

ALTER TABLE ONLY tenancy.invitations
    ADD CONSTRAINT f_k_invitations_tenants_tenant_id FOREIGN KEY (tenant_id) REFERENCES tenancy.tenants(id) ON DELETE CASCADE;


--
-- Name: memberships f_k_memberships_tenants_tenant_id; Type: FK CONSTRAINT; Schema: tenancy; Owner: -
--

ALTER TABLE ONLY tenancy.memberships
    ADD CONSTRAINT f_k_memberships_tenants_tenant_id FOREIGN KEY (tenant_id) REFERENCES tenancy.tenants(id) ON DELETE RESTRICT;


--
-- Name: memberships f_k_memberships_users_user_id; Type: FK CONSTRAINT; Schema: tenancy; Owner: -
--

ALTER TABLE ONLY tenancy.memberships
    ADD CONSTRAINT f_k_memberships_users_user_id FOREIGN KEY (user_id) REFERENCES identity.users(id) ON DELETE CASCADE;


--
-- Name: tenant_sequences f_k_tenant_sequences_tenants_tenant_id; Type: FK CONSTRAINT; Schema: tenancy; Owner: -
--

ALTER TABLE ONLY tenancy.tenant_sequences
    ADD CONSTRAINT f_k_tenant_sequences_tenants_tenant_id FOREIGN KEY (tenant_id) REFERENCES tenancy.tenants(id) ON DELETE CASCADE;


--
-- Name: assignment_submissions; Type: ROW SECURITY; Schema: academic; Owner: -
--

ALTER TABLE academic.assignment_submissions ENABLE ROW LEVEL SECURITY;

--
-- Name: class_sessions; Type: ROW SECURITY; Schema: academic; Owner: -
--

ALTER TABLE academic.class_sessions ENABLE ROW LEVEL SECURITY;

--
-- Name: enrollments; Type: ROW SECURITY; Schema: academic; Owner: -
--

ALTER TABLE academic.enrollments ENABLE ROW LEVEL SECURITY;

--
-- Name: group_announcements; Type: ROW SECURITY; Schema: academic; Owner: -
--

ALTER TABLE academic.group_announcements ENABLE ROW LEVEL SECURITY;

--
-- Name: group_assignments; Type: ROW SECURITY; Schema: academic; Owner: -
--

ALTER TABLE academic.group_assignments ENABLE ROW LEVEL SECURITY;

--
-- Name: group_operational_signals; Type: ROW SECURITY; Schema: academic; Owner: -
--

ALTER TABLE academic.group_operational_signals ENABLE ROW LEVEL SECURITY;

--
-- Name: groups; Type: ROW SECURITY; Schema: academic; Owner: -
--

ALTER TABLE academic.groups ENABLE ROW LEVEL SECURITY;

--
-- Name: students student_portal_lookup; Type: POLICY; Schema: academic; Owner: -
--

CREATE POLICY student_portal_lookup ON academic.students FOR SELECT TO educore_app USING (app_private.flag('app.student_lookup'::text));


--
-- Name: students; Type: ROW SECURITY; Schema: academic; Owner: -
--

ALTER TABLE academic.students ENABLE ROW LEVEL SECURITY;

--
-- Name: enrollments teacher_delete_guard; Type: POLICY; Schema: academic; Owner: -
--

CREATE POLICY teacher_delete_guard ON academic.enrollments AS RESTRICTIVE FOR DELETE TO educore_app USING ((NOT app_private.is_teacher()));


--
-- Name: groups teacher_delete_guard; Type: POLICY; Schema: academic; Owner: -
--

CREATE POLICY teacher_delete_guard ON academic.groups AS RESTRICTIVE FOR DELETE TO educore_app USING ((NOT app_private.is_teacher()));


--
-- Name: students teacher_delete_guard; Type: POLICY; Schema: academic; Owner: -
--

CREATE POLICY teacher_delete_guard ON academic.students AS RESTRICTIVE FOR DELETE TO educore_app USING ((NOT app_private.is_teacher()));


--
-- Name: enrollments teacher_insert_guard; Type: POLICY; Schema: academic; Owner: -
--

CREATE POLICY teacher_insert_guard ON academic.enrollments AS RESTRICTIVE FOR INSERT TO educore_app WITH CHECK ((NOT app_private.is_teacher()));


--
-- Name: groups teacher_insert_guard; Type: POLICY; Schema: academic; Owner: -
--

CREATE POLICY teacher_insert_guard ON academic.groups AS RESTRICTIVE FOR INSERT TO educore_app WITH CHECK ((NOT app_private.is_teacher()));


--
-- Name: students teacher_insert_guard; Type: POLICY; Schema: academic; Owner: -
--

CREATE POLICY teacher_insert_guard ON academic.students AS RESTRICTIVE FOR INSERT TO educore_app WITH CHECK ((NOT app_private.is_teacher()));


--
-- Name: assignment_submissions teacher_scope; Type: POLICY; Schema: academic; Owner: -
--

CREATE POLICY teacher_scope ON academic.assignment_submissions AS RESTRICTIVE TO educore_app USING (((NOT app_private.is_teacher()) OR (EXISTS ( SELECT 1
   FROM (academic.group_assignments a
     JOIN academic.groups g ON (((g.tenant_id = a.tenant_id) AND (g.id = a.group_id))))
  WHERE ((a.tenant_id = assignment_submissions.tenant_id) AND (a.id = assignment_submissions.assignment_id) AND (g.teacher_id = app_private.current_user_id())))))) WITH CHECK (((NOT app_private.is_teacher()) OR (EXISTS ( SELECT 1
   FROM (academic.group_assignments a
     JOIN academic.groups g ON (((g.tenant_id = a.tenant_id) AND (g.id = a.group_id))))
  WHERE ((a.tenant_id = assignment_submissions.tenant_id) AND (a.id = assignment_submissions.assignment_id) AND (g.teacher_id = app_private.current_user_id()))))));


--
-- Name: class_sessions teacher_scope; Type: POLICY; Schema: academic; Owner: -
--

CREATE POLICY teacher_scope ON academic.class_sessions AS RESTRICTIVE TO educore_app USING (((NOT app_private.is_teacher()) OR (EXISTS ( SELECT 1
   FROM academic.groups g
  WHERE ((g.tenant_id = class_sessions.tenant_id) AND (g.id = class_sessions.group_id) AND (g.teacher_id = app_private.current_user_id())))))) WITH CHECK (((NOT app_private.is_teacher()) OR (EXISTS ( SELECT 1
   FROM academic.groups g
  WHERE ((g.tenant_id = class_sessions.tenant_id) AND (g.id = class_sessions.group_id) AND (g.teacher_id = app_private.current_user_id()))))));


--
-- Name: enrollments teacher_scope; Type: POLICY; Schema: academic; Owner: -
--

CREATE POLICY teacher_scope ON academic.enrollments AS RESTRICTIVE TO educore_app USING (((NOT app_private.is_teacher()) OR (EXISTS ( SELECT 1
   FROM academic.groups g
  WHERE ((g.tenant_id = enrollments.tenant_id) AND (g.id = enrollments.group_id) AND (g.teacher_id = app_private.current_user_id())))))) WITH CHECK (((NOT app_private.is_teacher()) OR (EXISTS ( SELECT 1
   FROM academic.groups g
  WHERE ((g.tenant_id = enrollments.tenant_id) AND (g.id = enrollments.group_id) AND (g.teacher_id = app_private.current_user_id()))))));


--
-- Name: group_announcements teacher_scope; Type: POLICY; Schema: academic; Owner: -
--

CREATE POLICY teacher_scope ON academic.group_announcements AS RESTRICTIVE TO educore_app USING (((NOT app_private.is_teacher()) OR (EXISTS ( SELECT 1
   FROM academic.groups g
  WHERE ((g.tenant_id = group_announcements.tenant_id) AND (g.id = group_announcements.group_id) AND (g.teacher_id = app_private.current_user_id())))))) WITH CHECK (((NOT app_private.is_teacher()) OR (EXISTS ( SELECT 1
   FROM academic.groups g
  WHERE ((g.tenant_id = group_announcements.tenant_id) AND (g.id = group_announcements.group_id) AND (g.teacher_id = app_private.current_user_id()))))));


--
-- Name: group_assignments teacher_scope; Type: POLICY; Schema: academic; Owner: -
--

CREATE POLICY teacher_scope ON academic.group_assignments AS RESTRICTIVE TO educore_app USING (((NOT app_private.is_teacher()) OR (EXISTS ( SELECT 1
   FROM academic.groups g
  WHERE ((g.tenant_id = group_assignments.tenant_id) AND (g.id = group_assignments.group_id) AND (g.teacher_id = app_private.current_user_id())))))) WITH CHECK (((NOT app_private.is_teacher()) OR (EXISTS ( SELECT 1
   FROM academic.groups g
  WHERE ((g.tenant_id = group_assignments.tenant_id) AND (g.id = group_assignments.group_id) AND (g.teacher_id = app_private.current_user_id()))))));


--
-- Name: group_operational_signals teacher_scope; Type: POLICY; Schema: academic; Owner: -
--

CREATE POLICY teacher_scope ON academic.group_operational_signals AS RESTRICTIVE TO educore_app USING (((NOT app_private.is_teacher()) OR (EXISTS ( SELECT 1
   FROM academic.groups g
  WHERE ((g.tenant_id = group_operational_signals.tenant_id) AND (g.id = group_operational_signals.group_id) AND (g.teacher_id = app_private.current_user_id())))))) WITH CHECK (((NOT app_private.is_teacher()) OR (EXISTS ( SELECT 1
   FROM academic.groups g
  WHERE ((g.tenant_id = group_operational_signals.tenant_id) AND (g.id = group_operational_signals.group_id) AND (g.teacher_id = app_private.current_user_id()))))));


--
-- Name: groups teacher_scope; Type: POLICY; Schema: academic; Owner: -
--

CREATE POLICY teacher_scope ON academic.groups AS RESTRICTIVE TO educore_app USING (((NOT app_private.is_teacher()) OR (teacher_id = app_private.current_user_id()))) WITH CHECK (((NOT app_private.is_teacher()) OR (teacher_id = app_private.current_user_id())));


--
-- Name: students teacher_scope; Type: POLICY; Schema: academic; Owner: -
--

CREATE POLICY teacher_scope ON academic.students AS RESTRICTIVE TO educore_app USING (((NOT app_private.is_teacher()) OR (EXISTS ( SELECT 1
   FROM (academic.enrollments e
     JOIN academic.groups g ON (((g.tenant_id = e.tenant_id) AND (g.id = e.group_id))))
  WHERE ((e.tenant_id = students.tenant_id) AND (e.student_id = students.id) AND ((e.status)::text = 'Active'::text) AND (g.teacher_id = app_private.current_user_id())))))) WITH CHECK (((NOT app_private.is_teacher()) OR (EXISTS ( SELECT 1
   FROM (academic.enrollments e
     JOIN academic.groups g ON (((g.tenant_id = e.tenant_id) AND (g.id = e.group_id))))
  WHERE ((e.tenant_id = students.tenant_id) AND (e.student_id = students.id) AND ((e.status)::text = 'Active'::text) AND (g.teacher_id = app_private.current_user_id()))))));


--
-- Name: enrollments teacher_update_guard; Type: POLICY; Schema: academic; Owner: -
--

CREATE POLICY teacher_update_guard ON academic.enrollments AS RESTRICTIVE FOR UPDATE TO educore_app USING ((NOT app_private.is_teacher())) WITH CHECK ((NOT app_private.is_teacher()));


--
-- Name: groups teacher_update_guard; Type: POLICY; Schema: academic; Owner: -
--

CREATE POLICY teacher_update_guard ON academic.groups AS RESTRICTIVE FOR UPDATE TO educore_app USING ((NOT app_private.is_teacher())) WITH CHECK ((NOT app_private.is_teacher()));


--
-- Name: students teacher_update_guard; Type: POLICY; Schema: academic; Owner: -
--

CREATE POLICY teacher_update_guard ON academic.students AS RESTRICTIVE FOR UPDATE TO educore_app USING ((NOT app_private.is_teacher())) WITH CHECK ((NOT app_private.is_teacher()));


--
-- Name: assignment_submissions tenant_isolation; Type: POLICY; Schema: academic; Owner: -
--

CREATE POLICY tenant_isolation ON academic.assignment_submissions TO educore_app USING ((tenant_id = app_private.current_tenant_id())) WITH CHECK ((tenant_id = app_private.current_tenant_id()));


--
-- Name: class_sessions tenant_isolation; Type: POLICY; Schema: academic; Owner: -
--

CREATE POLICY tenant_isolation ON academic.class_sessions TO educore_app USING ((tenant_id = app_private.current_tenant_id())) WITH CHECK ((tenant_id = app_private.current_tenant_id()));


--
-- Name: enrollments tenant_isolation; Type: POLICY; Schema: academic; Owner: -
--

CREATE POLICY tenant_isolation ON academic.enrollments TO educore_app USING ((tenant_id = app_private.current_tenant_id())) WITH CHECK ((tenant_id = app_private.current_tenant_id()));


--
-- Name: group_announcements tenant_isolation; Type: POLICY; Schema: academic; Owner: -
--

CREATE POLICY tenant_isolation ON academic.group_announcements TO educore_app USING ((tenant_id = app_private.current_tenant_id())) WITH CHECK ((tenant_id = app_private.current_tenant_id()));


--
-- Name: group_assignments tenant_isolation; Type: POLICY; Schema: academic; Owner: -
--

CREATE POLICY tenant_isolation ON academic.group_assignments TO educore_app USING ((tenant_id = app_private.current_tenant_id())) WITH CHECK ((tenant_id = app_private.current_tenant_id()));


--
-- Name: group_operational_signals tenant_isolation; Type: POLICY; Schema: academic; Owner: -
--

CREATE POLICY tenant_isolation ON academic.group_operational_signals TO educore_app USING ((tenant_id = app_private.current_tenant_id())) WITH CHECK ((tenant_id = app_private.current_tenant_id()));


--
-- Name: groups tenant_isolation; Type: POLICY; Schema: academic; Owner: -
--

CREATE POLICY tenant_isolation ON academic.groups TO educore_app USING ((tenant_id = app_private.current_tenant_id())) WITH CHECK ((tenant_id = app_private.current_tenant_id()));


--
-- Name: students tenant_isolation; Type: POLICY; Schema: academic; Owner: -
--

CREATE POLICY tenant_isolation ON academic.students TO educore_app USING ((tenant_id = app_private.current_tenant_id())) WITH CHECK ((tenant_id = app_private.current_tenant_id()));


--
-- Name: attendance_records; Type: ROW SECURITY; Schema: attendance; Owner: -
--

ALTER TABLE attendance.attendance_records ENABLE ROW LEVEL SECURITY;

--
-- Name: attendance_records teacher_scope; Type: POLICY; Schema: attendance; Owner: -
--

CREATE POLICY teacher_scope ON attendance.attendance_records AS RESTRICTIVE TO educore_app USING (((NOT app_private.is_teacher()) OR (EXISTS ( SELECT 1
   FROM (academic.class_sessions s
     JOIN academic.groups g ON (((g.tenant_id = s.tenant_id) AND (g.id = s.group_id))))
  WHERE ((s.tenant_id = attendance_records.tenant_id) AND (s.id = attendance_records.class_session_id) AND (g.teacher_id = app_private.current_user_id())))))) WITH CHECK (((NOT app_private.is_teacher()) OR (EXISTS ( SELECT 1
   FROM (academic.class_sessions s
     JOIN academic.groups g ON (((g.tenant_id = s.tenant_id) AND (g.id = s.group_id))))
  WHERE ((s.tenant_id = attendance_records.tenant_id) AND (s.id = attendance_records.class_session_id) AND (g.teacher_id = app_private.current_user_id()))))));


--
-- Name: attendance_records tenant_isolation; Type: POLICY; Schema: attendance; Owner: -
--

CREATE POLICY tenant_isolation ON attendance.attendance_records TO educore_app USING ((tenant_id = app_private.current_tenant_id())) WITH CHECK ((tenant_id = app_private.current_tenant_id()));


--
-- Name: exam_marks; Type: ROW SECURITY; Schema: exams; Owner: -
--

ALTER TABLE exams.exam_marks ENABLE ROW LEVEL SECURITY;

--
-- Name: exam_print_assignments; Type: ROW SECURITY; Schema: exams; Owner: -
--

ALTER TABLE exams.exam_print_assignments ENABLE ROW LEVEL SECURITY;

--
-- Name: exam_questions; Type: ROW SECURITY; Schema: exams; Owner: -
--

ALTER TABLE exams.exam_questions ENABLE ROW LEVEL SECURITY;

--
-- Name: exam_submissions; Type: ROW SECURITY; Schema: exams; Owner: -
--

ALTER TABLE exams.exam_submissions ENABLE ROW LEVEL SECURITY;

--
-- Name: exams; Type: ROW SECURITY; Schema: exams; Owner: -
--

ALTER TABLE exams.exams ENABLE ROW LEVEL SECURITY;

--
-- Name: exam_print_assignments print_token_lookup; Type: POLICY; Schema: exams; Owner: -
--

CREATE POLICY print_token_lookup ON exams.exam_print_assignments FOR SELECT TO educore_app USING (app_private.flag('app.print_lookup'::text));


--
-- Name: exam_marks teacher_scope; Type: POLICY; Schema: exams; Owner: -
--

CREATE POLICY teacher_scope ON exams.exam_marks AS RESTRICTIVE TO educore_app USING (((NOT app_private.is_teacher()) OR (EXISTS ( SELECT 1
   FROM (exams.exams e
     JOIN academic.groups g ON (((g.tenant_id = e.tenant_id) AND (g.id = e.group_id))))
  WHERE ((e.tenant_id = exam_marks.tenant_id) AND (e.id = exam_marks.exam_id) AND (g.teacher_id = app_private.current_user_id())))))) WITH CHECK (((NOT app_private.is_teacher()) OR (EXISTS ( SELECT 1
   FROM (exams.exams e
     JOIN academic.groups g ON (((g.tenant_id = e.tenant_id) AND (g.id = e.group_id))))
  WHERE ((e.tenant_id = exam_marks.tenant_id) AND (e.id = exam_marks.exam_id) AND (g.teacher_id = app_private.current_user_id()))))));


--
-- Name: exam_print_assignments teacher_scope; Type: POLICY; Schema: exams; Owner: -
--

CREATE POLICY teacher_scope ON exams.exam_print_assignments AS RESTRICTIVE TO educore_app USING (((NOT app_private.is_teacher()) OR (EXISTS ( SELECT 1
   FROM (exams.exams e
     JOIN academic.groups g ON (((g.tenant_id = e.tenant_id) AND (g.id = e.group_id))))
  WHERE ((e.tenant_id = exam_print_assignments.tenant_id) AND (e.id = exam_print_assignments.exam_id) AND (g.teacher_id = app_private.current_user_id())))))) WITH CHECK (((NOT app_private.is_teacher()) OR (EXISTS ( SELECT 1
   FROM (exams.exams e
     JOIN academic.groups g ON (((g.tenant_id = e.tenant_id) AND (g.id = e.group_id))))
  WHERE ((e.tenant_id = exam_print_assignments.tenant_id) AND (e.id = exam_print_assignments.exam_id) AND (g.teacher_id = app_private.current_user_id()))))));


--
-- Name: exam_questions teacher_scope; Type: POLICY; Schema: exams; Owner: -
--

CREATE POLICY teacher_scope ON exams.exam_questions AS RESTRICTIVE TO educore_app USING (((NOT app_private.is_teacher()) OR (EXISTS ( SELECT 1
   FROM (exams.exams e
     JOIN academic.groups g ON (((g.tenant_id = e.tenant_id) AND (g.id = e.group_id))))
  WHERE ((e.tenant_id = exam_questions.tenant_id) AND (e.id = exam_questions.exam_id) AND (g.teacher_id = app_private.current_user_id())))))) WITH CHECK (((NOT app_private.is_teacher()) OR (EXISTS ( SELECT 1
   FROM (exams.exams e
     JOIN academic.groups g ON (((g.tenant_id = e.tenant_id) AND (g.id = e.group_id))))
  WHERE ((e.tenant_id = exam_questions.tenant_id) AND (e.id = exam_questions.exam_id) AND (g.teacher_id = app_private.current_user_id()))))));


--
-- Name: exam_submissions teacher_scope; Type: POLICY; Schema: exams; Owner: -
--

CREATE POLICY teacher_scope ON exams.exam_submissions AS RESTRICTIVE TO educore_app USING (((NOT app_private.is_teacher()) OR (EXISTS ( SELECT 1
   FROM (exams.exams e
     JOIN academic.groups g ON (((g.tenant_id = e.tenant_id) AND (g.id = e.group_id))))
  WHERE ((e.tenant_id = exam_submissions.tenant_id) AND (e.id = exam_submissions.exam_id) AND (g.teacher_id = app_private.current_user_id())))))) WITH CHECK (((NOT app_private.is_teacher()) OR (EXISTS ( SELECT 1
   FROM (exams.exams e
     JOIN academic.groups g ON (((g.tenant_id = e.tenant_id) AND (g.id = e.group_id))))
  WHERE ((e.tenant_id = exam_submissions.tenant_id) AND (e.id = exam_submissions.exam_id) AND (g.teacher_id = app_private.current_user_id()))))));


--
-- Name: exams teacher_scope; Type: POLICY; Schema: exams; Owner: -
--

CREATE POLICY teacher_scope ON exams.exams AS RESTRICTIVE TO educore_app USING (((NOT app_private.is_teacher()) OR (EXISTS ( SELECT 1
   FROM academic.groups g
  WHERE ((g.tenant_id = exams.tenant_id) AND (g.id = exams.group_id) AND (g.teacher_id = app_private.current_user_id())))))) WITH CHECK (((NOT app_private.is_teacher()) OR (EXISTS ( SELECT 1
   FROM academic.groups g
  WHERE ((g.tenant_id = exams.tenant_id) AND (g.id = exams.group_id) AND (g.teacher_id = app_private.current_user_id()))))));


--
-- Name: exam_marks tenant_isolation; Type: POLICY; Schema: exams; Owner: -
--

CREATE POLICY tenant_isolation ON exams.exam_marks TO educore_app USING ((tenant_id = app_private.current_tenant_id())) WITH CHECK ((tenant_id = app_private.current_tenant_id()));


--
-- Name: exam_print_assignments tenant_isolation; Type: POLICY; Schema: exams; Owner: -
--

CREATE POLICY tenant_isolation ON exams.exam_print_assignments TO educore_app USING ((tenant_id = app_private.current_tenant_id())) WITH CHECK ((tenant_id = app_private.current_tenant_id()));


--
-- Name: exam_questions tenant_isolation; Type: POLICY; Schema: exams; Owner: -
--

CREATE POLICY tenant_isolation ON exams.exam_questions TO educore_app USING ((tenant_id = app_private.current_tenant_id())) WITH CHECK ((tenant_id = app_private.current_tenant_id()));


--
-- Name: exam_submissions tenant_isolation; Type: POLICY; Schema: exams; Owner: -
--

CREATE POLICY tenant_isolation ON exams.exam_submissions TO educore_app USING ((tenant_id = app_private.current_tenant_id())) WITH CHECK ((tenant_id = app_private.current_tenant_id()));


--
-- Name: exams tenant_isolation; Type: POLICY; Schema: exams; Owner: -
--

CREATE POLICY tenant_isolation ON exams.exams TO educore_app USING ((tenant_id = app_private.current_tenant_id())) WITH CHECK ((tenant_id = app_private.current_tenant_id()));


--
-- Name: expenses; Type: ROW SECURITY; Schema: finance; Owner: -
--

ALTER TABLE finance.expenses ENABLE ROW LEVEL SECURITY;

--
-- Name: invoice_lines; Type: ROW SECURITY; Schema: finance; Owner: -
--

ALTER TABLE finance.invoice_lines ENABLE ROW LEVEL SECURITY;

--
-- Name: invoices; Type: ROW SECURITY; Schema: finance; Owner: -
--

ALTER TABLE finance.invoices ENABLE ROW LEVEL SECURITY;

--
-- Name: payment_allocations; Type: ROW SECURITY; Schema: finance; Owner: -
--

ALTER TABLE finance.payment_allocations ENABLE ROW LEVEL SECURITY;

--
-- Name: payment_attempts payment_attempt_worker_maintain; Type: POLICY; Schema: finance; Owner: -
--

CREATE POLICY payment_attempt_worker_maintain ON finance.payment_attempts FOR UPDATE TO educore_app USING (app_private.is_worker()) WITH CHECK (app_private.is_worker());


--
-- Name: payment_attempts; Type: ROW SECURITY; Schema: finance; Owner: -
--

ALTER TABLE finance.payment_attempts ENABLE ROW LEVEL SECURITY;

--
-- Name: payment_attempts payment_webhook_lookup; Type: POLICY; Schema: finance; Owner: -
--

CREATE POLICY payment_webhook_lookup ON finance.payment_attempts FOR SELECT TO educore_app USING (app_private.flag('app.webhook_lookup'::text));


--
-- Name: payments; Type: ROW SECURITY; Schema: finance; Owner: -
--

ALTER TABLE finance.payments ENABLE ROW LEVEL SECURITY;

--
-- Name: receipts; Type: ROW SECURITY; Schema: finance; Owner: -
--

ALTER TABLE finance.receipts ENABLE ROW LEVEL SECURITY;

--
-- Name: reconciliation_records; Type: ROW SECURITY; Schema: finance; Owner: -
--

ALTER TABLE finance.reconciliation_records ENABLE ROW LEVEL SECURITY;

--
-- Name: reversal_allocations; Type: ROW SECURITY; Schema: finance; Owner: -
--

ALTER TABLE finance.reversal_allocations ENABLE ROW LEVEL SECURITY;

--
-- Name: reversals; Type: ROW SECURITY; Schema: finance; Owner: -
--

ALTER TABLE finance.reversals ENABLE ROW LEVEL SECURITY;

--
-- Name: expenses teacher_scope; Type: POLICY; Schema: finance; Owner: -
--

CREATE POLICY teacher_scope ON finance.expenses AS RESTRICTIVE TO educore_app USING ((NOT app_private.is_teacher())) WITH CHECK ((NOT app_private.is_teacher()));


--
-- Name: invoice_lines teacher_scope; Type: POLICY; Schema: finance; Owner: -
--

CREATE POLICY teacher_scope ON finance.invoice_lines AS RESTRICTIVE TO educore_app USING ((NOT app_private.is_teacher())) WITH CHECK ((NOT app_private.is_teacher()));


--
-- Name: invoices teacher_scope; Type: POLICY; Schema: finance; Owner: -
--

CREATE POLICY teacher_scope ON finance.invoices AS RESTRICTIVE TO educore_app USING ((NOT app_private.is_teacher())) WITH CHECK ((NOT app_private.is_teacher()));


--
-- Name: payment_allocations teacher_scope; Type: POLICY; Schema: finance; Owner: -
--

CREATE POLICY teacher_scope ON finance.payment_allocations AS RESTRICTIVE TO educore_app USING ((NOT app_private.is_teacher())) WITH CHECK ((NOT app_private.is_teacher()));


--
-- Name: payments teacher_scope; Type: POLICY; Schema: finance; Owner: -
--

CREATE POLICY teacher_scope ON finance.payments AS RESTRICTIVE TO educore_app USING ((NOT app_private.is_teacher())) WITH CHECK ((NOT app_private.is_teacher()));


--
-- Name: receipts teacher_scope; Type: POLICY; Schema: finance; Owner: -
--

CREATE POLICY teacher_scope ON finance.receipts AS RESTRICTIVE TO educore_app USING ((NOT app_private.is_teacher())) WITH CHECK ((NOT app_private.is_teacher()));


--
-- Name: reconciliation_records teacher_scope; Type: POLICY; Schema: finance; Owner: -
--

CREATE POLICY teacher_scope ON finance.reconciliation_records AS RESTRICTIVE TO educore_app USING ((NOT app_private.is_teacher())) WITH CHECK ((NOT app_private.is_teacher()));


--
-- Name: reversal_allocations teacher_scope; Type: POLICY; Schema: finance; Owner: -
--

CREATE POLICY teacher_scope ON finance.reversal_allocations AS RESTRICTIVE TO educore_app USING ((NOT app_private.is_teacher())) WITH CHECK ((NOT app_private.is_teacher()));


--
-- Name: reversals teacher_scope; Type: POLICY; Schema: finance; Owner: -
--

CREATE POLICY teacher_scope ON finance.reversals AS RESTRICTIVE TO educore_app USING ((NOT app_private.is_teacher())) WITH CHECK ((NOT app_private.is_teacher()));


--
-- Name: expenses tenant_isolation; Type: POLICY; Schema: finance; Owner: -
--

CREATE POLICY tenant_isolation ON finance.expenses TO educore_app USING ((tenant_id = app_private.current_tenant_id())) WITH CHECK ((tenant_id = app_private.current_tenant_id()));


--
-- Name: invoice_lines tenant_isolation; Type: POLICY; Schema: finance; Owner: -
--

CREATE POLICY tenant_isolation ON finance.invoice_lines TO educore_app USING ((tenant_id = app_private.current_tenant_id())) WITH CHECK ((tenant_id = app_private.current_tenant_id()));


--
-- Name: invoices tenant_isolation; Type: POLICY; Schema: finance; Owner: -
--

CREATE POLICY tenant_isolation ON finance.invoices TO educore_app USING ((tenant_id = app_private.current_tenant_id())) WITH CHECK ((tenant_id = app_private.current_tenant_id()));


--
-- Name: payment_allocations tenant_isolation; Type: POLICY; Schema: finance; Owner: -
--

CREATE POLICY tenant_isolation ON finance.payment_allocations TO educore_app USING ((tenant_id = app_private.current_tenant_id())) WITH CHECK ((tenant_id = app_private.current_tenant_id()));


--
-- Name: payment_attempts tenant_isolation; Type: POLICY; Schema: finance; Owner: -
--

CREATE POLICY tenant_isolation ON finance.payment_attempts TO educore_app USING ((tenant_id = app_private.current_tenant_id())) WITH CHECK ((tenant_id = app_private.current_tenant_id()));


--
-- Name: payments tenant_isolation; Type: POLICY; Schema: finance; Owner: -
--

CREATE POLICY tenant_isolation ON finance.payments TO educore_app USING ((tenant_id = app_private.current_tenant_id())) WITH CHECK ((tenant_id = app_private.current_tenant_id()));


--
-- Name: receipts tenant_isolation; Type: POLICY; Schema: finance; Owner: -
--

CREATE POLICY tenant_isolation ON finance.receipts TO educore_app USING ((tenant_id = app_private.current_tenant_id())) WITH CHECK ((tenant_id = app_private.current_tenant_id()));


--
-- Name: reconciliation_records tenant_isolation; Type: POLICY; Schema: finance; Owner: -
--

CREATE POLICY tenant_isolation ON finance.reconciliation_records TO educore_app USING ((tenant_id = app_private.current_tenant_id())) WITH CHECK ((tenant_id = app_private.current_tenant_id()));


--
-- Name: reversal_allocations tenant_isolation; Type: POLICY; Schema: finance; Owner: -
--

CREATE POLICY tenant_isolation ON finance.reversal_allocations TO educore_app USING ((tenant_id = app_private.current_tenant_id())) WITH CHECK ((tenant_id = app_private.current_tenant_id()));


--
-- Name: reversals tenant_isolation; Type: POLICY; Schema: finance; Owner: -
--

CREATE POLICY tenant_isolation ON finance.reversals TO educore_app USING ((tenant_id = app_private.current_tenant_id())) WITH CHECK ((tenant_id = app_private.current_tenant_id()));


--
-- Name: invoices worker_read; Type: POLICY; Schema: finance; Owner: -
--

CREATE POLICY worker_read ON finance.invoices FOR SELECT TO educore_app USING (app_private.is_worker());


--
-- Name: payment_allocations worker_read; Type: POLICY; Schema: finance; Owner: -
--

CREATE POLICY worker_read ON finance.payment_allocations FOR SELECT TO educore_app USING (app_private.is_worker());


--
-- Name: payments worker_read; Type: POLICY; Schema: finance; Owner: -
--

CREATE POLICY worker_read ON finance.payments FOR SELECT TO educore_app USING (app_private.is_worker());


--
-- Name: ai_jobs; Type: ROW SECURITY; Schema: learning; Owner: -
--

ALTER TABLE learning.ai_jobs ENABLE ROW LEVEL SECURITY;

--
-- Name: ai_jobs teacher_scope; Type: POLICY; Schema: learning; Owner: -
--

CREATE POLICY teacher_scope ON learning.ai_jobs AS RESTRICTIVE TO educore_app USING (((NOT app_private.is_teacher()) OR (EXISTS ( SELECT 1
   FROM academic.groups g
  WHERE ((g.tenant_id = ai_jobs.tenant_id) AND (g.id = ai_jobs.group_id) AND (g.teacher_id = app_private.current_user_id())))))) WITH CHECK (((NOT app_private.is_teacher()) OR (EXISTS ( SELECT 1
   FROM academic.groups g
  WHERE ((g.tenant_id = ai_jobs.tenant_id) AND (g.id = ai_jobs.group_id) AND (g.teacher_id = app_private.current_user_id()))))));


--
-- Name: video_assets teacher_scope; Type: POLICY; Schema: learning; Owner: -
--

CREATE POLICY teacher_scope ON learning.video_assets AS RESTRICTIVE TO educore_app USING (((NOT app_private.is_teacher()) OR (EXISTS ( SELECT 1
   FROM academic.groups g
  WHERE ((g.tenant_id = video_assets.tenant_id) AND (g.id = video_assets.group_id) AND (g.teacher_id = app_private.current_user_id())))))) WITH CHECK (((NOT app_private.is_teacher()) OR (EXISTS ( SELECT 1
   FROM academic.groups g
  WHERE ((g.tenant_id = video_assets.tenant_id) AND (g.id = video_assets.group_id) AND (g.teacher_id = app_private.current_user_id()))))));


--
-- Name: ai_jobs tenant_isolation; Type: POLICY; Schema: learning; Owner: -
--

CREATE POLICY tenant_isolation ON learning.ai_jobs TO educore_app USING ((tenant_id = app_private.current_tenant_id())) WITH CHECK ((tenant_id = app_private.current_tenant_id()));


--
-- Name: video_assets tenant_isolation; Type: POLICY; Schema: learning; Owner: -
--

CREATE POLICY tenant_isolation ON learning.video_assets TO educore_app USING ((tenant_id = app_private.current_tenant_id())) WITH CHECK ((tenant_id = app_private.current_tenant_id()));


--
-- Name: video_assets; Type: ROW SECURITY; Schema: learning; Owner: -
--

ALTER TABLE learning.video_assets ENABLE ROW LEVEL SECURITY;

--
-- Name: communication_preferences; Type: ROW SECURITY; Schema: notifications; Owner: -
--

ALTER TABLE notifications.communication_preferences ENABLE ROW LEVEL SECURITY;

--
-- Name: notifications; Type: ROW SECURITY; Schema: notifications; Owner: -
--

ALTER TABLE notifications.notifications ENABLE ROW LEVEL SECURITY;

--
-- Name: communication_preferences teacher_scope; Type: POLICY; Schema: notifications; Owner: -
--

CREATE POLICY teacher_scope ON notifications.communication_preferences AS RESTRICTIVE TO educore_app USING (((NOT app_private.is_teacher()) OR (EXISTS ( SELECT 1
   FROM (academic.enrollments e
     JOIN academic.groups g ON (((g.tenant_id = e.tenant_id) AND (g.id = e.group_id))))
  WHERE ((e.tenant_id = communication_preferences.tenant_id) AND (e.student_id = communication_preferences.student_id) AND ((e.status)::text = 'Active'::text) AND (g.teacher_id = app_private.current_user_id())))))) WITH CHECK (((NOT app_private.is_teacher()) OR (EXISTS ( SELECT 1
   FROM (academic.enrollments e
     JOIN academic.groups g ON (((g.tenant_id = e.tenant_id) AND (g.id = e.group_id))))
  WHERE ((e.tenant_id = communication_preferences.tenant_id) AND (e.student_id = communication_preferences.student_id) AND ((e.status)::text = 'Active'::text) AND (g.teacher_id = app_private.current_user_id()))))));


--
-- Name: notifications teacher_scope; Type: POLICY; Schema: notifications; Owner: -
--

CREATE POLICY teacher_scope ON notifications.notifications AS RESTRICTIVE TO educore_app USING (((NOT app_private.is_teacher()) OR ((student_id IS NOT NULL) AND (EXISTS ( SELECT 1
   FROM (academic.enrollments e
     JOIN academic.groups g ON (((g.tenant_id = e.tenant_id) AND (g.id = e.group_id))))
  WHERE ((e.tenant_id = notifications.tenant_id) AND (e.student_id = notifications.student_id) AND ((e.status)::text = 'Active'::text) AND (g.teacher_id = app_private.current_user_id()))))))) WITH CHECK (((NOT app_private.is_teacher()) OR ((student_id IS NOT NULL) AND (EXISTS ( SELECT 1
   FROM (academic.enrollments e
     JOIN academic.groups g ON (((g.tenant_id = e.tenant_id) AND (g.id = e.group_id))))
  WHERE ((e.tenant_id = notifications.tenant_id) AND (e.student_id = notifications.student_id) AND ((e.status)::text = 'Active'::text) AND (g.teacher_id = app_private.current_user_id())))))));


--
-- Name: communication_preferences tenant_isolation; Type: POLICY; Schema: notifications; Owner: -
--

CREATE POLICY tenant_isolation ON notifications.communication_preferences TO educore_app USING ((tenant_id = app_private.current_tenant_id())) WITH CHECK ((tenant_id = app_private.current_tenant_id()));


--
-- Name: notifications tenant_isolation; Type: POLICY; Schema: notifications; Owner: -
--

CREATE POLICY tenant_isolation ON notifications.notifications TO educore_app USING ((tenant_id = app_private.current_tenant_id())) WITH CHECK ((tenant_id = app_private.current_tenant_id()));


--
-- Name: audit_logs; Type: ROW SECURITY; Schema: platform; Owner: -
--

ALTER TABLE platform.audit_logs ENABLE ROW LEVEL SECURITY;

--
-- Name: background_jobs; Type: ROW SECURITY; Schema: platform; Owner: -
--

ALTER TABLE platform.background_jobs ENABLE ROW LEVEL SECURITY;

--
-- Name: file_objects; Type: ROW SECURITY; Schema: platform; Owner: -
--

ALTER TABLE platform.file_objects ENABLE ROW LEVEL SECURITY;

--
-- Name: audit_logs global_auth_audit_insert; Type: POLICY; Schema: platform; Owner: -
--

CREATE POLICY global_auth_audit_insert ON platform.audit_logs FOR INSERT TO educore_app WITH CHECK (((tenant_id IS NULL) AND (((actor_type)::text = 'User'::text) OR (((actor_type)::text = 'PlatformOperator'::text) AND app_private.is_platform_operator()))));


--
-- Name: retention_policies global_policy_read; Type: POLICY; Schema: platform; Owner: -
--

CREATE POLICY global_policy_read ON platform.retention_policies FOR SELECT TO educore_app USING ((tenant_id IS NULL));


--
-- Name: idempotency_records; Type: ROW SECURITY; Schema: platform; Owner: -
--

ALTER TABLE platform.idempotency_records ENABLE ROW LEVEL SECURITY;

--
-- Name: legal_holds; Type: ROW SECURITY; Schema: platform; Owner: -
--

ALTER TABLE platform.legal_holds ENABLE ROW LEVEL SECURITY;

--
-- Name: outbox_events; Type: ROW SECURITY; Schema: platform; Owner: -
--

ALTER TABLE platform.outbox_events ENABLE ROW LEVEL SECURITY;

--
-- Name: retention_policies platform_global_policy; Type: POLICY; Schema: platform; Owner: -
--

CREATE POLICY platform_global_policy ON platform.retention_policies TO educore_app USING (((tenant_id IS NULL) AND app_private.is_platform_operator())) WITH CHECK (((tenant_id IS NULL) AND app_private.is_platform_operator()));


--
-- Name: legal_holds platform_lookup; Type: POLICY; Schema: platform; Owner: -
--

CREATE POLICY platform_lookup ON platform.legal_holds FOR SELECT TO educore_app USING (app_private.is_platform_operator());


--
-- Name: audit_logs platform_read; Type: POLICY; Schema: platform; Owner: -
--

CREATE POLICY platform_read ON platform.audit_logs FOR SELECT TO educore_app USING (app_private.is_platform_operator());


--
-- Name: retention_policies; Type: ROW SECURITY; Schema: platform; Owner: -
--

ALTER TABLE platform.retention_policies ENABLE ROW LEVEL SECURITY;

--
-- Name: retention_runs; Type: ROW SECURITY; Schema: platform; Owner: -
--

ALTER TABLE platform.retention_runs ENABLE ROW LEVEL SECURITY;

--
-- Name: file_objects teacher_scope; Type: POLICY; Schema: platform; Owner: -
--

CREATE POLICY teacher_scope ON platform.file_objects AS RESTRICTIVE TO educore_app USING (((NOT app_private.is_teacher()) OR (EXISTS ( SELECT 1
   FROM academic.groups g
  WHERE ((g.tenant_id = file_objects.tenant_id) AND (g.id = file_objects.group_id) AND (g.teacher_id = app_private.current_user_id())))))) WITH CHECK (((NOT app_private.is_teacher()) OR (EXISTS ( SELECT 1
   FROM academic.groups g
  WHERE ((g.tenant_id = file_objects.tenant_id) AND (g.id = file_objects.group_id) AND (g.teacher_id = app_private.current_user_id()))))));


--
-- Name: audit_logs tenant_isolation; Type: POLICY; Schema: platform; Owner: -
--

CREATE POLICY tenant_isolation ON platform.audit_logs TO educore_app USING ((tenant_id = app_private.current_tenant_id())) WITH CHECK ((tenant_id = app_private.current_tenant_id()));


--
-- Name: background_jobs tenant_isolation; Type: POLICY; Schema: platform; Owner: -
--

CREATE POLICY tenant_isolation ON platform.background_jobs TO educore_app USING ((tenant_id = app_private.current_tenant_id())) WITH CHECK ((tenant_id = app_private.current_tenant_id()));


--
-- Name: file_objects tenant_isolation; Type: POLICY; Schema: platform; Owner: -
--

CREATE POLICY tenant_isolation ON platform.file_objects TO educore_app USING ((tenant_id = app_private.current_tenant_id())) WITH CHECK ((tenant_id = app_private.current_tenant_id()));


--
-- Name: idempotency_records tenant_isolation; Type: POLICY; Schema: platform; Owner: -
--

CREATE POLICY tenant_isolation ON platform.idempotency_records TO educore_app USING ((tenant_id = app_private.current_tenant_id())) WITH CHECK ((tenant_id = app_private.current_tenant_id()));


--
-- Name: legal_holds tenant_isolation; Type: POLICY; Schema: platform; Owner: -
--

CREATE POLICY tenant_isolation ON platform.legal_holds TO educore_app USING ((tenant_id = app_private.current_tenant_id())) WITH CHECK ((tenant_id = app_private.current_tenant_id()));


--
-- Name: outbox_events tenant_isolation; Type: POLICY; Schema: platform; Owner: -
--

CREATE POLICY tenant_isolation ON platform.outbox_events TO educore_app USING ((tenant_id = app_private.current_tenant_id())) WITH CHECK ((tenant_id = app_private.current_tenant_id()));


--
-- Name: retention_policies tenant_isolation; Type: POLICY; Schema: platform; Owner: -
--

CREATE POLICY tenant_isolation ON platform.retention_policies TO educore_app USING ((tenant_id = app_private.current_tenant_id())) WITH CHECK ((tenant_id = app_private.current_tenant_id()));


--
-- Name: retention_runs tenant_isolation; Type: POLICY; Schema: platform; Owner: -
--

CREATE POLICY tenant_isolation ON platform.retention_runs TO educore_app USING ((tenant_id = app_private.current_tenant_id())) WITH CHECK ((tenant_id = app_private.current_tenant_id()));


--
-- Name: idempotency_records worker_expired_idempotency_delete; Type: POLICY; Schema: platform; Owner: -
--

CREATE POLICY worker_expired_idempotency_delete ON platform.idempotency_records FOR DELETE TO educore_app USING ((app_private.is_worker() AND (expires_at < now())));


--
-- Name: idempotency_records worker_expired_idempotency_read; Type: POLICY; Schema: platform; Owner: -
--

CREATE POLICY worker_expired_idempotency_read ON platform.idempotency_records FOR SELECT TO educore_app USING ((app_private.is_worker() AND (expires_at < now())));


--
-- Name: outbox_events worker_outbox_access; Type: POLICY; Schema: platform; Owner: -
--

CREATE POLICY worker_outbox_access ON platform.outbox_events TO educore_app USING (app_private.is_worker()) WITH CHECK (app_private.is_worker());


--
-- Name: background_jobs worker_queue_access; Type: POLICY; Schema: platform; Owner: -
--

CREATE POLICY worker_queue_access ON platform.background_jobs TO educore_app USING (app_private.is_worker()) WITH CHECK (app_private.is_worker());


--
-- Name: invoices; Type: ROW SECURITY; Schema: subscriptions; Owner: -
--

ALTER TABLE subscriptions.invoices ENABLE ROW LEVEL SECURITY;

--
-- Name: tenant_subscriptions teacher_no_del_sub; Type: POLICY; Schema: subscriptions; Owner: -
--

CREATE POLICY teacher_no_del_sub ON subscriptions.tenant_subscriptions AS RESTRICTIVE FOR DELETE TO educore_app USING ((NOT app_private.is_teacher()));


--
-- Name: tenant_subscriptions teacher_no_upd_sub; Type: POLICY; Schema: subscriptions; Owner: -
--

CREATE POLICY teacher_no_upd_sub ON subscriptions.tenant_subscriptions AS RESTRICTIVE FOR UPDATE TO educore_app USING ((NOT app_private.is_teacher())) WITH CHECK ((NOT app_private.is_teacher()));


--
-- Name: tenant_subscriptions teacher_no_write_sub; Type: POLICY; Schema: subscriptions; Owner: -
--

CREATE POLICY teacher_no_write_sub ON subscriptions.tenant_subscriptions AS RESTRICTIVE FOR INSERT TO educore_app WITH CHECK ((NOT app_private.is_teacher()));


--
-- Name: tenant_subscriptions teacher_read_quota; Type: POLICY; Schema: subscriptions; Owner: -
--

CREATE POLICY teacher_read_quota ON subscriptions.tenant_subscriptions AS RESTRICTIVE FOR SELECT TO educore_app USING (true);


--
-- Name: invoices teacher_scope; Type: POLICY; Schema: subscriptions; Owner: -
--

CREATE POLICY teacher_scope ON subscriptions.invoices AS RESTRICTIVE TO educore_app USING ((NOT app_private.is_teacher())) WITH CHECK ((NOT app_private.is_teacher()));


--
-- Name: invoices tenant_isolation; Type: POLICY; Schema: subscriptions; Owner: -
--

CREATE POLICY tenant_isolation ON subscriptions.invoices TO educore_app USING ((tenant_id = app_private.current_tenant_id())) WITH CHECK ((tenant_id = app_private.current_tenant_id()));


--
-- Name: tenant_subscriptions tenant_isolation; Type: POLICY; Schema: subscriptions; Owner: -
--

CREATE POLICY tenant_isolation ON subscriptions.tenant_subscriptions TO educore_app USING ((tenant_id = app_private.current_tenant_id())) WITH CHECK ((tenant_id = app_private.current_tenant_id()));


--
-- Name: tenant_subscriptions; Type: ROW SECURITY; Schema: subscriptions; Owner: -
--

ALTER TABLE subscriptions.tenant_subscriptions ENABLE ROW LEVEL SECURITY;

--
-- Name: invitations invitation_token_lookup; Type: POLICY; Schema: tenancy; Owner: -
--

CREATE POLICY invitation_token_lookup ON tenancy.invitations FOR SELECT TO educore_app USING (app_private.flag('app.invitation_lookup'::text));


--
-- Name: invitations; Type: ROW SECURITY; Schema: tenancy; Owner: -
--

ALTER TABLE tenancy.invitations ENABLE ROW LEVEL SECURITY;

--
-- Name: memberships membership_self_read; Type: POLICY; Schema: tenancy; Owner: -
--

CREATE POLICY membership_self_read ON tenancy.memberships FOR SELECT TO educore_app USING ((user_id = app_private.current_user_id()));


--
-- Name: tenants membership_tenant_read; Type: POLICY; Schema: tenancy; Owner: -
--

CREATE POLICY membership_tenant_read ON tenancy.tenants FOR SELECT TO educore_app USING (((app_private.current_user_id() IS NOT NULL) AND (EXISTS ( SELECT 1
   FROM tenancy.memberships m
  WHERE ((m.tenant_id = tenants.id) AND (m.user_id = app_private.current_user_id()) AND ((m.status)::text = 'Active'::text))))));


--
-- Name: memberships; Type: ROW SECURITY; Schema: tenancy; Owner: -
--

ALTER TABLE tenancy.memberships ENABLE ROW LEVEL SECURITY;

--
-- Name: tenants platform_provision; Type: POLICY; Schema: tenancy; Owner: -
--

CREATE POLICY platform_provision ON tenancy.tenants FOR INSERT TO educore_app WITH CHECK (app_private.is_platform_operator());


--
-- Name: tenants platform_read; Type: POLICY; Schema: tenancy; Owner: -
--

CREATE POLICY platform_read ON tenancy.tenants FOR SELECT TO educore_app USING (app_private.is_platform_operator());


--
-- Name: tenants platform_update; Type: POLICY; Schema: tenancy; Owner: -
--

CREATE POLICY platform_update ON tenancy.tenants FOR UPDATE TO educore_app USING (app_private.is_platform_operator()) WITH CHECK (app_private.is_platform_operator());


--
-- Name: invitations tenant_isolation; Type: POLICY; Schema: tenancy; Owner: -
--

CREATE POLICY tenant_isolation ON tenancy.invitations TO educore_app USING ((tenant_id = app_private.current_tenant_id())) WITH CHECK ((tenant_id = app_private.current_tenant_id()));


--
-- Name: memberships tenant_isolation; Type: POLICY; Schema: tenancy; Owner: -
--

CREATE POLICY tenant_isolation ON tenancy.memberships TO educore_app USING ((tenant_id = app_private.current_tenant_id())) WITH CHECK ((tenant_id = app_private.current_tenant_id()));


--
-- Name: tenant_sequences tenant_isolation; Type: POLICY; Schema: tenancy; Owner: -
--

CREATE POLICY tenant_isolation ON tenancy.tenant_sequences TO educore_app USING ((tenant_id = app_private.current_tenant_id())) WITH CHECK ((tenant_id = app_private.current_tenant_id()));


--
-- Name: tenants tenant_self; Type: POLICY; Schema: tenancy; Owner: -
--

CREATE POLICY tenant_self ON tenancy.tenants TO educore_app USING ((id = app_private.current_tenant_id())) WITH CHECK ((id = app_private.current_tenant_id()));


--
-- Name: tenant_sequences; Type: ROW SECURITY; Schema: tenancy; Owner: -
--

ALTER TABLE tenancy.tenant_sequences ENABLE ROW LEVEL SECURITY;

--
-- Name: tenants; Type: ROW SECURITY; Schema: tenancy; Owner: -
--

ALTER TABLE tenancy.tenants ENABLE ROW LEVEL SECURITY;

--
-- PostgreSQL database dump complete
--

\unrestrict IyfdG4UME04HB8tYej6eXfHyxLx2kVO8BnL0PlUEg9hob8g6bMeBxNBCHgRSyF9

