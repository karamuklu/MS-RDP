namespace RdpYoneticisi.Models;

public sealed class AppSettings
{
    public bool SidebarVisible { get; set; } = true;
    public double SidebarWidth { get; set; } = 310;
    public bool MinimizeToTray { get; set; } = true;
    public string Theme { get; set; } = "System";
    public string GitHubRepository { get; set; } = "karamuklu/MS-RDP";
}
