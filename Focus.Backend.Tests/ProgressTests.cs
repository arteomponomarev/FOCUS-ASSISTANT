using Focus.Application.Common;
using Focus.Application.Research;
using Focus.Domain.Entities;
using Focus.Domain.Enums;

namespace Focus.Backend.Tests;

public sealed class ProgressTests
{
    private static readonly DateTimeOffset Today = new(2026, 12, 16, 14, 0, 0, TimeSpan.Zero);
    private static readonly Guid Owner = Guid.NewGuid();
    private static readonly Guid Profile = Guid.NewGuid();
    private static readonly SessionInsightsEngine Engine = new(new ProgressOptions());

    [Fact]
    public void EmptyAndFirstSessionsHaveNoInventedHistory()
    {
        var empty = Analyze([]);
        Assert.Null(empty.Current);
        Assert.Empty(empty.Metrics);
        Assert.Equal("Cold Start", empty.Level);
        var first = Analyze([Sample(0, 3)]);
        Assert.Null(first.Previous);
        Assert.Equal(0, first.HistoryCount);
        Assert.All(first.Metrics, m => Assert.False(m.Eligible));
        Assert.Null(Metric(first, "Goal completion").Current);
        Assert.Null(Metric(first, "Face presence").Current);
        Assert.Null(Metric(first, "Gaze direction").Current);
        Assert.Null(Metric(first, "Website switches").Current);
        Assert.Null(Metric(first, "Planned breaks").Current);
        Assert.Null(Metric(first, "Unplanned interruptions").Current);
    }

    [Fact]
    public void MatchesEarlierProfileAndDurationAndUsesOnlyEarlierData()
    {
        var current = Sample(0, 4);
        var comparable = Sample(3, 3, minutes: 25);
        var other = Sample(1, 5, profile: Guid.NewGuid());
        var longSession = Sample(2, 1, minutes: 90);
        var report = Analyze([Sample(-1, 5), current, other, longSession, comparable], current);
        Assert.Equal(comparable.Session.Id, report.Previous!.Id);
        Assert.Equal("Initial Personalization", report.Level);
        Assert.Equal(3, report.HistoryCount);
        Assert.Equal(2, report.Profile.Single(m => m.Name == "Productivity").Count);
        var score = Metric(report, "Productivity");
        Assert.Equal(1, score.Difference);
        Assert.Null(score.RelativePercent);
        Assert.Null(score.HistoricalMean);
        Assert.Contains(report.Insights, x => x.Contains("rose"));
        Assert.DoesNotContain(report.BestSessions, x => x.EndedAt > current.Session.EndedAt);
        Assert.Equal(0, Metric(report, "Clicks").Difference);
        Assert.Equal(0, Metric(report, "Clicks").RelativePercent);
        var manual = Analyze([current, other], current, other);
        Assert.Contains("Different profiles", manual.ComparisonNote);
        Assert.DoesNotContain(manual.Insights, x => x.Contains("rose"));
        Assert.Contains("Different durations", Analyze([current, longSession], current, longSession).ComparisonNote);
        Assert.Throws<UseCaseException>(() => Analyze([other, current], other, current));
    }

    [Fact]
    public void RatesSharesCoverageAndSelfReportsHaveDifferentDenominators()
    {
        var earlier = Sample(1, 5, category: ProcessCategory.Allowed, clicks: 2);
        var current = Sample(0, 3, category: ProcessCategory.Distracting, clicks: 1);
        var report = Analyze([current, earlier]);
        Assert.Equal(-1, Metric(report, "Clicks").Difference);
        Assert.Equal(-50, Metric(report, "Clicks").RelativePercent);
        Assert.Equal(100, Metric(report, "Distracting apps").Difference);
        Assert.Null(Metric(report, "Distracting apps").RelativePercent);
        Assert.Equal(100, Metric(report, "Telemetry coverage").Current);
        Assert.Equal(100, Metric(report, "Estimated focused").Current);
        Assert.Contains("closing", report.Recommendation);
        Assert.Contains("Your productivity rating fell from 5 to 3 out of 5.", report.Insights);
        var stable = Analyze([Sample(0, 4), Sample(1, 4)]);
        Assert.Contains(stable.Insights, x => x.Contains("stayed"));
        var zero = Analyze([Sample(0, 4), Sample(1, 4, clicks: 0)]);
        Assert.Null(Metric(zero, "Clicks").RelativePercent);
        var sparse = Analyze([Sample(0, 4, observed: 5), earlier]);
        Assert.False(Metric(sparse, "Clicks").Eligible);
        Assert.Null(Metric(sparse, "Distracting apps").Difference);
        Assert.Equal(25, Metric(sparse, "Telemetry coverage").Current);
        Assert.Equal(100, Metric(stable, "Unclassified apps").Current);
        Assert.Equal(100, Metric(Analyze([Sample(0, 4, category: ProcessCategory.Neutral)]), "Neutral apps").Current);
    }

