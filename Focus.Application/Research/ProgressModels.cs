namespace Focus.Application.Research;

public sealed record ProgressOptions(int BaselineMinimum = 5, int PatternMinimum = 25,
    double DurationTolerance = .25, double MinimumCoverage = .5);

public sealed record MetricSummary(string Name, string Unit, int Count, double? Mean, double? Median,
    double? LowerQuartile, double? UpperQuartile);

public sealed record MetricComparison(string Name, string Unit, double? Current, double? Previous,
    double? HistoricalMean, int HistoricalCount, bool Eligible, double? Difference, double? RelativePercent);

public sealed record ProgressSession(Guid Id, Guid? ProfileId, DateTimeOffset StartedAt, DateTimeOffset EndedAt,
    double ActiveMinutes, int? Productivity, int? Concentration);

public sealed record PeriodComparison(DateTimeOffset From, DateTimeOffset To, DateTimeOffset PreviousFrom,
    DateTimeOffset PreviousTo, int Count, int PreviousCount, MetricComparison[] Metrics, string? Recommendation = null);

public sealed record PersonalPattern(string Factor, string Outcome, int Count, double Spearman, string Interpretation);

public sealed record ApplicationTime(string Name, double Seconds);

public sealed record ProgressReport(string Level, int HistoryCount, int BaselineMinimum, int PatternMinimum,
    ProgressSession? Current, ProgressSession? Previous, string ComparisonNote, MetricComparison[] Metrics,
    MetricSummary[] Overall, MetricSummary[] Profile, MetricSummary[] Last7Days, MetricSummary[] Last30Days,
    PeriodComparison Week, PeriodComparison Month, ProgressSession[] BestSessions, PersonalPattern[] Patterns,
    string[] Insights, string Recommendation, PeriodComparison Recent7, PeriodComparison Recent30,
    ApplicationTime[] Applications, double? UnknownActivityPercentage, string[] AdditionalRecommendations);
