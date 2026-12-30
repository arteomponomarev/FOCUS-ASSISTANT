using Focus.Domain.Entities;
using Focus.Domain.Enums;

namespace Focus.Application.Research;

internal sealed class ProgressSample(FocusSession session)
{
    private readonly Dictionary<ProcessCategory, double> _categories = [];
    private readonly Dictionary<string, double> _apps = new(StringComparer.OrdinalIgnoreCase);
    private double _unknown, _reading, _gazeSeconds, _gazeCovered;
    private double _observed, _idle, _focused, _distracted, _estimated;
    private long _clicks, _keys, _switches, _present, _missing, _facing, _away;

    internal void Observe(ObservedActivity row)
    {
        if (row.Vision is { } camera)
        {
            _present += camera.PresentMs;
            _missing += camera.NotDetectedMs;
            _facing += camera.FacingMs;
            _away += camera.AwayMs;
            return;
        }
        if (row.EndedAt is not { } end || end <= row.StartedAt)
            return;
        var seconds = session.GetDurations(row.StartedAt, end, session.EndedAt!.Value).Active.TotalSeconds;
        if (seconds <= 0)
            return;
        _observed += seconds;
        if (row.ScreenGazeMs is { } gaze)
        {
            _gazeSeconds += gaze / 1000d;
            _gazeCovered += seconds;
        }
        if ((row.Website ?? row.ProcessName) is { Length: > 0 } name)
            _apps[name] = _apps.GetValueOrDefault(name) + seconds;
        else
            _unknown += seconds;
        _idle += Math.Min(row.IdleSeconds, seconds);
        _clicks += row.MouseClicks;
        _keys += row.KeyboardEvents;
        _switches += row.WindowSwitches;
        if (row.Category is { } category)
            _categories[category] = _categories.GetValueOrDefault(category) + seconds;
    }

    internal void Estimate(EstimatedInterval row)
    {
        if (row.State == FocusStateType.Break)
            return;
        var seconds = (row.EndedAt - row.StartedAt).TotalSeconds;
        _estimated += seconds;
        if (row.State == FocusStateType.Reading)
            _reading += seconds;
        if (row.State is FocusStateType.Focused or FocusStateType.Reading)
            _focused += seconds;
        if (row.State == FocusStateType.Distracted)
            _distracted += seconds;
    }

    internal SessionMeasures Build()
    {
        var durations = session.GetDurations(session.EndedAt!.Value);
        var active = durations.Active.TotalSeconds;
        var goals = GoalStatistics.From(session.Goals);
        var identity = new ProgressSession(session.Id, session.WorkProfileId, session.StartedAt!.Value,
            session.EndedAt.Value, active / 60, session.SelfReportedProductivity, session.SelfReportedConcentration);
        var measures = new Dictionary<string, double?>
        {
            ["Productivity"] = identity.Productivity,
            ["Concentration"] = identity.Concentration,
            ["Goal completion"] = goals.Total > 0 ? goals.CompletionPercentage : null,
            ["Reading duration"] = _gazeCovered > 0 ? _reading / 60 : null,
            ["Estimated focused"] = Percent(_focused, _estimated),
            ["Estimated distracted"] = Percent(_distracted, _estimated),
            ["Clicks"] = Rate(_clicks),
            ["Key presses"] = Rate(_keys),
            ["Window switches"] = Rate(_switches),
            ["Application switches"] = null,
            ["Website switches"] = null,
            ["Distracting apps"] = Category(ProcessCategory.Distracting),
            ["Allowed apps"] = Category(ProcessCategory.Allowed),
            ["Neutral apps"] = Category(ProcessCategory.Neutral),
            ["Unclassified apps"] = Percent(Math.Max(0, _observed - _categories.Values.Sum()), _observed),
            ["Idle"] = Percent(_idle, _observed),
            ["Unplanned interruptions"] = null,
            ["Face presence"] = Percent(_present, _present + _missing),
            ["Head facing screen"] = Percent(_facing, _facing + _away),
            ["Gaze direction"] = Percent(_gazeSeconds, _gazeCovered),
            ["Active duration"] = identity.ActiveMinutes,
            ["Paused duration"] = durations.Paused.TotalMinutes,
            ["Planned breaks"] = null,
            ["Telemetry coverage"] = Percent(Math.Min(_observed, active), active),
            ["Camera coverage"] = Percent(Math.Min(_present + _missing, active * 1000), active * 1000)
        };
        return new SessionMeasures(identity, measures, _apps, Percent(_unknown, _observed));
    }

    private double? Rate(long count) => _observed > 0 ? count * 60 / _observed : null;
    private double? Category(ProcessCategory category) => Percent(_categories.GetValueOrDefault(category), _observed);
    private static double? Percent(double numerator, double denominator) => denominator > 0 ? 100 * numerator / denominator : null;
}

internal sealed record SessionMeasures(ProgressSession Session, IReadOnlyDictionary<string, double?> Values,
    IReadOnlyDictionary<string, double> Applications, double? UnknownActivityPercentage);