    [Fact]
    public void BaselinesExcludeCurrentAndFutureAndReportDistribution()
    {
        var current = Sample(0, 5);
        var rows = new[] { current, Sample(-1, 5), Sample(1, 1), Sample(2, 2), Sample(3, 2), Sample(4, 3), Sample(10, 5) };
        var report = Analyze(rows, current);
        Assert.Equal("Personal Baseline", report.Level);
        var baseline = report.Overall.Single(x => x.Name == "Productivity");
        Assert.Equal(5, baseline.Count);
        Assert.Equal(2.6, baseline.Mean);
        Assert.Equal(2, baseline.Median);
        Assert.Equal(2, baseline.LowerQuartile);
        Assert.Equal(3, baseline.UpperQuartile);
        Assert.Equal(2.6, Metric(report, "Productivity").HistoricalMean);
        Assert.Equal(5, Metric(report, "Productivity").HistoricalCount);
        Assert.Null(report.Last7Days.Single(x => x.Name == "Productivity").Mean);
        Assert.Equal(5, report.Last30Days.Single(x => x.Name == "Productivity").Count);
        Assert.Equal(3, report.Week.Count);
        Assert.Equal(0, report.Week.PreviousCount);
        Assert.Equal(6, report.Month.Count);
        Assert.Empty(report.Patterns);
        Assert.Equal(3, report.BestSessions.Length);
    }

    [Fact]
    public void CalendarPeriodsUseComparableElapsedTimeAndLocalBoundaries()
    {
        var rows = new[] { Sample(0, 4), Sample(1, 4), Sample(7, 2), Sample(8, 2), Sample(3, 1), Sample(31, 2), Sample(32, 2) };
        var report = Engine.Analyze(rows, Today.AddMinutes(1), null, null, TimeZoneInfo.FindSystemTimeZoneById("Europe/Kyiv"));
        Assert.Equal(22, report.Week.From.Hour);
        Assert.Equal(2, report.Week.PreviousCount);
        Assert.Equal(2, report.Week.Metrics.Single(x => x.Name == "Productivity").Difference);
        Assert.Equal(2, report.Month.PreviousCount);
        Assert.Null(report.Month.Metrics.Single(x => x.Name == "Goal completion").Difference);
    }

    [Fact]
    public void SpearmanHandlesTiesAndDoesNotReportConstantOrUnstableSeries()
    {
        var rows = Enumerable.Range(0, 26).Select(i => Sample(i, i % 5 + 1, minutes: 15 + i % 5)).ToArray();
        var report = Analyze(rows);
        Assert.Equal("Historical Patterns", report.Level);
        Assert.Contains(report.Patterns, x => x.Factor == "Active duration" && x.Outcome == "Productivity" &&
            x.Count == 25 && x.Spearman > .99);
        Assert.Empty(Analyze(rows[..25]).Patterns);
        Assert.Empty(Analyze(Enumerable.Range(0, 30).Select(i => Sample(i, 3)).ToArray()).Patterns);
        var unstable = Enumerable.Range(0, 31).Select(i => Sample(i, i % 5 + 1, minutes: i < 15 ? 15 + i % 5 : 20 - i % 5));
        Assert.Empty(Analyze(unstable.ToArray()).Patterns);
    }

    [Fact]
    public void RecentWindowsExcludeFutureRowsAndDoNotCountBoundarySessionsTwice()
    {
        var report = Analyze([Sample(-1, 1), Sample(0, 5), Sample(7, 3), Sample(8, 2), Sample(14, 2)]);
        Assert.Equal(2, report.Recent7.Count);
        Assert.Equal(2, report.Recent7.PreviousCount);
        Assert.Equal(2, report.Recent7.Metrics.Single(x => x.Name == "Productivity").Difference);
        Assert.Contains("ratings rose", report.Recent7.Recommendation);
        Assert.Null(report.Recent30.Recommendation);
        Assert.Null(report.Recent30.Metrics.Single(x => x.Name == "Productivity").Difference);
    }

    [Fact]
    public void AdditionalAdviceRequiresComparableAndSufficientActivity()
    {
        var earlier = Sample(2, 4, category: ProcessCategory.Allowed);
        var current = Sample(0, 5, category: ProcessCategory.Distracting);
        Assert.Contains("notifications", Assert.Single(Analyze([current, earlier]).AdditionalRecommendations));
        Assert.Empty(Analyze([Sample(0, 5, category: ProcessCategory.Distracting, observed: 1), earlier]).AdditionalRecommendations);
        Assert.Empty(Analyze([Sample(0, 5, profile: Guid.NewGuid()), earlier]).AdditionalRecommendations);
    }

