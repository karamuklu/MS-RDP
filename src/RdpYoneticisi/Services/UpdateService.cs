using System.Net.Http.Headers;
using System.Net.Http;
using System.Reflection;
using System.Text.Json;
using System.Security.Cryptography;

namespace RdpYoneticisi.Services;

public sealed record UpdateInfo(bool Available, Version Current, Version? Latest, string? DownloadUrl, string? Error, string? Digest = null);

public sealed class UpdateService
{
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(10) };
    public UpdateService() => _http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("RdpYoneticisi", "1.0"));

    public async Task<UpdateInfo> CheckAsync()
    {
        var current = Assembly.GetExecutingAssembly().GetName().Version ?? new Version(1, 0);
        try
        {
            using var response = await _http.GetAsync("https://api.github.com/repos/karamuklu/MS-RDP/releases/latest");
            response.EnsureSuccessStatusCode();
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var tag = json.RootElement.GetProperty("tag_name").GetString()?.TrimStart('v', 'V');
            if (!Version.TryParse(tag, out var latest)) return new(false, current, null, null, "Sürüm etiketi okunamadı.");
            if (latest <= current) return new(false, current, latest, null, null);
            var name = $"RdpYoneticisi-Setup-{latest}.exe";
            var url = $"https://github.com/karamuklu/MS-RDP/releases/download/v{latest}/{name}";
            foreach (var asset in json.RootElement.GetProperty("assets").EnumerateArray())
            {
                if (asset.GetProperty("browser_download_url").GetString() != url) continue;
                var digest = asset.GetProperty("digest").GetString();
                if (digest is { Length: 71 } && digest.StartsWith("sha256:", StringComparison.Ordinal) &&
                    digest[7..].All(Uri.IsHexDigit))
                    return new(true, current, latest, url, null, digest[7..]);
            }
            return new(false, current, latest, null, "Doğrulanabilir kurulum dosyası henüz hazır değil.");
        }
        catch (Exception ex) { return new(false, current, null, null, ex.Message); }
    }

    public async Task<string> DownloadInstallerAsync(UpdateInfo update)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(10));
        using var response = await _http.GetAsync(update.DownloadUrl!, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
        response.EnsureSuccessStatusCode();
        var path = Path.Combine(Path.GetTempPath(), $"RdpYoneticisi-Setup-{Guid.NewGuid():N}.exe");
        try
        {
            await using (var file = new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
            {
                await response.Content.CopyToAsync(file, timeout.Token);
                file.Position = 0;
                var hash = Convert.ToHexString(await SHA256.HashDataAsync(file, timeout.Token));
                if (!hash.Equals(update.Digest, StringComparison.OrdinalIgnoreCase))
                    throw new IOException("Kurulum dosyasının SHA-256 doğrulaması başarısız.");
            }
            return path;
        }
        catch
        {
            File.Delete(path);
            throw;
        }
    }
}
