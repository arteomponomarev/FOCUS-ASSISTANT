# Personal progress

Open a completed session to see **Session insights**. In **Analytics** choose a work
profile, expand **Compare two sessions** and select two completed sessions. The later
completion is the current one. The date range controls charts and the paged session
history. Personal progress uses the history of the selected profile or all profiles.

The overview compares rolling 7- and 30-day windows with immediately preceding
windows of equal length. The cutoff is the current time or selected completion.
The current window includes its start and cutoff. The earlier window excludes
the shared boundary. Each metric requires two valid sessions per window. Calendar
week and month comparisons remain in the detailed view. The chart date filter
does not change these comparisons. The work profile filter applies to both.

The [rules](../../Focus.Application/Research/Recommendations.cs) choose an action
for an observed period change. Session feedback may include two additional actions
when the comparison supports them. Activity breakdown separates named processes
without rules from intervals where the process was unavailable. The top apps and matched websites use observed active seconds from intervals,
excluding pauses. Only domains with explicit profile rules can be recorded. Raw signals, camera summaries and research tables remain in
the expandable sections.

The existing [analytics service](../../Focus.Application/Research/AnalyticsService.cs)
reads the account's completed sessions, activity windows and non-overlapping estimates.
The [insights engine](../../Focus.Application/Research/SessionInsightsEngine.cs)
computes the comparisons in memory. No extra storage or model training is required.

## API

Use the existing opaque Bearer access token. The [OpenAPI document](openapi.json)
contains a captured example. The following requests use the same endpoint.

```http
GET /api/v1/analytics/progress?TimeZone=Europe%2FKyiv
GET /api/v1/analytics/progress?CurrentId={sessionId}&PreviousId={earlierSessionId}
GET /api/v1/analytics/progress?ProfileId={profileId}&TimeZone=UTC
```

Omit the IDs to use the latest completion. A manual reference must be distinct and
earlier. Without a profile filter, a manual comparison may span profiles and the
report explains that limitation. Unknown or foreign session IDs return 404. Invalid
parameters return 400. A profile without matching sessions produces an empty report.
The same optional `ProfileId` applies to session listing, summary, statistics and
research sessions. The report can be refreshed after late telemetry arrives.

## Comparison rules

| Measure | Interpretation |
| --- | --- |
| Ratings | Self-reported values on a 1–5 scale. Changes use points. |
| Goals | Completed goals count as one, partial goals as half. No goals means missing. |
| Desktop input | Clicks, key presses and window changes per observed active minute. A window change may occur within one app. |
| App categories | Observed time by the rule recorded at ingestion. Unmatched rules now have a null category. Earlier Neutral records may include unmatched activity. |
| Engine output | Focused and Distracted shares of estimated time excluding breaks. The existing charts retain the full state distribution. |
| Idle and coverage | Idle seconds divided by observed active seconds. Coverage divides observed time by active time. |
| Camera | Face presence uses detected plus non-detected time. Head orientation uses facing plus away time. Unknown observations are excluded. |
| Duration | Active and actual paused minutes are separate. Changes in pause time and input counts carry no automatic judgment. |

Shares change in percentage points. Relative changes are available only for rates
and durations with a positive reference. Missing values are null. A low-coverage
value can remain visible while its comparison and baseline contribution are withheld.
Application switches, website switches, planned break duration, unplanned interruptions
lack separate historical measurements. Gaze direction is the share of observed
gaze intervals with a face and screen-directed gaze. Reading duration is measured
in minutes, contributes to estimated focused time and leaves raw idle time intact.
Older sessions with no gaze evidence have null values for these metrics.

## Historical boundaries and thresholds

The [configuration](../../Focus.Api/appsettings.json) uses the `Progress` section.
Environment overrides use the usual double underscore separator.

| Setting | Default | Effect |
| --- | ---: | --- |
| DurationTolerance | 0.25 | Automatic matching requires the same profile and active duration within 25% of the current session. |
| MinimumCoverage | 0.5 | Desktop and camera metrics need at least half the active time covered by their respective stream. |
| BaselineMinimum | 5 | Each mean, median and interquartile range requires five valid earlier values. |
| PatternMinimum | 25 | Each rank association needs 25 valid pairs from one profile. |

Cold Start offers general advice. The first comparable earlier session enables
Initial Personalization. Five comparable earlier sessions enable Personal Baseline.
Historical Patterns requires a qualifying association. Counts are per measure.
Baselines exclude the selected session and every later completion, including ties.
Rolling windows use 7 and 30 days before the cutoff. Calendar comparisons use
completion times, the chosen time zone and the elapsed portion of the previous
week or month, capped at its end. Each period mean requires two valid values.
Historical reports use the data currently available for the selected sessions.
There is no versioned snapshot of the data as it arrived.

## Research interpretation

[Personal patterns](../../Focus.Application/Research/PersonalPatterns.cs) use Spearman
correlation with average ranks for ties. The report shows at most three associations
with absolute correlation of at least 0.45 and direction agreement across both
chronological halves. Morning denotes a start from 06:00 to before noon.
Constant series and missing pairs are excluded. The thresholds are engineering
choices. Multiple comparisons, task difficulty, device conditions and selective
camera use can affect results. Compare profiles separately and report sample sizes.
An observed association cannot establish the effect of a recommendation or the app.

[Recommendations](../../Focus.Application/Research/Recommendations.cs) use a separate
set of rules. The [unit tests](../../Focus.Backend.Tests/ProgressTests.cs) cover
matching, missingness, normalization, time boundaries and rank correlations.
The [PostgreSQL test](../../Focus.Api.IntegrationTests/ResearchWorkflowTests.cs)
checks ownership. The [browser test](../../Focus.Web/e2e/workflows.spec.ts) exercises
manual selection, profile filters and a 320-pixel layout.
