using System.IO;
using System.Text.Json;
using Focus.Agent.Sync;

namespace Focus.Desktop.Services;

internal sealed record DesktopSettings(
    string ApiOrigin = DesktopSettings.Cloud, string DashboardOrigin = DesktopSettings.Cloud,
    bool RememberLogin = false, bool MinimizeToTray = false, bool ShowAvatar = true,
    string? AvatarFolder = null, string? VisionFolder = null, string? PythonPath = null, int CameraIndex = 0)
{
    internal const string Cloud = "https://focus-assistant-5rnu.onrender.com";
    internal const string LocalApi = "http://127.0.0.1:8080";
    internal const string LocalDashboard = "http://127.0.0.1:5173";

    internal Uri Api => AgentApi.ParseOrigin(ApiOrigin);
    internal Uri Dashboard => AgentApi.ParseOrigin(DashboardOrigin);
    internal string AvatarExecutable => Path.Combine(AvatarFolder ?? Path.Combine(AppContext.BaseDirectory, "Avatar"), "FocusAvatar.exe");

    internal CameraOptions Camera()
    {
        var folder = VisionFolder ?? Path.Combine(AppContext.BaseDirectory, "Vision");
        var embedded = Path.Combine(folder, "Python", "python.exe");
        var python = PythonPath ?? (File.Exists(embedded) ? embedded : Path.Combine(folder, ".venv", "Scripts", "python.exe"));
        var script = Path.Combine(folder, "vision.py");
        if (!File.Exists(script))
            throw new VisionSetupException("Vision files are missing. Select the folder containing vision.py in Settings.");
        if (!File.Exists(python))
            throw new VisionSetupException("Python for the camera was not found. Select a configured python.exe in Vision settings.");
        return new CameraOptions(python, script, CameraIndex, 5);
    }
}

internal sealed class VisionSetupException(string message) : Exception(message);

internal sealed class SettingsFile(string directory)
{
    internal static string DefaultDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FocusAssistant", "Desktop");

    private readonly string _path = Path.Combine(directory, "settings.json");

    internal DesktopSettings Read()
    {
        if (!File.Exists(_path))
            return new DesktopSettings();
        var value = JsonSerializer.Deserialize<DesktopSettings>(File.ReadAllText(_path)) ?? throw new JsonException();
        _ = value.Api;
        _ = value.Dashboard;
        if (value.CameraIndex is < 0 or > 15)
            throw new ArgumentOutOfRangeException(nameof(value.CameraIndex));
        return value;
    }

    internal void Write(DesktopSettings value)
    {
        _ = value.Api;
        _ = value.Dashboard;
        AtomicFile.Write(_path, JsonSerializer.SerializeToUtf8Bytes(value));
    }
}

internal static class AtomicFile
{
    internal static void Write(string path, byte[] contents)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporary = path + ".tmp";
        try
        {
            File.WriteAllBytes(temporary, contents);
            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary))
                File.Delete(temporary);
        }
    }
}
