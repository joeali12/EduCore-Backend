-- Local Development only: drop demo/tenant rows, keep schema + subscription plans.
\set ON_ERROR_STOP on
BEGIN;

DO $$
DECLARE r record;
BEGIN
  FOR r IN
    SELECT format('%I.%I', schemaname, tablename) AS fq
    FROM pg_tables
    WHERE schemaname IN (
      'identity','tenancy','academic','attendance','exams','finance',
      'learning','notifications','platform','subscriptions')
      AND NOT (schemaname = 'subscriptions' AND tablename = 'plans')
  LOOP
    EXECUTE 'TRUNCATE TABLE ' || r.fq || ' CASCADE';
  END LOOP;
END $$;

COMMIT;
