using MSTSCLib;
using System.Windows;
using System.Windows.Controls;
using AxMSTSCLib;
using RdpYoneticisi.Models;
using RdpYoneticisi.Services;

namespace RdpYoneticisi.UI;

public partial class RdpSessionView : System.Windows.Controls.UserControl, IDisposable
{
    private readonly ConnectionProfile _profile;
    private readonly CredentialProtector _protector;
    private readonly AxMsRdpClient10NotSafeForScripting _client = new();
    private bool _initialized;
    private bool _disposing;
    private bool _reconnectPending;
    private bool _disconnectPending;
    public event EventHandler<string>? StateChanged;
    public ConnectionProfile Profile => _profile;
    public bool IsConnected { get; private set; }

    public RdpSessionView(ConnectionProfile profile, CredentialProtector protector)
    {
        InitializeComponent();
        _profile = profile;
        _protector = protector;
        Loaded += (_, _) =>
        {
            if (!_initialized && !_disposing)
                Dispatcher.BeginInvoke(new Action(() => { if (!_initialized && !_disposing) Connect(); }));
        };
        SizeChanged += (_, _) => ResizeDesktop();
    }

    private void EnsureInitialized()
    {
        if (_initialized) return;
        _client.BeginInit();
        _client.Dock = System.Windows.Forms.DockStyle.Fill;
        RdpHost.Child = _client;
        _client.EndInit();
        _client.OnConnected += (_, _) => Dispatcher.Invoke(() =>
        {
            if (!_disposing && !_disconnectPending) SetState("Bağlandı", false);
        });
        _client.OnDisconnected += (_, e) => Dispatcher.Invoke(() => OnDisconnected(e.discReason));
        _initialized = true;
    }

    public void Connect(bool savedOnly = false)
    {
        if (_disposing || _disconnectPending) return;
        var stage = "ActiveX bileşenini hazırlama";
        try
        {
            EnsureInitialized();
            if (_client.Connected != 0) return;
            SetState("Bağlanıyor", true, $"{_profile.DisplayAddress} sunucusuna bağlantı kuruluyor…");
            stage = "Sunucu ve görüntü ayarları";
            var ocx = _client.GetOcx();
            var rdp = (IMsRdpClient10)ocx;
            rdp.Server = _profile.Server;
            rdp.UserName = _profile.Username;
            rdp.Domain = _profile.Domain;
            rdp.DesktopWidth = _profile.ResolutionMode == ResolutionMode.Fixed ? _profile.DesktopWidth : Math.Max(800, (int)ActualWidth);
            rdp.DesktopHeight = _profile.ResolutionMode == ResolutionMode.Fixed ? _profile.DesktopHeight : Math.Max(600, (int)ActualHeight);
            rdp.ColorDepth = _profile.ColorDepth;
            stage = "RDP güvenlik ve yönlendirme ayarları";
            var advanced = rdp.AdvancedSettings9;
            advanced.RDPPort = _profile.Port;
            advanced.EnableCredSspSupport = _profile.Nla;
            advanced.SmartSizing = _profile.ResolutionMode == ResolutionMode.FitToWindow;
            advanced.RedirectClipboard = _profile.Clipboard;
            advanced.RedirectDrives = _profile.Drives;
            advanced.RedirectPrinters = _profile.Printers;
            advanced.AudioRedirectionMode = _profile.Audio ? 0u : 2u;
            advanced.EnableAutoReconnect = _profile.AutoReconnect;
            if (!string.IsNullOrWhiteSpace(_profile.GatewayHost))
            {
                stage = "RD Gateway ayarları";
                var transport = rdp.TransportSettings4;
                transport.GatewayHostname = _profile.GatewayHost;
                transport.GatewayUsageMethod = 1u;
                transport.GatewayProfileUsageMethod = 1u;
                transport.GatewayCredsSource = 0u;
            }
            stage = "Kayıtlı kimlik bilgilerini hazırlama";
            var password = _protector.Unprotect(_profile.EncryptedPassword);
            if (savedOnly)
            {
                if (string.IsNullOrWhiteSpace(_profile.Username) || string.IsNullOrEmpty(password))
                {
                    SetState("Kayıtlı bilgiler eksik", true, "Bağlantıyı düzenleyip kullanıcı adını ve parolayı kaydet.", true);
                    return;
                }
                var credentials = (IMsRdpClientNonScriptable5)ocx;
                credentials.PromptForCredentials = false;
                credentials.AllowPromptingForCredentials = false;
            }
            ((IMsTscNonScriptable)ocx).ClearTextPassword = password;
            stage = "RDP bağlantısını başlatma";
            rdp.Connect();
        }
        catch (Exception ex)
        {
            var cause = ex.GetBaseException();
            SetState("Bağlantı kurulamadı", true, $"{stage} · 0x{cause.HResult:X8}\n{cause.Message}", true);
        }
    }

