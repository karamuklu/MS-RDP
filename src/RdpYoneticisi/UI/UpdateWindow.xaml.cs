using System.Diagnostics;
using System.Windows;
using RdpYoneticisi.Services;

namespace RdpYoneticisi.UI;

public partial class UpdateWindow : Window
{
    private readonly UpdateService _service;
    private UpdateInfo? _update;
    private bool _busy;

    public UpdateWindow(UpdateService service)
    {
        InitializeComponent();
        _service = service;
        Loaded += async (_, _) => await CheckAsync();
        Closing += (_, e) => e.Cancel = _busy;
    }

    private async Task CheckAsync()
    {
        ShowState("Güncellemeler kontrol ediliyor", "Yayımlanan son sürüm sorgulanıyor.", true);
        _update = await _service.CheckAsync();
        if (_update.Error is not null)
            ShowState("Güncelleme denetlenemedi", _update.Error, false, "Tekrar dene");
        else if (_update.Available)
            ShowState($"Yeni sürüm hazır · {_update.Latest}", $"Kurulu sürüm: {_update.Current.ToString(3)}. Kurulum başladığında açık RDP oturumları kapanır.", false, "İndir ve kur");
        else
            ShowState("Uygulama güncel", $"Kurulu sürüm: {_update.Current.ToString(3)}.", false);
    }

    private async void Action_Click(object sender, RoutedEventArgs e)
    {
        if (_update is not { Available: true } update)
        {
            await CheckAsync();
            return;
        }

        ShowState("Güncelleme indiriliyor", "Kurulum dosyası indiriliyor ve SHA-256 özeti doğrulanıyor.", true);
        try
        {
            var installer = await _service.DownloadInstallerAsync(update);
            using var process = Process.Start(new ProcessStartInfo(installer, "/SP- /NORESTART") { UseShellExecute = true });
            if (process is null) throw new InvalidOperationException("Kurulum başlatılamadı.");
            _busy = false;
            DialogResult = true;
        }
        catch (Exception ex)
        {
            ShowState("Kurulum başlatılamadı", ex.Message, false, "Tekrar dene");
        }
    }

    private void ShowState(string title, string detail, bool busy, string? action = null)
    {
        _busy = busy;
        Heading.Text = title;
        Detail.Text = detail;
        Progress.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        Dismiss.IsEnabled = !busy;
        Action.Content = action;
        Action.Visibility = action is null ? Visibility.Collapsed : Visibility.Visible;
    }
}
