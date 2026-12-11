using System.Text.Json.Serialization;

namespace RdpYoneticisi.Models;

public enum ResolutionMode { FitToWindow, Fixed }

public sealed class ConnectionProfile
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "Yeni Bağlantı";
    public string Server { get; set; } = "";
    public int Port { get; set; } = 3389;
    public string Username { get; set; } = "";
    public string Domain { get; set; } = "";
    public string EncryptedPassword { get; set; } = "";
    public string Group { get; set; } = "Genel";
    public string Notes { get; set; } = "";
    public string ColorTag { get; set; } = "#5B8CFF";
    public ResolutionMode ResolutionMode { get; set; } = ResolutionMode.FitToWindow;
    public int DesktopWidth { get; set; } = 1920;
    public int DesktopHeight { get; set; } = 1080;
    public int ColorDepth { get; set; } = 32;
    public bool Clipboard { get; set; } = true;
    public bool Drives { get; set; }
    public bool Printers { get; set; }
    public bool Audio { get; set; } = true;
    public bool Nla { get; set; } = true;
    public bool AutoReconnect { get; set; } = true;
    public string GatewayHost { get; set; } = "";
    [JsonIgnore] public bool? IsOnline { get; set; }
    [JsonIgnore] public string DisplayAddress => Port == 3389 ? Server : $"{Server}:{Port}";

    public ConnectionProfile Clone()
    {
        var copy = (ConnectionProfile)MemberwiseClone();
        copy.Id = Guid.NewGuid();
        copy.Name += " - Kopya";
        return copy;
    }
}
