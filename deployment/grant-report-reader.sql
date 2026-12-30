-- Run as the reporting schema owner after approval of a dedicated login.
-- No membership, account mapping or password is provisioned automatically.
\set ON_ERROR_STOP on
BEGIN;
DO $$
BEGIN
    IF NOT EXISTS (SELECT FROM pg_roles WHERE rolname = 'focus_report_reader'
        AND NOT (rolcanlogin OR rolsuper OR rolcreatedb OR rolcreaterole OR rolbypassrls OR rolreplication))
        OR EXISTS (SELECT FROM pg_auth_members WHERE member = to_regrole('focus_report_reader'))
        OR EXISTS (SELECT FROM pg_roles WHERE rolname = 'focus_runtime'
            AND pg_has_role(oid, 'focus_report_reader', 'MEMBER'))
        OR EXISTS (SELECT FROM pg_class WHERE relnamespace = 'public'::regnamespace
            AND relkind IN ('r','p') AND has_table_privilege('focus_report_reader', oid, 'SELECT'))
    THEN
        RAISE EXCEPTION 'A dedicated unprivileged reporting group is required';
    END IF;
END $$;
GRANT USAGE ON SCHEMA focus_reporting TO focus_report_reader;
GRANT SELECT ON focus_reporting.masked_session_summary TO focus_report_reader;
GRANT EXECUTE ON FUNCTION focus_reporting.overlap_seconds(timestamptz,timestamptz,timestamptz,timestamptz)
    TO focus_report_reader;
COMMIT;
