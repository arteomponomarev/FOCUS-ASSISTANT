# PostgreSQL indexes and query evidence

The [catalog](oltp-data-dictionary.md) identifies 30 indexes in public, including EF history. The reporting schema adds two. The PostgreSQL 17 fixture also has 124 pg_catalog indexes. The original review mentioned 122. Its counting query is unknown. The following filter separates application objects from PostgreSQL internals and distinguishes named constraints from standalone unique indexes.

```sql
SELECT i.schemaname, i.tablename, i.indexname, i.indexdef, c.conname, s.idx_scan
FROM pg_indexes i JOIN pg_stat_user_indexes s
  ON i.schemaname=s.schemaname AND i.indexname=s.indexrelname
LEFT JOIN pg_constraint c ON c.conindid=s.indexrelid AND c.contype IN ('p','u','x')
WHERE i.schemaname IN ('public','focus_reporting')
ORDER BY 1,2,3;
```

All keys below are B-tree in the displayed order. PK and AK are EF migrations backed by PRIMARY KEY and UNIQUE constraints respectively. IX is a standalone index from EF configuration or its FK conventions. Unique IX also enforces a business invariant. Each extra index adds storage and write work. A leading column supports equality lookup and the remaining columns support narrower searches. Unique keys require conflict checks. The index notes give query purpose and retention decisions. The following links identify the actual access paths.

- [AccountStore](../../Focus.Infrastructure/Accounts/AccountStore.cs) checks login identity, expiry, rotation and revocation.
- [SessionStore](../../Focus.Infrastructure/Persistence/SessionStore.cs) uses owner-scoped detail, lifecycle locks and filtered history.
- [AnalyticsStore](../../Focus.Infrastructure/Persistence/AnalyticsStore.cs) reads dated sessions, estimates and activity for [SessionInsightsEngine](../../Focus.Application/Research/SessionInsightsEngine.cs).
- [ResearchStore](../../Focus.Infrastructure/Persistence/ResearchStore.cs) checks event IDs, overlaps and profile rules.
- [SettingsStore](../../Focus.Infrastructure/Persistence/SettingsStore.cs) reads and writes preferences and profiles.
- [DatabaseMigration](../../Focus.Api/Hosting/DatabaseMigration.cs) applies the EF history. [Mappings](../../Focus.Infrastructure/Persistence/Configurations/) and [DDL](oltp-schema.sql) document the physical source.

