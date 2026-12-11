using System.IO;
using System.Windows;
using System.Windows.Threading;
using RdpYoneticisi.Services;
using RdpYoneticisi.UI;

namespace RdpYoneticisi;

public partial class App : System.Windows.Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        ThemeService.Apply(this, false);
        DispatcherUnhandledException += OnUiException;
        AppDomain.CurrentDomain.UnhandledException += (_, args) => Log(args.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, args) => { Log(args.Exception); args.SetObserved(); };
        var window = new MainWindow();
        MainWindow = window;
        window.Show();
    }

    private static void OnUiException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Log(e.Exception);
        MessageBox.Show("Beklenmeyen bir hata oluştu. Ayrıntılar günlük dosyasına yazıldı.\n\n" + e.Exception.Message, "RDP Yöneticisi", MessageBoxButton.OK, MessageBoxImage.Error);
        e.Handled = true;
    }

    private static void Log(Exception? exception)
    {
        if (exception is null) return;
        try
        {
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "RdpYoneticisi", "Logs");
            Directory.CreateDirectory(dir);
            File.AppendAllText(Path.Combine(dir, $"rdp-{DateTime.Today:yyyy-MM-dd}.log"), $"[{DateTime.Now:O}] {exception}\n\n");
        }
        catch { }
    }
}
