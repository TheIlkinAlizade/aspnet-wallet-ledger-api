using System.Security.Cryptography;
using System.Text;

namespace WalletLedger.Application.Idempotency;

public static class RequestFingerprint
{
    public static string Create(params string[] parts)
    {
        var canonical = string.Concat(parts.Select(part => $"{part.Length}:{part};"));
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)));
    }
}