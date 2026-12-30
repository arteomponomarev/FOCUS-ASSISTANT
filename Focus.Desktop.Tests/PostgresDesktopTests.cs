using System.IO.Pipes;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Focus.Agent.Sync;
using Focus.Api.IntegrationTests;
using Focus.Avatar.Protocol;
using Focus.Desktop.Services;
using Focus.Domain.Entities;
using Focus.Domain.Enums;

namespace Focus.Desktop.Tests;

public sealed class PostgresDesktopTests
{
    [PostgresFact]
    public async Task DesktopAgentAndAvatarUseOneOwnedSessionThroughTheRealApi()
    {
        await using var host = new PostgresApi();
        await host.MigrateAsync();
        using var browser = host.CreateClient();
        var email = "desktop-integration@example.invalid";
        var password = Guid.NewGuid().ToString("N");
        using var registration = await browser.PostAsJsonAsync("/api/v1/auth/register", new { email, password, displayName = "Desktop fixture" });
        Assert.Equal(HttpStatusCode.Created, registration.StatusCode);
        using var desktop = new DesktopApi(host.CreateClient(), host.Clock);
        using var web = new DesktopApi(host.CreateClient(), host.Clock);
        Assert.Equal((await desktop.SignInAsync(email, password, default)).Id, (await web.SignInAsync(email, password, default)).Id);
        var profile = await web.Agent.WriteAsync<Services.WorkProfile>(HttpMethod.Post, "api/v1/settings/work-profiles", new
        {
            name = "Desktop fixture",
            focusMinutes = 25,
            breakMinutes = 5,
            rules = new[] { new { processName = "Discord", category = "Distracting" }, new { processName = "code", category = "Allowed" } }
        }, default);
        await desktop.SaveApplicationRuleAsync(profile.Id, new ProfileRule("winword", ProcessCategory.Allowed), default);
        var session = await desktop.CreateAsync(120, profile.Id, ["First goal"], default, "Research");
        Assert.Equal("Research", (await web.ReadAsync(session.Id, default)).Title);
        var goal = await desktop.AddGoalAsync(session.Id, "Read history", default);
        Assert.Equal(SessionStatus.Planned, session.Status);
        Assert.Null((await desktop.Agent.CheckAsync(session.Id, default)).Session);
        Assert.True((await desktop.UpdatePrivacyAsync(false, true, default)).TelemetryEnabled);
        var active = await desktop.TransitionAsync(session.Id, "start", default);
        Assert.Equal(SessionStatus.Active, active.Status);
        var rules = await web.Agent.ReadRulesAsync(session.Id, default);
        Assert.Equal(ProcessCategory.Allowed, rules["winword"]);
        Assert.Equal(ProcessCategory.Distracting, rules["discord"]);
        var begin = host.Clock.GetUtcNow().AddSeconds(1);
        host.Clock.Advance(TimeSpan.FromSeconds(19));

        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var estimate = await CollectThroughAgentAsync(host, desktop, session.Id, begin, stop.Token);
        Assert.Equal(FocusStateType.Neutral, estimate.EstimatedState);
        var windows = await desktop.Agent.GetAsync<Page<Activity>>($"api/v1/sessions/{session.Id:D}/activity", stop.Token);
        var input = Assert.Single(windows.Items);
        Assert.Equal(7, input.KeyboardEventCount);
        Assert.Equal(new UploadReceipt(0, 1), await desktop.Agent.UploadAsync(session.Id, [input], stop.Token));

        await desktop.UpdateAvatarAsync(AvatarSettings.Default with { AvatarId = "frog" }, stop.Token);
        Assert.Equal("frog", (await web.ReadAvatarAsync(stop.Token)).AvatarId);
        var opened = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var theme = await desktop.UpdateAppearanceAsync(new(ThemeMode.Dark, null, 0), stop.Token);
        Assert.Equal(theme, await web.ReadAppearanceAsync(stop.Token));
        var review = new TaskCompletionSource<Guid>(TaskCreationOptions.RunContinuationsAsynchronously);
        var bridge = new AvatarBridge(session.Id, desktop.Agent, () => opened.TrySetResult(), () => theme, () => 1,
            id => review.TrySetResult(id))
            .RunAsync(stop.Token);
        try
        {
            var snapshot = await SendAvatarCommandAsync(session.Id, AvatarProtocol.Snapshot, stop.Token);
            Assert.Equal("Active", snapshot.status);
            Assert.Equal("frog", snapshot.character);
            await web.UpdateAvatarAsync(AvatarSettings.Default with { AvatarId = "fox" }, stop.Token);
            var changed = await SendAvatarCommandAsync(session.Id, AvatarProtocol.Snapshot, stop.Token);
            Assert.Equal("fox", changed.character);
            Assert.Equal(snapshot.activeSeconds, changed.activeSeconds);
            Assert.Equal("Neutral", snapshot.estimate);
            Assert.Equal(theme.Palette().Background, snapshot.themeBackground);
            Assert.Equal(1, snapshot.showRequest);
            Assert.True(snapshot.hasTiming);
            var now = host.Clock.GetUtcNow();
            desktop.Agent.Live.Observe(session.Id, new SignalSample(now.AddMilliseconds(-250), now, null, 0, 0, 0, .25,
                TimeSinceInput: TimeSpan.FromSeconds(6)));
            var idle = await SendAvatarCommandAsync(session.Id, AvatarProtocol.LiveSnapshot, stop.Token);
            Assert.Equal("Idle", idle.live);
            Assert.Equal(AvatarMood.Idle, AvatarPresentation.Mood(idle, false));
            desktop.Agent.Live.Observe(session.Id, new SignalSample(now, now.AddMilliseconds(250), null, 1, 0, 0, .25,
                TimeSinceInput: TimeSpan.Zero));
            var awake = await SendAvatarCommandAsync(session.Id, AvatarProtocol.LiveSnapshot, stop.Token);
            Assert.Equal(AvatarMood.Neutral, AvatarPresentation.Mood(awake, false));
            Assert.Equal(snapshot.estimate, awake.estimate);
            desktop.Agent.Live.SetRules(session.Id, await desktop.Agent.ReadRulesAsync(session.Id, stop.Token));
            desktop.Agent.Live.Observe(session.Id, new SignalSample(now, now.AddMilliseconds(250), "editor", 0, 0, 1, 0,
                ForegroundProcess: "discord"));
            var discord = await SendAvatarCommandAsync(session.Id, AvatarProtocol.LiveSnapshot, stop.Token);
            Assert.Equal("Distracting", discord.live);
            Assert.Equal(AvatarMood.Distracted, AvatarPresentation.Mood(discord, false));
            desktop.Agent.Live.Observe(session.Id, new SignalSample(now, now.AddMilliseconds(250), "discord", 0, 0, 1, 0,
                ForegroundProcess: "code"));
            var code = await SendAvatarCommandAsync(session.Id, AvatarProtocol.LiveSnapshot, stop.Token);
            Assert.Equal("Allowed", code.live);
            Assert.Equal(AvatarMood.Focused, AvatarPresentation.Mood(code, false));
            Assert.Equal(snapshot.estimate, code.estimate);
            desktop.Agent.Live.Clear(session.Id, camera: false);
            var finish = await SendAvatarCommandAsync(session.Id, AvatarProtocol.FinishSession, stop.Token);
            Assert.Equal("accepted", finish.result);
            Assert.Equal(session.Id, await review.Task.WaitAsync(stop.Token));
            Assert.Equal(SessionStatus.Active, (await web.ReadAsync(session.Id, stop.Token)).Status);
            var command = await SendAvatarCommandAsync(session.Id, AvatarProtocol.OpenDesktop, stop.Token);
            Assert.Equal("accepted", command.result);
            await opened.Task.WaitAsync(stop.Token);
        }
        finally
        {
            await stop.CancelAsync();
            try { await bridge; }
            catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
        }

        if (Environment.GetEnvironmentVariable("FOCUS_DESKTOP_PLAYER_FOLDER") is { Length: > 0 } player)
            await VerifyPlayerAsync(desktop, session.Id, player);

        await web.TransitionAsync(session.Id, "pause", default);
        Assert.Equal(SessionStatus.Paused, (await desktop.ReadAsync(session.Id, default)).Status);
        host.Clock.Advance(TimeSpan.FromSeconds(1));
        await desktop.TransitionAsync(session.Id, "resume", default);
        await desktop.UpdatePrivacyAsync(camera: true, enabled: false, default);
        Assert.False((await desktop.Agent.CheckAsync(session.Id, default)).Privacy.CameraEnabled);
        await desktop.CompleteAsync(session.Id, new Completion(4, 3, "Synthetic fixture",
            [new GoalOutcome(goal.Id, GoalStatus.Completed)]), default);

        var observed = await web.ReadAsync(session.Id, default);
        Assert.Equal(SessionStatus.Completed, observed.Status);
        Assert.Contains(observed.Goals, item => item.Id == goal.Id && item.Status == GoalStatus.Completed);
        await desktop.Agent.SignOutAsync(default);
    }

