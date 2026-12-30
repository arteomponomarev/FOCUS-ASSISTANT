using Focus.Agent.Services;
using Focus.Domain.Entities;
using Focus.Engine;
using Focus.Domain.Enums;

namespace Focus.Agent.Sync;

// Local presentation only. The two collectors share an API client but run on different threads.
internal sealed class LiveActivity(TimeProvider clock)
{
    private static readonly TimeSpan Freshness = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan FaceConfirmation = TimeSpan.FromMilliseconds(400);
    private static readonly TimeSpan RecentInput = TimeSpan.FromSeconds(1);
    private readonly object _gate = new();
    private Guid _session;
    private string? _foreground;
    private string? _website;
    private bool _siteKnown;
    private TimeSpan _reading;
    private IReadOnlyDictionary<string, ProcessCategory>? _rules;
    private DateTimeOffset _inputAt;
    private TimeSpan _sinceInput;
    private DateTimeOffset _cameraAt;
    private bool? _candidate;
    private TimeSpan _evidence;
    private bool? _present;
    private bool _returned;

    internal void Observe(Guid session, SignalSample sample)
    {
        lock (_gate)
        {
            if (_session != session)
            {
                _session = session;
                _inputAt = default;
                _rules = null;
                ResetCamera();
            }

            if (sample.Vision is { } vision)
            {
                ObserveCamera(sample, vision);
                return;
            }

            if (_foreground != sample.ForegroundProcess || _website != sample.ForegroundWebsite ||
                sample.ScreenGaze != true || sample.Keys != 0 || sample.Clicks != 0 || sample.Switches != 0 ||
                sample.TimeSinceInput < RecentInput || sample.StartedAt != _inputAt)
                _reading = TimeSpan.Zero;
            else
                _reading += sample.EndedAt - sample.StartedAt;
            _website = sample.ForegroundWebsite;
            _siteKnown = sample.SiteKnown;
            _inputAt = sample.EndedAt;
            _foreground = sample.ForegroundProcess;
            _sinceInput = sample.Keys > 0 || sample.Clicks > 0 ? TimeSpan.Zero :
                sample.TimeSinceInput ?? TimeSpan.FromSeconds(sample.IdleSeconds);
            if (_sinceInput < RecentInput)
                _returned = false;
        }
    }

    private void ObserveCamera(SignalSample sample, VisionSlice vision)
    {
        if (sample.StartedAt != _cameraAt)
            ResetCamera();
        _cameraAt = sample.EndedAt;
        bool? present = vision.PresentTicks == vision.NotDetectedTicks
            ? null : vision.PresentTicks > vision.NotDetectedTicks;
        if (present != _candidate)
            _evidence = TimeSpan.Zero;
        _candidate = present;
        if (_evidence >= FaceConfirmation)
            return;
        _evidence += present is null ? sample.EndedAt - sample.StartedAt
            : TimeSpan.FromTicks(Math.Max(vision.PresentTicks, vision.NotDetectedTicks));
        if (_evidence < FaceConfirmation)
            return;

        if (_present != present)
            _returned = present == true && _present == false;
        _present = present;
    }

    internal string? CurrentApplication(Guid session)
    {
        lock (_gate)
        {
            if (_session != session || clock.GetUtcNow() - _inputAt > Freshness || _foreground is null)
                return null;
            var name = _website ?? _foreground;
            if (!_siteKnown && _website is null && ActivityRules.IsBrowser(_foreground))
                name += " · Сайт не определён";
            var category = ActivityRules.Resolve(_rules, _foreground, _website);
            return $"{name} · {category?.ToString() ?? "Без правила"}";
        }
    }

    internal string? MatchSite(string? process, string? host)
    {
        lock (_gate)
            return ActivityRules.MatchSite(_rules, process, host);
    }

    internal void SetRules(Guid session, IReadOnlyDictionary<string, ProcessCategory> rules)
    {
        lock (_gate)
        {
            if (session == _session)
                _rules = rules;
        }
    }

    internal string Read(Guid session, string estimate, bool useCamera)
    {
        lock (_gate)
        {
            var now = clock.GetUtcNow();
            if (session != _session || now - _inputAt > Freshness || estimate == "Break")
                return "";
            if (useCamera && _sinceInput >= RecentInput && now - _cameraAt <= Freshness)
            {
                if (_present == false)
                    return "Absent";
                if (_present == true && (_returned || estimate == "Absent"))
                    return "Present";
            }
            var category = ActivityRules.Resolve(_rules, _foreground, _website);
            if (useCamera && _sinceInput >= RecentInput && category == ProcessCategory.Allowed &&
                _reading.TotalSeconds >= FocusClassifier.ReadingMinimumSeconds)
                return "Reading";
            if (_website is not null && category == ProcessCategory.Distracting)
                return "Distracting";
            if (_sinceInput >= TelemetryService.IdleThreshold)
                return "Idle";
            if (_foreground is not null && _rules is { Count: > 0 })
                return category?.ToString() ?? "Active";
            return estimate is "" or "Idle" or "Absent" or "Reading" ? "Active" : "";
        }
    }

    internal void Clear(Guid session, bool camera)
    {
        lock (_gate)
        {
            if (_session != session)
                return;
            if (camera)
                ResetCamera();
            else
            {
                _inputAt = default;
                _foreground = _website = null;
                _reading = TimeSpan.Zero;
                _rules = null;
            }
        }
    }

    private void ResetCamera()
    {
        _cameraAt = default;
        _reading = TimeSpan.Zero;
        _candidate = _present = null;
        _evidence = TimeSpan.Zero;
        _returned = false;
    }
}
