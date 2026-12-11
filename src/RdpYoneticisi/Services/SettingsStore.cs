using System.Text.Json;
using RdpYoneticisi.Models;

namespace RdpYoneticisi.Services;

public sealed class SettingsStore
{
    private readonly string _file;
    public SettingsStore()
    {
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "RdpYoneticisi");
        Directory.CreateDirectory(dir);
        _file = Path.Combine(dir, "settings.json");
    }
    public AppSettings Load()
    {
        try { return File.Exists(_file) ? JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(_file)) ?? new() : new(); }
        catch { return new(); }
    }
    public void Save(AppSettings settings) => File.WriteAllText(_file, JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true }));
}