    [PostgresFact]
    public async Task SessionTrackingOptOutSurvivesSwitchingAndDoesNotGrantCameraAccess()
    {
        await using var host = new PostgresApi();
        await host.MigrateAsync();
        using var browser = host.CreateClient();
        var email = "tracking@example.invalid";
        var password = Guid.NewGuid().ToString("N");
        using var registration = await browser.PostAsJsonAsync("/api/v1/auth/register", new { email, password, displayName = "Tracking" });
        Assert.Equal(HttpStatusCode.Created, registration.StatusCode);
        var directory = Directory.CreateTempSubdirectory("focus-tracking-");
        var workspace = new DesktopWorkspace(directory.FullName, _ => new DesktopApi(host.CreateClient(), host.Clock))
        {
            Settings = new DesktopSettings(ShowAvatar: false)
        };
        try
        {
            await workspace.OpenAsync(email, password, default);
            Assert.False(workspace.ActivityApproved);
            Assert.False(workspace.CameraApproved);
            await workspace.ApplyConsentAsync(false, true, default);
            await workspace.CreateAsync(1500, null, [], default, activity: false, camera: false);
            var first = workspace.Session!.Id;
            Assert.False(workspace.ActivityForSession);
            Assert.False(workspace.Components.Agent.IsRunning);
            await workspace.CreateAsync(1500, null, [], default, activity: true, camera: false);
            Assert.True(workspace.ActivityForSession);
            Assert.False(workspace.CameraForSession);
            await workspace.SelectAsync(first, default);
            Assert.False(workspace.ActivityForSession);
            Assert.False(workspace.Components.Agent.IsRunning);
            Assert.False(workspace.Components.Vision.IsRunning);
            await workspace.ApplyConsentAsync(false, false, default);
            Assert.False(workspace.ActivityApproved);
            Assert.False(workspace.Privacy.TelemetryEnabled);
        }
        finally
        {
            await workspace.CloseAsync(revoke: true);
            directory.Delete(recursive: true);
        }
    }

