using Focus.Agent.Collectors;
using Focus.Agent.Hooks;
using Focus.Agent.Services;

namespace Focus.Agent.Sync;

internal static class AgentRuntime
{
    internal static async Task CollectAsync(Uri origin, Guid account, Guid session, AgentApi api,
        Action<string> log, CancellationToken ct, Func<bool>? mayFlush = null)
    {
        using var capture = OpenCaptureLease("activity");
        using var queue = ActivityQueue.ForWindowsAccount(origin, account);
        using var hooks = new GlobalInputHook();
        using var counts = new InputActivityCollector(hooks);
        var source = new TelemetryService(new ActiveWindowCollector(), new IdleTimeCollector(), counts,
            new WindowSwitchTracker(), TimeProvider.System, api.Live, api.Browser, () => api.ScreenGaze?.Invoke());
        log("event=agent_connected collection=awaiting_session_and_consent");
        await new SessionAgent(session, api, source, queue, TimeProvider.System, log, mayFlush: mayFlush, live: api.Live).RunAsync(ct);
    }

    internal static async Task CollectCameraAsync(Uri origin, Guid account, Guid session, AgentApi api,
        CameraOptions options, Action<string> log, CancellationToken ct, Func<bool>? mayFlush = null)
    {
        using var capture = OpenCaptureLease("camera");
        using var queue = ActivityQueue.ForWindowsAccount(origin, account, camera: true);
        using var camera = new CameraSource(options, TimeProvider.System, log);
        api.ScreenGaze = () => camera.ScreenGaze;
        api.CameraStatus = () => camera.Status;
        api.CameraGaze = () => camera.Gaze;
        try
        {
            await new SessionAgent(session, api, camera, queue, TimeProvider.System, log, camera: true,
                mayFlush: mayFlush, live: api.Live).RunAsync(ct);
        }
        finally
        {
            api.ScreenGaze = null;
            api.CameraStatus = null;
            api.CameraGaze = null;
        }
    }

    private static FileStream OpenCaptureLease(string source)
    {
        var directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FocusAssistant");
        Directory.CreateDirectory(directory);
        return new FileStream(Path.Combine(directory, source + ".capture.lock"), FileMode.OpenOrCreate,
            FileAccess.ReadWrite, FileShare.None);
    }
}
