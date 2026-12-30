using System.Text.Json;
using Focus.Agent.Sync;
using Focus.Desktop.Services;

namespace Focus.Desktop.Tests;

public sealed class BrowserBridgeTests
{
    [Theory]
    [InlineData("chrome.exe", "chrome://extensions/")]
    [InlineData("msedge.exe", "edge://extensions/")]
    public void OpensOnlyTheSelectedBrowserOnItsExtensionsPage(string executable, string page)
    {
        var directory = Directory.CreateTempSubdirectory("focus browser ");
        try
        {
            var target = executable == "chrome.exe" ? ExtensionTarget.Chrome : ExtensionTarget.Edge;
            var path = Path.Combine(directory.FullName, executable);
            var other = Path.Combine(directory.FullName, "other.exe");
            File.WriteAllText(other, "");
            Assert.Null(BrowserExtension.GetLaunchInfo(target, [other, path]));
            File.WriteAllText(path, "");
            var launch = Assert.IsType<System.Diagnostics.ProcessStartInfo>(
                BrowserExtension.GetLaunchInfo(target, [other, path]));
            Assert.Equal(path, launch.FileName);
            Assert.Equal(page, Assert.Single(launch.ArgumentList));
            Assert.False(launch.UseShellExecute);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void ExtensionRequiresBothBundledFilesBesideDesktop()
    {
        var directory = Directory.CreateTempSubdirectory("focus extension ");
        try
        {
            var folder = directory.CreateSubdirectory("Browser");
            Assert.Null(BrowserExtension.FindFolder(directory.FullName));
            File.WriteAllText(Path.Combine(folder.FullName, "manifest.json"), "{}");
            Assert.Null(BrowserExtension.FindFolder(directory.FullName));
            File.WriteAllText(Path.Combine(folder.FullName, "worker.js"), "");
            Assert.Equal(folder.FullName, BrowserExtension.FindFolder(directory.FullName));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void NativeHostNeedsConsentAnActiveSessionAndTheForegroundBrowser()
    {
        var pipeName = $"FocusAssistant.Browser.Test.{Guid.NewGuid():N}";
        using var browser = new BrowserActivity(TimeProvider.System, pipeName);
        browser.Start();
        Assert.Null(browser.Read("chrome"));
        Assert.False(Relay("chrome"));

        browser.Enabled = true;
        Assert.False(Relay("msedge"));
        Assert.True(Relay("chrome", "www.youtube.com"));
        Assert.Equal("youtube.com", browser.Read("chrome"));
        Assert.Null(browser.Read("msedge"));
        Assert.True(Relay("msedge", "docs.google.com"));
        Assert.Equal("docs.google.com", browser.Read("msedge"));
        Assert.True(Relay("msedge", "docs.google.com/secret"));
        Assert.Null(browser.Read("msedge"));

        browser.Enabled = false;
        Assert.False(Relay("msedge"));
        browser.Enabled = true;
        browser.Stop();
        Assert.False(Relay("msedge"));
        bool Relay(params string[] messages)
        {
            using var input = new MemoryStream();
            foreach (var message in messages)
            {
                var bytes = JsonSerializer.SerializeToUtf8Bytes(message);
                input.Write(BitConverter.GetBytes(bytes.Length));
                input.Write(bytes);
            }
            input.Position = 0;
            using var output = new MemoryStream();
            Assert.Equal(0, BrowserHost.Relay(input, output, pipeName));
            var result = output.ToArray();
            return JsonSerializer.Deserialize<bool>(result.AsSpan(4, BitConverter.ToInt32(result)));
        }
    }
}
