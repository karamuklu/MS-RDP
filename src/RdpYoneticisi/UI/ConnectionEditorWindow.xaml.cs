using System.Windows;
using System.Windows.Controls;
using RdpYoneticisi.Models;
using RdpYoneticisi.Services;

namespace RdpYoneticisi.UI;

public partial class ConnectionEditorWindow : Window
{
    private readonly CredentialProtector _protector;
    public ConnectionProfile Profile { get; }
    public ConnectionEditorWindow(ConnectionProfile profile, CredentialProtector protector)
    {
        InitializeComponent();
        Profile = profile;
        _protector = protector;
        NameBox.Text = profile.Name; ServerBox.Text = profile.Server; PortBox.Text = profile.Port.ToString(); UserBox.Text = profile.Username; DomainBox.Text = profile.Domain;
        PasswordBox.Password = protector.Unprotect(profile.EncryptedPassword); GroupBox.Text = profile.Group; ColorBox.Text = profile.ColorTag; NotesBox.Text = profile.Notes;
        ResolutionBox.SelectedIndex = profile.ResolutionMode == ResolutionMode.FitToWindow ? 0 : 1; WidthBox.Text = profile.DesktopWidth.ToString(); HeightBox.Text = profile.DesktopHeight.ToString();
        DepthBox.SelectedIndex = profile.ColorDepth switch { 24 => 1, 16 => 2, _ => 0 };
        ClipboardBox.IsChecked = profile.Clipboard; DrivesBox.IsChecked = profile.Drives; PrintersBox.IsChecked = profile.Printers; AudioBox.IsChecked = profile.Audio; NlaBox.IsChecked = profile.Nla; AutoReconnectBox.IsChecked = profile.AutoReconnect; GatewayBox.Text = profile.GatewayHost;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(NameBox.Text) || string.IsNullOrWhiteSpace(ServerBox.Text)) { MessageBox.Show("Ad ve Sunucu / IP alanları zorunludur.", "Eksik bilgi"); Tabs.SelectedIndex = 0; return; }
        if (!int.TryParse(PortBox.Text, out var port) || port is < 1 or > 65535) { MessageBox.Show("Port 1-65535 arasında olmalıdır.", "Geçersiz port"); return; }
        Profile.Name = NameBox.Text.Trim(); Profile.Server = ServerBox.Text.Trim(); Profile.Port = port; Profile.Username = UserBox.Text.Trim(); Profile.Domain = DomainBox.Text.Trim(); Profile.EncryptedPassword = _protector.Protect(PasswordBox.Password); Profile.Group = string.IsNullOrWhiteSpace(GroupBox.Text) ? "Genel" : GroupBox.Text.Trim(); Profile.ColorTag = ColorBox.Text.Trim(); Profile.Notes = NotesBox.Text;
        Profile.ResolutionMode = ResolutionBox.SelectedIndex == 0 ? ResolutionMode.FitToWindow : ResolutionMode.Fixed;
        Profile.DesktopWidth = int.TryParse(WidthBox.Text, out var w) ? Math.Max(640, w) : 1920; Profile.DesktopHeight = int.TryParse(HeightBox.Text, out var h) ? Math.Max(480, h) : 1080; Profile.ColorDepth = DepthBox.SelectedIndex switch { 1 => 24, 2 => 16, _ => 32 };
        Profile.Clipboard = ClipboardBox.IsChecked == true; Profile.Drives = DrivesBox.IsChecked == true; Profile.Printers = PrintersBox.IsChecked == true; Profile.Audio = AudioBox.IsChecked == true; Profile.Nla = NlaBox.IsChecked == true; Profile.AutoReconnect = AutoReconnectBox.IsChecked == true; Profile.GatewayHost = GatewayBox.Text.Trim();
        DialogResult = true;
    }
    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