    [PostgresFact]
    public async Task ReviewPausesOnlyItsOwnSessionAndCancellationResumesOnlyPreviouslyActiveWork()
    {
        await using var host = new PostgresApi();
        await host.MigrateAsync();
        using var browser = host.CreateClient();
        var email = "review@example.invalid";
        var password = Guid.NewGuid().ToString("N");
        using var registration = await browser.PostAsJsonAsync("/api/v1/auth/register", new { email, password, displayName = "Review" });
        Assert.Equal(HttpStatusCode.Created, registration.StatusCode);
        var directory = Directory.CreateTempSubdirectory("focus-review-");
        var workspace = new DesktopWorkspace(directory.FullName, _ => new DesktopApi(host.CreateClient(), host.Clock))
        {
            Settings = new DesktopSettings(ShowAvatar: false)
        };
        try
        {
            await workspace.OpenAsync(email, password, default);
            await workspace.CreateAsync(1500, null, ["Read"], default, "Study");
            var id = workspace.Session!.Id;
            await workspace.TransitionAsync("start", default);
            host.Clock.Advance(TimeSpan.FromMinutes(2));
            await workspace.BeginReviewAsync(Guid.NewGuid(), default);
            Assert.Equal(SessionStatus.Active, workspace.Session.Status);
            await workspace.BeginReviewAsync(id, default);
            await workspace.BeginReviewAsync(id, default);
            Assert.True(workspace.Reviewing(id));
            Assert.False(workspace.Components.Agent.IsRunning);
            Assert.False(workspace.Components.Vision.IsRunning);
            host.Clock.Advance(TimeSpan.FromMinutes(3));
            await workspace.EndReviewAsync(id, true, default);
            Assert.Equal(SessionStatus.Active, workspace.Session.Status);
            Assert.Equal(120, workspace.Session.ActiveSeconds);
            await workspace.TransitionAsync("pause", default);
            await workspace.BeginReviewAsync(id, default);
            await workspace.EndReviewAsync(id, false, default);
            Assert.Equal(SessionStatus.Paused, workspace.Session.Status);
            await workspace.BeginReviewAsync(id, default);
            await workspace.CompleteAsync(new Completion(3, 4, null, []), default);
            Assert.False(workspace.Reviewing(id));
            Assert.Equal(SessionStatus.Completed, workspace.Session.Status);
            var feedback = await workspace.Api.FeedbackAsync(id, default);
            Assert.NotEmpty(feedback.Recommendation);
            Assert.Null(feedback.Metrics.Single(m => m.Name == "Distracting apps").Current);
        }
        finally
        {
            await workspace.CloseAsync(revoke: true);
            directory.Delete(recursive: true);
        }
    }

