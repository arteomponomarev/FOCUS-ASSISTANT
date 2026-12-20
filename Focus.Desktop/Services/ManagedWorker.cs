using System.Diagnostics;

namespace Focus.Desktop.Services;

internal sealed class ManagedWorker
{
    private CancellationTokenSource? _stop;
    private Task? _task;
    private string _status = "Выключен";
    private int _discard;

    internal string Status => Volatile.Read(ref _status);
    internal bool IsRunning => _task is { IsCompleted: false };
    internal void Report(string status) => Volatile.Write(ref _status, status);

    // Lifecycle calls are serialized by the workspace. Status may be updated from a worker thread.
    internal void Start(Func<Action<string>, Func<bool>, CancellationToken, Task> run, Func<Exception, string> explain)
    {
        if (_task is not null)
            return;

        Volatile.Write(ref _discard, 0);
        Report("Подключается");
        _stop = new CancellationTokenSource();
        var token = _stop.Token;
        _task = Task.Run(async () =>
        {
            try
            {
                await run(Report, () => Volatile.Read(ref _discard) == 0, token);
                if (token.IsCancellationRequested)
                    Report("Остановлен");
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                Report("Остановлен");
            }
            catch (Exception error)
            {
                Trace.TraceWarning("Desktop worker stopped: {0}", error.GetType().Name);
                Report(explain(error));
            }
        });
    }

    internal async Task StopAsync(bool discard = false)
    {
        if (discard)
            Volatile.Write(ref _discard, 1);
        if (_stop is not null)
        {
            await _stop.CancelAsync();
            await _task!;
            _stop.Dispose();
            _stop = null;
            _task = null;
        }
        Report("Выключен");
    }
}
