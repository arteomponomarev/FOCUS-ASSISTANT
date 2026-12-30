using System.Data.Common;
using Focus.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Focus.Api.IntegrationTests;

public sealed class ReportingDatabaseTests
{
    private const string Previous = "20261229124558_AddWebsiteAndReading";
    private const string Owner = "00000000-0000-0000-0000-000000000001";
    private const string Session = "00000000-0000-0000-0000-000000000011";

    private const string Seed = """
        INSERT INTO "Users" ("Id","Email","DisplayName","CreatedAt") VALUES
            ('00000000-0000-0000-0000-000000000001','alpha@example.invalid','Owner',now()),
            ('00000000-0000-0000-0000-000000000002','beta@example.invalid','Other',now());
        INSERT INTO "FocusSessions" ("Id","UserId","Status","CreatedAt","StartedAt","EndedAt","PlannedDuration","SelfReportedConcentration")
        VALUES
            ('00000000-0000-0000-0000-000000000011','00000000-0000-0000-0000-000000000001',
                2,now(),'2026-01-01 10:00Z','2026-01-01 10:10Z','10 min',4),
            ('00000000-0000-0000-0000-000000000012','00000000-0000-0000-0000-000000000002',
                2,now(),'2026-01-01 10:00Z','2026-01-01 10:10Z','10 min',2);
        INSERT INTO "SessionPauses" ("Id","FocusSessionId","StartedAt","EndedAt")
        VALUES (gen_random_uuid(),'00000000-0000-0000-0000-000000000011','2026-01-01 10:02Z','2026-01-01 10:03Z');
        INSERT INTO "ActivityAggregates" ("Id","FocusSessionId","StartedAt","EndedAt",
            "KeyboardEventCount","MouseClickCount","WindowSwitchCount","IdleSeconds")
        VALUES ('00000000-0000-0000-0000-000000000021','00000000-0000-0000-0000-000000000011',
            '2026-01-01 10:00Z','2026-01-01 10:01Z',0,0,0,0);
        """;

    private const string Estimate = """
        INSERT INTO "FocusStateRecords" ("Id","FocusSessionId","ActivityAggregateId","State","RuleVersion","StartedAt","EndedAt")
        SELECT gen_random_uuid(),"FocusSessionId","Id",1,'fixture',"StartedAt","EndedAt" FROM "ActivityAggregates"
        """;

    [PostgresFact]
    public async Task UpgradeAndRollbackPreserveExistingRowsAndAuditDetectsLegacyMismatch()
    {
        await using var api = new PostgresApi();
        await api.MigrateAsync(Previous);
        await using var scope = api.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FocusDbContext>().Database;
        await db.ExecuteSqlRawAsync(Seed);
        await db.ExecuteSqlRawAsync(Estimate);
        await db.ExecuteSqlRawAsync("""UPDATE "FocusStateRecords" SET "EndedAt" = "EndedAt" + interval '1 second'""");
        await api.MigrateAsync();
        Assert.False(db.HasPendingModelChanges());
        await db.OpenConnectionAsync();
        var connection = db.GetDbConnection();
        Assert.Equal(1L, await Read(connection, $"CALL focus_reporting.audit_session('{Owner}','{Session}',NULL)"));
        await Reject(connection, "CALL focus_reporting.audit_session(gen_random_uuid(),gen_random_uuid(),NULL)", "P0002");
        Assert.Equal(30m, await Read(connection, """
            SELECT focus_reporting.overlap_seconds('2026-01-01 10:00Z','2026-01-01 10:01Z',
                '2026-01-01 10:00:30Z','2026-01-01 10:05Z')
            """));
        Assert.Equal(DBNull.Value, await Read(connection, "SELECT focus_reporting.overlap_seconds(NULL,now(),now(),now())"));
        await api.MigrateAsync(Previous);
        Assert.Equal(1L, await Read(connection, """SELECT count(*) FROM "FocusStateRecords" """));
        Assert.Equal(DBNull.Value, await Read(connection, "SELECT to_regclass('focus_reporting.masked_session_summary')::text"));
        await api.MigrateAsync();
        Assert.Equal(1L, await Read(connection, $"CALL focus_reporting.audit_session('{Owner}','{Session}',NULL)"));
    }

