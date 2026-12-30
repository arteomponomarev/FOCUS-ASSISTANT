using Focus.Application.Common;

namespace Focus.Application.Research;

public sealed class SessionInsightsEngine(ProgressOptions options)
{
    internal ProgressReport Analyze(SessionMeasures[] rows, DateTimeOffset cutoff, Guid? currentId, Guid? previousId,
        TimeZoneInfo zone)
    {
        var ordered = rows.Where(x => x.Session.EndedAt <= cutoff)
            .OrderByDescending(x => x.Session.EndedAt).ThenByDescending(x => x.Session.Id).ToArray();
        var current = currentId is { } id ? ordered.Single(x => x.Session.Id == id) : ordered.FirstOrDefault();
        var history = current is null ? [] : ordered.Where(x => x.Session.EndedAt < current.Session.EndedAt).ToArray();
        var comparable = current is null ? [] : history.Where(x => Comparable(current, x)).ToArray();
        var previous = previousId is { } other
            ? history.FirstOrDefault(x => x.Session.Id == other) ??
              throw new UseCaseException(Failure.Invalid, "The reference session must have ended earlier.")
            : comparable.FirstOrDefault();
        var profile = current?.Session.ProfileId is { } profileId
            ? history.Where(x => x.Session.ProfileId == profileId).ToArray() : [];
        var overall = Summarize(history);
        var byProfile = Summarize(profile);
        var baseline = Summarize(comparable).ToDictionary(x => x.Name);
        MetricComparison[] metrics = current is null ? [] : current.Values.Keys.Select(name => Compare(name,
            current.Values[name], previous?.Values[name], baseline.GetValueOrDefault(name),
            Value(current, name).HasValue && previous is not null && Value(previous, name).HasValue)).ToArray();
        var sameProfile = previous is null || current?.Session.ProfileId == previous.Session.ProfileId;
        var matched = current is not null && previous is not null && Comparable(current, previous);
        var note = previous is null ? "No earlier session with a matching profile and similar active time."
            : !sameProfile ? "Different profiles. Changes are descriptive and may reflect different tasks."
            : !matched ? "Different durations. Compare rates and shares with care."
            : "Same profile and similar active time. Input rates use observed minutes.";
        var patterns = PersonalPatterns.Find(current?.Session.ProfileId is null
            ? history.Where(x => x.Session.ProfileId is null).ToArray() : profile, zone, options.PatternMinimum, Value);
        var level = patterns.Length > 0 ? "Historical Patterns" : comparable.Length >= options.BaselineMinimum
            ? "Personal Baseline" : comparable.Length > 0 ? "Initial Personalization" : "Cold Start";
        var feedback = Recommendations.For(metrics, matched, patterns);
        var best = ordered.Where(x => x.Session.Productivity.HasValue)
            .OrderByDescending(x => x.Session.Productivity).ThenByDescending(x => x.Session.Concentration)
            .Take(3).Select(x => x.Session).ToArray();
        return new ProgressReport(level, history.Length, options.BaselineMinimum, options.PatternMinimum,
            current?.Session, previous?.Session, note, metrics, overall, byProfile,
            Summarize(history.Where(x => x.Session.EndedAt > cutoff.AddDays(-7)).ToArray()),
            Summarize(history.Where(x => x.Session.EndedAt > cutoff.AddDays(-30)).ToArray()),
            Period(ordered, cutoff, zone, false), Period(ordered, cutoff, zone, true), best, patterns,
            feedback.Insights, feedback.Advice, Recent(ordered, cutoff, 7), Recent(ordered, cutoff, 30),
            current?.Applications.OrderByDescending(x => x.Value).ThenBy(x => x.Key, StringComparer.Ordinal)
                .Select(x => new ApplicationTime(x.Key, x.Value)).ToArray() ?? [], current?.UnknownActivityPercentage,
            Recommendations.Additional(metrics, matched, feedback.Advice));
    }

    private bool Comparable(SessionMeasures current, SessionMeasures other) =>
        current.Session.ProfileId == other.Session.ProfileId && current.Session.ActiveMinutes > 0 &&
        Math.Abs(current.Session.ActiveMinutes - other.Session.ActiveMinutes) <=
        current.Session.ActiveMinutes * options.DurationTolerance;

