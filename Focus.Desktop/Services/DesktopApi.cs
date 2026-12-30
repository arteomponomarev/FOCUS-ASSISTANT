using System.IO;
using System.Net;
using System.Net.Http;
using Focus.Agent.Sync;
using Focus.Appearance;
using Focus.Domain.Entities;
using Focus.Domain.Enums;

namespace Focus.Desktop.Services;

internal sealed record DesktopAccount(Guid Id, string DisplayName, string Email);
internal sealed record Goal(Guid Id, string Description, GoalStatus Status);
internal sealed record WorkProfile(Guid Id, string Name);
internal sealed record ProfileRule(string ProcessName, ProcessCategory Category);
internal sealed record ProfileDetails(string Name, string? Description, int FocusMinutes, int BreakMinutes, ProfileRule[] Rules);
internal sealed record FocusSessionInfo(Guid Id, SessionStatus Status, DateTimeOffset CreatedAt, double PlannedDurationSeconds,
    double ActiveSeconds, Goal[] Goals, Guid? WorkProfileId = null, string? Title = null,
    int? SelfReportedProductivity = null)
{
    internal string DisplayTitle => Title ?? Goals.FirstOrDefault()?.Description ?? "Focus session";
}
internal sealed record SessionFeedback(string Recommendation, FeedbackMetric[] Metrics);
internal sealed record FeedbackMetric(string Name, double? Previous, double? Current, bool Eligible);
internal sealed record Estimate(FocusStateType EstimatedState, DateTimeOffset EndedAt);
internal sealed record CurrentFocus(SessionStatus SessionStatus, Estimate? LatestEstimate);
internal sealed record GoalOutcome(Guid GoalId, GoalStatus Status);
internal sealed record Completion(int SelfReportedConcentration, int SelfReportedProductivity, string? Reflection, GoalOutcome[] GoalOutcomes);
internal sealed record Page<T>(T[] Items, long TotalCount);

internal sealed class DesktopApi(HttpClient http, TimeProvider clock) : IDisposable
{
    private const string Sessions = "api/v1/sessions";
    private const string Privacy = "api/v1/settings/privacy";
    private const string Avatar = "api/v1/settings/avatar";
    private const string Appearance = "api/v1/settings/appearance";
    internal AgentApi Agent { get; } = new(http, clock);

    internal static DesktopApi Connect(Uri origin) => new(new HttpClient(new HttpClientHandler
    {
        AllowAutoRedirect = false,
        UseCookies = false,
        UseProxy = !origin.IsLoopback
    })
    {
        BaseAddress = origin,
        Timeout = TimeSpan.FromSeconds(10)
    }, TimeProvider.System);

    internal async Task CheckReadyAsync(CancellationToken ct)
    {
        using var response = await http.GetAsync("health/ready", ct);
        if (!response.IsSuccessStatusCode)
            throw new RemoteFailure(response.StatusCode, null);
        if (response.Content.Headers.ContentType?.MediaType != "text/plain" ||
            (await response.Content.ReadAsStringAsync(ct)).Trim() != "Healthy")
            throw new RemoteFailure(HttpStatusCode.ServiceUnavailable, null);
    }

    internal async Task WaitForReadyAsync(CancellationToken ct)
    {
        if (http.BaseAddress?.IsLoopback == true)
        {
            await CheckReadyAsync(ct);
            return;
        }

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(TimeSpan.FromSeconds(75));
        try
        {
            while (true)
            {
                try
                {
                    await CheckReadyAsync(deadline.Token);
                    return;
                }
                catch (Exception error) when (!deadline.IsCancellationRequested && CanWaitForStartup(error))
                {
                    await Task.Delay(TimeSpan.FromSeconds(2), clock, deadline.Token);
                }
            }
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested && deadline.IsCancellationRequested)
        {
            throw new TimeoutException("The server did not become ready within 75 seconds.");
        }
    }

    private static bool CanWaitForStartup(Exception error) => error is OperationCanceledException ||
        error is RemoteFailure { Status: HttpStatusCode.RequestTimeout or HttpStatusCode.BadGateway
            or HttpStatusCode.ServiceUnavailable or HttpStatusCode.GatewayTimeout };

    internal async Task<DesktopAccount> SignInAsync(string email, string password, CancellationToken ct)
    {
        return Validate(await Agent.SignInAsync<DesktopAccount>(email, password, ct));
    }

    internal async Task<DesktopAccount> RestoreAsync(string refreshToken, CancellationToken ct)
    {
        await Agent.RestoreAsync(refreshToken, ct);
        return Validate(await Agent.GetAsync<DesktopAccount>("api/v1/auth/me", ct));
    }

    private static DesktopAccount Validate(DesktopAccount account) =>
        account.Id != Guid.Empty ? account : throw new InvalidDataException("Missing account ID.");

