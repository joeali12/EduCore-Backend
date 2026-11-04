-- Local-only synthetic dataset for performance and tenant-isolation exercises.
-- Run only through tools/performance/seed-local.sh against the disposable
-- educore-postgres Docker container. This intentionally does not seed files,
-- send messages, call payment providers, or create real personal data.
\set ON_ERROR_STOP on
BEGIN;

DO $$
BEGIN
    IF current_database() <> 'educore' OR current_user <> 'postgres' OR inet_server_addr() IS NOT NULL THEN
        RAISE EXCEPTION 'Refusing seed: expected local Unix-socket superuser connection to database educore';
    END IF;
    IF EXISTS (SELECT 1 FROM tenancy.tenants WHERE slug IN ('educore-load-a', 'educore-load-b')) THEN
        RAISE EXCEPTION 'Synthetic tenants already exist. Reset the disposable local database before reseeding.';
    END IF;
END $$;

CREATE TEMP TABLE _seed_tenants (
    tenant_id uuid PRIMARY KEY,
    user_id uuid NOT NULL,
    slug text NOT NULL,
    tenant_name text NOT NULL,
    student_count integer NOT NULL
) ON COMMIT DROP;

INSERT INTO _seed_tenants VALUES
('11111111-1111-4111-8111-111111111111','11111111-1111-4111-8111-111111111112','educore-load-a','EduCore Synthetic Load A',45000),
('22222222-2222-4222-8222-222222222221','22222222-2222-4222-8222-222222222222','educore-load-b','EduCore Synthetic Load B',5000);

INSERT INTO tenancy.tenants
    (id,name,slug,type,status,time_zone_id,academic_year_start_month,academic_year_start_day,created_at,updated_at)
SELECT tenant_id, tenant_name, slug, 'PrivateTeacher', 'Active', 'Africa/Cairo', 9, 1, now(), now()
FROM _seed_tenants;

-- Local-only demo credential: EduCoreLocalTest!2026 (same for both owners).
-- It exists only in this guarded local SQL seed and must never be deployed.
INSERT INTO identity.users
    (id,email,normalized_email,password_hash,full_name,phone,status,email_confirmed,
     failed_login_count,created_at,updated_at)
VALUES
('11111111-1111-4111-8111-111111111112','load-owner-a@example.invalid','load-owner-a@example.invalid',
 'AQAAAAIAAYagAAAAEDAxMjM0NTY3ODlhYmNkZWbNJHDPrmxEK8KfVh6orBQpKvfsy3udhe/y4RmAKs0Yww==','Synthetic Owner A','+201000000001','Active',true,0,now(),now()),
('22222222-2222-4222-8222-222222222222','load-owner-b@example.invalid','load-owner-b@example.invalid',
 'AQAAAAIAAYagAAAAEDAxMjM0NTY3ODlhYmNkZWbNJHDPrmxEK8KfVh6orBQpKvfsy3udhe/y4RmAKs0Yww==','Synthetic Owner B','+201000000002','Active',true,0,now(),now());

INSERT INTO tenancy.memberships
    (id,user_id,role,status,permissions_version,permissions,accepted_at,tenant_id,created_at,updated_at)
SELECT md5('educore-load-membership-'||tenant_id::text)::uuid, user_id, 'Owner', 'Active', 1,
       '[]'::jsonb, now(), tenant_id, now(), now()
FROM _seed_tenants;

CREATE TEMP TABLE _seed_groups ON COMMIT DROP AS
SELECT t.tenant_id, t.user_id, g.group_no,
       md5('educore-load-group-'||t.tenant_id::text||'-'||g.group_no)::uuid AS group_id
FROM _seed_tenants t
CROSS JOIN LATERAL generate_series(1, ceil(t.student_count / 50.0)::int) g(group_no);

INSERT INTO academic.groups
    (id,name,description,subject,monthly_fee,capacity,status,academic_year,created_by_user_id,tenant_id,created_at,updated_at)
