using Focus.Avatar.Protocol;

namespace Focus.Agent.Sync;

// Fast local IPC reads share one server refresh. A command invalidates even a refresh already in flight.
internal sealed class AvatarSnapshots(Func<CancellationToken, Task<AvatarMessage>> fetch, TimeProvider clock,
    CancellationToken stop) : IDisposable
{
    private readonly CancellationTokenSource _lifetime = CancellationTokenSource.CreateLinkedTokenSource(stop);
    private Task<AvatarMessage>? _pending;
    private AvatarMessage? _cached;
    private long _received;
    private double _activeSeconds;

    internal async Task<AvatarMessage> ReadAsync(CancellationToken ct)
    {
        var age = clock.GetElapsedTime(_received);
        if (_cached is null || age >= TimeSpan.FromSeconds(2))
            _pending ??= fetch(_lifetime.Token);

        if (_pending is not null && (_pending.IsCompleted || _cached is null || age >= TimeSpan.FromSeconds(3)))
        {
            var pending = _pending;
            _pending = null;
            _cached = null;
            var snapshot = await pending.WaitAsync(ct);
            if (snapshot.result != "ok")
                return snapshot;
            _cached = snapshot;
            _received = clock.GetTimestamp();
            _activeSeconds = snapshot.activeSeconds;
            return snapshot;
        }

        if (_cached is { status: "Active", hasTiming: true })
            _cached.activeSeconds = _activeSeconds + age.TotalSeconds;
        return _cached!;
    }

    internal void Invalidate()
    {
        _cached = null;
        if (_pending is not null)
            _ = _pending.ContinueWith(task => { _ = task.Exception; }, TaskContinuationOptions.OnlyOnFaulted);
        _pending = null;
    }

    public void Dispose()
    {
        _lifetime.Cancel();
        Invalidate();
        _lifetime.Dispose();
    }
}