    private static async Task<AvatarMessage> SendAvatarCommandAsync(Guid session, string command, CancellationToken ct)
    {
        using var avatar = new NamedPipeClientStream(".", AvatarProtocol.PipeName(session), PipeDirection.InOut, PipeOptions.Asynchronous);
        await avatar.ConnectAsync(ct);
        await AvatarProtocol.WriteAsync(avatar, Encoding.ASCII.GetBytes(command), ct);
        var reply = JsonSerializer.Deserialize<AvatarMessage>(await AvatarProtocol.ReadAsync(avatar, ct),
            new JsonSerializerOptions { IncludeFields = true })!;
        await avatar.WriteAsync(new byte[] { 1 }, ct);
        return reply;
    }

    private static async Task<Estimate> CollectThroughAgentAsync(PostgresApi host, DesktopApi desktop,
        Guid session, DateTimeOffset begin, CancellationToken ct)
    {
        var directory = Directory.CreateTempSubdirectory("focus-desktop-agent-");
        try
        {
            using var queue = ActivityQueue.ForWindowsAccount(new Uri("http://127.0.0.1:5188"), Guid.NewGuid(), directory.FullName);
            using var stop = CancellationTokenSource.CreateLinkedTokenSource(ct);
            var source = new SampleSource(new SignalSample(begin, begin.AddSeconds(15), "editor", 7, 2, 1, 0));
            var agent = new SessionAgent(session, desktop.Agent, source, queue, host.Clock, _ => { }).RunAsync(stop.Token);
            try
            {
                while (true)
                {
                    if (agent.IsCompleted)
                    {
                        await agent;
                        throw new InvalidOperationException("The Agent stopped before delivering the fixture window.");
                    }
                    var state = await desktop.CurrentAsync(session, ct);
                    if (state.LatestEstimate is { } estimate)
                        return estimate;
                    await Task.Delay(150, ct);
                    host.Clock.Advance(TimeSpan.FromMilliseconds(150));
                }
            }
            finally
            {
                await stop.CancelAsync();
                await agent;
            }
        }
        finally { directory.Delete(recursive: true); }
    }

    private static async Task VerifyPlayerAsync(DesktopApi desktop, Guid session, string player)
    {
        var account = await desktop.Agent.GetAsync<DesktopAccount>("api/v1/auth/me", default);
        var components = new SessionComponents();
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(22));
        try
        {
            await components.ApplyAsync(new DesktopSettings(AvatarFolder: player),
                desktop, account.Id, session, new ComponentPlan(false, false, true), () => AppearanceSettings.Default);
            while (components.Avatar.Status != "Connected to session")
            {
                if (limit.IsCancellationRequested)
                    throw new TimeoutException(components.Avatar.Status);
                await Task.Delay(150);
            }
        }
        finally { await components.StopAsync(); }
    }

    private sealed class SampleSource(SignalSample sample) : ISignalSource
    {
        private SignalSample? _pending = sample;

        public void Start() { }
        public SignalSample? Sample() => Interlocked.Exchange(ref _pending, null);
        public void Stop() { }
    }
}
