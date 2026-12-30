using System.IO.Pipes;
using System.Diagnostics;
using System.Text;
using Focus.Domain.Entities;

namespace Focus.Agent.Sync;

internal sealed class BrowserActivity(TimeProvider clock, string pipeName = BrowserActivity.PipeName) : IDisposable
{
    internal const string PipeName = "FocusAssistant.Browser.v1";
    private readonly object _gate = new();
    private bool _enabled, _capturing;
    private CancellationTokenSource? _listener;
    private string? _foreground, _domain;
    private DateTimeOffset _received;

    internal bool Enabled
    {
        get { lock (_gate) return _enabled; }
        set { lock (_gate) { _enabled = value; UpdateListener(); } }
    }

    internal void Start()
    {
        lock (_gate)
        {
            _capturing = true;
            UpdateListener();
        }
    }

    internal void Stop()
    {
        lock (_gate)
        {
            _capturing = false;
            UpdateListener();
        }
    }

    public void Dispose() => Stop();

    internal string? Read(string? process)
    {
        lock (_gate)
        {
            if (_foreground != process)
            {
                _foreground = process;
                _domain = null;
            }
            return _enabled && _capturing && clock.GetUtcNow() - _received <= TimeSpan.FromSeconds(2)
                ? _domain : null;
        }
    }

    private void UpdateListener()
    {
        if (_enabled && _capturing)
        {
            if (_listener is null)
            {
                _listener = new CancellationTokenSource();
                _ = ListenAsync(_listener.Token);
            }
            return;
        }

        _domain = _foreground = null;
        _listener?.Cancel();
        _listener?.Dispose();
        _listener = null;
    }

    private async Task ListenAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                using var pipe = new NamedPipeServerStream(pipeName, PipeDirection.InOut, 1,
                    PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                using var stop = ct.Register(pipe.Dispose);
                await pipe.WaitForConnectionAsync(ct).ConfigureAwait(false);
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
                timeout.CancelAfter(TimeSpan.FromSeconds(1));
                var token = timeout.Token;
                var browser = await ReadMessageAsync(pipe, token).ConfigureAwait(false);
                bool allowed;
                lock (_gate)
                    allowed = !ct.IsCancellationRequested && ActivityRules.IsBrowser(browser) && _foreground == browser;
                await WriteMessageAsync(pipe, allowed ? "read" : "", token).ConfigureAwait(false);
                if (!allowed)
                    continue;
                var host = await ReadMessageAsync(pipe, token).ConfigureAwait(false);
                lock (_gate)
                {
                    if (!ct.IsCancellationRequested && browser == _foreground)
                    {
                        _domain = ActivityRules.TryDomain(host, out var domain) ? domain : null;
                        _received = clock.GetUtcNow();
                    }
                }
                await WriteMessageAsync(pipe, "ok", token).ConfigureAwait(false);
            }
            catch (Exception error) when (error is IOException or OperationCanceledException or UnauthorizedAccessException or ObjectDisposedException)
            {
                if (ct.IsCancellationRequested)
                    return;
                Trace.TraceWarning("Browser pipe interrupted: {0}", error.GetType().Name);
                await Task.Delay(100).ConfigureAwait(false);
            }
        }
    }

    internal static async Task<string> ReadMessageAsync(Stream stream, CancellationToken ct)
    {
        var length = new byte[1];
        await stream.ReadExactlyAsync(length, ct).ConfigureAwait(false);
        var bytes = new byte[length[0]];
        await stream.ReadExactlyAsync(bytes, ct).ConfigureAwait(false);
        return Encoding.ASCII.GetString(bytes);
    }

    internal static async Task WriteMessageAsync(Stream stream, string value, CancellationToken ct)
    {
        var bytes = Encoding.ASCII.GetBytes(value);
        if (bytes.Length > 255)
            throw new InvalidDataException("Browser message too long.");
        await stream.WriteAsync(new byte[] { (byte)bytes.Length }, ct).ConfigureAwait(false);
        await stream.WriteAsync(bytes, ct).ConfigureAwait(false);
    }
}
