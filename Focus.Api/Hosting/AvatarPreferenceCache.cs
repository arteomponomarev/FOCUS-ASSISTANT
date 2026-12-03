using Focus.Application.Settings;
using Focus.Domain.Entities;
using Microsoft.Extensions.Caching.Memory;

namespace Focus.Api.Hosting;

public sealed class AvatarPreferenceCache : IDisposable
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(10);
    private readonly MemoryCache _entries = new(new MemoryCacheOptions { SizeLimit = 512 });
    private readonly SemaphoreSlim[] _stripes = Enumerable.Range(0, 32).Select(_ => new SemaphoreSlim(1)).ToArray();

    public async Task<AvatarSettings> ReadAsync(Guid account, SettingsService settings, CancellationToken ct)
    {
        var gate = LockFor(account);
        await gate.WaitAsync(ct);
        try
        {
            if (_entries.TryGetValue(account, out AvatarSettings? cached) && cached is not null)
                return cached;

            var value = await settings.GetAvatarAsync(account, ct);
            _entries.Set(account, value, new MemoryCacheEntryOptions { Size = 1, AbsoluteExpirationRelativeToNow = Lifetime });
            return value;
        }
        finally
        {
            gate.Release();
        }
    }

    public async Task<AvatarSettings> WriteAsync(Guid account, AvatarSettings input, SettingsService settings, CancellationToken ct)
    {
        var gate = LockFor(account);
        await gate.WaitAsync(ct);
        try
        {
            return await settings.SetAvatarAsync(account, input, ct);
        }
        finally
        {
            // A cancellation can occur after the database commits. Drop the old value either way.
            _entries.Remove(account);
            gate.Release();
        }
    }

    private SemaphoreSlim LockFor(Guid account) => _stripes[(int)((uint)account.GetHashCode() % _stripes.Length)];

    public void Dispose()
    {
        _entries.Dispose();
        foreach (var stripe in _stripes)
            stripe.Dispose();
    }
}