    [PostgresFact]
    public async Task LinkedIntervalsAreEnforcedAndRollbackLeavesNoEstimate()
    {
        await using var api = new PostgresApi();
        await api.MigrateAsync();
        await using var scope = api.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FocusDbContext>().Database;
        await db.OpenConnectionAsync();
        var connection = db.GetDbConnection();
        await Read(connection, Seed);
        await Reject(connection, Estimate.Replace("\"EndedAt\" FROM", "\"EndedAt\" + interval '1 second' FROM"), "23514");
        await using (var transaction = await connection.BeginTransactionAsync())
        {
            await Read(connection, Estimate);
            await transaction.RollbackAsync();
        }
        Assert.Equal(0L, await Read(connection, """SELECT count(*) FROM "FocusStateRecords" """));
        await Read(connection, Estimate);
        await Reject(connection, Estimate, "23505");
        await Reject(connection, """UPDATE "FocusStateRecords" SET "EndedAt" = now()""", "23514");
        await Reject(connection, """UPDATE "ActivityAggregates" SET "StartedAt" = now()""", "23514");
        await Read(connection, """UPDATE "ActivityAggregates" SET "StartedAt" = "StartedAt" """);
        Assert.Equal(0L, await Read(connection, $"CALL focus_reporting.audit_session('{Owner}','{Session}',NULL)"));
        await Read(connection, """DELETE FROM "ActivityAggregates" """);
        Assert.Equal(0L, await Read(connection, """SELECT count(*) FROM "FocusStateRecords" """));
    }

    [PostgresFact]
    public async Task RestrictedLoginCanReadOnlyOwnMaskedSummary()
    {
        await using var api = new PostgresApi();
        await api.MigrateAsync();
        await using var scope = api.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FocusDbContext>().Database;
        await db.OpenConnectionAsync();
        var connection = db.GetDbConnection();
        await using var transaction = await connection.BeginTransactionAsync();
        await Read(connection, Seed);
        // Temporary test principals exist only inside this transaction on the disposable cluster.
        var login = "report_" + Guid.NewGuid().ToString("N");
        await Read(connection, $"""
            CREATE ROLE {login} NOLOGIN;
            GRANT USAGE ON SCHEMA focus_reporting TO {login};
            GRANT SELECT ON focus_reporting.masked_session_summary TO {login};
            GRANT EXECUTE ON FUNCTION focus_reporting.overlap_seconds(timestamptz,timestamptz,timestamptz,timestamptz) TO {login};
            SET LOCAL SESSION AUTHORIZATION {login};
            """);
        const string view = "focus_reporting.masked_session_summary";
        Assert.Equal(0L, await Read(connection, $"SELECT count(*) FROM {view}"));
        await Read(connection, "RESET SESSION AUTHORIZATION");
        await Read(connection, $"""
            INSERT INTO focus_reporting.owner_access VALUES ('{login}','{Owner}');
            SET LOCAL SESSION AUTHORIZATION {login};
            """);
        Assert.Equal("a***@***", await Read(connection, $"SELECT masked_email FROM {view}"));
        Assert.Equal(1L, await Read(connection, $"SELECT completed_sessions FROM {view}"));
        Assert.Equal(540m, await Read(connection, $"SELECT active_seconds FROM {view}"));
        Assert.Equal(4m, await Read(connection, $"SELECT mean_concentration FROM {view}"));
        Assert.Equal(DBNull.Value, await Read(connection, $"SELECT mean_productivity FROM {view}"));
        foreach (var sql in new[] { """SELECT "Email" FROM "Users" """, """SELECT "PasswordHash" FROM "AccountCredentials" """,
            """SELECT "UserId" FROM "FocusSessions" """, "SELECT * FROM focus_reporting.owner_access",
            "CALL focus_reporting.audit_session(NULL,NULL,NULL)", "DELETE FROM focus_reporting.owner_access" })
        {
            await transaction.SaveAsync("permission_check");
            await Reject(connection, sql, "42501");
            await transaction.RollbackAsync("permission_check");
        }
        await transaction.RollbackAsync();
    }

    private static async Task<object?> Read(DbConnection connection, string sql)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        return await command.ExecuteScalarAsync();
    }

    private static async Task Reject(DbConnection connection, string sql, string code)
    {
        var error = await Assert.ThrowsAsync<PostgresException>(() => Read(connection, sql));
        Assert.Equal(code, error.SqlState);
    }
}
