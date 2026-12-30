using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using Focus.Agent.Sync;
using Focus.Desktop.Services;
using Focus.Domain.Entities;
using Focus.Domain.Enums;

namespace Focus.Desktop.ViewModels;

internal sealed record SessionChoice(Guid Id, string Label, SessionStatus Status);
internal sealed record ProfileChoice(Guid? Id, string Name);

internal sealed class DesktopViewModel(DesktopWorkspace workspace, SettingsFile file) : INotifyPropertyChanged
{
    private readonly CancellationTokenSource _lifetime = new();
    private Task? _current;
    private Task _refresh = Task.CompletedTask;
    private bool _shutdown;
    private bool _creationUnconfirmed;
    private int _page = 1;
    private long _total;
    private string _connection = "Ready to connect";
    private DesktopSettings _configured = new();

    public event PropertyChangedEventHandler? PropertyChanged;
    public DesktopSettings Settings => workspace.Settings;
    public bool Busy { get; private set; }
    public bool SignedIn => workspace.Account is not null;
    public bool CanUse => SignedIn && !Busy;
    public bool IsSignedOut => !SignedIn;
    public bool CanSignIn => IsSignedOut && !Busy;
    public bool CanOpenSettings => !Busy;
    public bool CanEditAppearance => CanUse && workspace.AppearanceAvailable;
    public AppearanceSettings Appearance => workspace.Appearance;
    public bool CanCreate => CanUse && !_creationUnconfirmed;
    public string AccountName => workspace.Account?.DisplayName ?? "";
    public string AccountEmail => workspace.Account?.Email ?? "";
    public string Mode => Settings.ApiOrigin == DesktopSettings.Cloud ? "Render" :
        Uri.TryCreate(Settings.ApiOrigin, UriKind.Absolute, out var uri) && uri.IsLoopback ? "Local server" : "Custom server";
    public string ConnectionStatus => _connection;
    public string Message { get; private set; } = "";

    public SessionChoice[] Available { get; private set; } = [];
    public SessionChoice[] Recent => Available.Take(3).ToArray();
    public ProfileChoice[] Profiles { get; private set; } = [new(null, "No profile")];
    public Guid? Picked { get; set; }
    public Guid? PickedProfile { get; set; }
    public string NewTitle { get; set; } = "";
    public string Duration { get; set; } = "25";
    public string NewGoals { get; set; } = "";
    public string GoalText { get; set; } = "";
    public string PageLabel => _total == 0 ? "0 sessions" : $"Page {_page} · {_total} total";
    public bool CanBack => CanUse && _page > 1;
    public bool CanNext => CanUse && _page * 25L < _total;
    public FocusSessionInfo? Session => workspace.Session;
    public string SessionTitle => Session?.DisplayTitle ?? "Ready to focus?";
    public string ProfileName => Profiles.FirstOrDefault(p => p.Id == Session?.WorkProfileId)?.Name ?? "Work profile";
    public bool HasSession => Session is not null;
    public bool NoSession => !HasSession || IsCompleted;
    public bool IsActive => Session?.Status == SessionStatus.Active;
    public bool IsPaused => Session?.Status == SessionStatus.Paused;
    public bool IsPlanned => Session?.Status == SessionStatus.Planned;
    public bool IsCompleted => Session?.Status == SessionStatus.Completed;
    public bool CanReview => Session?.Status is SessionStatus.Active or SessionStatus.Paused;
    public string ResultSummary => Session is { Status: SessionStatus.Completed } s
        ? $"Goals · {s.Goals.Count(g => g.Status == GoalStatus.Completed)} of {s.Goals.Length}   ·   Productivity {s.SelfReportedProductivity?.ToString() ?? "—"} / 5" : "";
    public string Feedback { get; private set; } = "";
    public string SessionLabel => Session is null ? "Select or create a session" : Name(Session.Status);
    private FocusSessionInfo? _timedSession;
    private long _timeReceived;
    private string? _lastTime;
    public string SessionTime
    {
        get
        {
            if (Session is not { } current)
                return "—";
            if (!ReferenceEquals(current, _timedSession))
            {
                _timedSession = current;
                _timeReceived = Stopwatch.GetTimestamp();
            }
            var tick = IsActive ? Math.Min(5, Stopwatch.GetElapsedTime(_timeReceived).TotalSeconds) : 0;
            return $"{FormatDuration(current.ActiveSeconds + tick)} / {FormatDuration(current.PlannedDurationSeconds)}";
        }
    }
    public Goal[] Goals => Session?.Goals ?? [];
    public bool CanStart => CanUse && Session?.Status == SessionStatus.Planned;
    public bool CanPause => CanUse && Session?.Status == SessionStatus.Active;
    public bool CanResume => CanUse && Session?.Status == SessionStatus.Paused;
    public bool CanComplete => CanUse && CanReview;
    public bool CanShowAvatar => CanUse && Visibility != AvatarVisibility.Hidden &&
        Session?.Status is SessionStatus.Planned or SessionStatus.Active or SessionStatus.Paused;
    public string FocusLabel
    {
        get
        {
            if (Session is not { Status: SessionStatus.Active } session)
                return "Waiting for data";
            var estimate = workspace.Focus is { SessionStatus: SessionStatus.Active, LatestEstimate: { } latest }
                && DateTimeOffset.UtcNow - latest.EndedAt <= TimeSpan.FromSeconds(45)
                ? latest.EstimatedState.ToString() : "";
            if (estimate == "Reading" && (!workspace.GazeEnabled || !workspace.ActivityForSession))
                estimate = "";
            var live = workspace.ActivityForSession && workspace.Privacy.Consent(false) is not null
                ? workspace.Api.Agent.Live.Read(session.Id, estimate, workspace.CameraForSession)
                : "";
            return (live.Length == 0 ? estimate : live) switch
            {
                "Active" => "Activity",
                "Allowed" => "Allowed application",
                "Distracting" => "Distracting application",
                "Neutral" when live.Length != 0 => "Neutral application",
                "Present" => "Face detected",
                "Reading" => "Reading · looking at screen",
                "Focused" => "Focused",
                "Distracted" => "Distracted",
                "Idle" => "Idle",
                "Break" => "Break",
                "Absent" => "No signs of presence",
                "Neutral" => "Neutral",
                _ => "Waiting for data"
            };
        }
    }

