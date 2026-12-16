-- Demo portal accounts matching web/index.html (Identity v3 PBKDF2-SHA512 hashes).
-- Center tenant aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa plus a solo PrivateTeacher tenant.
\set ON_ERROR_STOP on
BEGIN;

INSERT INTO tenancy.tenants
    (id,name,slug,type,status,time_zone_id,academic_year_start_month,academic_year_start_day,created_at,updated_at)
VALUES
('aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa','سنتر الفاتح التعليمي','demo1-center','EducationCenter','Active','Africa/Cairo',9,1,now(),now())
ON CONFLICT (id) DO UPDATE
SET type = 'EducationCenter', name = 'سنتر الفاتح التعليمي', updated_at = now();

INSERT INTO tenancy.tenants
    (id,name,slug,type,status,time_zone_id,academic_year_start_month,academic_year_start_day,created_at,updated_at)
VALUES
('a1111111-aaaa-4aaa-8aaa-aaaaaaaaaaaa','هشام عادل — معلم مستقل','demo1-solo','PrivateTeacher','Active','Africa/Cairo',9,1,now(),now())
ON CONFLICT (id) DO NOTHING;

INSERT INTO identity.users
    (id,email,normalized_email,password_hash,full_name,phone,status,email_confirmed,failed_login_count,created_at,updated_at)
VALUES
('bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb','owner@educore.local','owner@educore.local',
 'AQAAAAIAAYagAAAAELL/uyUqQ3DsZQ3r0f6lAzdVzYx/y6px5w2A+VVNcBP8OM2Izen5UZ8mRP5HhY/mCw==',
 'أ/ يوسف عبد المنعم','+201111111111','Active',true,0,now(),now())
ON CONFLICT (id) DO UPDATE
SET failed_login_count = 0, lockout_ends_at = NULL, status = 'Active', email_confirmed = true, updated_at = now();

INSERT INTO identity.users
    (id,email,normalized_email,password_hash,full_name,phone,status,email_confirmed,failed_login_count,created_at,updated_at)
VALUES
('b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb','teacher@educore.local','teacher@educore.local',
 'AQAAAAIAAYagAAAAELL/uyUqQ3DsZQ3r0f6lAzdVzYx/y6px5w2A+VVNcBP8OM2Izen5UZ8mRP5HhY/mCw==',
 'أ/ يوسف عبد المنعم','+201111111112','Active',true,0,now(),now()),
('b2222222-bbbb-4bbb-8bbb-bbbbbbbbbbbb','arabic@educore.local','arabic@educore.local',
 'AQAAAAIAAYagAAAAEO/4OOptZDDK7tYFbC/ZySnPAa15ZFVxE42vyCkBGxtlpGjFznalO19btP8O7LABMQ==',
 'أ/ كمال الشيخ','+201111111113','Active',true,0,now(),now()),
('b3333333-bbbb-4bbb-8bbb-bbbbbbbbbbbb','chem@educore.local','chem@educore.local',
 'AQAAAAIAAYagAAAAEH7QSUb1Wvli7VpADS64Wv3tMi7jV9n7lG327JE6ojKlsiowoYVXcvk2rTshptHWyA==',
 'أ/ سامح نصر','+201111111114','Active',true,0,now(),now()),
('b4444444-bbbb-4bbb-8bbb-bbbbbbbbbbbb','secretary@educore.local','secretary@educore.local',
 'AQAAAAIAAYagAAAAEDJghB9JRTP7SV8H6zPxH2PAXtLfznbLxDfr3ObBWBswM+vCH41DOttod2QIqcwm4Q==',
 'أ/ منى ناصر','+201111111115','Active',true,0,now(),now()),
('b5555555-bbbb-4bbb-8bbb-bbbbbbbbbbbb','secretary2@educore.local','secretary2@educore.local',
 'AQAAAAIAAYagAAAAEDJghB9JRTP7SV8H6zPxH2PAXtLfznbLxDfr3ObBWBswM+vCH41DOttod2QIqcwm4Q==',
 'أ/ هالة جمال','+201111111116','Active',true,0,now(),now()),
