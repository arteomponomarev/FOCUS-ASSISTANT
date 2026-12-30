using System.Text.Json;
using Focus.Agent.Sync;
using Focus.Desktop.Services;

namespace Focus.Desktop.Tests;

public sealed class BrowserBridgeTests
{
    [Fact]
    public void NativeHostNeedsConsentAnActiveSessionAndTheForegroundBrowser()
    {
        using var browser = new BrowserActivity(TimeProvider.System);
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
    }

    private static bool Relay(params string[] messages)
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
        Assert.Equal(0, BrowserHost.Relay(input, output));
        var result = output.ToArray();
        return JsonSerializer.Deserialize<bool>(result.AsSpan(4, BitConverter.ToInt32(result)));
    }
}
