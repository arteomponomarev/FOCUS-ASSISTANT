using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Text.Json;
using Microsoft.Win32;
using Focus.Agent.Sync;
using Focus.Domain.Entities;

namespace Focus.Desktop.Services;

internal static class BrowserHost
{
    private const string Name = "com.focusassistant.browser";
    internal const string Origin = "chrome-extension://gjpdeffcnkeffanjaediaefnpacdlfeo/";

    internal static void Register(string directory)
    {
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, Name + ".json");
        var executable = Path.Combine(AppContext.BaseDirectory, "Focus.Desktop.exe");
        if (!File.Exists(executable))
            throw new FileNotFoundException("Focus.Desktop.exe");
        File.WriteAllBytes(path, JsonSerializer.SerializeToUtf8Bytes(new
        {
            name = Name,
            description = "Focus Assistant active tab",
            path = executable,
            type = "stdio",
            allowed_origins = new[] { Origin }
        }));
        foreach (var browser in new[] { @"Google\Chrome", @"Microsoft\Edge" })
        {
            using var key = Registry.CurrentUser.CreateSubKey($@"Software\{browser}\NativeMessagingHosts\{Name}");
            key.SetValue("", path);
        }
    }

    // Chromium starts this process with the extension origin as its first argument.
    internal static int Run()
    {
        using var input = Console.OpenStandardInput();
        using var output = Console.OpenStandardOutput();
        return Relay(input, output);
    }

    internal static int Relay(Stream input, Stream output, string pipeName = BrowserActivity.PipeName)
    {
        try
        {
            while (true)
            {
                var browser = Read(input);
                if (!ActivityRules.IsBrowser(browser))
                    return 1;
                using var pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut,
                    PipeOptions.Asynchronous);
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(1));
                var token = timeout.Token;
                bool allowed;
                try
                {
                    pipe.Connect(200);
                    BrowserActivity.WriteMessageAsync(pipe, browser, token).GetAwaiter().GetResult();
                    allowed = BrowserActivity.ReadMessageAsync(pipe, token).GetAwaiter().GetResult() == "read";
                }
                catch (Exception error) when (error is IOException or TimeoutException or OperationCanceledException)
                {
                    // Revocation or switching sessions may close the pipe mid-handshake.
                    allowed = false;
                }
                Write(output, allowed);
                if (allowed)
                {
                    var host = Read(input);
                    try
                    {
                        BrowserActivity.WriteMessageAsync(pipe, host, token).GetAwaiter().GetResult();
                        BrowserActivity.ReadMessageAsync(pipe, token).GetAwaiter().GetResult();
                    }
                    catch (Exception error) when (error is IOException or OperationCanceledException)
                    {
                        // The session ended during the tab query. Discard the response.
                        Trace.TraceInformation("Browser response discarded: {0}", error.GetType().Name);
                    }
                }
            }
        }
        catch (EndOfStreamException)
        {
            return 0;
        }
        catch (Exception error) when (error is IOException or JsonException or OperationCanceledException)
        {
            return 1;
        }
    }

    private static string Read(Stream input)
    {
        var header = new byte[4];
        input.ReadExactly(header);
        var length = BitConverter.ToInt32(header);
        if (length is < 2 or > 512)
            throw new InvalidDataException("Invalid native message.");
        var payload = new byte[length];
        input.ReadExactly(payload);
        return JsonSerializer.Deserialize<string>(payload) ?? "";
    }

    private static void Write(Stream output, bool allowed)
    {
        var payload = JsonSerializer.SerializeToUtf8Bytes(allowed);
        output.Write(BitConverter.GetBytes(payload.Length));
        output.Write(payload);
        output.Flush();
    }
}
