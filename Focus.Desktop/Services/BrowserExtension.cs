using System.Diagnostics;
using System.IO;
using Microsoft.Win32;

namespace Focus.Desktop.Services;

internal sealed record ExtensionTarget(string Name, string Executable, string InstallFolder, string Page)
{
    internal static readonly ExtensionTarget Chrome = new("Chrome", "chrome.exe", @"Google\Chrome", "chrome://extensions/");
    internal static readonly ExtensionTarget Edge = new("Edge", "msedge.exe", @"Microsoft\Edge", "edge://extensions/");
}

internal static class BrowserExtension
{
    internal static string? FindFolder(string applicationDirectory)
    {
        var folder = Path.Combine(applicationDirectory, "Browser");
        return File.Exists(Path.Combine(folder, "manifest.json")) && File.Exists(Path.Combine(folder, "worker.js"))
            ? folder : null;
    }

    internal static ProcessStartInfo? GetLaunchInfo(ExtensionTarget browser)
    {
        var key = $@"Software\Microsoft\Windows\CurrentVersion\App Paths\{browser.Executable}";
        var paths = new List<string>();
        foreach (var hive in new[] { Registry.CurrentUser, Registry.LocalMachine })
        {
            using var registration = hive.OpenSubKey(key);
            if (registration?.GetValue("") is string path)
                paths.Add(path.Trim('"'));
        }

        foreach (var location in new[] { Environment.SpecialFolder.LocalApplicationData,
                     Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86 })
        {
            var root = Environment.GetFolderPath(location);
            if (root.Length > 0)
                paths.Add(Path.Combine(root, browser.InstallFolder, "Application", browser.Executable));
        }
        return GetLaunchInfo(browser, paths);
    }

    internal static ProcessStartInfo? GetLaunchInfo(ExtensionTarget browser, IEnumerable<string> paths)
    {
        var executable = paths.FirstOrDefault(path => Path.IsPathFullyQualified(path)
            && string.Equals(Path.GetFileName(path), browser.Executable, StringComparison.OrdinalIgnoreCase)
            && File.Exists(path));
        if (executable is null)
            return null;

        var launch = new ProcessStartInfo(executable) { UseShellExecute = false };
        launch.ArgumentList.Add(browser.Page);
        return launch;
    }
}
