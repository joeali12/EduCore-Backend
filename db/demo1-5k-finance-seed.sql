-- DEMO 1: ~5000 students + finance/attendance (tenant educore-load-b). Local only.
-- Owner: load-owner-b@example.invalid / EduCoreLocalTest!2026
\set ON_ERROR_STOP on
BEGIN;

DO $$
BEGIN
    IF current_database() <> 'educore' OR current_user <> 'postgres' THEN
        RAISE EXCEPTION 'Refusing seed: expected postgres@educore';
    END IF;
    IF EXISTS (SELECT 1 FROM tenancy.tenants WHERE id = '22222222-2222-4222-8222-222222222221') THEN
        RAISE EXCEPTION 'Load-B tenant already exists. Skip or reset before reseeding.';
    END IF;
END $$;

INSERT INTO tenancy.tenants
    (id,name,slug,type,status,time_zone_id,academic_year_start_month,academic_year_start_day,created_at,updated_at)
VALUES
('22222222-2222-4222-8222-222222222221','EduCore Synthetic Load B','educore-load-b','PrivateTeacher','Active','Africa/Cairo',9,1,now(),now());

INSERT INTO identity.users
    (id,email,normalized_email,password_hash,full_name,phone,status,email_confirmed,
     failed_login_count,created_at,updated_at)
VALUES
('22222222-2222-4222-8222-222222222222','load-owner-b@example.invalid','load-owner-b@example.invalid',
 'AQAAAAIAAYagAAAAEDAxMjM0NTY3ODlhYmNkZWbNJHDPrmxEK8KfVh6orBQpKvfsy3udhe/y4RmAKs0Yww==',
 'Synthetic Owner B','+201000000002','Active',true,0,now(),now())
ON CONFLICT (id) DO NOTHING;

INSERT INTO tenancy.memberships
    (id,user_id,role,status,permissions_version,permissions,accepted_at,tenant_id,created_at,updated_at)
VALUES
(md5('educore-load-membership-b')::uuid,'22222222-2222-4222-8222-222222222222','Owner','Active',1,'[]'::jsonb,now(),
 '22222222-2222-4222-8222-222222222221',now(),now());

INSERT INTO subscriptions.tenant_subscriptions
    (id,plan_id,status,current_period_start,current_period_end,next_billing_date,tenant_id,created_at,updated_at)
VALUES
(md5('educore-load-sub-b')::uuid,'10000000-0000-0000-0000-000000000001','Active',
 CURRENT_DATE, CURRENT_DATE + 30, CURRENT_DATE + 30,
 '22222222-2222-4222-8222-222222222221', now(), now());

CREATE TEMP TABLE _seed_groups ON COMMIT DROP AS
SELECT g.group_no,
       md5('educore-load-group-b-'||g.group_no)::uuid AS group_id
FROM generate_series(1, 100) g(group_no);

INSERT INTO academic.groups
    (id,name,description,subject,monthly_fee,capacity,status,academic_year,created_by_user_id,tenant_id,created_at,updated_at)
SELECT group_id, 'LoadB Group '||group_no, 'DEMO 1 5k finance group',
       CASE WHEN group_no%3=0 THEN 'Mathematics' WHEN group_no%3=1 THEN 'Science' ELSE 'English' END,
       1000, 50, 'Active', '2026-2027',
       '22222222-2222-4222-8222-222222222222',
       '22222222-2222-4222-8222-222222222221', now(), now()
FROM _seed_groups;

CREATE TEMP TABLE _seed_students ON COMMIT DROP AS
SELECT n.local_no,
       ceil(n.local_no / 50.0)::int AS group_no,
       md5('educore-load-student-b-'||n.local_no)::uuid AS student_id
FROM generate_series(1, 5000) n(local_no);

INSERT INTO academic.students
    (id,student_code,full_name,guardian_name,guardian_phone,guardian_email,status,enrolled_at,
     created_by_user_id,tenant_id,created_at,updated_at)
SELECT student_id, 'LB-'||lpad(local_no::text,5,'0'),
       'LoadB Student '||local_no, 'Guardian '||local_no,
       '+201100'||lpad((local_no%1000000)::text,6,'0'),
       'lb-guardian-'||local_no||'@example.invalid', 'Active', current_date-((local_no%90)::int),
       '22222222-2222-4222-8222-222222222222',
       '22222222-2222-4222-8222-222222222221', now(), now()
FROM _seed_students;

INSERT INTO academic.enrollments
    (id,student_id,group_id,enrolled_at,status,tenant_id,created_at,updated_at)
SELECT md5('educore-load-enrollment-b-'||student_id::text)::uuid, student_id, g.group_id,
       current_date-((s.local_no%90)::int), 'Active',
       '22222222-2222-4222-8222-222222222221', now(), now()
