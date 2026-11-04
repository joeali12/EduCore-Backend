-- EduCore PostgreSQL bootstrap (run once per cluster as a superuser).
--
-- Usage:
--   psql -v migrator_password='<strong-secret>' -v app_password='<strong-secret>' \
--     -f db/00-bootstrap.sql
--
-- This script creates two login roles with deliberately different duties:
--   educore_migrator: owns the schema and applies EF Core migrations. It is not
--                     a superuser and does not have BYPASSRLS.
--   educore_app:      the runtime role. It owns nothing, is not a superuser and
--                     does not have BYPASSRLS, so PostgreSQL RLS is enforced.
--
-- The passwords are supplied at execution time. Do not commit real passwords.
-- This script does not create paid resources or production credentials.

\set ON_ERROR_STOP on

SELECT format(
    'CREATE ROLE educore_migrator LOGIN PASSWORD %L NOSUPERUSER NOBYPASSRLS NOCREATEDB NOCREATEROLE NOREPLICATION',
    :'migrator_password')
WHERE NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'educore_migrator')
\gexec

SELECT format(
    'CREATE ROLE educore_app LOGIN PASSWORD %L NOSUPERUSER NOBYPASSRLS NOCREATEDB NOCREATEROLE NOREPLICATION',
    :'app_password')
WHERE NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'educore_app')
\gexec

SELECT 'CREATE DATABASE educore OWNER educore_migrator'
WHERE NOT EXISTS (SELECT 1 FROM pg_database WHERE datname = 'educore')
\gexec

REVOKE ALL ON DATABASE educore FROM PUBLIC;
GRANT CONNECT ON DATABASE educore TO educore_migrator;
GRANT CONNECT ON DATABASE educore TO educore_app;

-- Re-assert the security attributes even if the roles already existed.
ALTER ROLE educore_migrator NOSUPERUSER NOBYPASSRLS NOCREATEDB NOCREATEROLE NOREPLICATION;
ALTER ROLE educore_app NOSUPERUSER NOBYPASSRLS NOCREATEDB NOCREATEROLE NOREPLICATION;
