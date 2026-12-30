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
    private string _connection = "Готов к подключению";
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
        Uri.TryCreate(Settings.ApiOrigin, UriKind.Absolute, out var uri) && uri.IsLoopback ? "Локальный сервер" : "Свой сервер";
    public string ConnectionStatus => _connection;
    public string Message { get; private set; } = "";

    public SessionChoice[] Available { get; private set; } = [];
    public SessionChoice[] Recent => Available.Take(3).ToArray();
    public ProfileChoice[] Profiles { get; private set; } = [new(null, "Без профиля")];
    public Guid? Picked { get; set; }
    public Guid? PickedProfile { get; set; }
    public string NewTitle { get; set; } = "";
    public string Duration { get; set; } = "25";
    public string NewGoals { get; set; } = "";
    public string GoalText { get; set; } = "";
    public string PageLabel => _total == 0 ? "0 сессий" : $"Страница {_page} · всего {_total}";
    public bool CanBack => CanUse && _page > 1;
    public bool CanNext => CanUse && _page * 25L < _total;
    public FocusSessionInfo? Session => workspace.Session;
    public string SessionTitle => Session?.DisplayTitle ?? "Готовы сосредоточиться?";
    public string ProfileName => Profiles.FirstOrDefault(p => p.Id == Session?.WorkProfileId)?.Name ?? "Рабочий профиль";
    public bool HasSession => Session is not null;
    public bool NoSession => !HasSession || IsCompleted;
    public bool IsActive => Session?.Status == SessionStatus.Active;
    public bool IsPaused => Session?.Status == SessionStatus.Paused;
    public bool IsPlanned => Session?.Status == SessionStatus.Planned;
    public bool IsCompleted => Session?.Status == SessionStatus.Completed;
    public bool CanReview => Session?.Status is SessionStatus.Active or SessionStatus.Paused;
    public string ResultSummary => Session is { Status: SessionStatus.Completed } s
        ? $"Цели · {s.Goals.Count(g => g.Status == GoalStatus.Completed)} из {s.Goals.Length}   ·   Продуктивность {s.SelfReportedProductivity?.ToString() ?? "—"} / 5" : "";
    public string Feedback { get; private set; } = "";
    public string SessionLabel => Session is null ? "Выберите или создайте сессию" : Name(Session.Status);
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
                return "Ожидает данных";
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
                "Active" => "Активность",
                "Allowed" => "Разрешённое приложение",
                "Distracting" => "Отвлекающее приложение",
                "Neutral" when live.Length != 0 => "Нейтральное приложение",
                "Present" => "Лицо в кадре",
                "Reading" => "Чтение · взгляд на экране",
                "Focused" => "Сосредоточенная работа",
                "Distracted" => "Отвлечение",
                "Idle" => "Бездействие",
                "Break" => "Перерыв",
                "Absent" => "Нет признаков присутствия",
                "Neutral" => "Нейтральное состояние",
                _ => "Ожидает данных"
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
    public string GazeButton => workspace.GazeEnabled ? "Отключить взгляд" : "Включить взгляд";
    public string GazeLabel => !workspace.GazeEnabled ? "" : workspace.Api.Agent.CameraGaze?.Invoke() switch
    {
        "Calibrating" => "Смотрите в центр экрана, держите голову неподвижно.",
        "Center" => "Взгляд · по центру",
        "Left" => "Взгляд · влево",
        "Right" => "Взгляд · вправо",
        "Up" => "Взгляд · вверх",
        "Down" => "Взгляд · вниз",
        "Unknown" => "Взгляд · не определён",
        _ => "Взгляд · ожидание изображения"
    };
    public string AvatarStatus => workspace.Components.Avatar.Status;
    public string ActivityConsent => DescribeConsent(workspace.Privacy.TelemetryEnabled, ActivityApproved);
    public string CameraConsent => DescribeConsent(workspace.Privacy.CameraEnabled, CameraApproved);
    public bool MayCapture => workspace.ActivityForSession || workspace.CameraForSession;
    public string BackgroundStatus => MayCapture
        ? "При активной сессии разрешён сбор в фоне." : "Сбор метрик на этом компьютере выключен.";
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
                _connection = "Готов к подключению";
        }
    });

    internal Task SignInAsync(string email, string password, DesktopSettings settings) => ExecuteAsync(async ct =>
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrEmpty(password))
            throw new ArgumentException("Введите электронную почту и пароль.");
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
            throw new ArgumentException("Выберите сессию из списка.");
        await workspace.SelectAsync(id, ct);
        Feedback = "";
    });

    internal Task CreateAsync(bool start = false, bool? activity = null, bool? camera = null) => ExecuteAsync(async ct =>
    {
        if (!CanCreateWhileBusy())
            throw new ArgumentException("Обновите список и проверьте, сохранилась ли предыдущая сессия.");
        if (!int.TryParse(Duration, NumberStyles.None, CultureInfo.InvariantCulture, out var minutes) || minutes is < 1 or > 1440)
            throw new ArgumentException("Продолжительность должна быть от 1 до 1440 минут.");
        var goals = NewGoals.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (goals.Length > 100 || goals.Any(goal => goal.Length > 500))
            throw new ArgumentException("Укажите до 100 целей. Длина каждой цели — до 500 символов.");
        try
        {
            await workspace.CreateAsync(minutes * 60, PickedProfile, goals, ct, NewTitle.Trim(), activity, camera);
        }
        catch (Exception error) when (error is HttpRequestException or OperationCanceledException ||
            error is RemoteFailure { IsTransient: true })
        {
            _creationUnconfirmed = true;
            throw new InvalidOperationException("Сервер не подтвердил создание. Обновите список перед повторной попыткой.", error);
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
            throw new ArgumentException("Введите цель длиной до 500 символов.");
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
        var comparison = rating is null ? "" : $"Прошлая сопоставимая сессия · {rating.Previous} / 5. ";
        Feedback = comparison + report.Recommendation;
        await ListAsync(_page, ct);
    });

    internal Task ConsentAsync(bool camera, bool enabled) =>
        ExecuteAsync(ct => workspace.ApplyConsentAsync(camera, enabled, ct));

    public bool WebsiteTracking => SignedIn && workspace.Api.Agent.Browser.Enabled;
    internal Task SetWebsiteTrackingAsync(bool enabled) => ExecuteAsync(_ =>
    {
        if (enabled && !workspace.ActivityApproved)
            throw new InvalidOperationException("Сначала разрешите сбор активности.");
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
            throw new ArgumentException("Для смены сервера сначала выйдите из аккаунта.");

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
            _connection = "Сервер готов";
        }
        Message = "Настройки сохранены.";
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
        Profiles = [new(null, "Без профиля"), .. profiles.Items.Select(profile => new ProfileChoice(profile.Id, profile.Name))];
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
                _connection = "Подключён";
            if (workspace.Connection?.StorageFailed == true)
                Message = "Windows не смогла прочитать или сохранить вход. Проверьте доступ к профилю.";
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
                Message = "Срок входа истёк. Войдите снова.";
            }
            else
            {
                if (error is HttpRequestException or OperationCanceledException or TimeoutException ||
                    error is RemoteFailure { IsTransient: true, Status: not HttpStatusCode.TooManyRequests })
                    _connection = "Нет связи с сервером";
                else if (error is RemoteFailure)
                    _connection = "Сервер ответил";
                if (error is RemoteFailure { Status: HttpStatusCode.Conflict } && SignedIn)
                {
                    try { await workspace.RefreshAsync(ct); }
                    catch (Exception refreshError) { Trace.TraceWarning("Session refresh: {0}", refreshError.GetType().Name); }
                }
                Message = Mode == "Локальный сервер" && error is HttpRequestException or OperationCanceledException
                    ? $"Локальный API недоступен по адресу {Settings.ApiOrigin}. Запустите API или выберите Render в настройках."
                    : Explain(error);
            }
            Trace.TraceWarning("Desktop action failed: {0}", error.GetType().Name);
        }
    }

    private void ResetPresentation()
    {
        Available = [];
        Profiles = [new(null, "Без профиля")];
        Picked = null;
        PickedProfile = null;
        Feedback = NewTitle = "";
        NewGoals = "";
        GoalText = "";
        _page = 1;
        _total = 0;
        _creationUnconfirmed = false;
        _connection = "Вход не выполнен";
    }

    private void Notify() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));

    private void ShowConnecting()
    {
        _connection = Mode == "Render" ? "Ожидает готовности Render · до 75 секунд" : "Проверяет доступность API";
        Notify();
    }

    private static string Explain(Exception error) => error switch
    {
        RemoteFailure { Status: HttpStatusCode.Unauthorized } => "Проверьте электронную почту и пароль.",
        RemoteFailure { Status: HttpStatusCode.TooManyRequests } => "Сервер ограничил частоту запросов. Повторите позже.",
        RemoteFailure { Status: HttpStatusCode.Conflict } => "Состояние сессии изменилось. Проверьте обновлённые данные.",
        RemoteFailure { Status: HttpStatusCode.NotFound } => "Сессия или профиль больше недоступны.",
        RemoteFailure { Status: HttpStatusCode.Forbidden } => "Сервер отклонил действие. Проверьте разрешения.",
        TimeoutException => "API не подтвердил готовность за 75 секунд. Попробуйте снова.",
        RemoteFailure { IsTransient: true } or HttpRequestException or OperationCanceledException =>
            "Сервер недоступен. Проверьте подключение и адрес.",
        RemoteFailure => "Сервер отклонил запрос. Проверьте поля и состояние сессии.",
        VisionSetupException => error.Message,
        ArgumentException => error.Message,
        InvalidOperationException { InnerException: not null } => error.Message,
        JsonException => "Не удалось прочитать данные. Проверьте адрес и версию сервера.",
        IOException or UnauthorizedAccessException => "Не удалось прочитать или записать локальные настройки.",
        _ => "Операция завершилась ошибкой. Повторите после проверки настроек."
    };

    private static string DescribeConsent(bool enabled, bool approved) => approved ? "Разрешён сбор на этом ПК" :
        enabled ? "Разрешено в аккаунте · ждёт подтверждения на этом ПК" : "Отключено в аккаунте";

    private static string FormatDuration(double seconds) =>
        TimeSpan.FromSeconds(Math.Max(0, seconds)).ToString(@"hh\:mm\:ss", CultureInfo.InvariantCulture);

    private static string Name(SessionStatus status) => status switch
    {
        SessionStatus.Planned => "Запланирована",
        SessionStatus.Active => "В работе",
        SessionStatus.Paused => "На паузе",
        SessionStatus.Completed => "Завершена",
        SessionStatus.Cancelled => "Отменена",
        _ => status.ToString()
    };
}