    private string? _lastFocusLabel;
    private string? _lastGazeLabel;
    private string? _lastApplication;
    public string? CurrentApplication => IsActive && workspace.ActivityForSession
        ? workspace.Api.Agent.Live.CurrentApplication(Session!.Id) : null;

    internal void RefreshLiveLabel()
    {
        var time = SessionTime;
        if (_lastTime != time)
        {
            _lastTime = time;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SessionTime)));
        }
        var current = FocusLabel;
        if (current != _lastFocusLabel)
        {
            _lastFocusLabel = current;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(FocusLabel)));
        }
        var application = CurrentApplication;
        if (application != _lastApplication)
        {
            _lastApplication = application;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CurrentApplication)));
        }
        var gaze = GazeLabel;
        if (gaze != _lastGazeLabel)
        {
            _lastGazeLabel = gaze;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(GazeLabel)));
        }
    }

    public string AgentStatus => workspace.Components.Agent.Status;
    public string CameraStatus => workspace.Components.Vision.Status;
    public bool CanTestGaze => CanUse && workspace.CanTestGaze;
    public string GazeButton => workspace.GazeEnabled ? "Disable gaze tracking" : "Enable gaze tracking";
    public string GazeLabel => !workspace.GazeEnabled ? "" : workspace.Api.Agent.CameraGaze?.Invoke() switch
    {
        "Calibrating" => "Look at the center of the screen and keep your head still.",
        "Center" => "Gaze · center",
        "Left" => "Gaze · left",
        "Right" => "Gaze · right",
        "Up" => "Gaze · up",
        "Down" => "Gaze · down",
        "Unknown" => "Gaze · unknown",
        _ => "Gaze · waiting for camera"
    };
    public string AvatarStatus => workspace.Components.Avatar.Status;
    public string ActivityConsent => DescribeConsent(workspace.Privacy.TelemetryEnabled, ActivityApproved);
    public string CameraConsent => DescribeConsent(workspace.Privacy.CameraEnabled, CameraApproved);
    public bool MayCapture => workspace.ActivityForSession || workspace.CameraForSession;
    public string BackgroundStatus => MayCapture
        ? "Background collection is allowed during an active session." : "Tracking is off on this PC.";
    public AvatarVisibility Visibility => workspace.AvatarPreferences.Visibility;
    public string? AvatarId => workspace.AvatarPreferences.AvatarId;
    public NotificationIntensity Intensity => workspace.AvatarPreferences.Intensity;
    public bool ActivityEnabled => workspace.ActivityForSession;
    public bool CameraEnabled => workspace.CameraForSession;
    public bool CanChangeTracking => CanUse && Session?.Status is SessionStatus.Planned or SessionStatus.Active or SessionStatus.Paused;
    public bool ActivityApproved => workspace.ActivityApproved;
    public bool CameraApproved => workspace.CameraApproved;
    internal Task SetTrackingAsync(bool activity, bool camera) =>
        ExecuteAsync(_ => workspace.SetSessionTrackingAsync(activity, camera));
    internal void OnReviewFromAvatar(Action<Guid> review) => workspace.Components.Review = review;
    internal void OnOpenFromAvatar(Action open) => workspace.Components.OpenDesktop = open;

    internal Task InitializeAsync() => ExecuteAsync(async ct =>
    {
        _configured = file.Read();
        workspace.Settings = _configured;
        if (_configured.RememberLogin)
        {
            ShowConnecting();
            if (await workspace.OpenAsync(null, null, ct))
                await PopulateAsync(ct);
            else
                _connection = "Ready to connect";
        }
    });

    internal Task SignInAsync(string email, string password, DesktopSettings settings) => ExecuteAsync(async ct =>
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrEmpty(password))
            throw new ArgumentException("Enter your email and password.");
        workspace.Settings = settings;
        ShowConnecting();
        await workspace.OpenAsync(email.Trim(), password, ct);
        SaveSettings(settings);
        await PopulateAsync(ct);
    });

    internal Task SignOutAsync() => ExecuteAsync(async _ =>
    {
        try { await workspace.CloseAsync(revoke: true); }
        finally { ResetPresentation(); }
    });

    internal Task PollAsync()
    {
        if (_shutdown || Busy || !SignedIn || !_refresh.IsCompleted)
            return Task.CompletedTask;
        _refresh = PollCoreAsync();
        return _refresh;
    }

    private async Task PollCoreAsync()
    {
        var account = workspace.Account;
        var previousGoals = Goals;
        var before = PollProperties();
        try { await RunAsync(workspace.RefreshAsync, _lifetime.Token, background: true); }
        finally
        {
            if (account != workspace.Account)
                Notify();
            else
            {
                foreach (var (name, value) in PollProperties())
                    if (!Equals(value, before[name]))
                        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
                if (!previousGoals.SequenceEqual(Goals))
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Goals)));
            }
        }
    }

    private Dictionary<string, object?> PollProperties() => new()
    {
        [nameof(IsActive)] = IsActive, [nameof(IsPaused)] = IsPaused, [nameof(IsPlanned)] = IsPlanned,
        [nameof(IsCompleted)] = IsCompleted, [nameof(HasSession)] = HasSession, [nameof(NoSession)] = NoSession,
        [nameof(SessionTitle)] = SessionTitle, [nameof(ProfileName)] = ProfileName, [nameof(ResultSummary)] = ResultSummary,
        [nameof(CanReview)] = CanReview, [nameof(Feedback)] = Feedback,
        [nameof(SessionLabel)] = SessionLabel, [nameof(SessionTime)] = SessionTime,
        [nameof(CanStart)] = CanStart, [nameof(CanPause)] = CanPause, [nameof(CanResume)] = CanResume,
        [nameof(CanComplete)] = CanComplete, [nameof(CanShowAvatar)] = CanShowAvatar,
        [nameof(AgentStatus)] = AgentStatus, [nameof(CameraStatus)] = CameraStatus, [nameof(AvatarStatus)] = AvatarStatus,
        [nameof(ActivityConsent)] = ActivityConsent, [nameof(CameraConsent)] = CameraConsent,
        [nameof(ActivityEnabled)] = ActivityEnabled, [nameof(CameraEnabled)] = CameraEnabled,
        [nameof(ActivityApproved)] = ActivityApproved, [nameof(CameraApproved)] = CameraApproved,
        [nameof(CanChangeTracking)] = CanChangeTracking,
        [nameof(CanTestGaze)] = CanTestGaze, [nameof(GazeButton)] = GazeButton,
        [nameof(BackgroundStatus)] = BackgroundStatus, [nameof(ConnectionStatus)] = ConnectionStatus, [nameof(Message)] = Message,
        [nameof(CanEditAppearance)] = CanEditAppearance, [nameof(Appearance)] = Appearance
    };

    internal Task RefreshAsync(int page) => ExecuteAsync(async ct =>
    {
        await ListAsync(page, ct);
        await workspace.RefreshAsync(ct);
    });

    internal Task LoadPageAsync(int direction) => RefreshAsync(Math.Max(1, _page + direction));
    internal Task SelectAsync() => ExecuteAsync(async ct =>
    {
        if (Picked is not { } id)
            throw new ArgumentException("Select a session from the list.");
        await workspace.SelectAsync(id, ct);
        Feedback = "";
    });

    internal Task CreateAsync(bool start = false, bool? activity = null, bool? camera = null) => ExecuteAsync(async ct =>
    {
        if (!CanCreateWhileBusy())
            throw new ArgumentException("Refresh the list to check whether the previous session was saved.");
        if (!int.TryParse(Duration, NumberStyles.None, CultureInfo.InvariantCulture, out var minutes) || minutes is < 1 or > 1440)
            throw new ArgumentException("Duration must be between 1 and 1,440 minutes.");
        var goals = NewGoals.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (goals.Length > 100 || goals.Any(goal => goal.Length > 500))
            throw new ArgumentException("Add up to 100 goals, each up to 500 characters.");
        try
        {
            await workspace.CreateAsync(minutes * 60, PickedProfile, goals, ct, NewTitle.Trim(), activity, camera);
        }
        catch (Exception error) when (error is HttpRequestException or OperationCanceledException ||
            error is RemoteFailure { IsTransient: true })
        {
            _creationUnconfirmed = true;
            throw new InvalidOperationException("The server did not confirm creation. Refresh the list before trying again.", error);
        }

        NewGoals = NewTitle = Feedback = "";
        Picked = Session?.Id;
        if (activity.HasValue && camera.HasValue)
        {
            if (activity.Value && !ActivityEnabled)
                await workspace.ApplyConsentAsync(false, true, ct);
            if (camera.Value && !CameraEnabled)
                await workspace.ApplyConsentAsync(true, true, ct);
        }
        if (start)
            await workspace.TransitionAsync("start", ct);
        await ListAsync(1, ct);
        Picked = Session?.Id;
    });

    private bool CanCreateWhileBusy() => SignedIn && !_creationUnconfirmed;

    internal Task AddGoalAsync() => ExecuteAsync(async ct =>
    {
        if (string.IsNullOrWhiteSpace(GoalText) || GoalText.Length > 500)
            throw new ArgumentException("Enter a goal of up to 500 characters.");
        await workspace.AddGoalAsync(GoalText.Trim(), ct);
        GoalText = "";
    });

    internal Task TransitionAsync(string action) => ExecuteAsync(ct => workspace.TransitionAsync(action, ct));

    internal Task BeginReviewAsync(Guid id) => ExecuteAsync(ct => workspace.BeginReviewAsync(id, ct));
    internal bool Reviewing(Guid id) => workspace.Reviewing(id);
    internal Task EndReviewAsync(Guid id, bool resume) => ExecuteAsync(ct => workspace.EndReviewAsync(id, resume, ct));

    internal Task CompleteAsync(Completion completion) => ExecuteAsync(async ct =>
    {
        await workspace.CompleteAsync(completion, ct);
        Feedback = "";
        var report = await workspace.Api.FeedbackAsync(Session!.Id, ct);
        var rating = report.Metrics.FirstOrDefault(m => m.Name == "Productivity" && m.Eligible);
        var comparison = rating is null ? "" : FormattableString.Invariant($"Previous comparable session · {rating.Previous} / 5. ");
        Feedback = comparison + report.Recommendation;
        await ListAsync(_page, ct);
    });

    internal Task ConsentAsync(bool camera, bool enabled) =>
        ExecuteAsync(ct => workspace.ApplyConsentAsync(camera, enabled, ct));

    public bool WebsiteTracking => SignedIn && workspace.Api.Agent.Browser.Enabled;
    internal Task SetWebsiteTrackingAsync(bool enabled) => ExecuteAsync(_ =>
    {
        if (enabled && !workspace.ActivityApproved)
            throw new InvalidOperationException("Allow activity tracking first.");
        if (enabled)
            BrowserHost.Register(SettingsFile.DefaultDirectory);
        workspace.Api.Agent.Browser.Enabled = enabled;
        return Task.CompletedTask;
    });

    internal Task SetApplicationRuleAsync(Guid id, ProfileRule rule) =>
        ExecuteAsync(ct => workspace.Api.SaveApplicationRuleAsync(id, rule, ct));

    internal Task ToggleGazeAsync() => ExecuteAsync(_ => workspace.ToggleGazeAsync());

    internal Task UpdateAvatarAsync(AvatarVisibility visibility, NotificationIntensity intensity, string? avatarId) =>
        ExecuteAsync(ct => workspace.ApplyAvatarAsync(visibility, intensity, avatarId, ct));

    internal Task UpdateAppearanceAsync(AppearanceSettings appearance) =>
        ExecuteAsync(ct => workspace.ApplyAppearanceAsync(appearance, ct));

    internal Task ShowAvatarAsync() => ExecuteAsync(async _ =>
    {
        if (Visibility == AvatarVisibility.Hidden ||
            Session?.Status is not (SessionStatus.Planned or SessionStatus.Active or SessionStatus.Paused))
            return;
        if (!Settings.ShowAvatar)
        {
            var input = Settings with { ShowAvatar = true };
            SaveSettings(input);
            workspace.Settings = input;
        }
        await workspace.Components.RequestAvatarAsync();
        await workspace.ReconcileAsync();
    });

    internal Task ApplySettingsAsync(DesktopSettings input) => ExecuteAsync(async ct =>
    {
        _ = input.Api;
        _ = input.Dashboard;
        if (SignedIn && input.Api != _configured.Api)
            throw new ArgumentException("Sign out before changing servers.");

        var componentsChanged = input.AvatarFolder != Settings.AvatarFolder ||
            input.VisionFolder != Settings.VisionFolder || input.PythonPath != Settings.PythonPath ||
            input.CameraIndex != Settings.CameraIndex || input.DashboardOrigin != Settings.DashboardOrigin;
        SaveSettings(input);
        workspace.Settings = input;
        if (componentsChanged)
            await workspace.RetryComponentsAsync();
        else
            await workspace.ReconcileAsync();

        if (!SignedIn)
        {
            ShowConnecting();
            using var api = DesktopApi.Connect(input.Api);
            await api.WaitForReadyAsync(ct);
            _connection = "Server ready";
        }
        Message = "Settings saved.";
    });

    internal Task RetryAsync() => ExecuteAsync(async ct =>
    {
        await workspace.RefreshAsync(ct);
        await workspace.RetryComponentsAsync();
    });

    internal async Task CloseAsync()
    {
        _shutdown = true;
        await _lifetime.CancelAsync();
        if (_current is { } pending)
            await pending;
        await _refresh;
        try { await workspace.CloseAsync(revoke: !Settings.RememberLogin); }
        catch (Exception error) when (error is HttpRequestException or OperationCanceledException or RemoteFailure)
        {
            Trace.TraceWarning("Logout at shutdown was not confirmed: {0}", error.GetType().Name);
        }
        _lifetime.Dispose();
    }

    private async Task PopulateAsync(CancellationToken ct)
    {
        await ListAsync(1, ct);
        var profiles = await workspace.Api.ProfilesAsync(ct);
        Profiles = [new(null, "No profile"), .. profiles.Items.Select(profile => new ProfileChoice(profile.Id, profile.Name))];
        var selected = Available.FirstOrDefault(s => s.Status == SessionStatus.Active);
        if (selected is null && _total > Available.Length)
        {
            var active = await workspace.Api.SessionsAsync(1, ct, SessionStatus.Active);
            selected = active.Items.Select(Choice).FirstOrDefault();
        }
        selected ??= Available.FirstOrDefault(s => s.Status == SessionStatus.Paused);
        if (selected is not null)
        {
            Picked = selected.Id;
            await workspace.SelectAsync(selected.Id, ct);
        }
    }

    private async Task ListAsync(int page, CancellationToken ct)
    {
        var result = await workspace.Api.SessionsAsync(page, ct);
        Available = result.Items.Select(Choice).ToArray();
        _page = page;
        _total = result.TotalCount;
        _creationUnconfirmed = false;
    }

    private static SessionChoice Choice(FocusSessionInfo x) => new(x.Id,
        $"{Name(x.Status)} · {x.CreatedAt.ToLocalTime():dd.MM HH:mm} · {FormatDuration(x.ActiveSeconds)} · {x.DisplayTitle}", x.Status);

    private void SaveSettings(DesktopSettings value)
    {
        file.Write(value);
        _configured = value;
    }

    private Task ExecuteAsync(Func<CancellationToken, Task> action)
    {
        if (_shutdown || Busy)
            return Task.CompletedTask;
        Busy = true;
        Notify();
        _current = RunActionAsync(action, SignedIn);
        return _current;
    }

    private async Task RunActionAsync(Func<CancellationToken, Task> action, bool wasSignedIn)
    {
        try
        {
            // A read can be rotating the account's refresh token. Let it finish before writing.
            await _refresh;
            if (!_shutdown && (!wasSignedIn || SignedIn))
                await RunAsync(action, _lifetime.Token, background: false);
        }
        finally
        {
            Busy = false;
            Notify();
        }
    }

    private async Task RunAsync(Func<CancellationToken, Task> action, CancellationToken ct, bool background)
    {
        try
        {
            if (!background)
                Message = "";
            await action(ct);
            if (SignedIn)
                _connection = "Connected";
            if (workspace.Connection?.StorageFailed == true)
                Message = "Windows could not read or save your sign-in. Check access to your Windows profile.";
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
        catch (Exception error)
        {
            if (_shutdown)
                return;
            if (DesktopApi.IsUnauthorized(error) && SignedIn)
            {
                await workspace.CloseAsync(revoke: false, expired: true);
                ResetPresentation();
                Message = "Your sign-in expired. Sign in again.";
            }
            else
            {
                if (error is HttpRequestException or OperationCanceledException or TimeoutException ||
                    error is RemoteFailure { IsTransient: true, Status: not HttpStatusCode.TooManyRequests })
                    _connection = "Cannot reach the server";
                else if (error is RemoteFailure)
                    _connection = "Server responded";
                if (error is RemoteFailure { Status: HttpStatusCode.Conflict } && SignedIn)
                {
                    try { await workspace.RefreshAsync(ct); }
                    catch (Exception refreshError) { Trace.TraceWarning("Session refresh: {0}", refreshError.GetType().Name); }
                }
                Message = Mode == "Local server" && error is HttpRequestException or OperationCanceledException
                    ? $"Local API unavailable at {Settings.ApiOrigin}. Start the API or select Render in Settings."
                    : Explain(error);
            }
            Trace.TraceWarning("Desktop action failed: {0}", error.GetType().Name);
        }
    }

    private void ResetPresentation()
    {
        Available = [];
        Profiles = [new(null, "No profile")];
        Picked = null;
        PickedProfile = null;
        Feedback = NewTitle = "";
        NewGoals = "";
        GoalText = "";
        _page = 1;
        _total = 0;
        _creationUnconfirmed = false;
        _connection = "Sign-in failed";
    }

    private void Notify() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));

    private void ShowConnecting()
    {
        _connection = Mode == "Render" ? "Waiting for Render · up to 75 seconds" : "Checking API availability";
        Notify();
    }

    private static string Explain(Exception error) => error switch
    {
        RemoteFailure { Status: HttpStatusCode.Unauthorized } => "Check your email and password.",
        RemoteFailure { Status: HttpStatusCode.TooManyRequests } => "Too many requests. Try again later.",
        RemoteFailure { Status: HttpStatusCode.Conflict } => "The session status changed. Review the updated details.",
        RemoteFailure { Status: HttpStatusCode.NotFound } => "The session or profile is no longer available.",
        RemoteFailure { Status: HttpStatusCode.Forbidden } => "The server rejected this action. Check your permissions.",
        TimeoutException => "The API did not become ready within 75 seconds. Try again.",
        RemoteFailure { IsTransient: true } or HttpRequestException or OperationCanceledException =>
            "Server unavailable. Check your connection and the server address.",
        RemoteFailure => "The server rejected the request. Check the fields and session status.",
        VisionSetupException => error.Message,
        ArgumentException => error.Message,
        InvalidOperationException { InnerException: not null } => error.Message,
        JsonException => "Could not read the data. Check the server address and version.",
        IOException or UnauthorizedAccessException => "Could not read or save local settings.",
        _ => "The operation failed. Check Settings and try again."
    };

    private static string DescribeConsent(bool enabled, bool approved) => approved ? "Collection allowed on this PC" :
        enabled ? "Allowed for this account · awaiting confirmation on this PC" : "Disabled for this account";

    private static string FormatDuration(double seconds) =>
        TimeSpan.FromSeconds(Math.Max(0, seconds)).ToString(@"hh\:mm\:ss", CultureInfo.InvariantCulture);

    private static string Name(SessionStatus status) => status switch
    {
        SessionStatus.Planned => "Planned",
        SessionStatus.Active => "Active",
        SessionStatus.Paused => "Paused",
        SessionStatus.Completed => "Completed",
        SessionStatus.Cancelled => "Cancelled",
        _ => status.ToString()
    };
}