    internal Task<Page<FocusSessionInfo>> SessionsAsync(int page, CancellationToken ct, SessionStatus? status = null) =>
        Agent.GetAsync<Page<FocusSessionInfo>>($"{Sessions}?Page={page}&PageSize=25" + (status is null ? "" : $"&Status={status}"), ct);

    internal async Task SaveApplicationRuleAsync(Guid id, ProfileRule rule, CancellationToken ct)
    {
        var route = $"api/v1/settings/work-profiles/{id:D}";
        var profile = await Agent.GetAsync<ProfileDetails>(route, ct);
        var rules = profile.Rules.Where(x => !string.Equals(x.ProcessName, rule.ProcessName, StringComparison.OrdinalIgnoreCase))
            .Append(rule).ToArray();
        await Agent.WriteAsync<ProfileDetails>(HttpMethod.Put, route, profile with { Rules = rules }, ct);
    }

    internal Task<Page<WorkProfile>> ProfilesAsync(CancellationToken ct) =>
        Agent.GetAsync<Page<WorkProfile>>("api/v1/settings/work-profiles?PageSize=25", ct);

    internal Task<FocusSessionInfo> ReadAsync(Guid session, CancellationToken ct) =>
        Agent.GetAsync<FocusSessionInfo>($"{Sessions}/{session:D}", ct);

    internal Task<FocusSessionInfo> CreateAsync(int seconds, Guid? profile, string[] goals, CancellationToken ct, string? title = null) =>
        Agent.WriteAsync<FocusSessionInfo>(HttpMethod.Post, Sessions, new { plannedDurationSeconds = seconds, workProfileId = profile, goals, title }, ct);

    internal Task<SessionFeedback> FeedbackAsync(Guid id, CancellationToken ct) =>
        Agent.GetAsync<SessionFeedback>($"api/v1/analytics/progress?CurrentId={id:D}", ct);

    internal Task<Goal> AddGoalAsync(Guid session, string description, CancellationToken ct) =>
        Agent.WriteAsync<Goal>(HttpMethod.Post, $"{Sessions}/{session:D}/goals", new { description }, ct);

    internal Task<FocusSessionInfo> TransitionAsync(Guid session, string action, CancellationToken ct)
    {
        if (action is not ("start" or "pause" or "resume"))
            throw new ArgumentOutOfRangeException(nameof(action));
        return Agent.WriteAsync<FocusSessionInfo>(HttpMethod.Post, $"{Sessions}/{session:D}/{action}", null, ct);
    }

    internal Task<FocusSessionInfo> CompleteAsync(Guid session, Completion completion, CancellationToken ct) =>
        Agent.WriteAsync<FocusSessionInfo>(HttpMethod.Post, $"{Sessions}/{session:D}/complete", completion, ct);

    internal Task<Permission> ReadPrivacyAsync(CancellationToken ct) => Agent.GetAsync<Permission>(Privacy, ct);

    internal Task<Permission> UpdatePrivacyAsync(bool camera, bool enabled, CancellationToken ct)
    {
        object change = camera ? new { cameraEnabled = enabled } : new { telemetryEnabled = enabled };
        return Agent.WriteAsync<Permission>(HttpMethod.Patch, Privacy, change, ct);
    }

    internal Task<AvatarSettings> ReadAvatarAsync(CancellationToken ct) => Agent.GetAsync<AvatarSettings>(Avatar, ct);

    internal Task<AvatarSettings> UpdateAvatarAsync(AvatarSettings settings, CancellationToken ct) =>
        Agent.WriteAsync<AvatarSettings>(HttpMethod.Put, Avatar, settings, ct);

    internal async Task<AppearanceSettings> ReadAppearanceAsync(CancellationToken ct) =>
        Validate(await Agent.GetAsync<AppearanceSettings>(Appearance, ct));

    internal async Task<AppearanceSettings> UpdateAppearanceAsync(AppearanceSettings settings, CancellationToken ct) =>
        Validate(await Agent.WriteAsync<AppearanceSettings>(HttpMethod.Put, Appearance, settings, ct));

    private static AppearanceSettings Validate(AppearanceSettings setting)
    {
        var colors = setting.Palette();
        if (!Enum.IsDefined(setting.Mode) || setting.Revision < 0 ||
            (setting.Mode == ThemeMode.Custom) != (setting.Custom is not null) ||
            !ThemeColors.IsReadable(colors.Background, colors.Surface, colors.Text, colors.Accent))
            throw new InvalidDataException("Invalid account appearance.");
        return setting;
    }

    internal Task<CurrentFocus> CurrentAsync(Guid session, CancellationToken ct) =>
        Agent.GetAsync<CurrentFocus>($"{Sessions}/{session:D}/focus-states/current", ct);

    internal static bool IsUnauthorized(Exception error) => error is RemoteFailure { Status: HttpStatusCode.Unauthorized };

    public void Dispose()
    {
        Agent.Dispose();
        http.Dispose();
    }
}
