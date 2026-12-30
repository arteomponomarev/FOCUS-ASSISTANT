\set ON_ERROR_STOP on
BEGIN READ ONLY;
DO $$ BEGIN
    IF current_database() <> 'focus_test_task20_ddl' THEN
        RAISE EXCEPTION 'This demo requires the local synthetic fixture';
    END IF;
END $$;
SELECT "MigrationId" FROM public."__EFMigrationsHistory" ORDER BY 1;
SELECT schemaname, count(*) FROM pg_indexes GROUP BY 1 ORDER BY 1;
SELECT i.schemaname, i.tablename, i.indexname, i.indexdef, s.idx_scan, c.contype
FROM pg_indexes i JOIN pg_stat_user_indexes s ON s.schemaname=i.schemaname AND s.indexrelname=i.indexname
LEFT JOIN pg_constraint c ON c.conindid=s.indexrelid AND c.contype IN ('p','u','x')
WHERE i.schemaname IN ('public','focus_reporting') ORDER BY 1,2,3;
SELECT conrelid::regclass, contype, pg_get_constraintdef(oid) FROM pg_constraint
WHERE connamespace IN ('public'::regnamespace,'focus_reporting'::regnamespace) ORDER BY 1,2;
SELECT proname, prokind, provolatile, prosecdef FROM pg_proc WHERE pronamespace='focus_reporting'::regnamespace;
SELECT tgname, pg_get_triggerdef(oid) FROM pg_trigger WHERE NOT tgisinternal
AND tgrelid IN ('public."FocusStateRecords"'::regclass,'public."ActivityAggregates"'::regclass);
SELECT * FROM focus_reporting.masked_session_summary ORDER BY day_utc LIMIT 5;
SELECT focus_reporting.overlap_seconds('2026-01-01 10:00Z','2026-01-01 10:10Z',
    '2026-01-01 10:05Z','2026-01-01 10:15Z');
CALL focus_reporting.audit_session(md5('oltp-user:42')::uuid, md5('oltp-session:42:140')::uuid, NULL);
SELECT rolname, rolsuper, rolcreatedb, rolcreaterole,
       has_schema_privilege(oid,'public','CREATE') AS can_create,
       has_table_privilege(oid,'public."Users"','SELECT') AS can_read_users,
       has_table_privilege(oid,'focus_reporting.masked_session_summary','SELECT') AS can_read_summary
FROM pg_roles WHERE rolname IN ('focus_migrate','focus_runtime','focus_report_reader');
EXPLAIN (ANALYZE, BUFFERS) SELECT "Id" FROM public."FocusSessions"
WHERE "UserId"=md5('oltp-user:42')::uuid AND "WorkProfileId"=md5('oltp-profile:42')::uuid;
COMMIT;

-- Disposable local administrator only. The temporary principal and grant are rolled back.
BEGIN;
CREATE ROLE focus_demo_reader NOLOGIN;
GRANT USAGE ON SCHEMA focus_reporting TO focus_demo_reader;
GRANT SELECT ON focus_reporting.masked_session_summary TO focus_demo_reader;
GRANT EXECUTE ON FUNCTION focus_reporting.overlap_seconds(timestamptz,timestamptz,timestamptz,timestamptz)
    TO focus_demo_reader;
INSERT INTO focus_reporting.owner_access VALUES ('focus_demo_reader', md5('oltp-user:42')::uuid);
SET LOCAL SESSION AUTHORIZATION focus_demo_reader;
SELECT masked_email, sum(completed_sessions) AS own_sessions, sum(active_seconds) AS own_seconds
FROM focus_reporting.masked_session_summary GROUP BY masked_email;
DO $$ BEGIN
    BEGIN
        PERFORM "Email" FROM public."Users";
        RAISE EXCEPTION 'Unexpected raw email access';
    EXCEPTION WHEN insufficient_privilege THEN
        RAISE NOTICE 'Expected 42501 for raw email';
    END;
    BEGIN
        PERFORM owner_id FROM focus_reporting.owner_access;
        RAISE EXCEPTION 'Unexpected mapping access';
    EXCEPTION WHEN insufficient_privilege THEN
        RAISE NOTICE 'Expected 42501 for owner mapping';
    END;
END $$;
ROLLBACK;