    private void ResizeDesktop()
    {
        if (!_initialized || _profile.ResolutionMode != ResolutionMode.FitToWindow || ActualWidth < 100 || ActualHeight < 100) return;
        try { dynamic rdp = _client; rdp.UpdateSessionDisplaySettings((uint)ActualWidth, (uint)ActualHeight, (uint)ActualWidth, (uint)ActualHeight, 0u, 100u, 100u); } catch { }
    }

    private void OnDisconnected(int reason)
    {
        if (_disposing) return;
        if (_disconnectPending)
        {
            _disconnectPending = false;
            SetState("Bağlantı kesildi", true, "Oturum bağlantısı kapatıldı.", true);
            return;
        }
        if (_reconnectPending)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (_disposing || !_reconnectPending) return;
                _reconnectPending = false;
                Connect(savedOnly: true);
            }));
            return;
        }
        int extended = 0;
        try { extended = (int)((IMsRdpClient10)_client.GetOcx()).ExtendedDisconnectReason; } catch { }
        var message = DisconnectReasonTranslator.Translate(reason, extended);
        SetState("Bağlantı koptu", true, $"{message}\nRDP kodu: {reason} · Ayrıntı: {extended}", true);
    }

    private void SetState(string state, bool overlay, string? message = null, bool reconnect = false)
    {
        IsConnected = state == "Bağlandı";
        StatusTitle.Text = state;
        StatusMessage.Text = message ?? "";
        StatusOverlay.Visibility = overlay ? Visibility.Visible : Visibility.Collapsed;
        RdpHost.Visibility = reconnect ? Visibility.Collapsed : Visibility.Visible;
        ReconnectButton.Visibility = reconnect ? Visibility.Visible : Visibility.Collapsed;
        StateChanged?.Invoke(this, state);
    }

    private void Reconnect_Click(object sender, RoutedEventArgs e) => ReconnectWithSavedCredentials();

    public void ReconnectWithSavedCredentials()
    {
        if (_disposing || _reconnectPending || _disconnectPending) return;
        try
        {
            if (string.IsNullOrWhiteSpace(_profile.Username) || string.IsNullOrEmpty(_protector.Unprotect(_profile.EncryptedPassword)))
            {
                var connected = _initialized && _client.Connected != 0;
                if (connected)
                    MessageBox.Show("Yeniden bağlanmak için bağlantıda kullanıcı adını ve parolayı kaydet.", "Kayıtlı bilgiler eksik");
                else
                    SetState("Kayıtlı bilgiler eksik", true, "Bağlantıyı düzenleyip kullanıcı adını ve parolayı kaydet.", true);
                return;
            }
            if (!_initialized || _client.Connected == 0)
            {
                Connect(savedOnly: true);
                return;
            }
            _reconnectPending = true;
            _client.Disconnect();
        }
        catch (Exception ex)
        {
            _reconnectPending = false;
            MessageBox.Show(ex.GetBaseException().Message, "Yeniden bağlanılamadı");
        }
    }

    public void ToggleFullScreen()
    {
        if (!_initialized) return;
        try { dynamic rdp = _client; rdp.FullScreen = !rdp.FullScreen; } catch { }
    }

    public void DisconnectByUser()
    {
        if (_disposing || _disconnectPending) return;
        _reconnectPending = false;
        try
        {
            if (!_initialized || _client.Connected == 0)
            {
                SetState("Bağlantı kesildi", true, "Açık bağlantı yok.", true);
                return;
            }
            _disconnectPending = true;
            SetState("Bağlantı kesiliyor", true, "RDP bileşeninden kapanış bekleniyor…");
            _client.Disconnect();
        }
        catch (Exception ex)
        {
            _disconnectPending = false;
            SetState("Bağlantı kesilemedi", true, ex.GetBaseException().Message);
        }
    }

    public void Dispose()
    {
        _disposing = true;
        _reconnectPending = false;
        try
        {
            if (!_disconnectPending && _initialized && _client.Connected != 0) _client.Disconnect();
        }
        catch (System.Runtime.InteropServices.COMException) { }
        catch (InvalidOperationException) { }
        finally
        {
            RdpHost.Child = null;
            _client.Dispose();
        }
    }
}
