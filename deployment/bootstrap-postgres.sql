-- Run as the PostgreSQL administrator of a new, dedicated production cluster.
-- Create the login credentials interactively with psql's \password after bootstrap.
\set ON_ERROR_STOP on
CREATE ROLE focus_migrate NOLOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION;
CREATE ROLE focus_runtime NOLOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION;
CREATE DATABASE focus_production OWNER focus_migrate TEMPLATE template0;

\connect focus_production
REVOKE ALL ON DATABASE focus_production FROM PUBLIC;
GRANT CONNECT ON DATABASE focus_production TO focus_runtime;
REVOKE ALL ON SCHEMA public FROM PUBLIC;
GRANT USAGE ON SCHEMA public TO focus_runtime;
ALTER DEFAULT PRIVILEGES FOR ROLE focus_migrate IN SCHEMA public
    GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO focus_runtime;
