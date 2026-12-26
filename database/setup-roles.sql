-- Creates the API roles and the empty auth schema. An administrator runs it once in each database,
-- before the first migration. It can run again. psql reads both passwords from the environment.
\set ON_ERROR_STOP on
\getenv migration_password KAIZEN_AUTH_MIGRATION_PASSWORD
\getenv runtime_password KAIZEN_AUTH_RUNTIME_PASSWORD

SELECT format('CREATE ROLE %I', name)
FROM unnest(ARRAY['kaizen_auth_migration', 'kaizen_auth_runtime']) AS name
WHERE NOT EXISTS (SELECT FROM pg_roles WHERE rolname = name)
\gexec

ALTER ROLE kaizen_auth_migration LOGIN PASSWORD :'migration_password';
ALTER ROLE kaizen_auth_runtime LOGIN PASSWORD :'runtime_password';

CREATE SCHEMA IF NOT EXISTS auth AUTHORIZATION kaizen_auth_migration;
GRANT USAGE ON SCHEMA auth TO kaizen_auth_runtime;

-- Every table that a migration creates is ready for the running API.
ALTER DEFAULT PRIVILEGES FOR ROLE kaizen_auth_migration IN SCHEMA auth
    GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO kaizen_auth_runtime;
