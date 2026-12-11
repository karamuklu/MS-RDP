using System.Net.Http.Headers;
using System.Net.Http;
using System.Reflection;
using System.Text.Json;

namespace RdpYoneticisi.Services;

public sealed record UpdateInfo(bool Available, Version Current, Version? Latest, string? DownloadUrl, string? Error);

public sealed class UpdateService
{
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(10) };
    public UpdateService() => _http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("RdpYoneticisi", "1.0"));

    public async Task<UpdateInfo> CheckAsync(string repository)
    {
        var current = Assembly.GetExecutingAssembly().GetName().Version ?? new Version(1, 0);
        try
        {
            using var response = await _http.GetAsync($"https://api.github.com/repos/{repository}/releases/latest");
            response.EnsureSuccessStatusCode();
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var tag = json.RootElement.GetProperty("tag_name").GetString()?.TrimStart('v', 'V');
            var url = json.RootElement.GetProperty("html_url").GetString();
            if (!Version.TryParse(tag, out var latest)) return new(false, current, null, url, "Sürüm etiketi okunamadı.");
            return new(latest > current, current, latest, url, null);
        }
        catch (Exception ex) { return new(false, current, null, null, ex.Message); }
    }
}