FROM _seed_students s JOIN _seed_groups g USING (group_no);

CREATE TEMP TABLE _seed_sessions ON COMMIT DROP AS
SELECT g.group_no, g.group_id,
       md5('educore-load-session-b-'||g.group_id::text||'-1')::uuid AS session_id
FROM _seed_groups g;

INSERT INTO academic.class_sessions
    (id,group_id,title,starts_at,ends_at,status,created_by_user_id,tenant_id,created_at,updated_at)
SELECT session_id, group_id, 'LoadB Lesson 1',
       now()-interval '2 days', now()-interval '2 days'+interval '90 minutes',
       'Completed', '22222222-2222-4222-8222-222222222222',
       '22222222-2222-4222-8222-222222222221', now(), now()
FROM _seed_sessions;

INSERT INTO attendance.attendance_records
    (id,class_session_id,student_id,status,recorded_at,recorded_by_user_id,tenant_id,created_at,updated_at)
SELECT md5('educore-load-att-b-'||s.student_id::text)::uuid,
       c.session_id, s.student_id,
       CASE WHEN s.local_no % 2 = 0 THEN 'Present' ELSE 'Absent' END,
       now(), '22222222-2222-4222-8222-222222222222',
       '22222222-2222-4222-8222-222222222221', now(), now()
FROM _seed_students s JOIN _seed_sessions c USING (group_no);

INSERT INTO finance.invoices
    (id,number,student_id,group_id,issue_date,due_date,currency,subtotal,total_amount,paid_amount,status,
     created_by_user_id,tenant_id,created_at,updated_at)
SELECT md5('educore-load-invoice-b-'||student_id::text)::uuid,
       'LB-I-'||lpad(local_no::text,5,'0'), student_id, g.group_id,
       date_trunc('month', current_date)::date,
       (date_trunc('month', current_date) + interval '1 month - 1 day')::date,
       'EGP', 1000, 1000,
       CASE WHEN local_no%2=0 THEN 1000 ELSE 0 END,
       CASE WHEN local_no%2=0 THEN 'Paid' ELSE 'Issued' END,
       '22222222-2222-4222-8222-222222222222',
       '22222222-2222-4222-8222-222222222221', now(), now()
FROM _seed_students s JOIN _seed_groups g USING (group_no);

INSERT INTO finance.invoice_lines
    (id,invoice_id,description,quantity,unit_amount,line_amount,sort_order,tenant_id,created_at,updated_at)
SELECT md5('educore-load-invoice-line-b-'||student_id::text)::uuid,
       md5('educore-load-invoice-b-'||student_id::text)::uuid,
       'Monthly tuition', 1, 1000, 1000, 1,
       '22222222-2222-4222-8222-222222222221', now(), now()
FROM _seed_students;

INSERT INTO finance.payments
    (id,number,student_id,amount,currency,method,source,status,paid_at,recorded_by_user_id,tenant_id,created_at,updated_at)
SELECT md5('educore-load-payment-b-'||student_id::text)::uuid,
       'LB-P-'||lpad(local_no::text,5,'0'), student_id, 1000, 'EGP', 'Cash', 'Manual', 'Completed',
       now(), '22222222-2222-4222-8222-222222222222',
       '22222222-2222-4222-8222-222222222221', now(), now()
FROM _seed_students WHERE local_no%2=0;

INSERT INTO finance.payment_allocations
    (id,payment_id,invoice_id,amount,reversed_amount,tenant_id,created_at,updated_at)
SELECT md5('educore-load-allocation-b-'||student_id::text)::uuid,
       md5('educore-load-payment-b-'||student_id::text)::uuid,
       md5('educore-load-invoice-b-'||student_id::text)::uuid,
       1000, 0, '22222222-2222-4222-8222-222222222221', now(), now()
FROM _seed_students WHERE local_no%2=0;

COMMIT;

SELECT 'students' AS metric, count(*)::text AS value
FROM academic.students WHERE tenant_id='22222222-2222-4222-8222-222222222221'
UNION ALL SELECT 'invoices_issued', count(*)::text FROM finance.invoices
  WHERE tenant_id='22222222-2222-4222-8222-222222222221' AND status='Issued'
UNION ALL SELECT 'invoices_paid', count(*)::text FROM finance.invoices
  WHERE tenant_id='22222222-2222-4222-8222-222222222221' AND status='Paid'
UNION ALL SELECT 'attendance_present', count(*)::text FROM attendance.attendance_records
  WHERE tenant_id='22222222-2222-4222-8222-222222222221' AND status='Present'
UNION ALL SELECT 'attendance_absent', count(*)::text FROM attendance.attendance_records
  WHERE tenant_id='22222222-2222-4222-8222-222222222221' AND status='Absent';
