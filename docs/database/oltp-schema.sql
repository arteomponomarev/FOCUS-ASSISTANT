CREATE TABLE IF NOT EXISTS "__EFMigrationsHistory" (
    "MigrationId" character varying(150) NOT NULL,
    "ProductVersion" character varying(32) NOT NULL,
    CONSTRAINT "PK___EFMigrationsHistory" PRIMARY KEY ("MigrationId")
);

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261018200509_InitialCreate') THEN
    CREATE TABLE "Users" (
        "Id" uuid NOT NULL,
        "Email" character varying(320) NOT NULL,
        "DisplayName" character varying(100) NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_Users" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261018200509_InitialCreate') THEN
    CREATE TABLE "FocusSessions" (
        "Id" uuid NOT NULL,
        "UserId" uuid NOT NULL,
        "PlannedDuration" interval NOT NULL,
        "Status" integer NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "StartedAt" timestamp with time zone,
        "EndedAt" timestamp with time zone,
        "SelfReportedConcentration" integer,
        "Reflection" character varying(1000),
        CONSTRAINT "PK_FocusSessions" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_FocusSessions_Users_UserId" FOREIGN KEY ("UserId") REFERENCES "Users" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261018200509_InitialCreate') THEN
    CREATE TABLE "SessionGoals" (
        "Id" uuid NOT NULL,
        "FocusSessionId" uuid NOT NULL,
        "Description" character varying(500) NOT NULL,
        "Status" integer NOT NULL,
        CONSTRAINT "PK_SessionGoals" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_SessionGoals_FocusSessions_FocusSessionId" FOREIGN KEY ("FocusSessionId") REFERENCES "FocusSessions" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261018200509_InitialCreate') THEN
    CREATE INDEX "IX_FocusSessions_StartedAt" ON "FocusSessions" ("StartedAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261018200509_InitialCreate') THEN
    CREATE INDEX "IX_FocusSessions_UserId" ON "FocusSessions" ("UserId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261018200509_InitialCreate') THEN
    CREATE INDEX "IX_SessionGoals_FocusSessionId" ON "SessionGoals" ("FocusSessionId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261018200509_InitialCreate') THEN
    CREATE UNIQUE INDEX "IX_Users_Email" ON "Users" ("Email");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261018200509_InitialCreate') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261018200509_InitialCreate', '10.0.13');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261115233249_AddTelemetryAndResearchData') THEN
    ALTER TABLE "FocusSessions" ADD "SelfReportedProductivity" integer;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261115233249_AddTelemetryAndResearchData') THEN
    CREATE TABLE "ActivityAggregates" (
        "Id" uuid NOT NULL,
        "FocusSessionId" uuid NOT NULL,
        "StartedAt" timestamp with time zone NOT NULL,
        "EndedAt" timestamp with time zone NOT NULL,
        "ActiveProcessName" character varying(200),
        "KeyboardEventCount" integer NOT NULL,
        "MouseClickCount" integer NOT NULL,
        "WindowSwitchCount" integer NOT NULL,
        "IdleSeconds" integer NOT NULL,
        CONSTRAINT "PK_ActivityAggregates" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_ActivityAggregates_FocusSessions_FocusSessionId" FOREIGN KEY ("FocusSessionId") REFERENCES "FocusSessions" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261115233249_AddTelemetryAndResearchData') THEN
    CREATE TABLE "FocusStateRecords" (
        "Id" uuid NOT NULL,
        "FocusSessionId" uuid NOT NULL,
        "StartedAt" timestamp with time zone NOT NULL,
        "EndedAt" timestamp with time zone NOT NULL,
        "State" integer NOT NULL,
        "RuleVersion" character varying(50) NOT NULL,
        "Reason" character varying(500),
        CONSTRAINT "PK_FocusStateRecords" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_FocusStateRecords_FocusSessions_FocusSessionId" FOREIGN KEY ("FocusSessionId") REFERENCES "FocusSessions" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261115233249_AddTelemetryAndResearchData') THEN
    CREATE INDEX "IX_ActivityAggregates_FocusSessionId_StartedAt" ON "ActivityAggregates" ("FocusSessionId", "StartedAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261115233249_AddTelemetryAndResearchData') THEN
    CREATE INDEX "IX_FocusStateRecords_FocusSessionId_StartedAt" ON "FocusStateRecords" ("FocusSessionId", "StartedAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261115233249_AddTelemetryAndResearchData') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261115233249_AddTelemetryAndResearchData', '10.0.13');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261122120202_AddAccountAuthentication') THEN
    CREATE TABLE "AccountCredentials" (
        "UserId" uuid NOT NULL,
        "NormalizedEmail" character varying(320) NOT NULL,
        "PasswordHash" character varying(512) NOT NULL,
        CONSTRAINT "PK_AccountCredentials" PRIMARY KEY ("UserId"),
        CONSTRAINT "FK_AccountCredentials_Users_UserId" FOREIGN KEY ("UserId") REFERENCES "Users" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261122120202_AddAccountAuthentication') THEN
    CREATE TABLE "AccountLogins" (
        "Id" uuid NOT NULL,
        "UserId" uuid NOT NULL,
        "ExpiresAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_AccountLogins" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_AccountLogins_AccountCredentials_UserId" FOREIGN KEY ("UserId") REFERENCES "AccountCredentials" ("UserId") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261122120202_AddAccountAuthentication') THEN
    CREATE UNIQUE INDEX "IX_AccountCredentials_NormalizedEmail" ON "AccountCredentials" ("NormalizedEmail");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261122120202_AddAccountAuthentication') THEN
    CREATE INDEX "IX_AccountLogins_UserId_ExpiresAt" ON "AccountLogins" ("UserId", "ExpiresAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261122120202_AddAccountAuthentication') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261122120202_AddAccountAuthentication', '10.0.13');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261122120453_AddSessionLifecycle') THEN
    CREATE TABLE "SessionPauses" (
        "Id" uuid NOT NULL,
        "FocusSessionId" uuid NOT NULL,
        "StartedAt" timestamp with time zone NOT NULL,
        "EndedAt" timestamp with time zone,
        CONSTRAINT "PK_SessionPauses" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_SessionPauses_Interval" CHECK ( "EndedAt" IS NULL OR "EndedAt" >= "StartedAt" ),
        CONSTRAINT "FK_SessionPauses_FocusSessions_FocusSessionId" FOREIGN KEY ("FocusSessionId") REFERENCES "FocusSessions" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261122120453_AddSessionLifecycle') THEN
    CREATE INDEX "IX_FocusSessions_UserId_CreatedAt" ON "FocusSessions" ("UserId", "CreatedAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261122120453_AddSessionLifecycle') THEN
    CREATE UNIQUE INDEX "IX_SessionPauses_FocusSessionId" ON "SessionPauses" ("FocusSessionId") WHERE  "EndedAt" IS NULL ;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261122120453_AddSessionLifecycle') THEN
    CREATE INDEX "IX_SessionPauses_FocusSessionId_StartedAt" ON "SessionPauses" ("FocusSessionId", "StartedAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261122120453_AddSessionLifecycle') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261122120453_AddSessionLifecycle', '10.0.13');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261122120945_AddTelemetryConsentAndIdempotency') THEN
    ALTER TABLE "Users" ADD "TelemetryConsentAt" timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261122120945_AddTelemetryConsentAndIdempotency') THEN
    ALTER TABLE "FocusStateRecords" ADD "ActivityAggregateId" uuid;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261122120945_AddTelemetryConsentAndIdempotency') THEN
    ALTER TABLE "ActivityAggregates" ADD "ClientEventId" uuid;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261122120945_AddTelemetryConsentAndIdempotency') THEN
    ALTER TABLE "ActivityAggregates" ADD CONSTRAINT "AK_ActivityAggregates_FocusSessionId_Id" UNIQUE ("FocusSessionId", "Id");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261122120945_AddTelemetryConsentAndIdempotency') THEN
    CREATE UNIQUE INDEX "IX_FocusStateRecords_ActivityAggregateId" ON "FocusStateRecords" ("ActivityAggregateId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261122120945_AddTelemetryConsentAndIdempotency') THEN
    CREATE UNIQUE INDEX "IX_FocusStateRecords_FocusSessionId_ActivityAggregateId" ON "FocusStateRecords" ("FocusSessionId", "ActivityAggregateId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261122120945_AddTelemetryConsentAndIdempotency') THEN
    CREATE UNIQUE INDEX "IX_ActivityAggregates_FocusSessionId_ClientEventId" ON "ActivityAggregates" ("FocusSessionId", "ClientEventId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261122120945_AddTelemetryConsentAndIdempotency') THEN
    ALTER TABLE "FocusStateRecords" ADD CONSTRAINT "FK_FocusStateRecords_ActivityAggregates_FocusSessionId_Activit~" FOREIGN KEY ("FocusSessionId", "ActivityAggregateId") REFERENCES "ActivityAggregates" ("FocusSessionId", "Id") ON DELETE CASCADE;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261122120945_AddTelemetryConsentAndIdempotency') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261122120945_AddTelemetryConsentAndIdempotency', '10.0.13');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261122121319_AddWorkProfilesAndPreferences') THEN
    ALTER TABLE "FocusStateRecords" ADD "InputProcessCategory" integer;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261122121319_AddWorkProfilesAndPreferences') THEN
    ALTER TABLE "FocusSessions" ADD "WorkProfileId" uuid;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261122121319_AddWorkProfilesAndPreferences') THEN
    CREATE TABLE "UserPreferences" (
        "UserId" uuid NOT NULL,
        "FocusMinutes" integer NOT NULL,
        "ShortBreakMinutes" integer NOT NULL,
        "LongBreakMinutes" integer NOT NULL,
        "IntervalsBeforeLongBreak" integer NOT NULL,
        "Visibility" integer NOT NULL,
        "Intensity" integer NOT NULL,
        "AvatarId" character varying(80),
        CONSTRAINT "PK_UserPreferences" PRIMARY KEY ("UserId"),
        CONSTRAINT "FK_UserPreferences_Users_UserId" FOREIGN KEY ("UserId") REFERENCES "Users" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261122121319_AddWorkProfilesAndPreferences') THEN
    CREATE TABLE "WorkProfiles" (
        "Id" uuid NOT NULL,
        "UserId" uuid NOT NULL,
        "Name" character varying(100) NOT NULL,
        "Description" character varying(500),
        "FocusMinutes" integer NOT NULL,
        "BreakMinutes" integer NOT NULL,
        CONSTRAINT "PK_WorkProfiles" PRIMARY KEY ("Id"),
        CONSTRAINT "AK_WorkProfiles_UserId_Id" UNIQUE ("UserId", "Id"),
        CONSTRAINT "FK_WorkProfiles_Users_UserId" FOREIGN KEY ("UserId") REFERENCES "Users" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261122121319_AddWorkProfilesAndPreferences') THEN
    CREATE TABLE "ProcessRules" (
        "WorkProfileId" uuid NOT NULL,
        "ProcessName" character varying(200) NOT NULL,
        "Category" integer NOT NULL,
        CONSTRAINT "PK_ProcessRules" PRIMARY KEY ("WorkProfileId", "ProcessName"),
        CONSTRAINT "FK_ProcessRules_WorkProfiles_WorkProfileId" FOREIGN KEY ("WorkProfileId") REFERENCES "WorkProfiles" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261122121319_AddWorkProfilesAndPreferences') THEN
    CREATE INDEX "IX_FocusSessions_UserId_WorkProfileId" ON "FocusSessions" ("UserId", "WorkProfileId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261122121319_AddWorkProfilesAndPreferences') THEN
    ALTER TABLE "FocusSessions" ADD CONSTRAINT "FK_FocusSessions_WorkProfiles_UserId_WorkProfileId" FOREIGN KEY ("UserId", "WorkProfileId") REFERENCES "WorkProfiles" ("UserId", "Id");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261122121319_AddWorkProfilesAndPreferences') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261122121319_AddWorkProfilesAndPreferences', '10.0.13');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261122123708_TrackLoginFamily') THEN
    ALTER TABLE "AccountLogins" ADD "FamilyId" uuid;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261122123708_TrackLoginFamily') THEN
    CREATE UNIQUE INDEX "IX_AccountLogins_UserId_FamilyId" ON "AccountLogins" ("UserId", "FamilyId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261122123708_TrackLoginFamily') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261122123708_TrackLoginFamily', '10.0.13');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261123161834_AddCameraObservation') THEN
    ALTER TABLE "Users" ADD "CameraConsentAt" timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261123161834_AddCameraObservation') THEN
    ALTER TABLE "Users" ADD "VisionExperimental" boolean NOT NULL DEFAULT FALSE;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261123161834_AddCameraObservation') THEN
    ALTER TABLE "ActivityAggregates" ADD "Vision" jsonb;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261123161834_AddCameraObservation') THEN
    ALTER TABLE "ActivityAggregates" ADD CONSTRAINT "CK_ActivityAggregates_CameraOnly" CHECK ( "Vision" IS NULL OR (jsonb_typeof("Vision") = 'object' AND "ActiveProcessName" IS NULL AND "KeyboardEventCount" = 0 AND "MouseClickCount" = 0 AND "WindowSwitchCount" = 0 AND "IdleSeconds" = 0) );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261123161834_AddCameraObservation') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261123161834_AddCameraObservation', '10.0.13');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261220214038_AddAccountAppearance') THEN
    ALTER TABLE "UserPreferences" ADD "ThemeAccent" character varying(7);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261220214038_AddAccountAppearance') THEN
    ALTER TABLE "UserPreferences" ADD "ThemeBackground" character varying(7);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261220214038_AddAccountAppearance') THEN
    ALTER TABLE "UserPreferences" ADD "ThemeMode" integer NOT NULL DEFAULT 0;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261220214038_AddAccountAppearance') THEN
    ALTER TABLE "UserPreferences" ADD "ThemeRevision" integer NOT NULL DEFAULT 0;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261220214038_AddAccountAppearance') THEN
    ALTER TABLE "UserPreferences" ADD "ThemeSurface" character varying(7);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261220214038_AddAccountAppearance') THEN
    ALTER TABLE "UserPreferences" ADD "ThemeText" character varying(7);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261220214038_AddAccountAppearance') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261220214038_AddAccountAppearance', '10.0.13');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261227133323_AddSessionTitle') THEN
    ALTER TABLE "FocusSessions" ADD "Title" character varying(120);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261227133323_AddSessionTitle') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261227133323_AddSessionTitle', '10.0.13');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261229124558_AddWebsiteAndReading') THEN
    ALTER TABLE "ActivityAggregates" ADD "ScreenGazeMs" integer;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261229124558_AddWebsiteAndReading') THEN
    ALTER TABLE "ActivityAggregates" ADD "Website" character varying(195);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261229124558_AddWebsiteAndReading') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261229124558_AddWebsiteAndReading', '10.0.13');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261229191538_AddReportingSafeguards') THEN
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
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261229191538_AddReportingSafeguards') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261229191538_AddReportingSafeguards', '10.0.13');
    END IF;
END $EF$;
COMMIT;
