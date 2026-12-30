using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Focus.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddReportingSafeguards : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
            DO $schema$
            BEGIN
                IF to_regnamespace('focus_reporting') IS NULL THEN
                    CREATE SCHEMA focus_reporting;
                ELSIF NOT EXISTS (SELECT 1 FROM pg_namespace
                    WHERE nspname = 'focus_reporting' AND nspowner = current_user::regrole) THEN
                    RAISE EXCEPTION 'The reporting schema must belong to the migration role';
                END IF;
            END
            $schema$;
            REVOKE ALL ON SCHEMA focus_reporting FROM PUBLIC;
            CREATE TABLE focus_reporting.owner_access (
                login_name name PRIMARY KEY,
                owner_id uuid NOT NULL REFERENCES public."Users"("Id") ON DELETE CASCADE
            );
            CREATE INDEX ix_owner_access_owner ON focus_reporting.owner_access(owner_id);
            REVOKE ALL ON focus_reporting.owner_access FROM PUBLIC;

            CREATE FUNCTION focus_reporting.overlap_seconds(
                window_start timestamptz, window_end timestamptz,
                pause_start timestamptz, pause_end timestamptz)
            RETURNS numeric LANGUAGE sql IMMUTABLE STRICT SECURITY INVOKER
            SET search_path = pg_catalog
            AS $body$
                SELECT greatest(0, extract(epoch FROM
                    least(window_end, pause_end) - greatest(window_start, pause_start)))
            $body$;
            REVOKE ALL ON FUNCTION focus_reporting.overlap_seconds(timestamptz,timestamptz,timestamptz,timestamptz) FROM PUBLIC;

            CREATE VIEW focus_reporting.masked_session_summary WITH (security_barrier = true) AS
            SELECT date_trunc('day', s."StartedAt" AT TIME ZONE 'UTC')::date AS day_utc,
                   left(u."Email", 1) || '***@***' AS masked_email,
                   count(*) AS completed_sessions,
                   avg(s."SelfReportedConcentration") AS mean_concentration,
                   avg(s."SelfReportedProductivity") AS mean_productivity,
                   sum(greatest(0, extract(epoch FROM s."EndedAt" - s."StartedAt") -
                       coalesce(pauses.seconds, 0))) AS active_seconds
            FROM focus_reporting.owner_access AS access
            JOIN public."Users" AS u ON u."Id" = access.owner_id
            JOIN public."FocusSessions" AS s ON s."UserId" = u."Id"
            LEFT JOIN LATERAL (
                SELECT sum(focus_reporting.overlap_seconds(s."StartedAt", s."EndedAt",
                    p."StartedAt", coalesce(p."EndedAt", s."EndedAt"))) AS seconds
                FROM public."SessionPauses" AS p WHERE p."FocusSessionId" = s."Id"
            ) AS pauses ON true
            WHERE access.login_name = session_user AND s."Status" = 2
                AND s."StartedAt" IS NOT NULL AND s."EndedAt" IS NOT NULL
            GROUP BY 1, 2;
            REVOKE ALL ON focus_reporting.masked_session_summary FROM PUBLIC;

            CREATE PROCEDURE focus_reporting.audit_session(
                IN owner_id uuid, IN session_id uuid, INOUT mismatches bigint)
            LANGUAGE plpgsql SECURITY INVOKER SET search_path = pg_catalog
            AS $body$
            BEGIN
                IF NOT EXISTS (SELECT 1 FROM public."FocusSessions" s
                    WHERE s."UserId" = owner_id AND s."Id" = session_id) THEN
                    RAISE EXCEPTION 'Session unavailable' USING ERRCODE = 'P0002';
                END IF;
                SELECT count(*) INTO mismatches
                FROM public."FocusStateRecords" r
                JOIN public."ActivityAggregates" a ON a."Id" = r."ActivityAggregateId"
                WHERE r."FocusSessionId" = session_id AND
                    (a."FocusSessionId", a."StartedAt", a."EndedAt") IS DISTINCT FROM
                    (r."FocusSessionId", r."StartedAt", r."EndedAt");
            END
            $body$;
            REVOKE ALL ON PROCEDURE focus_reporting.audit_session(uuid,uuid,bigint) FROM PUBLIC;

            CREATE FUNCTION focus_reporting.validate_estimate_span()
            RETURNS trigger LANGUAGE plpgsql SECURITY INVOKER SET search_path = pg_catalog
            AS $body$
            BEGIN
                IF NEW."ActivityAggregateId" IS NOT NULL AND NOT EXISTS (
                    SELECT 1 FROM public."ActivityAggregates" a
                    WHERE a."Id" = NEW."ActivityAggregateId"
                        AND a."FocusSessionId" = NEW."FocusSessionId"
                        AND a."StartedAt" = NEW."StartedAt" AND a."EndedAt" = NEW."EndedAt"
                        AND a."Vision" IS NULL FOR SHARE
                ) THEN
                    RAISE EXCEPTION 'Estimate must match its desktop activity interval' USING ERRCODE = '23514';
                END IF;
                RETURN NEW;
            END
            $body$;
            REVOKE ALL ON FUNCTION focus_reporting.validate_estimate_span() FROM PUBLIC;
            CREATE TRIGGER validate_estimate_span
                BEFORE INSERT OR UPDATE OF "ActivityAggregateId", "FocusSessionId", "StartedAt", "EndedAt"
                ON public."FocusStateRecords" FOR EACH ROW
                EXECUTE FUNCTION focus_reporting.validate_estimate_span();

            CREATE FUNCTION focus_reporting.protect_estimated_span()
            RETURNS trigger LANGUAGE plpgsql SECURITY INVOKER SET search_path = pg_catalog
            AS $body$
            BEGIN
                IF EXISTS (SELECT 1 FROM public."FocusStateRecords" r WHERE r."ActivityAggregateId" = OLD."Id") THEN
                    RAISE EXCEPTION 'An estimated activity interval cannot be changed' USING ERRCODE = '23514';
                END IF;
                RETURN NEW;
            END
            $body$;
            REVOKE ALL ON FUNCTION focus_reporting.protect_estimated_span() FROM PUBLIC;
            CREATE TRIGGER protect_estimated_span
                BEFORE UPDATE OF "StartedAt", "EndedAt", "Vision" ON public."ActivityAggregates"
                FOR EACH ROW WHEN ((OLD."StartedAt", OLD."EndedAt", OLD."Vision") IS DISTINCT FROM
                    (NEW."StartedAt", NEW."EndedAt", NEW."Vision"))
                EXECUTE FUNCTION focus_reporting.protect_estimated_span();
            """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
            DROP TRIGGER protect_estimated_span ON public."ActivityAggregates";
            DROP TRIGGER validate_estimate_span ON public."FocusStateRecords";
            DROP FUNCTION focus_reporting.protect_estimated_span();
            DROP FUNCTION focus_reporting.validate_estimate_span();
            DROP PROCEDURE focus_reporting.audit_session(uuid,uuid,bigint);
            DROP VIEW focus_reporting.masked_session_summary;
            DROP FUNCTION focus_reporting.overlap_seconds(timestamptz,timestamptz,timestamptz,timestamptz);
            DROP TABLE focus_reporting.owner_access;
            """);
        }
    }
}