('b6666666-bbbb-4bbb-8bbb-bbbbbbbbbbbb','solo@educore.local','solo@educore.local',
 'AQAAAAIAAYagAAAAEIiqsim8KM6f/p8PNatw1KjvQdCeM/gyTsYF0fKVe8tQWoAXRKVg+DDd1cLxV8gy8Q==',
 'أ/ هشام عادل','+201111111117','Active',true,0,now(),now()),
('b7777777-bbbb-4bbb-8bbb-bbbbbbbbbbbb','student@educore.local','student@educore.local',
 'AQAAAAIAAYagAAAAEFXi/FpE1B/boFYLhow+WLSQbQI4UUimHEeGc9xuSY0K+UVdaIpK4eZKoxJyMV/fkg==',
 'يوسف أحمد عبد الرحمن','+201111111118','Active',true,0,now(),now())
ON CONFLICT (id) DO UPDATE
SET password_hash = EXCLUDED.password_hash,
    full_name = EXCLUDED.full_name,
    status = 'Active',
    email_confirmed = true,
    failed_login_count = 0,
    lockout_ends_at = NULL,
    updated_at = now();

-- Student portal uses MembershipRole.Student plus ai.generate.
INSERT INTO tenancy.memberships
    (id,user_id,role,status,permissions_version,permissions,accepted_at,tenant_id,created_at,updated_at)
VALUES
('c1111111-cccc-4ccc-8ccc-cccccccccccc','b1111111-bbbb-4bbb-8bbb-bbbbbbbbbbbb','Owner','Active',1,'[]'::jsonb,now(),
 'aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa',now(),now()),
('c2222222-cccc-4ccc-8ccc-cccccccccccc','b2222222-bbbb-4bbb-8bbb-bbbbbbbbbbbb','Teacher','Active',1,
 '["groups.read","students.roster.read","attendance.read","attendance.write","exams.read","exams.write","exams.grade","exams.approve","files.read","files.upload","content.read","content.write","alerts.read","alerts.write","ai.generate"]'::jsonb,now(),
 'aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa',now(),now()),
('c3333333-cccc-4ccc-8ccc-cccccccccccc','b3333333-bbbb-4bbb-8bbb-bbbbbbbbbbbb','Teacher','Active',1,
 '["groups.read","students.roster.read","attendance.read","attendance.write","exams.read","exams.write","exams.grade","exams.approve","files.read","files.upload","content.read","content.write","alerts.read","alerts.write","ai.generate"]'::jsonb,now(),
 'aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa',now(),now()),
('c4444444-cccc-4ccc-8ccc-cccccccccccc','b4444444-bbbb-4bbb-8bbb-bbbbbbbbbbbb','Secretary','Active',1,
 '["finance.read","finance.write","reports.read","notifications.send","alerts.read","students.roster.read","students.write","groups.read"]'::jsonb,now(),
 'aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa',now(),now()),
('c5555555-cccc-4ccc-8ccc-cccccccccccc','b5555555-bbbb-4bbb-8bbb-bbbbbbbbbbbb','Secretary','Active',1,
 '["finance.read","finance.write","reports.read","notifications.send","alerts.read","students.roster.read","students.write","groups.read"]'::jsonb,now(),
 'aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa',now(),now()),
('c6666666-cccc-4ccc-8ccc-cccccccccccc','b6666666-bbbb-4bbb-8bbb-bbbbbbbbbbbb','Owner','Active',1,'[]'::jsonb,now(),
 'a1111111-aaaa-4aaa-8aaa-aaaaaaaaaaaa',now(),now()),
('c7777777-cccc-4ccc-8ccc-cccccccccccc','b7777777-bbbb-4bbb-8bbb-bbbbbbbbbbbb','Student','Active',1,
 '["groups.read","content.read","files.read","files.upload","exams.read","ai.generate"]'::jsonb,now(),
 'aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa',now(),now())