SELECT group_id, 'Synthetic Group '||group_no, 'Generated for local performance testing',
       CASE WHEN group_no%3=0 THEN 'Mathematics' WHEN group_no%3=1 THEN 'Science' ELSE 'English' END,
       1000, 50, 'Active', '2026-2027', user_id, tenant_id, now(), now()
FROM _seed_groups;

CREATE TEMP TABLE _seed_students ON COMMIT DROP AS
SELECT t.tenant_id, t.user_id, n.local_no,
       ceil(n.local_no / 50.0)::int AS group_no,
       md5('educore-load-student-'||t.tenant_id::text||'-'||n.local_no)::uuid AS student_id
FROM _seed_tenants t
CROSS JOIN LATERAL generate_series(1, t.student_count) n(local_no);

INSERT INTO academic.students
    (id,student_code,full_name,guardian_name,guardian_phone,guardian_email,status,enrolled_at,
     created_by_user_id,tenant_id,created_at,updated_at)
SELECT student_id, 'SYN-'||substr(md5(tenant_id::text||local_no),1,16),
       'Synthetic Student '||local_no, 'Synthetic Guardian '||local_no,
       '+201000'||lpad((local_no%10000000)::text,7,'0'),
       'guardian-'||local_no||'@example.invalid', 'Active', current_date-((local_no%300)::int),
       user_id, tenant_id, now(), now()
FROM _seed_students;

INSERT INTO academic.enrollments
    (id,student_id,group_id,enrolled_at,status,tenant_id,created_at,updated_at)
SELECT md5('educore-load-enrollment-'||student_id::text)::uuid, student_id, g.group_id,
       current_date-((s.local_no%300)::int), 'Active', s.tenant_id, now(), now()
FROM _seed_students s JOIN _seed_groups g USING (tenant_id,group_no);

CREATE TEMP TABLE _seed_sessions ON COMMIT DROP AS
SELECT g.tenant_id,g.user_id,g.group_no,g.group_id,n.session_no,
       md5('educore-load-session-'||g.group_id::text||'-'||n.session_no)::uuid AS session_id
FROM _seed_groups g CROSS JOIN generate_series(1,4) n(session_no);

INSERT INTO academic.class_sessions
    (id,group_id,title,starts_at,ends_at,status,created_by_user_id,tenant_id,created_at,updated_at)
SELECT session_id, group_id, 'Synthetic Lesson '||session_no,
       now()-((session_no*7)||' days')::interval,
       now()-((session_no*7)||' days')::interval+interval '90 minutes',
       'Completed',user_id,tenant_id,now(),now()
FROM _seed_sessions;

INSERT INTO attendance.attendance_records
    (id,class_session_id,student_id,status,recorded_at,recorded_by_user_id,tenant_id,created_at,updated_at)
SELECT md5('educore-load-attendance-'||s.student_id::text||'-'||c.session_id::text)::uuid,
       c.session_id,s.student_id,
       CASE WHEN (s.local_no+c.session_no)%17=0 THEN 'Absent'
            WHEN (s.local_no+c.session_no)%11=0 THEN 'Late' ELSE 'Present' END,
       now(),s.user_id,s.tenant_id,now(),now()
FROM _seed_students s JOIN _seed_sessions c USING (tenant_id,group_no);

CREATE TEMP TABLE _seed_exams ON COMMIT DROP AS
SELECT g.tenant_id,g.user_id,g.group_no,g.group_id,
       md5('educore-load-exam-'||g.group_id::text)::uuid AS exam_id
FROM _seed_groups g;

INSERT INTO exams.exams
    (id,group_id,title,instructions,total_marks,status,source,created_by_user_id,tenant_id,created_at,updated_at)
SELECT exam_id,group_id,'Synthetic Assessment '||group_no,'Generated synthetic questions',100,
       'Published','Manual',user_id,tenant_id,now(),now()
FROM _seed_exams;

INSERT INTO exams.exam_questions
    (id,exam_id,sort_order,text,marks,answer_key,tenant_id,created_at,updated_at)
