using System.Net;
using Focus.Agent.Sync;
using Focus.Domain.Entities;
using Focus.Domain.Enums;

namespace Focus.Desktop.Services;

internal sealed class DesktopWorkspace(string directory, Func<Uri, DesktopApi>? connect = null)
{
    internal DesktopSettings Settings { get; set; } = new();
    internal DesktopAccount? Account { get; private set; }
    internal FocusSessionInfo? Session { get; private set; }
    internal CurrentFocus? Focus { get; private set; }
    internal Permission Privacy { get; private set; } = new(false, null);
    internal AvatarSettings AvatarPreferences { get; private set; } = AvatarSettings.Default;
    internal AppearanceSettings Appearance { get; private set; } = AppearanceSettings.Default;
    internal bool AppearanceAvailable { get; private set; }
    internal bool ActivityApproved { get; private set; }
    internal bool CameraApproved { get; private set; }
    private Guid? _gazeSession;
    internal bool CanTestGaze => Session is { Status: SessionStatus.Active } && CameraApproved &&
        Privacy.Consent(true) is not null;
    internal bool GazeEnabled => CanTestGaze && _gazeSession == Session?.Id;
    internal SessionComponents Components { get; } = new();
    internal DesktopConnection? Connection { get; private set; }
    internal DesktopApi Api => Connection?.Api ?? throw new InvalidOperationException("Sign in first.");

    internal async Task<bool> OpenAsync(string? email, string? password, CancellationToken ct)
    {
        var origin = Settings.Api;
        var connection = new DesktopConnection((connect ?? DesktopApi.Connect)(origin), new RememberedLogin(directory, origin));
        try
        {
            var account = email is null
                ? await connection.RestoreAsync(ct)
                : await connection.SignInAsync(email, password!, Settings.RememberLogin, ct);
            if (account is null)
                return false;

            var privacy = await connection.Api.ReadPrivacyAsync(ct);
            var avatar = await connection.Api.ReadAvatarAsync(ct);
            await RefreshAppearanceAsync(connection.Api, ct);
            Connection = connection;
            Account = account;
            Privacy = privacy;
            AvatarPreferences = avatar;
            return true;
        }
        finally
        {
            if (Connection != connection)
                connection.Api.Dispose();
        }
    }

    internal async Task SelectAsync(Guid session, CancellationToken ct)
    {
        var selected = await Api.ReadAsync(session, ct);
        if (Session?.Id != selected.Id)
            Focus = null;
        Session = selected;
        await ReconcileAsync();
    }

    internal async Task RefreshAsync(CancellationToken ct)
    {
        var selected = Session;
        Privacy = await Api.ReadPrivacyAsync(ct);
        ActivityApproved &= Privacy.Consent(false) is not null;
        CameraApproved &= Privacy.Consent(true) is not null;
        AvatarPreferences = await Api.ReadAvatarAsync(ct);
        await RefreshAppearanceAsync(Api, ct);

        if (selected is not null)
        {
            try
            {
                Session = await Api.ReadAsync(selected.Id, ct);
            }
            catch (RemoteFailure error) when (error.Status == HttpStatusCode.NotFound)
            {
                Session = null;
                Focus = null;
                await ReconcileAsync();
                throw;
            }
        }

        await ReconcileAsync();
        Focus = Session is { Status: SessionStatus.Active } active
            ? await Api.CurrentAsync(active.Id, ct)
            : null;
    }

    internal async Task CreateAsync(int seconds, Guid? profile, string[] goals, CancellationToken ct)
    {
        Session = await Api.CreateAsync(seconds, profile, goals, ct);
        Focus = null;
        await ReconcileAsync();
    }

    internal async Task AddGoalAsync(string description, CancellationToken ct)
    {
        var id = RequiredSession();
        await Api.AddGoalAsync(id, description, ct);
        Session = await Api.ReadAsync(id, ct);
    }

    internal async Task TransitionAsync(string action, CancellationToken ct)
    {
        Session = await Api.TransitionAsync(RequiredSession(), action, ct);
        if (Session.Status != SessionStatus.Active)
            Focus = null;
        await ReconcileAsync();
    }

    internal async Task CompleteAsync(Completion completion, CancellationToken ct)
    {
        Session = await Api.CompleteAsync(RequiredSession(), completion, ct);
        Focus = null;
        await ReconcileAsync();
    }

    internal async Task ApplyConsentAsync(bool camera, bool enabled, CancellationToken ct)
    {
        if (camera && enabled)
            _ = Settings.Camera();

        if (!enabled && !camera)
        {
            ActivityApproved = false;
            await Components.Agent.StopAsync(discard: true);
        }
        if (!enabled && camera)
        {
            _gazeSession = null;
            CameraApproved = false;
            await Components.Vision.StopAsync(discard: true);
        }

        Privacy = await Api.UpdatePrivacyAsync(camera, enabled, ct);
        if (camera)
            CameraApproved = enabled && Privacy.Consent(true) is not null;
        else
            ActivityApproved = enabled && Privacy.Consent(false) is not null;
        await ReconcileAsync();
    }

    internal Task ToggleGazeAsync()
    {
        if (!CanTestGaze)
            throw new InvalidOperationException("Сначала запустите сессию и разрешите камеру.");
        _gazeSession = GazeEnabled ? null : Session!.Id;
        return ReconcileAsync();
    }

    internal async Task ApplyAvatarAsync(AvatarVisibility visibility, NotificationIntensity intensity, CancellationToken ct)
    {
        AvatarPreferences = await Api.UpdateAvatarAsync(AvatarPreferences with { Visibility = visibility, Intensity = intensity }, ct);
        await ReconcileAsync();
    }

    private async Task RefreshAppearanceAsync(DesktopApi api, CancellationToken ct)
    {
        try
        {
            Appearance = await api.ReadAppearanceAsync(ct);
            AppearanceAvailable = true;
        }
        catch (RemoteFailure error) when (error.Status == HttpStatusCode.NotFound)
        {
            AppearanceAvailable = false;
        }
    }

    internal async Task ApplyAppearanceAsync(AppearanceSettings input, CancellationToken ct) =>
        Appearance = await Api.UpdateAppearanceAsync(input, ct);

    internal async Task RetryComponentsAsync()
    {
        await Components.StopAsync();
        await ReconcileAsync();
    }

    internal async Task ReconcileAsync()
    {
        if (Account is null)
            return;
        var plan = ComponentPlan.For(Session?.Status, Privacy, ActivityApproved, CameraApproved,
            Settings.ShowAvatar && AvatarPreferences.Visibility != AvatarVisibility.Hidden);
        if (!GazeEnabled)
            _gazeSession = null;
        await Components.ApplyAsync(Settings, Api, Account.Id, Session?.Id, plan, () => Appearance, GazeEnabled);
    }

    internal async Task CloseAsync(bool revoke, bool expired = false)
    {
        await Components.StopAsync();
        if (Connection is { } connection)
        {
            try
            {
                if (expired)
                    connection.Forget();
                else if (revoke)
                {
                    using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                    await connection.SignOutAsync(timeout.Token);
                }
            }
            finally
            {
                connection.Api.Dispose();
                Connection = null;
                Account = null;
                Session = null;
                Focus = null;
                ActivityApproved = false;
                CameraApproved = false;
                _gazeSession = null;
                Privacy = new(false, null);
                Appearance = AppearanceSettings.Default;
                AppearanceAvailable = false;
            }
        }
    }

    private Guid RequiredSession() => Session?.Id ?? throw new InvalidOperationException("Choose a session.");
}
