using System.Text.Json;
using System.Security.Cryptography;
using RdpYoneticisi.Models;

namespace RdpYoneticisi.Services;

public sealed class ConnectionStore
{
    private sealed record TransferPackage(int Version, byte[] Salt, byte[] Nonce, byte[] Tag, byte[] Data);
    private sealed record TransferEntry(ConnectionProfile Profile, string Password);
    public sealed record ImportResult(List<ConnectionProfile> Profiles, int UnavailablePasswords);
    private readonly string _file;
    private readonly string _backup;
    private readonly JsonSerializerOptions _json = new() { WriteIndented = true };

    public ConnectionStore()
    {
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "RdpYoneticisi");
        Directory.CreateDirectory(dir);
        _file = Path.Combine(dir, "connections.json");
        _backup = _file + ".bak";
    }

    public async Task<List<ConnectionProfile>> LoadAsync()
    {
        foreach (var path in new[] { _file, _backup })
        {
            try
            {
                if (!File.Exists(path)) continue;
                var data = JsonSerializer.Deserialize<List<ConnectionProfile>>(await File.ReadAllTextAsync(path), _json);
                if (data is not null) return data;
            }
            catch (JsonException) { }
            catch (IOException) { }
        }
        return [];
    }

    public async Task SaveAsync(IEnumerable<ConnectionProfile> connections)
    {
        var temp = _file + ".tmp";
        await File.WriteAllTextAsync(temp, JsonSerializer.Serialize(connections, _json));
        if (File.Exists(_file)) File.Copy(_file, _backup, true);
        File.Move(temp, _file, true);
        File.Copy(_file, _backup, true);
    }

    public async Task ExportAsync(string path, IEnumerable<ConnectionProfile> connections, string? transferPassphrase, CredentialProtector protector)
    {
        if (string.IsNullOrEmpty(transferPassphrase)) transferPassphrase = null;
        else if (transferPassphrase.Length < 12) throw new ArgumentException("Aktarım parolası en az 12 karakter olmalı.");
        var items = connections.Select(source =>
        {
            var copy = source.Clone();
            copy.Id = source.Id;
            copy.Name = source.Name;
            copy.EncryptedPassword = "";
            var password = transferPassphrase is null ? "" : protector.Unprotect(source.EncryptedPassword);
            if (transferPassphrase is not null && source.EncryptedPassword.Length > 0 && password.Length == 0)
                throw new CryptographicException("Kayıtlı parolalardan biri açılamadı. İlgili parolayı yeniden kaydet veya parolasız dışa aktar.");
            return new TransferEntry(copy, password);
        }).ToList();

        if (transferPassphrase is null)
        {
            await File.WriteAllTextAsync(path, JsonSerializer.Serialize(items.Select(x => x.Profile), _json));
            return;
        }

        var package = await Task.Run(() => Encrypt(items, transferPassphrase));
        await File.WriteAllTextAsync(path, JsonSerializer.Serialize(package, _json));
    }

    public async Task<ImportResult?> ImportAsync(string path, Func<string?> requestPassphrase, CredentialProtector protector)
    {
        using var document = JsonDocument.Parse(await File.ReadAllTextAsync(path));
        var root = document.RootElement;
        if (root.ValueKind == JsonValueKind.Object)
        {
            var package = root.Deserialize<TransferPackage>() ?? throw new JsonException("Aktarım paketi boş.");
            if (package.Version != 1 || package.Salt?.Length != 16 || package.Nonce?.Length != 12 ||
                package.Tag?.Length != 16 || package.Data is not { Length: > 0 })
                throw new JsonException("Aktarım paketi geçersiz veya sürümü desteklenmiyor.");
            var passphrase = requestPassphrase();
            if (passphrase is null) return null;
            var entries = await Task.Run(() => Decrypt(package, passphrase));
            var profiles = entries.Select(entry =>
            {
                if (entry?.Profile is null || entry.Password is null) throw new JsonException("Aktarım kaydı geçersiz.");
                entry.Profile.EncryptedPassword = protector.Protect(entry.Password);
                return entry.Profile;
            }).ToList();
            Validate(profiles);
            return new(profiles, 0);
        }

        var legacy = root.Deserialize<List<ConnectionProfile>>() ?? throw new JsonException("Bağlantı listesi boş.");
        Validate(legacy);
        int unavailable = 0;
        foreach (var profile in legacy)
        {
            if (!string.IsNullOrEmpty(profile.EncryptedPassword) && protector.Unprotect(profile.EncryptedPassword).Length == 0)
            {
                profile.EncryptedPassword = "";
                unavailable++;
            }
        }
        return new(legacy, unavailable);
    }

    private static void Validate(IEnumerable<ConnectionProfile> profiles)
    {
        foreach (var profile in profiles)
            if (profile is null || string.IsNullOrWhiteSpace(profile.Name) || string.IsNullOrWhiteSpace(profile.Server) ||
                profile.Port is < 1 or > 65535 || profile.Username is null || profile.Domain is null ||
                profile.Group is null || profile.GatewayHost is null || profile.EncryptedPassword is null)
                throw new JsonException("Bağlantı dosyasında eksik veya geçersiz bir kayıt var.");
    }

    private static TransferPackage Encrypt(List<TransferEntry> entries, string passphrase)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        var nonce = RandomNumberGenerator.GetBytes(12);
        var tag = new byte[16];
        var plain = JsonSerializer.SerializeToUtf8Bytes(entries);
        var data = new byte[plain.Length];
        var key = DeriveKey(passphrase, salt);
        try
        {
            using var cipher = new AesGcm(key, tag.Length);
            cipher.Encrypt(nonce, plain, data, tag);
            return new(1, salt, nonce, tag, data);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plain);
            CryptographicOperations.ZeroMemory(key);
        }
    }

    private static List<TransferEntry> Decrypt(TransferPackage package, string passphrase)
    {
        var key = DeriveKey(passphrase, package.Salt);
        var plain = new byte[package.Data.Length];
        try
        {
            using var cipher = new AesGcm(key, package.Tag.Length);
            cipher.Decrypt(package.Nonce, package.Data, package.Tag, plain);
            return JsonSerializer.Deserialize<List<TransferEntry>>(plain) ?? throw new JsonException("Aktarım paketi boş.");
        }
        catch (AuthenticationTagMismatchException)
        {
            throw new CryptographicException("Aktarım parolası yanlış veya paket değiştirilmiş. Hiçbir bağlantı aktarılmadı.");
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plain);
            CryptographicOperations.ZeroMemory(key);
        }
    }

    private static byte[] DeriveKey(string passphrase, byte[] salt) =>
        Rfc2898DeriveBytes.Pbkdf2(passphrase, salt, 600_000, HashAlgorithmName.SHA256, 32);
}