ON CONFLICT (id) DO UPDATE
SET role = EXCLUDED.role,
    status = 'Active',
    permissions = EXCLUDED.permissions,
    accepted_at = COALESCE(tenancy.memberships.accepted_at, now()),
    updated_at = now();

INSERT INTO subscriptions.tenant_subscriptions
    (id,plan_id,status,current_period_start,current_period_end,next_billing_date,tenant_id,created_at,updated_at)
VALUES
('d0000000-dddd-4ddd-8ddd-dddddddddddd','10000000-0000-0000-0000-000000000001','Active',
 CURRENT_DATE, CURRENT_DATE + 30, CURRENT_DATE + 30,
 'aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa', now(), now()),
('d1111111-dddd-4ddd-8ddd-dddddddddddd','10000000-0000-0000-0000-000000000001','Active',
 CURRENT_DATE, CURRENT_DATE + 30, CURRENT_DATE + 30,
 'a1111111-aaaa-4aaa-8aaa-aaaaaaaaaaaa', now(), now())
ON CONFLICT (id) DO NOTHING;

INSERT INTO academic.groups
    (id,name,description,subject,monthly_fee,capacity,status,academic_year,teacher_id,schedule_days,created_by_user_id,tenant_id,created_at,updated_at)
VALUES
('f1111111-eeee-4eee-8eee-eeeeeeeeeeee','عربي ٣ث','لغة عربية','لغة عربية',450,30,'Active','2026-2027',
 'b2222222-bbbb-4bbb-8bbb-bbbbbbbbbbbb', ARRAY['Sunday','Wednesday']::text[],
 'bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb','aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa',now(),now()),
('f2222222-eeee-4eee-8eee-eeeeeeeeeeee','كيمياء ٣ث — أ','كيمياء','كيمياء',600,30,'Active','2026-2027',
 'b3333333-bbbb-4bbb-8bbb-bbbbbbbbbbbb', ARRAY['Saturday','Tuesday']::text[],
 'bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb','aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa',now(),now()),
('f3333333-eeee-4eee-8eee-eeeeeeeeeeee','رياضيات ٣ث','رياضيات','رياضيات',500,30,'Active','2026-2027',
 'b6666666-bbbb-4bbb-8bbb-bbbbbbbbbbbb', ARRAY['Monday','Thursday']::text[],
 'b6666666-bbbb-4bbb-8bbb-bbbbbbbbbbbb','a1111111-aaaa-4aaa-8aaa-aaaaaaaaaaaa',now(),now())
ON CONFLICT (id) DO NOTHING;

INSERT INTO academic.students
    (id,student_code,full_name,guardian_name,guardian_phone,status,enrolled_at,created_by_user_id,tenant_id,created_at,updated_at)
VALUES
('10000001-dddd-4ddd-8ddd-dddddddddddd','1001','يوسف أحمد','ولي يوسف','+201200000001','Active',CURRENT_DATE,'bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb','aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa',now(),now()),
('10000002-dddd-4ddd-8ddd-dddddddddddd','1002','ملك حسام','ولي ملك','+201200000002','Active',CURRENT_DATE,'bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb','aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa',now(),now()),
('10000003-dddd-4ddd-8ddd-dddddddddddd','1003','كريم سعيد','ولي كريم','+201200000003','Active',CURRENT_DATE,'bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb','aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa',now(),now()),
('10000004-dddd-4ddd-8ddd-dddddddddddd','1004','عمر خالد','ولي عمر','+201200000004','Active',CURRENT_DATE,'bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb','aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa',now(),now()),
('10000005-dddd-4ddd-8ddd-dddddddddddd','1005','مريم أشرف','ولي مريم','+201200000005','Active',CURRENT_DATE,'bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb','aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa',now(),now()),
('10000006-dddd-4ddd-8ddd-dddddddddddd','1006','أحمد طارق','ولي أحمد','+201200000006','Active',CURRENT_DATE,'bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb','aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa',now(),now()),
('10000007-dddd-4ddd-8ddd-dddddddddddd','1007','سلمى حسن','ولي سلمى','+201200000007','Active',CURRENT_DATE,'bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb','aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa',now(),now()),
('10000008-dddd-4ddd-8ddd-dddddddddddd','1008','آدم رمضان','ولي آدم','+201200000008','Active',CURRENT_DATE,'bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb','aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa',now(),now()),
('10000009-dddd-4ddd-8ddd-dddddddddddd','2001','سلمى حسن','ولي سلمى','+201200000007','Active',CURRENT_DATE,'b6666666-bbbb-4bbb-8bbb-bbbbbbbbbbbb','a1111111-aaaa-4aaa-8aaa-aaaaaaaaaaaa',now(),now()),
('10000010-dddd-4ddd-8ddd-dddddddddddd','2002','آدم رمضان','ولي آدم','+201200000008','Active',CURRENT_DATE,'b6666666-bbbb-4bbb-8bbb-bbbbbbbbbbbb','a1111111-aaaa-4aaa-8aaa-aaaaaaaaaaaa',now(),now())
ON CONFLICT (id) DO NOTHING;

