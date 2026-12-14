using System.IO;
using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Windows;
using System.Windows.Threading;
using RdpYoneticisi.Services;
using RdpYoneticisi.UI;

namespace RdpYoneticisi;

public partial class App : System.Windows.Application
{
    private Mutex? _instanceMutex;
    private EventWaitHandle? _showWindowSignal;
    private RegisteredWaitHandle? _showWindowWait;
    private MemoryMappedFile? _instanceOwner;
    private bool _ownsInstance;
    private readonly CancellationTokenSource _vpnRequests = new();

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        using var identity = WindowsIdentity.GetCurrent();
        var instanceName = $@"Local\MKA-RDP-{identity.User?.Value}";
        _showWindowSignal = new EventWaitHandle(false, EventResetMode.AutoReset, instanceName + "-show");
        _instanceMutex = new Mutex(false, instanceName);
        try { _ownsInstance = _instanceMutex.WaitOne(0); }
        catch (AbandonedMutexException) { _ownsInstance = true; }
        if (!_ownsInstance)
        {
            GrantForegroundToOwner(instanceName);
            _showWindowSignal.Set();
            Shutdown();
            return;
        }
        _instanceOwner = MemoryMappedFile.CreateNew(instanceName + "-owner", sizeof(int));
        using (var owner = _instanceOwner.CreateViewAccessor()) owner.Write(0, Environment.ProcessId);

        ThemeService.Apply(this, false);
        DispatcherUnhandledException += OnUiException;
        AppDomain.CurrentDomain.UnhandledException += (_, args) => Log(args.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, args) => { Log(args.Exception); args.SetObserved(); };
        var window = new MainWindow();
        MainWindow = window;
        window.Show();
        _ = ReceiveVpnRequests(window, identity.User!.Value, _vpnRequests.Token);
        _showWindowWait = ThreadPool.RegisterWaitForSingleObject(_showWindowSignal,
            (_, _) => Dispatcher.BeginInvoke(new Action(window.RestoreFromTray)),
            null, Timeout.Infinite, executeOnlyOnce: false);
    }

    private static async Task ReceiveVpnRequests(MainWindow window, string user, CancellationToken stopping)
    {
        while (!stopping.IsCancellationRequested)
        {
            try
            {
                using var pipe = new System.IO.Pipes.NamedPipeServerStream(
                    $"MKA-RDP-VPN-v1-{user}", System.IO.Pipes.PipeDirection.InOut, 1,
                    System.IO.Pipes.PipeTransmissionMode.Byte,
                    System.IO.Pipes.PipeOptions.Asynchronous | System.IO.Pipes.PipeOptions.CurrentUserOnly);
                await pipe.WaitForConnectionAsync(stopping).ConfigureAwait(false);
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stopping);
                timeout.CancelAfter(TimeSpan.FromSeconds(12));
                var payload = new byte[16];
                await pipe.ReadExactlyAsync(payload, timeout.Token).ConfigureAwait(false);
                var id = new Guid(payload);
                byte result = await window.Dispatcher.InvokeAsync(
                    () => window.OpenFromVpn(id), DispatcherPriority.Normal, timeout.Token);
                await pipe.WriteAsync(new[] { result }, timeout.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (stopping.IsCancellationRequested) { return; }
            catch (OperationCanceledException) { }
            catch (IOException) { await Task.Delay(100).ConfigureAwait(false); }
            catch (Exception error) { Log(error); await Task.Delay(250).ConfigureAwait(false); }
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _vpnRequests.Cancel();
        _showWindowWait?.Unregister(null);
        _showWindowSignal?.Dispose();
        _instanceOwner?.Dispose();
        if (_ownsInstance) _instanceMutex?.ReleaseMutex();
        _instanceMutex?.Dispose();
        base.OnExit(e);
    }

    private static void GrantForegroundToOwner(string instanceName)
    {
        try
        {
            using var mapping = MemoryMappedFile.OpenExisting(instanceName + "-owner", MemoryMappedFileRights.Read);
            using var view = mapping.CreateViewAccessor(0, sizeof(int), MemoryMappedFileAccess.Read);
            var pid = view.ReadInt32(0);
            if (pid > 0) AllowSetForegroundWindow((uint)pid);
        }
        catch (IOException) { /* İlk pencere açılırken sinyal yine kuyrukta kalır. */ }
        catch (UnauthorizedAccessException) { }
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AllowSetForegroundWindow(uint processId);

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
