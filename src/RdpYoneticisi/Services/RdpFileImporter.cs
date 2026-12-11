using RdpYoneticisi.Models;

namespace RdpYoneticisi.Services;

public sealed class RdpFileImporter
{
    public ConnectionProfile Import(string path)
    {
        var values = File.ReadAllLines(path)
            .Select(line => line.Split(new[] { ':' }, 3))
            .Where(parts => parts.Length == 3)
            .ToDictionary(parts => parts[0].Trim(), parts => parts[2].Trim(), StringComparer.OrdinalIgnoreCase);
        values.TryGetValue("full address", out var address);
        var host = address ?? "";
        var port = 3389;
        var split = host.LastIndexOf(':');
        if (split > 0 && int.TryParse(host[(split + 1)..], out var parsed)) { port = parsed; host = host[..split]; }
        values.TryGetValue("username", out var username);
        values.TryGetValue("gatewayhostname", out var gateway);
        return new ConnectionProfile { Name = Path.GetFileNameWithoutExtension(path), Server = host, Port = port, Username = username ?? "", GatewayHost = gateway ?? "" };
    }
}