SELECT md5('educore-load-question-'||exam_id::text||'-'||q.question_no)::uuid,
       exam_id,q.question_no,'Synthetic question '||q.question_no,20,'Synthetic answer',tenant_id,now(),now()
FROM _seed_exams CROSS JOIN generate_series(1,5) q(question_no);

INSERT INTO exams.exam_marks
    (id,exam_id,student_id,score,graded_by_user_id,graded_at,tenant_id,created_at,updated_at)
SELECT md5('educore-load-mark-'||s.student_id::text||'-'||e.exam_id::text)::uuid,
       e.exam_id,s.student_id,(s.local_no%101)::numeric,s.user_id,now(),s.tenant_id,now(),now()
FROM _seed_students s JOIN _seed_exams e USING (tenant_id,group_no);

INSERT INTO finance.invoices
    (id,number,student_id,group_id,issue_date,due_date,currency,subtotal,total_amount,paid_amount,status,
     created_by_user_id,tenant_id,created_at,updated_at)
SELECT md5('educore-load-invoice-'||student_id::text)::uuid,
       'SYN-I-'||substr(md5(student_id::text),1,20),student_id,g.group_id,
       current_date-30,current_date+5,'EGP',1000,1000,
       CASE WHEN local_no%2=0 THEN 1000 ELSE 0 END,
       CASE WHEN local_no%2=0 THEN 'Paid' ELSE 'Issued' END,
       s.user_id,s.tenant_id,now(),now()
FROM _seed_students s JOIN _seed_groups g USING (tenant_id,group_no);

INSERT INTO finance.invoice_lines
    (id,invoice_id,description,quantity,unit_amount,line_amount,sort_order,tenant_id,created_at,updated_at)
SELECT md5('educore-load-invoice-line-'||student_id::text)::uuid,
       md5('educore-load-invoice-'||student_id::text)::uuid,'Synthetic monthly tuition',1,1000,1000,1,
       tenant_id,now(),now()
FROM _seed_students;

INSERT INTO finance.payments
    (id,number,student_id,amount,currency,method,source,status,paid_at,recorded_by_user_id,tenant_id,created_at,updated_at)
SELECT md5('educore-load-payment-'||student_id::text)::uuid,
       'SYN-P-'||substr(md5(student_id::text),1,20),student_id,1000,'EGP','Cash','Manual','Completed',
       now(),user_id,tenant_id,now(),now()
FROM _seed_students WHERE local_no%2=0;

INSERT INTO finance.payment_allocations
    (id,payment_id,invoice_id,amount,reversed_amount,tenant_id,created_at,updated_at)
SELECT md5('educore-load-allocation-'||student_id::text)::uuid,
       md5('educore-load-payment-'||student_id::text)::uuid,
       md5('educore-load-invoice-'||student_id::text)::uuid,1000,0,tenant_id,now(),now()
FROM _seed_students WHERE local_no%2=0;

COMMIT;

SELECT 'synthetic_data' AS dataset,
       (SELECT count(*) FROM academic.students WHERE tenant_id IN ('11111111-1111-4111-8111-111111111111','22222222-2222-4222-8222-222222222221')) AS students,
       (SELECT count(*) FROM attendance.attendance_records WHERE tenant_id IN ('11111111-1111-4111-8111-111111111111','22222222-2222-4222-8222-222222222221')) AS attendance_rows,
       (SELECT count(*) FROM finance.invoices WHERE tenant_id IN ('11111111-1111-4111-8111-111111111111','22222222-2222-4222-8222-222222222221')) AS invoices,
       (SELECT count(*) FROM finance.payments WHERE tenant_id IN ('11111111-1111-4111-8111-111111111111','22222222-2222-4222-8222-222222222221')) AS payments,
       (SELECT count(*) FROM exams.exam_marks WHERE tenant_id IN ('11111111-1111-4111-8111-111111111111','22222222-2222-4222-8222-222222222221')) AS exam_marks;
