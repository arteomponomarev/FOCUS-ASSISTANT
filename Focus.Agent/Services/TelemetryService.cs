using Focus.Agent.Collectors;
using Focus.Agent.Models;
using Focus.Agent.Sync;
using Focus.Domain.Entities;

namespace Focus.Agent.Services;

internal sealed class TelemetryService(
    ActiveWindowCollector windows,
    IdleTimeCollector idle,
    InputActivityCollector input,
    WindowSwitchTracker switches,
    TimeProvider clock, LiveActivity? live = null, BrowserActivity? browser = null,
    Func<bool?>? screenGaze = null) : ISignalSource
{
    internal static readonly TimeSpan IdleThreshold = TimeSpan.FromSeconds(5);
    private DateTimeOffset? _previousAt;
    private ActiveWindowInfo? _previousWindow;
    private bool _wasIdle;
    private string? _previousSite;
    private bool? _previousGaze;

    public void Start()
    {
        if (_previousAt is not null)
            return;

        switches.Reset();
        _previousWindow = windows.Collect();
        switches.Observe(_previousWindow);
        browser?.Start();
        (_previousSite, _previousGaze, _) = Context(Normalize(_previousWindow));
        _wasIdle = idle.Collect() >= IdleThreshold;
        input.Start();
        input.SnapshotAndReset();
        _previousAt = clock.GetUtcNow();
    }

    public SignalSample? Sample()
    {
        if (_previousAt is not { } start)
            return null;

        var window = windows.Collect();
        switches.Observe(window);
        var timeSinceInput = idle.Collect();
        var counts = input.SnapshotAndReset();
        var switchCount = switches.SnapshotAndReset();
        var end = clock.GetUtcNow();
        // Attribute elapsed time to the previous window, but present the new one immediately.
        var foreground = Normalize(window);
        var (site, gaze, known) = Context(foreground);
        var sample = new SignalSample(start, end, Normalize(_previousWindow),
            counts.KeyboardEvents, counts.MouseEvents, switchCount,
            _wasIdle ? (end - start).TotalSeconds : 0, TimeSinceInput: timeSinceInput,
            ForegroundProcess: foreground, Website: _previousSite, ForegroundWebsite: site,
            ScreenGaze: _previousGaze, SiteKnown: known);
        _previousSite = site;
        _previousGaze = gaze;
        _previousAt = end;
        _previousWindow = window;
        _wasIdle = timeSinceInput >= IdleThreshold;
        return sample;
    }

    private (string? Site, bool? Gaze, bool Known) Context(string? process)
    {
        var host = browser?.Read(process);
        var site = live?.MatchSite(process, host);
        var canRead = process != null && (!ActivityRules.IsBrowser(process) || host != null);
        return (site, canRead ? screenGaze?.Invoke() : null, host is not null);
    }

    private static string? Normalize(ActiveWindowInfo? window) =>
        ProcessIdentity.TryNormalize(window?.ProcessName, out var name) ? name : null;

    public void Stop()
    {
        browser?.Stop();
        _previousAt = null;
        _previousWindow = null;
        input.Stop();
        input.SnapshotAndReset();
        switches.Reset();
    }
}
