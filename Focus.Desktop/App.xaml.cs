using System.Security.Principal;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using Focus.Desktop.Services;
using Focus.Desktop.ViewModels;

namespace Focus.Desktop;

public partial class App : System.Windows.Application
{
    private Mutex? _instance;
    private Mutex? _installation;
    private EventWaitHandle? _update;
    private RegisteredWaitHandle? _watch;
    private const string Installation = @"Local\FocusAssistant.Installation";
    private const string Update = @"Local\FocusAssistant.Update";

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if (e.Args.FirstOrDefault() == BrowserHost.Origin)
        {
            Shutdown(BrowserHost.Run());
            return;
        }
        if (e.Args is ["--verify-package"])
        {
            var bundledRuntime = Path.TrimEndingDirectorySeparator(RuntimeEnvironment.GetRuntimeDirectory())
                .Equals(Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory), StringComparison.OrdinalIgnoreCase);
            Shutdown(bundledRuntime && File.Exists(Path.Combine(AppContext.BaseDirectory, "Avatar", "FocusAvatar.exe")) &&
                File.Exists(Path.Combine(AppContext.BaseDirectory, "Vision", "Python", "python.exe")) ? 0 : 1);
            return;
        }
        if (e.Args is ["--prepare-update"])
        {
            Shutdown(RequestExit());
            return;
        }
        using var identity = WindowsIdentity.GetCurrent();
        var version = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3);
        _instance = new Mutex(false, $@"Local\FocusAssistant.Desktop.{identity.User?.Value}", out var first);
        if (!first)
        {
            System.Windows.MessageBox.Show(
                $"Focus Assistant уже открыт. Чтобы запустить версию {version}, выберите «Завершить приложение» " +
                "в меню значка Focus Assistant рядом с часами, затем снова откройте этот EXE.",
                "Focus Assistant", MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown();
            return;
        }

        _installation = new Mutex(false, Installation);
        _update = new EventWaitHandle(false, EventResetMode.AutoReset, Update);
        var directory = SettingsFile.DefaultDirectory;
        DesktopTheme.Apply(Resources, Focus.Domain.Entities.AppearanceSettings.Default);
        var view = new MainWindow(new DesktopViewModel(new DesktopWorkspace(directory), new SettingsFile(directory)));
        MainWindow = view;
        view.Title = $"Focus Assistant · {version}";
        view.Show();
        _watch = ThreadPool.RegisterWaitForSingleObject(_update, (_, _) =>
            Dispatcher.BeginInvoke(new Action(view.RequestUpdateExit)), null, Timeout.Infinite, false);
    }

    private static int RequestExit()
    {
        if (!Mutex.TryOpenExisting(Installation, out var running))
            return 0;
        running.Dispose();
        if (!EventWaitHandle.TryOpenExisting(Update, out var signal))
            return 1;
        using (signal)
            signal.Set();
        for (var attempt = 0; attempt < 150; attempt++)
        {
            if (!Mutex.TryOpenExisting(Installation, out running))
                return 0;
            running.Dispose();
            Thread.Sleep(100);
        }
        return 1;
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _watch?.Unregister(null);
        _update?.Dispose();
        _installation?.Dispose();
        _instance?.Dispose();
        base.OnExit(e);
    }
}
