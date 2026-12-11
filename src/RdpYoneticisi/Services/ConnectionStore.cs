using System.Text.Json;
using RdpYoneticisi.Models;

namespace RdpYoneticisi.Services;

public sealed class ConnectionStore
{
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

    public async Task ExportAsync(string path, IEnumerable<ConnectionProfile> connections, bool includePasswords)
    {
        var items = connections.Select(x => { var c = x.Clone(); c.Id = x.Id; c.Name = x.Name; if (!includePasswords) c.EncryptedPassword = ""; return c; }).ToList();
        await File.WriteAllTextAsync(path, JsonSerializer.Serialize(items, _json));
    }

    public async Task<List<ConnectionProfile>> ImportAsync(string path) => JsonSerializer.Deserialize<List<ConnectionProfile>>(await File.ReadAllTextAsync(path), _json) ?? [];
}