UPDATE academic.students
SET user_id = 'b7777777-bbbb-4bbb-8bbb-bbbbbbbbbbbb',
    updated_at = now()
WHERE id = '10000001-dddd-4ddd-8ddd-dddddddddddd';

INSERT INTO academic.enrollments
    (id,student_id,group_id,enrolled_at,status,tenant_id,created_at,updated_at)
VALUES
('e0000001-eeee-4eee-8eee-eeeeeeeeeeee','10000001-dddd-4ddd-8ddd-dddddddddddd','f2222222-eeee-4eee-8eee-eeeeeeeeeeee',CURRENT_DATE,'Active','aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa',now(),now()),
('e0000002-eeee-4eee-8eee-eeeeeeeeeeee','10000002-dddd-4ddd-8ddd-dddddddddddd','f1111111-eeee-4eee-8eee-eeeeeeeeeeee',CURRENT_DATE,'Active','aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa',now(),now()),
('e0000003-eeee-4eee-8eee-eeeeeeeeeeee','10000003-dddd-4ddd-8ddd-dddddddddddd','f2222222-eeee-4eee-8eee-eeeeeeeeeeee',CURRENT_DATE,'Active','aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa',now(),now()),
('e0000004-eeee-4eee-8eee-eeeeeeeeeeee','10000004-dddd-4ddd-8ddd-dddddddddddd','f1111111-eeee-4eee-8eee-eeeeeeeeeeee',CURRENT_DATE,'Active','aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa',now(),now()),
('e0000005-eeee-4eee-8eee-eeeeeeeeeeee','10000005-dddd-4ddd-8ddd-dddddddddddd','f2222222-eeee-4eee-8eee-eeeeeeeeeeee',CURRENT_DATE,'Active','aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa',now(),now()),
('e0000006-eeee-4eee-8eee-eeeeeeeeeeee','10000006-dddd-4ddd-8ddd-dddddddddddd','f1111111-eeee-4eee-8eee-eeeeeeeeeeee',CURRENT_DATE,'Active','aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa',now(),now()),
('e0000007-eeee-4eee-8eee-eeeeeeeeeeee','10000007-dddd-4ddd-8ddd-dddddddddddd','f1111111-eeee-4eee-8eee-eeeeeeeeeeee',CURRENT_DATE,'Active','aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa',now(),now()),
('e0000008-eeee-4eee-8eee-eeeeeeeeeeee','10000008-dddd-4ddd-8ddd-dddddddddddd','f2222222-eeee-4eee-8eee-eeeeeeeeeeee',CURRENT_DATE,'Active','aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa',now(),now()),
('e0000009-eeee-4eee-8eee-eeeeeeeeeeee','10000009-dddd-4ddd-8ddd-dddddddddddd','f3333333-eeee-4eee-8eee-eeeeeeeeeeee',CURRENT_DATE,'Active','a1111111-aaaa-4aaa-8aaa-aaaaaaaaaaaa',now(),now()),
('e0000010-eeee-4eee-8eee-eeeeeeeeeeee','10000010-dddd-4ddd-8ddd-dddddddddddd','f3333333-eeee-4eee-8eee-eeeeeeeeeeee',CURRENT_DATE,'Active','a1111111-aaaa-4aaa-8aaa-aaaaaaaaaaaa',now(),now())
ON CONFLICT (id) DO NOTHING;

