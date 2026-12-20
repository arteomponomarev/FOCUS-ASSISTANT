using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace Focus.Desktop.Services;

internal sealed class RememberedLogin
{
    private readonly string _path;
    private readonly byte[] _origin;

    internal RememberedLogin(string directory, Uri origin)
    {
        _origin = Encoding.UTF8.GetBytes(origin.AbsoluteUri);
        _path = Path.Combine(directory, "login-" + Convert.ToHexString(SHA256.HashData(_origin)) + ".bin");
    }

    internal string? Read()
    {
        if (!File.Exists(_path))
            return null;

        var bytes = ProtectedData.Unprotect(File.ReadAllBytes(_path), _origin, DataProtectionScope.CurrentUser);
        try { return Encoding.UTF8.GetString(bytes); }
        finally { CryptographicOperations.ZeroMemory(bytes); }
    }

    internal void Write(string token)
    {
        var bytes = Encoding.UTF8.GetBytes(token);
        try { AtomicFile.Write(_path, ProtectedData.Protect(bytes, _origin, DataProtectionScope.CurrentUser)); }
        finally { CryptographicOperations.ZeroMemory(bytes); }
    }

    internal void Clear() => File.Delete(_path);
}
