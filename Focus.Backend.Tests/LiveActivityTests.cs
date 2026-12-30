using Focus.Agent.Sync;
using Focus.Avatar.Protocol;
using Focus.Domain.Enums;

namespace Focus.Backend.Tests;

public sealed class LiveActivityTests
{
    private readonly Guid _session = Guid.NewGuid();
    private readonly Clock _clock = new();
    private readonly LiveActivity _live;

    public LiveActivityTests() => _live = new LiveActivity(_clock);

    [Theory]
    [InlineData("site:youtube.com/watch")]
    [InlineData("site:youtube.com?token=example")]
    [InlineData("site:youtube.com:443")]
    [InlineData("site:127.0.0.1")]
    [InlineData("site:-foo.com")]
    [InlineData("site:foo-.com")]
    [InlineData("site:foo..com")]
    [InlineData("site:")]
    public void SiteRulesRejectAddressesAndMalformedDomains(string value) =>
        Assert.False(Focus.Domain.Entities.ActivityRules.TryRule(value, out _));

    [Fact]
    public void SiteRulesTakePriorityAndUnlistedDomainsStayLocal()
    {
        Input(0, foreground: "chrome");
        _live.SetRules(_session, new Dictionary<string, ProcessCategory>
        {
            ["chrome"] = ProcessCategory.Allowed,
            ["site:youtube.com"] = ProcessCategory.Distracting,
            ["site:studio.youtube.com"] = ProcessCategory.Neutral
        });
        Assert.Equal("youtube.com", _live.MatchSite("chrome", "m.youtube.com"));
        Assert.Equal("studio.youtube.com", _live.MatchSite("msedge", "studio.youtube.com"));
        Assert.Null(_live.MatchSite("chrome", "notyoutube.com"));
        Assert.Null(_live.MatchSite("chrome", "private.example"));
        Assert.Null(_live.MatchSite("winword", "youtube.com"));
        var start = _clock.GetUtcNow();
        _clock.Advance(250);
        _live.Observe(_session, new SignalSample(start, _clock.GetUtcNow(), "chrome", 0, 0, 0, 0,
            ForegroundProcess: "chrome", ForegroundWebsite: "youtube.com"));
        Assert.Equal("Distracting", _live.Read(_session, "Focused", false));
    }

    [Fact]
    public void ReadingIsLiveOnlyWhileGazeAndConsentAreCurrent()
    {
        Input(6, foreground: "winword");
        _live.SetRules(_session, new Dictionary<string, ProcessCategory> { ["winword"] = ProcessCategory.Allowed });
        for (var i = 0; i < 40; i++)
        {
            var start = _clock.GetUtcNow();
            _clock.Advance(250);
            _live.Observe(_session, new SignalSample(start, _clock.GetUtcNow(), "winword", 0, 0, 0, .25,
                TimeSinceInput: TimeSpan.FromSeconds(10), ForegroundProcess: "winword", ScreenGaze: true));
        }
        Assert.Equal("Reading", _live.Read(_session, "Idle", true));
        Assert.Equal("Idle", _live.Read(_session, "Reading", false));
        Input(0, keys: 1, foreground: "winword");
        Assert.Equal("Allowed", _live.Read(_session, "Reading", true));
    }

    [Fact]
    public void ForegroundChangesOverrideStaleEstimatesWithoutChangingTheIntervalProcess()
    {
        Input(0, foreground: "discord");
        _live.SetRules(_session, new Dictionary<string, ProcessCategory>
        {
            ["discord"] = ProcessCategory.Distracting,
            ["code"] = ProcessCategory.Allowed,
            ["notes"] = ProcessCategory.Neutral
        });
        Assert.Equal("Distracting", _live.Read(_session, "Focused", false));
        Input(0, foreground: "code");
        Assert.Equal("Allowed", _live.Read(_session, "Distracted", false));
        Input(0, foreground: "notes");
        Assert.Equal("Neutral", _live.Read(_session, "Focused", false));
        Input(0, foreground: "unknown");
        Assert.Equal("Active", _live.Read(_session, "Distracted", false));
        Input(6, foreground: "discord");
        Assert.Equal("Idle", _live.Read(_session, "Focused", false));
        Input(0, foreground: "discord");
        Assert.Equal("", _live.Read(_session, "Break", false));
        _clock.Advance(2001);
        Assert.Equal("", _live.Read(_session, "Focused", false));
        _live.Clear(_session, camera: false);
        Input(0, foreground: "discord");
        Assert.Equal("", _live.Read(_session, "Focused", false));
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(0, 1)]
    [InlineData(0, 0)]
    public void FirstInputOrMouseMovementWakesAvatarWithoutWaitingForAnUpload(int keys, int clicks)
    {
        Input(8);
        Assert.Equal("Idle", _live.Read(_session, "Focused", false));
        Input(0, keys, clicks);
        Assert.Equal("Active", _live.Read(_session, "Idle", false));
        Assert.Equal("Active", _live.Read(_session, "Absent", true));
        Assert.Equal("", _live.Read(_session, "Focused", true));
        Assert.Equal("", _live.Read(_session, "Break", true));
        Assert.Equal("", _live.Read(Guid.NewGuid(), "Idle", true));
    }