    [Fact]
    public void VisionAndPausesDoNotInflateDesktopTime()
    {
        var start = Today.AddMinutes(-11);
        var session = new FocusSession(Owner, TimeSpan.FromMinutes(10), start, Profile);
        var goal = session.AddGoal("Read");
        session.Start(start);
        session.Pause(start.AddMinutes(5));
        session.Resume(start.AddMinutes(6));
        session.SetGoalOutcome(goal.Id, GoalStatus.Completed);
        session.Complete(4, selfReportedProductivity: 5, now: Today);
        var sample = new ProgressSample(session);
        sample.Observe(new ObservedActivity(session.Id, start, 30, 10, 4, 60, start.AddMinutes(5), ProcessCategory.Allowed, ProcessName: "editor"));
        sample.Observe(new ObservedActivity(session.Id, start.AddMinutes(5), 10, 10, 0, 0, start.AddMinutes(6)));
        sample.Observe(new ObservedActivity(session.Id, start, 0, 0, 0, 0, start.AddMinutes(5), null,
            new VisionAggregate(180000, 120000, 0, 120000, 60000, 300)));
        sample.Estimate(new EstimatedInterval(session.Id, start, start.AddMinutes(5), FocusStateType.Distracted));
        sample.Estimate(new EstimatedInterval(session.Id, start.AddMinutes(5), start.AddMinutes(6), FocusStateType.Break));
        var report = Analyze([sample.Build()]);
        Assert.Equal(60, Metric(report, "Face presence").Current);
        Assert.Equal(100d * 2 / 3, Metric(report, "Head facing screen").Current);
        Assert.Equal(new ApplicationTime("editor", 300), Assert.Single(report.Applications));
        Assert.Equal(0, report.UnknownActivityPercentage);
        Assert.Equal(50, Metric(report, "Telemetry coverage").Current);
        Assert.Equal(2, Metric(report, "Clicks").Current);
        Assert.Equal(20, Metric(report, "Idle").Current);
        Assert.Equal(1, Metric(report, "Paused duration").Current);
        Assert.Equal(100, Metric(report, "Estimated distracted").Current);
        Assert.Contains("You completed all your goals.", report.Insights);
    }

    [Fact]
    public void ReadingCountsAsFocusedTimeWithoutChangingRawIdleTime()
    {
        var start = Today.AddMinutes(-1);
        var session = new FocusSession(Owner, TimeSpan.FromMinutes(1), start, Profile);
        session.Start(start);
        session.Complete(4, now: Today);
        var sample = new ProgressSample(session);
        sample.Observe(new ObservedActivity(session.Id, start, 0, 0, 0, 60, Today, ProcessCategory.Allowed,
            ProcessName: "chrome", Website: "docs.google.com", ScreenGazeMs: 48000));
        sample.Estimate(new EstimatedInterval(session.Id, start, Today, FocusStateType.Reading));
        var report = Analyze([sample.Build()]);
        Assert.Equal(1, Metric(report, "Reading duration").Current);
        Assert.Equal(100, Metric(report, "Estimated focused").Current);
        Assert.Equal(100, Metric(report, "Idle").Current);
        Assert.Equal(80, Metric(report, "Gaze direction").Current);
        Assert.Equal(new ApplicationTime("docs.google.com", 60), Assert.Single(report.Applications));
    }

    private static MetricComparison Metric(ProgressReport report, string name) => report.Metrics.Single(x => x.Name == name);

    private static ProgressReport Analyze(SessionMeasures[] rows, SessionMeasures? current = null, SessionMeasures? previous = null) =>
        Engine.Analyze(rows, current?.Session.EndedAt ?? Today, current?.Session.Id, previous?.Session.Id, TimeZoneInfo.Utc);

    private static SessionMeasures Sample(int days, int rating, int minutes = 20, Guid? profile = null,
        ProcessCategory? category = null, int clicks = 1, int? observed = null)
    {
        var end = Today.AddDays(-days);
        var start = end.AddMinutes(-minutes);
        var session = new FocusSession(Owner, TimeSpan.FromMinutes(minutes), start, profile ?? Profile);
        session.Start(start);
        session.Complete(rating, selfReportedProductivity: rating, now: end);
        var sample = new ProgressSample(session);
        var span = observed ?? minutes;
        sample.Observe(new ObservedActivity(session.Id, start, 5 * span, clicks * span, span, 0, start.AddMinutes(span), category));
        sample.Estimate(new EstimatedInterval(session.Id, start, start.AddMinutes(span), FocusStateType.Focused));
        return sample.Build();
    }
}
