using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;

namespace Focus.Desktop.Services;

internal sealed class DesktopConnection(DesktopApi api, RememberedLogin login)
{
    internal DesktopApi Api { get; } = api;
    internal bool StorageFailed { get; private set; }

    internal async Task<DesktopAccount> SignInAsync(string email, string password, bool remember, CancellationToken ct)
    {
        await Api.WaitForReadyAsync(ct);
        ConfigurePersistence(remember);
        if (!remember)
            RunStorage(login.Clear);
        return await Api.SignInAsync(email, password, ct);
    }

    internal async Task<DesktopAccount?> RestoreAsync(CancellationToken ct)
    {
        string? token = null;
        RunStorage(() => token = login.Read());
        if (string.IsNullOrEmpty(token))
            return null;
        ConfigurePersistence(true);
        try
        {
            await Api.WaitForReadyAsync(ct);
            return await Api.RestoreAsync(token, ct);
        }
        catch (Exception error) when (DesktopApi.IsUnauthorized(error))
        {
            Forget();
            return null;
        }
    }

    internal async Task SignOutAsync(CancellationToken ct)
    {
        Forget();
        await Api.Agent.SignOutAsync(ct);
    }

    internal void Forget()
    {
        Api.Agent.RefreshTokenChanged = null;
        RunStorage(login.Clear);
    }

    private void ConfigurePersistence(bool remember) =>
        Api.Agent.RefreshTokenChanged = remember ? token => RunStorage(() => login.Write(token)) : null;

    private void RunStorage(Action action)
    {
        try { action(); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or CryptographicException)
        {
            StorageFailed = true;
            Trace.TraceWarning("Windows login storage: {0}", error.GetType().Name);
        }
    }
}