INSERT INTO finance.invoices
    (id,number,student_id,group_id,issue_date,due_date,currency,subtotal,total_amount,paid_amount,status,created_by_user_id,tenant_id,created_at,updated_at)
VALUES
('a0000001-ffff-4fff-8fff-ffffffffffff','INV-1001','10000001-dddd-4ddd-8ddd-dddddddddddd','f2222222-eeee-4eee-8eee-eeeeeeeeeeee',CURRENT_DATE,CURRENT_DATE+7,'EGP',600,600,0,'Issued','bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb','aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa',now(),now()),
('a0000002-ffff-4fff-8fff-ffffffffffff','INV-1002','10000002-dddd-4ddd-8ddd-dddddddddddd','f1111111-eeee-4eee-8eee-eeeeeeeeeeee',CURRENT_DATE,CURRENT_DATE+7,'EGP',450,450,450,'Paid','bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb','aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa',now(),now()),
('a0000003-ffff-4fff-8fff-ffffffffffff','INV-1003','10000003-dddd-4ddd-8ddd-dddddddddddd','f2222222-eeee-4eee-8eee-eeeeeeeeeeee',CURRENT_DATE,CURRENT_DATE-3,'EGP',600,600,0,'Issued','bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb','aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa',now(),now()),
('a0000004-ffff-4fff-8fff-ffffffffffff','INV-1004','10000004-dddd-4ddd-8ddd-dddddddddddd','f1111111-eeee-4eee-8eee-eeeeeeeeeeee',CURRENT_DATE,CURRENT_DATE+7,'EGP',450,450,0,'Issued','bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb','aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa',now(),now()),
('a0000005-ffff-4fff-8fff-ffffffffffff','INV-1005','10000005-dddd-4ddd-8ddd-dddddddddddd','f2222222-eeee-4eee-8eee-eeeeeeeeeeee',CURRENT_DATE,CURRENT_DATE+7,'EGP',600,600,600,'Paid','bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb','aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa',now(),now()),
('a0000006-ffff-4fff-8fff-ffffffffffff','INV-1006','10000006-dddd-4ddd-8ddd-dddddddddddd','f1111111-eeee-4eee-8eee-eeeeeeeeeeee',CURRENT_DATE,CURRENT_DATE-3,'EGP',450,450,0,'Issued','bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb','aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa',now(),now()),
('a0000007-ffff-4fff-8fff-ffffffffffff','INV-1007','10000007-dddd-4ddd-8ddd-dddddddddddd','f1111111-eeee-4eee-8eee-eeeeeeeeeeee',CURRENT_DATE,CURRENT_DATE+7,'EGP',450,450,0,'Issued','bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb','aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa',now(),now()),
('a0000008-ffff-4fff-8fff-ffffffffffff','INV-1008','10000008-dddd-4ddd-8ddd-dddddddddddd','f2222222-eeee-4eee-8eee-eeeeeeeeeeee',CURRENT_DATE,CURRENT_DATE-3,'EGP',600,600,0,'Issued','bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb','aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa',now(),now()),
('a0000009-ffff-4fff-8fff-ffffffffffff','INV-2001','10000009-dddd-4ddd-8ddd-dddddddddddd','f3333333-eeee-4eee-8eee-eeeeeeeeeeee',CURRENT_DATE,CURRENT_DATE+7,'EGP',500,500,0,'Issued','b6666666-bbbb-4bbb-8bbb-bbbbbbbbbbbb','a1111111-aaaa-4aaa-8aaa-aaaaaaaaaaaa',now(),now()),
('a0000010-ffff-4fff-8fff-ffffffffffff','INV-2002','10000010-dddd-4ddd-8ddd-dddddddddddd','f3333333-eeee-4eee-8eee-eeeeeeeeeeee',CURRENT_DATE,CURRENT_DATE-3,'EGP',500,500,0,'Issued','b6666666-bbbb-4bbb-8bbb-bbbbbbbbbbbb','a1111111-aaaa-4aaa-8aaa-aaaaaaaaaaaa',now(),now())
ON CONFLICT (id) DO NOTHING;

