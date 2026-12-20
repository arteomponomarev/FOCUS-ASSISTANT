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

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if (e.Args is ["--verify-package"])
        {
            var bundledRuntime = Path.TrimEndingDirectorySeparator(RuntimeEnvironment.GetRuntimeDirectory())
                .Equals(Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory), StringComparison.OrdinalIgnoreCase);
            Shutdown(bundledRuntime && File.Exists(Path.Combine(AppContext.BaseDirectory, "Avatar", "FocusAvatar.exe")) &&
                File.Exists(Path.Combine(AppContext.BaseDirectory, "Vision", "Python", "python.exe")) ? 0 : 1);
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

        var directory = SettingsFile.DefaultDirectory;
        DesktopTheme.Apply(Resources, Focus.Domain.Entities.AppearanceSettings.Default);
        var view = new MainWindow(new DesktopViewModel(new DesktopWorkspace(directory), new SettingsFile(directory)));
        MainWindow = view;
        view.Title = $"Focus Assistant · {version}";
        view.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _instance?.Dispose();
        base.OnExit(e);
    }
}
