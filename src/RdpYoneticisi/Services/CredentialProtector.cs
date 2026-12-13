using System.Security.Cryptography;
using System.Text;

namespace RdpYoneticisi.Services;

public sealed class CredentialProtector
{
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("RdpYoneticisi.v1");
    public string Protect(string plainText) => string.IsNullOrEmpty(plainText) ? "" : Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(plainText), Entropy, DataProtectionScope.CurrentUser));
    public string Unprotect(string cipherText)
    {
        if (string.IsNullOrWhiteSpace(cipherText)) return "";
        try { return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(cipherText), Entropy, DataProtectionScope.CurrentUser)); }
        catch (Exception ex) when (ex is CryptographicException or FormatException) { return ""; }
    }
}
