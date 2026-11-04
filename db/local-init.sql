-- LOCAL DEVELOPMENT ONLY. Never use these passwords outside a developer
-- machine. This file is mounted into the disposable postgres:17 container.
--
-- Production provisioning uses db/00-bootstrap.sql with secrets supplied at
-- execution time.

CREATE ROLE educore_migrator LOGIN PASSWORD 'educore_migrator_local_only'
    NOSUPERUSER NOBYPASSRLS NOCREATEDB NOCREATEROLE NOREPLICATION;
CREATE ROLE educore_app LOGIN PASSWORD 'educore_app_local_only'
    NOSUPERUSER NOBYPASSRLS NOCREATEDB NOCREATEROLE NOREPLICATION;

CREATE DATABASE educore OWNER educore_migrator;

REVOKE ALL ON DATABASE educore FROM PUBLIC;
GRANT CONNECT ON DATABASE educore TO educore_migrator;
GRANT CONNECT ON DATABASE educore TO educore_app;