    [Fact]
    public void FaceMustBeStableAndCannotOverrideRecentInputOrSurviveCameraShutdown()
    {
        Input(6);
        Camera(false);
        Assert.Equal("Idle", _live.Read(_session, "Idle", true));
        Camera(false);
        Assert.Equal("Absent", _live.Read(_session, "Idle", true));
        Camera(true);
        Assert.Equal("Absent", _live.Read(_session, "Idle", true));
        Camera(true);
        Assert.Equal("Present", _live.Read(_session, "Idle", true));
        Assert.Equal("Idle", _live.Read(_session, "Idle", false));
        Camera(false);
        Camera(false);
        Input(0, 1, 0);
        Assert.Equal("Active", _live.Read(_session, "Absent", true));
        Input(6);
        _live.Clear(_session, camera: true);
        Assert.Equal("Idle", _live.Read(_session, "Idle", true));
        _live.Clear(_session, camera: false);
        Assert.Equal("", _live.Read(_session, "Idle", true));
    }

    [Fact]
    public void UnknownFramesDoNotProveAbsenceAndOldSamplesExpire()
    {
        Input(6);
        Camera(false);
        Camera(false);
        Camera(null);
        Assert.Equal("Absent", _live.Read(_session, "Idle", true));
        Camera(null);
        Assert.Equal("Idle", _live.Read(_session, "Idle", true));
        _clock.Advance(3000);
        Assert.Equal("", _live.Read(_session, "Idle", true));
    }

    [Fact]
    public void LiveCueHasPriorityForPresentationOnlyWhileActiveAndConsented()
    {
        var snapshot = AvatarMessage.Reply(_session, "ok");
        snapshot.status = "Active";
        snapshot.telemetryAllowed = true;
        snapshot.estimate = "Idle";
        snapshot.ruleVersion = "rules-1.0.0";
        snapshot.live = "Active";
        Assert.True(snapshot.IsValid(_session));
        Assert.Equal(AvatarMood.Neutral, AvatarPresentation.Mood(snapshot, false, 40));
        Assert.Equal("Idle", snapshot.estimate);
        snapshot.live = "Present";
        Assert.False(snapshot.IsValid(_session));
        snapshot.cameraState = "Processing";
        Assert.True(snapshot.IsValid(_session));
        snapshot.telemetryAllowed = false;
        snapshot.estimate = "";
        Assert.False(snapshot.IsValid(_session));
        snapshot.telemetryAllowed = true;
        snapshot.status = "Paused";
        Assert.False(snapshot.IsValid(_session));
        Assert.Equal(AvatarMood.Break, AvatarPresentation.Mood(snapshot, false));
    }

    [Fact]
    public async Task LocalSnapshotsKeepTimerRunningDuringSlowRefreshAndInvalidateAfterCommands()
    {
        var calls = 0;
        var slow = new TaskCompletionSource<AvatarMessage>();
        var initial = AvatarMessage.Reply(_session, "ok");
        initial.status = "Active";
        initial.hasTiming = true;
        initial.activeSeconds = 12;
        var paused = AvatarMessage.Reply(_session, "ok");
        paused.status = "Paused";
        using var cache = new AvatarSnapshots(_ => ++calls switch
        {
            1 => Task.FromResult(initial),
            2 => slow.Task,
            _ => Task.FromResult(paused)
        }, _clock, default);
        await cache.ReadAsync(default);
        for (var i = 1; i <= 6; i++)
        {
            _clock.Advance(400);
            Assert.Equal(12 + i * .4, (await cache.ReadAsync(default)).activeSeconds, 3);
        }
        Assert.Equal(2, calls);
        cache.Invalidate();
        slow.SetResult(initial);
        Assert.Equal("Paused", (await cache.ReadAsync(default)).status);
        Assert.Equal(3, calls);
    }

    private void Input(int seconds, int keys = 0, int clicks = 0, string? foreground = null)
    {
        var start = _clock.GetUtcNow();
        _clock.Advance(250);
        _live.Observe(_session, new SignalSample(start, _clock.GetUtcNow(), "previous", keys, clicks, 0, .25,
            TimeSinceInput: TimeSpan.FromSeconds(seconds), ForegroundProcess: foreground));
    }

    private void Camera(bool? present)
    {
        var start = _clock.GetUtcNow();
        _clock.Advance(250);
        var ticks = TimeSpan.FromMilliseconds(250).Ticks;
        _live.Observe(_session, new SignalSample(start, _clock.GetUtcNow(), null, 0, 0, 0, 0,
            new VisionSlice(present == true ? ticks : 0, present == false ? ticks : 0, 0, 0, 1)));
    }

    private sealed class Clock : TimeProvider
    {
        private long _ticks;
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
        public override long GetTimestamp() => _ticks;
        public override DateTimeOffset GetUtcNow() => DateTimeOffset.UnixEpoch.AddTicks(_ticks);
        internal void Advance(int milliseconds) => _ticks += TimeSpan.FromMilliseconds(milliseconds).Ticks;
    }
}
