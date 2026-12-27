using System.ComponentModel;
using System.IO;
using Focus.Agent.Sync;
using Focus.Domain.Entities;
using Focus.Domain.Enums;

namespace Focus.Desktop.Services;

internal sealed record ComponentPlan(bool Activity, bool Camera, bool Avatar)
{
    internal static ComponentPlan For(SessionStatus? status, Permission permission, bool activityApproved, bool cameraApproved, bool avatar)
    {
        var connected = status is SessionStatus.Planned or SessionStatus.Active or SessionStatus.Paused;
        return new(connected && activityApproved && permission.Consent(false) is not null,
            connected && cameraApproved && permission.Consent(true) is not null, connected && avatar);
    }
}

internal sealed class SessionComponents
{
    internal ManagedWorker Agent { get; } = new();
    internal ManagedWorker Vision { get; } = new();
    internal ManagedWorker Avatar { get; } = new();
    internal Action? OpenDesktop { get; set; }
    internal Action<Guid>? Review { get; set; }
    private Guid? _session;
    private bool _gaze;
    private int _showRequest;

    internal async Task RequestAvatarAsync()
    {
        if (!Avatar.IsRunning)
            await Avatar.StopAsync();
        Interlocked.Increment(ref _showRequest);
    }

    internal async Task ApplyAsync(DesktopSettings settings, DesktopApi api, Guid owner, Guid? session, ComponentPlan plan,
        Func<AppearanceSettings> appearance, bool gaze = false)
    {
        if (_session != session)
        {
            await StopAsync();
            _session = session;
        }

        if (!plan.Activity)
            await Agent.StopAsync();
        if (!plan.Camera || _gaze != gaze)
            await Vision.StopAsync();
        _gaze = gaze;
        if (!plan.Avatar)
            await Avatar.StopAsync();
        if (session is not { } id)
            return;

        if (plan.Activity)
            Agent.Start((report, mayFlush, ct) => AgentRuntime.CollectAsync(settings.Api, owner, id, api.Agent,
                entry => ReportCapture(entry, report), ct, mayFlush), Explain);
        if (plan.Camera)
            Vision.Start((report, mayFlush, ct) => AgentRuntime.CollectCameraAsync(settings.Api, owner, id, api.Agent,
                settings.Camera() with { Gaze = gaze }, entry => ReportCapture(entry, report), ct, mayFlush), Explain);
        if (plan.Avatar)
            Avatar.Start((report, _, ct) => RunAvatarAsync(settings, api, id, report, OpenDesktop, Review, appearance,
                () => Volatile.Read(ref _showRequest), ct), Explain);
    }

    internal async Task StopAsync() =>
        await Task.WhenAll(Avatar.StopAsync(), Agent.StopAsync(), Vision.StopAsync());

    private static async Task RunAvatarAsync(DesktopSettings settings, DesktopApi api, Guid session, Action<string> report,
        Action? openDesktop, Action<Guid>? review, Func<AppearanceSettings> appearance, Func<int> showRequest, CancellationToken ct)
    {
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var connected = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var bridge = new AvatarBridge(session, api.Agent, openDesktop, appearance, showRequest, review).RunAsync(lifetime.Token, () => ready.TrySetResult(),
            () => connected.TrySetResult());
        Task? player = null;
        try
        {
            if (await Task.WhenAny(ready.Task, bridge).WaitAsync(TimeSpan.FromSeconds(5), ct) == bridge)
                await bridge;
            lifetime.Token.ThrowIfCancellationRequested();

            player = AvatarPlayer.RunAsync(settings, session, report, connected.Task, lifetime.Token);
            if (await Task.WhenAny(player, bridge) == bridge)
            {
                await bridge;
                lifetime.Token.ThrowIfCancellationRequested();
                throw new IOException("The Avatar bridge stopped unexpectedly.");
            }
            await player;
        }
        finally
        {
            await lifetime.CancelAsync();
            try { await Task.WhenAll(player ?? Task.CompletedTask, bridge); }
            catch (OperationCanceledException) when (lifetime.IsCancellationRequested)
            {
                // Pending pipe I/O is cancelled on shutdown.
            }
        }
    }

    private static void ReportCapture(string entry, Action<string> report)
    {
        var status = entry switch
        {
            "event=capture_started" => "Сбор активности",
            "event=capture_stopped" => "Сбор приостановлен",
            "event=agent_connected collection=awaiting_session_and_consent" => "Ожидает активную сессию",
            "event=authority_retry collection=paused" => "Связь потеряна · сбор остановлен",
            "event=upload_retry" => "Отправка будет повторена",
            "event=camera_state state=Starting" => "Открывает камеру",
            "event=camera_state state=Waiting" => "Камера выключена",
            "event=camera_state state=Processing" => "Камера включена",
            "event=camera_state state=Unavailable" => "Камера недоступна · проверьте доступ и другие приложения",
            _ => null
        };
        if (status is not null)
            report(status);
    }

    private static string Explain(Exception error) => error switch
    {
        AvatarPipeUnavailableException => "Сессия уже подключена к другому Agent",
        VisionSetupException => error.Message,
        FileNotFoundException => "Компонент отсутствует · проверьте настройки",
        TimeoutException => "Время подключения истекло",
        RemoteFailure => "Сервер отклонил подключение · обновите сессию",
        Win32Exception => "Windows не смогла запустить компонент",
        IOException => "Компонент занят или недоступен",
        _ => "Компонент остановился · нажмите «Переподключить»"
    };
}