INSERT INTO finance.invoice_lines
    (id,invoice_id,description,quantity,unit_amount,line_amount,sort_order,tenant_id,created_at,updated_at)
VALUES
('b0000001-ffff-4fff-8fff-ffffffffffff','a0000001-ffff-4fff-8fff-ffffffffffff','شهري كيمياء',1,600,600,0,'aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa',now(),now()),
('b0000002-ffff-4fff-8fff-ffffffffffff','a0000002-ffff-4fff-8fff-ffffffffffff','شهري عربي',1,450,450,0,'aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa',now(),now()),
('b0000003-ffff-4fff-8fff-ffffffffffff','a0000003-ffff-4fff-8fff-ffffffffffff','شهري كيمياء',1,600,600,0,'aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa',now(),now()),
('b0000004-ffff-4fff-8fff-ffffffffffff','a0000004-ffff-4fff-8fff-ffffffffffff','شهري عربي',1,450,450,0,'aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa',now(),now()),
('b0000005-ffff-4fff-8fff-ffffffffffff','a0000005-ffff-4fff-8fff-ffffffffffff','شهري كيمياء',1,600,600,0,'aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa',now(),now()),
('b0000006-ffff-4fff-8fff-ffffffffffff','a0000006-ffff-4fff-8fff-ffffffffffff','شهري عربي',1,450,450,0,'aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa',now(),now()),
('b0000007-ffff-4fff-8fff-ffffffffffff','a0000007-ffff-4fff-8fff-ffffffffffff','شهري رياضيات',1,500,500,0,'aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa',now(),now()),
('b0000008-ffff-4fff-8fff-ffffffffffff','a0000008-ffff-4fff-8fff-ffffffffffff','شهري رياضيات',1,500,500,0,'aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa',now(),now()),
('b0000009-ffff-4fff-8fff-ffffffffffff','a0000009-ffff-4fff-8fff-ffffffffffff','شهري رياضيات',1,500,500,0,'a1111111-aaaa-4aaa-8aaa-aaaaaaaaaaaa',now(),now()),
('b0000010-ffff-4fff-8fff-ffffffffffff','a0000010-ffff-4fff-8fff-ffffffffffff','شهري رياضيات',1,500,500,0,'a1111111-aaaa-4aaa-8aaa-aaaaaaaaaaaa',now(),now())
ON CONFLICT (id) DO NOTHING;

UPDATE tenancy.memberships
SET role = 'Student',
    permissions = '["groups.read","content.read","files.read","files.upload","exams.read","ai.generate"]'::jsonb,
    updated_at = now()
WHERE id = 'c7777777-cccc-4ccc-8ccc-cccccccccccc';

UPDATE tenancy.memberships
SET permissions = '["finance.read","finance.write","reports.read","notifications.send","alerts.read","ai.generate"]'::jsonb,
    updated_at = now()
WHERE id IN ('c4444444-cccc-4ccc-8ccc-cccccccccccc','c5555555-cccc-4ccc-8ccc-cccccccccccc');

INSERT INTO academic.groups
    (id,name,description,subject,monthly_fee,capacity,status,academic_year,teacher_id,schedule_days,created_by_user_id,tenant_id,created_at,updated_at)
VALUES
('f4444444-eeee-4eee-8eee-eeeeeeeeeeee','مذاكرة يوسف','مجموعة الطالب لتوليد امتحانات المراجعة','كيمياء',0,30,'Active','2026-2027',
 'b7777777-bbbb-4bbb-8bbb-bbbbbbbbbbbb', ARRAY['Sunday']::text[],
 'bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb','aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa',now(),now())
ON CONFLICT (id) DO NOTHING;

COMMIT;