| Table | Index | Columns | Type | Access path | Purpose and retention |
|---|---|---|---|---|---|
| AccountCredentials | `IX_AccountCredentials_NormalizedEmail` | (NormalizedEmail) | IX, unique | AccountStore | Normalized sign-in lookup and uniqueness. Keep. |
| AccountCredentials | `PK_AccountCredentials` | (UserId) | PK, unique | AccountStore | PK and owner FK. Keep. |
| AccountLogins | `IX_AccountLogins_UserId_ExpiresAt` | (UserId, ExpiresAt) | IX, nonunique | AccountStore | Expiry cleanup by user. Keep. |
| AccountLogins | `IX_AccountLogins_UserId_FamilyId` | (UserId, FamilyId) | IX, unique | AccountStore | Login family rotation and revocation. Keep uniqueness. |
| AccountLogins | `PK_AccountLogins` | (Id) | PK, unique | AccountStore | Active login lookup. Keep. |
| ActivityAggregates | `AK_ActivityAggregates_FocusSessionId_Id` | (FocusSessionId, Id) | AK, unique | ResearchStore | Target of the composite estimate FK. Keep. |
| ActivityAggregates | `IX_ActivityAggregates_FocusSessionId_ClientEventId` | (FocusSessionId, ClientEventId) | IX, unique | ResearchStore | Deduplicate uploads and locate activity by session. Keep. |
| ActivityAggregates | `IX_ActivityAggregates_FocusSessionId_StartedAt` | (FocusSessionId, StartedAt) | IX, nonunique | ResearchStore | Date ranges within a session. Used by analytics. Keep. |
| ActivityAggregates | `PK_ActivityAggregates` | (Id) | PK, unique | ResearchStore | Observation identity. Keep. |
| FocusSessions | `IX_FocusSessions_StartedAt` | (StartedAt) | IX, nonunique | SessionStore | Global date lookup. Measure its benefit for owner-independent queries. |
| FocusSessions | `IX_FocusSessions_UserId` | (UserId) | IX, nonunique | SessionStore | Owner prefix overlaps two composite indexes. Candidate for controlled comparison. |
| FocusSessions | `IX_FocusSessions_UserId_CreatedAt` | (UserId, CreatedAt) | IX, nonunique | SessionStore | Creation-time lookup. Compare with an effective-date expression for history. |
| FocusSessions | `IX_FocusSessions_UserId_WorkProfileId` | (UserId, WorkProfileId) | IX, nonunique | SessionStore | Profile ownership FK and history filtering. Keep. |
| FocusSessions | `PK_FocusSessions` | (Id) | PK, unique | SessionStore | Session lookup and locking. Keep. |
| FocusStateRecords | `IX_FocusStateRecords_ActivityAggregateId` | (ActivityAggregateId) | IX, unique | ResearchStore | One estimate per observation. Keep. |
| FocusStateRecords | `IX_FocusStateRecords_FocusSessionId_ActivityAggregateId` | (FocusSessionId, ActivityAggregateId) | IX, unique | ResearchStore | Composite FK support. Overlaps the single-column uniqueness for non-null IDs. Review the EF relationship before any change. |
| FocusStateRecords | `IX_FocusStateRecords_FocusSessionId_StartedAt` | (FocusSessionId, StartedAt) | IX, nonunique | ResearchStore | Estimate timeline and latest estimate. Keep. |
| FocusStateRecords | `PK_FocusStateRecords` | (Id) | PK, unique | ResearchStore | Estimate identity. Keep. |
| ProcessRules | `PK_ProcessRules` | (WorkProfileId, ProcessName) | PK, unique | SettingsStore | Profile rules including site keys. Keep. |
| SessionGoals | `IX_SessionGoals_FocusSessionId` | (FocusSessionId) | IX, nonunique | SessionStore | Goal hydration and FK cascade. Keep. |
| SessionGoals | `PK_SessionGoals` | (Id) | PK, unique | SessionStore | Individual goal updates. Keep. |
| SessionPauses | `IX_SessionPauses_FocusSessionId` | (FocusSessionId) WHERE (EndedAt IS NULL) | IX, unique | SessionStore | Only one open pause. Keep. |
| SessionPauses | `IX_SessionPauses_FocusSessionId_StartedAt` | (FocusSessionId, StartedAt) | IX, nonunique | SessionStore | Pause timeline and FK. Keep. |
| SessionPauses | `PK_SessionPauses` | (Id) | PK, unique | SessionStore | Pause identity. Keep. |
| UserPreferences | `PK_UserPreferences` | (UserId) | PK, unique | SettingsStore | Settings by owner. PK and FK. Keep. |
| Users | `IX_Users_Email` | (Email) | IX, unique | AccountStore | Original email uniqueness. Compare with normalized login key before any change. |
| Users | `PK_Users` | (Id) | PK, unique | AccountStore | Owner lookup and locking. Keep. |
| WorkProfiles | `AK_WorkProfiles_UserId_Id` | (UserId, Id) | AK, unique | SettingsStore | Target of composite profile ownership FK. Keep. |
| WorkProfiles | `PK_WorkProfiles` | (Id) | PK, unique | SettingsStore | Profile lookup. Keep. |
| __EFMigrationsHistory | `PK___EFMigrationsHistory` | (MigrationId) | PK, unique | DatabaseMigration | EF migration history. Keep. |
| focus_reporting.owner_access | owner_access_pkey | login_name | PK, unique | Summary view | One binding per database login. Keep. |
| focus_reporting.owner_access | ix_owner_access_owner | owner_id | B-tree, nonunique | User FK | Supports cascade on account removal. Keep. |

## PostgreSQL 17 fixture

Run [seed](oltp-seed.sql) on a fresh isolated focus_test_task20_ddl database, then [plans](oltp-plans.sql). This run used 100 owners, 100 profiles, 15,000 sessions, 15,000 goals, 105,000 observations including 15,000 website windows and 90,000 estimates. The script runs EXPLAIN ANALYZE BUFFERS. Raw output is in [plans](../defense/improvement-evidence/plans.txt). Times are individual SQL executions on local data, without client and EF overhead.

| Query | Execution ms | Observed path |
|---|---:|---|
| History | 0.532 | Owner/profile bitmap and sort by COALESCE |
| Goals | 0.063 | Session PK and goal FK |
| Activity page | 0.130 | Client event index prefix, sort |
| Camera rows | 0.042 | Session prefix and Vision filter |
| Analytics date range | 1.371 | Owner prefix, 150 lookups by session and start |
| Session by owner and ID | 0.015 | Session PK and owner filter |
| Profile history | 0.069 | Owner/profile index, 133 rows |
| App/site aggregation | 0.108 | Session prefix, seven windows, two desktop groups |
| Candidate expression index | 0.056 | Transactional comparison, rolled back |

The candidate removes the separate history sort. One cold/warm pair cannot quantify the gain or justify a permanent write cost. No index was removed. Repeat with representative histories and concurrent writes before changing the model. A zero scan count alone is insufficient.