    private double? Value(SessionMeasures row, string name)
    {
        var coverage = name switch
        {
            "Face presence" or "Head facing screen" => "Camera coverage",
            "Productivity" or "Concentration" or "Goal completion" or "Active duration" or "Paused duration"
                or "Camera coverage" or "Telemetry coverage" => null,
            _ => "Telemetry coverage"
        };
        return coverage is not null && !(row.Values[coverage] >= options.MinimumCoverage * 100)
            ? null : row.Values[name];
    }

    private MetricSummary[] Summarize(SessionMeasures[] rows)
    {
        if (rows.Length == 0)
            return [];
        return rows[0].Values.Keys.Select(name =>
        {
            var data = rows.Select(x => Value(x, name)).OfType<double>().Order().ToArray();
            if (data.Length < options.BaselineMinimum)
                return new MetricSummary(name, Unit(name), data.Length, null, null, null, null);
            return new MetricSummary(name, Unit(name), data.Length, data.Average(),
                Quantile(data, .5), Quantile(data, .25), Quantile(data, .75));
        }).ToArray();
    }

    private static double Quantile(double[] sorted, double fraction)
    {
        var index = (sorted.Length - 1) * fraction;
        var lower = (int)index;
        return sorted[lower] + (sorted[(int)Math.Ceiling(index)] - sorted[lower]) * (index - lower);
    }

    private static string Unit(string name) => name switch
    {
        "Productivity" or "Concentration" => "points",
        "Clicks" or "Key presses" or "Window switches" or "Application switches" or "Website switches" => "per minute",
        "Active duration" or "Paused duration" or "Planned breaks" or "Reading duration" => "minutes",
        "Unplanned interruptions" => "count",
        _ => "percent"
    };

    private static MetricComparison Compare(string name, double? current, double? previous, MetricSummary? baseline, bool eligible)
    {
        var unit = Unit(name);
        var difference = eligible ? current - previous : null;
        var relative = (unit is "per minute" or "minutes") && previous > 0 ? difference / previous * 100 : null;
        return new MetricComparison(name, unit, current, previous, baseline?.Mean, baseline?.Count ?? 0,
            difference.HasValue, difference, relative);
    }

    private PeriodComparison Period(SessionMeasures[] rows, DateTimeOffset cutoff, TimeZoneInfo zone, bool month)
    {
        var local = TimeZoneInfo.ConvertTime(cutoff, zone).Date;
        var start = month ? local.AddDays(1 - local.Day) : local.AddDays(-((int)local.DayOfWeek + 6) % 7);
        var prior = month ? start.AddMonths(-1) : start.AddDays(-7);
        var from = AnalyticsService.AtBoundary(start, zone);
        var previousFrom = AnalyticsService.AtBoundary(prior, zone);
        var previousTo = previousFrom + (cutoff - from);
        if (previousTo > from)
            previousTo = from;
        return ComparePeriods(rows, cutoff, from, previousFrom, previousTo);
    }

    private PeriodComparison Recent(SessionMeasures[] rows, DateTimeOffset cutoff, int days)
    {
        var from = cutoff.AddDays(-days);
        return ComparePeriods(rows, cutoff, from, from.AddDays(-days), from);
    }

    private PeriodComparison ComparePeriods(SessionMeasures[] rows, DateTimeOffset cutoff, DateTimeOffset from,
        DateTimeOffset previousFrom, DateTimeOffset previousTo)
    {
        var current = rows.Where(x => x.Session.EndedAt >= from).ToArray();
        var previous = rows.Where(x => x.Session.EndedAt >= previousFrom && x.Session.EndedAt < previousTo).ToArray();
        double? Average(SessionMeasures[] group, string name)
        {
            var valid = group.Select(x => Value(x, name)).OfType<double>().ToArray();
            return valid.Length >= 2 ? valid.Average() : null;
        }
        string[] names = ["Productivity", "Concentration", "Goal completion", "Distracting apps"];
        var metrics = names.Select(name => Compare(name, Average(current, name), Average(previous, name), null, true)).ToArray();
        return new PeriodComparison(from, cutoff, previousFrom, previousTo, current.Length, previous.Length, metrics,
            Recommendations.ForPeriod(metrics));
    }
}
