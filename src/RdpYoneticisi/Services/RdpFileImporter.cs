using RdpYoneticisi.Models;
using System.Security.Cryptography;
using System.Text;

namespace RdpYoneticisi.Services;

public sealed class RdpFileImporter
{
    public (ConnectionProfile Profile, string? Notice) Import(string path, CredentialProtector protector)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var passwordBlob = "";
        foreach (var line in File.ReadLines(path))
        {
            var parts = line.Split(':', 3);
            if (parts.Length != 3) continue;
            var key = parts[0].Trim().TrimStart('\uFEFF');
            if (key.StartsWith("password", StringComparison.OrdinalIgnoreCase))
            {
                if (key.Equals("password 51", StringComparison.OrdinalIgnoreCase) &&
                    parts[1].Trim().Equals("b", StringComparison.OrdinalIgnoreCase))
                    passwordBlob = parts[2].Trim();
                continue;
            }
            values[key] = parts[2].Trim();
        }
        values.TryGetValue("full address", out var address);
        var host = address ?? "";
        var port = 3389;
        if (values.TryGetValue("server port", out var configuredPort) &&
            int.TryParse(configuredPort, out var explicitPort) && explicitPort is >= 1 and <= 65535)
            port = explicitPort;
        if (Uri.TryCreate("rdp://" + host, UriKind.Absolute, out var endpoint) && endpoint.Port > 0)
        {
            port = endpoint.Port;
            host = endpoint.Host.Trim('[', ']');
        }
        else host = host.Trim('[', ']');
        values.TryGetValue("username", out var username);
        values.TryGetValue("gatewayhostname", out var gateway);
        values.TryGetValue("domain", out var domain);
        username ??= "";
        var separator = username.IndexOf('\\');
        if (separator > 0)
        {
            domain = username[..separator];
            username = username[(separator + 1)..];
        }

        var profile = new ConnectionProfile
        {
            Name = Path.GetFileNameWithoutExtension(path), Server = host, Port = port,
            Username = username, Domain = domain ?? "", GatewayHost = gateway ?? ""
        };
        var notices = new List<string>();
        if (username.Length == 0) notices.Add("Dosyada kullanıcı adı kayıtlı değil. Kullanıcı adını forma gir.");
        if (passwordBlob.Length == 0)
            notices.Add("Dosyada gömülü parola yok. Windows Kimlik Bilgisi Yöneticisi’ndeki parola .rdp dosyasının parçası değildir.");
        else
        {
            try
            {
                var clear = ProtectedData.Unprotect(Convert.FromHexString(passwordBlob), null, DataProtectionScope.CurrentUser);
                try
                {
                    if (clear.Length == 0 || clear.Length % 2 != 0) throw new FormatException();
                    profile.EncryptedPassword = protector.Protect(Encoding.Unicode.GetString(clear).TrimEnd('\0'));
                }
                finally { CryptographicOperations.ZeroMemory(clear); }
                if (profile.EncryptedPassword.Length == 0) notices.Add("Dosyadaki parola boş.");
            }
            catch (Exception ex) when (ex is CryptographicException or FormatException)
            {
                notices.Add("Dosyadaki şifreli parola açılamadı. Parolayı bu Windows hesabında yeniden gir.");
            }
        }
        return (profile, notices.Count == 0 ? null : string.Join(Environment.NewLine, notices));
    }
}
