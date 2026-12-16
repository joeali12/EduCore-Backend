-- DEMO 1 only: tiny dataset for AI smoke. Password for owner: EduCoreLocalTest!2026
\set ON_ERROR_STOP on
BEGIN;

INSERT INTO tenancy.tenants
    (id,name,slug,type,status,time_zone_id,academic_year_start_month,academic_year_start_day,created_at,updated_at)
VALUES
('aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa','DEMO 1 AI Tenant','demo1-ai','PrivateTeacher','Active','Africa/Cairo',9,1,now(),now())
ON CONFLICT (id) DO NOTHING;

INSERT INTO identity.users
    (id,email,normalized_email,password_hash,full_name,phone,status,email_confirmed,
     failed_login_count,created_at,updated_at)
VALUES
('bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb','demo1-owner@example.invalid','demo1-owner@example.invalid',
 'AQAAAAIAAYagAAAAEDAxMjM0NTY3ODlhYmNkZWbNJHDPrmxEK8KfVh6orBQpKvfsy3udhe/y4RmAKs0Yww==',
 'DEMO 1 Owner','+201111111111','Active',true,0,now(),now())
ON CONFLICT (id) DO NOTHING;

INSERT INTO tenancy.memberships
    (id,user_id,role,status,permissions_version,permissions,accepted_at,tenant_id,created_at,updated_at)
VALUES
('cccccccc-cccc-4ccc-8ccc-cccccccccccc','bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb','Owner','Active',1,'[]'::jsonb,now(),
 'aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa',now(),now())
ON CONFLICT (id) DO NOTHING;

INSERT INTO subscriptions.tenant_subscriptions
    (id,plan_id,status,current_period_start,current_period_end,next_billing_date,tenant_id,created_at,updated_at)
VALUES
('dddddddd-dddd-4ddd-8ddd-dddddddddddd','10000000-0000-0000-0000-000000000001','Active',
 CURRENT_DATE, CURRENT_DATE + 30, CURRENT_DATE + 30,
 'aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa', now(), now())
ON CONFLICT (id) DO NOTHING;

INSERT INTO academic.groups
    (id,name,description,subject,monthly_fee,capacity,status,academic_year,created_by_user_id,tenant_id,created_at,updated_at)
VALUES
('eeeeeeee-eeee-4eee-8eee-eeeeeeeeeeee','DEMO 1 Math Group','AI smoke group','Mathematics',500,30,'Active','2026-2027',
 'bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb','aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa',now(),now())
ON CONFLICT (id) DO NOTHING;

COMMIT;
