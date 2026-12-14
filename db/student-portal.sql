-- Legacy idempotent SQL for databases that were patched before
-- 20261213225403_StudentPortalAndAssignmentSubmissions. New environments must
-- apply EF migrations, then db/roles.sql, then db/rls.sql. Do not run this
-- file on a database that already has that migration, and do not use it as a
-- substitute for the EF model.
\set ON_ERROR_STOP on

ALTER TABLE academic.students
    ALTER COLUMN student_code TYPE varchar(80);

ALTER TABLE academic.students
    ADD COLUMN IF NOT EXISTS user_id uuid;

ALTER TABLE academic.students
    ADD COLUMN IF NOT EXISTS activation_token_hash varchar(128);

ALTER TABLE academic.students
    ADD COLUMN IF NOT EXISTS activation_expires_at timestamptz;

ALTER TABLE academic.students
    ADD COLUMN IF NOT EXISTS phone varchar(40);

ALTER TABLE academic.students
    ADD COLUMN IF NOT EXISTS qr_payload varchar(160);

ALTER TABLE platform.file_objects
    ADD COLUMN IF NOT EXISTS extracted_text text;

CREATE UNIQUE INDEX IF NOT EXISTS i_x_group_assignments_tenant_id_id
    ON academic.group_assignments (tenant_id, id);

CREATE TABLE IF NOT EXISTS academic.assignment_submissions (
    id uuid PRIMARY KEY,
    tenant_id uuid NOT NULL,
    assignment_id uuid NOT NULL,
    student_id uuid NOT NULL,
    file_id uuid NULL,
    notes varchar(2000) NULL,
    submitted_at timestamptz NOT NULL,
    created_at timestamptz NOT NULL,
    updated_at timestamptz NOT NULL,
    CONSTRAINT f_k_assignment_submissions_assignments
        FOREIGN KEY (tenant_id, assignment_id)
        REFERENCES academic.group_assignments (tenant_id, id)
        ON DELETE CASCADE,
    CONSTRAINT f_k_assignment_submissions_students
        FOREIGN KEY (tenant_id, student_id)
        REFERENCES academic.students (tenant_id, id)
        ON DELETE RESTRICT
);

CREATE UNIQUE INDEX IF NOT EXISTS i_x_assignment_submissions_tenant_assignment_student
    ON academic.assignment_submissions (tenant_id, assignment_id, student_id);

GRANT SELECT, INSERT, UPDATE, DELETE ON academic.assignment_submissions TO educore_app;
