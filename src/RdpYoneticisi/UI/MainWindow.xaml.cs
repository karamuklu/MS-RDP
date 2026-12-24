using Microsoft.Win32;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using RdpYoneticisi.Models;
using RdpYoneticisi.Services;

namespace RdpYoneticisi.UI;

public partial class MainWindow : Window
{
    private readonly ObservableCollection<ConnectionProfile> _connections = [];
    private readonly ConnectionStore _store = new();
    private readonly SettingsStore _settingsStore = new();
    private readonly CredentialProtector _protector = new();
    private readonly PingService _ping = new();
    private readonly RdpSessionManager _sessions = new();
    private readonly UpdateService _updates = new();
    private readonly AppSettings _settings;
    private readonly System.Windows.Forms.NotifyIcon _tray;
    private bool _allowClose;
    private bool _manualDark;
    private bool _connectionsLoaded;

    public MainWindow()
    {
        InitializeComponent();
        _settings = _settingsStore.Load();
        _manualDark = _settings.Theme == "Dark";
        ThemeService.Apply(Application.Current, _manualDark);
        _settings.SidebarWidth = double.IsFinite(_settings.SidebarWidth) ? Math.Clamp(_settings.SidebarWidth, 200, 520) : 310;
        SetSidebarVisibility(_settings.SidebarVisible);
        _tray = new System.Windows.Forms.NotifyIcon { Text = Title, Visible = true, Icon = System.Drawing.SystemIcons.Application };
        _tray.DoubleClick += (_, _) => Dispatcher.Invoke(RestoreFromTray);
        var menu = new System.Windows.Forms.ContextMenuStrip();
        menu.Items.Add("Göster", null, (_, _) => Dispatcher.Invoke(RestoreFromTray));
        menu.Items.Add("Çıkış", null, (_, _) => Dispatcher.Invoke(ExitApplication));
        _tray.ContextMenuStrip = menu;
        Loaded += async (_, _) => { _connections.Clear(); foreach (var item in await _store.LoadAsync()) _connections.Add(item); _connectionsLoaded = true; RefreshTree(); _ = RefreshPingsAsync(); };
    }

    private void RefreshTree()
    {
        var selectedId = (ConnectionTree.SelectedItem as TreeViewItem)?.Tag is ConnectionProfile selected ? selected.Id : Guid.Empty;
        var expanded = ConnectionTree.Items.OfType<TreeViewItem>().ToDictionary(item => (string)item.Tag, item => item.IsExpanded);
        AllConnectionsFilter.Content = $"Tüm bağlantılar · {_connections.Count}";
        ActiveConnectionsFilter.Content = $"Aktif oturumlar · {_connections.Count(c => IsSessionConnected(c.Id))}";
        ConnectionTree.Items.Clear();
        var filter = SearchBox.Text.Trim();
        var items = _connections.Where(c => string.IsNullOrEmpty(filter) || c.Name.Contains(filter, StringComparison.CurrentCultureIgnoreCase) || c.Server.Contains(filter, StringComparison.OrdinalIgnoreCase));
        if (ActiveConnectionsFilter.IsChecked == true) items = items.Where(c => IsSessionConnected(c.Id));
        foreach (var group in items.GroupBy(c => string.IsNullOrWhiteSpace(c.Group) ? "Genel" : c.Group).OrderBy(g => g.Key))
        {
            var heading = new TextBlock { Text = $"{group.Key}  ·  {group.Count()}", FontWeight = FontWeights.SemiBold };
            var root = new TreeViewItem { Header = heading, Tag = group.Key, IsExpanded = filter.Length > 0 || !expanded.TryGetValue(group.Key, out var open) || open, Padding = new Thickness(6, 5, 4, 5) };
            ConnectionTree.Items.Add(root);
            foreach (var profile in group.OrderBy(c => c.Name))
            {
                var node = CreateConnectionNode(profile);
                root.Items.Add(node);
                if (profile.Id == selectedId) node.IsSelected = true;
            }
        }
    }

    private bool IsSessionConnected(Guid id) => _sessions.Sessions.TryGetValue(id, out var session) && session.IsConnected;

    private void ConnectionScope_Changed(object sender, RoutedEventArgs e)
    {
        if (ConnectionTree is not null && _connectionsLoaded) RefreshTree();
    }

    private TreeViewItem CreateConnectionNode(ConnectionProfile profile)
    {
        var connected = IsSessionConnected(profile.Id);
        var monitor = new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse("M 1,1 H 14 V 10 H 1 Z M 7.5,10 V 13 M 4,13 H 11"),
            Stretch = Stretch.Uniform, Width = 14, Height = 14, StrokeThickness = 1.5,
            Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center
        };
        monitor.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, connected ? "ConnectedBrush" : "MutedBrush");
        if (connected)
            monitor.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "ConnectedBrush");
        var title = new TextBlock { Text = profile.Name, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis };
        var address = new TextBlock { Text = profile.DisplayAddress, FontSize = 11, Foreground = (Brush)FindResource("MutedBrush") };
        var text = new StackPanel(); text.Children.Add(title); text.Children.Add(address);
        var panel = new DockPanel();
        DockPanel.SetDock(monitor, Dock.Left);
        panel.Children.Add(monitor);
        if (connected)
        {
            var badge = new TextBlock { Text = "Bağlı", FontSize = 11, FontWeight = FontWeights.SemiBold, Margin = new Thickness(7, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            badge.SetResourceReference(TextBlock.ForegroundProperty, "ConnectedBrush");
            DockPanel.SetDock(badge, Dock.Right);
            panel.Children.Add(badge);
            title.SetResourceReference(TextBlock.ForegroundProperty, "ConnectedBrush");
        }
        panel.Children.Add(text);
        var node = new TreeViewItem { Header = panel, Tag = profile, ToolTip = string.IsNullOrWhiteSpace(profile.Notes) ? profile.DisplayAddress : profile.Notes, Style = (Style)FindResource("ConnectionCard") };
        node.PreviewMouseMove += ConnectionNode_MouseMove;
        var menu = new ContextMenu();
        menu.Items.Add(Menu("Bağlan", (_, _) => OpenSession(profile)));
        menu.Items.Add(Menu("Düzenle", async (_, _) => await EditAsync(profile)));
        menu.Items.Add(Menu("Çoğalt", async (_, _) => { _connections.Add(profile.Clone()); await SaveAndRefreshAsync(); }));
        menu.Items.Add(new Separator());
        var move = new MenuItem { Header = "Gruba taşı" };
        foreach (var group in _connections.Select(c => c.Group).Where(g => !string.IsNullOrWhiteSpace(g)).Distinct().Order()) move.Items.Add(Menu(group, async (_, _) => { profile.Group = group; await SaveAndRefreshAsync(); }));
        menu.Items.Add(move);
        menu.Items.Add(Menu("Sil", async (_, _) => await DeleteAsync(profile)));
        node.ContextMenu = menu;
        return node;
    }

    private static MenuItem Menu(string text, RoutedEventHandler action) { var item = new MenuItem { Header = text }; item.Click += action; return item; }

    private async Task RefreshPingsAsync()
    {
        foreach (var profile in _connections) profile.IsOnline = await _ping.IsReachableAsync(profile);
        RefreshTree();
    }

    private void ConnectionTree_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if ((e.OriginalSource as DependencyObject)?.FindAncestor<TreeViewItem>()?.Tag is ConnectionProfile profile) OpenSession(profile);
    }

    private void OpenSession(ConnectionProfile profile)
    {
        var existing = SessionTabs.Items.OfType<TabItem>().FirstOrDefault(t => t.Tag is ConnectionProfile p && p.Id == profile.Id);
        if (existing is not null) { SessionTabs.SelectedItem = existing; return; }
        var view = _sessions.GetOrCreate(profile, _protector);
        var dot = new System.Windows.Shapes.Ellipse { Width = 8, Height = 8, Fill = Brushes.Goldenrod, Margin = new Thickness(0, 0, 7, 0) };
        var label = new TextBlock { Text = profile.Name, VerticalAlignment = VerticalAlignment.Center };
        var close = new Button { Content = "×", Width = 24, Height = 22, Padding = new Thickness(0), Margin = new Thickness(7, 0, 0, 0), ToolTip = "Oturumu kapat" };
        AutomationProperties.SetName(close, $"{profile.Name} oturumunu kapat");
        var refresh = new Button { Content = "↻", Width = 24, Height = 22, Padding = new Thickness(0), Margin = new Thickness(7, 0, 0, 0), ToolTip = "Kayıtlı bilgilerle yeniden bağlan" };
        AutomationProperties.SetName(refresh, $"{profile.Name} oturumuna yeniden bağlan");
        var grip = new StackPanel { Orientation = Orientation.Horizontal, Background = Brushes.Transparent };
        grip.Children.Add(dot);
        grip.Children.Add(label);
        var header = new StackPanel { Orientation = Orientation.Horizontal };
        header.Children.Add(grip);
        header.Children.Add(refresh);
        header.Children.Add(close);
        var tab = new TabItem { Header = header, Content = view, Tag = profile, AllowDrop = true };
        var sessionMenu = new ContextMenu();
        sessionMenu.Items.Add(Menu("Bağlantıyı kes", (_, _) => view.DisconnectByUser()));
        sessionMenu.Items.Add(Menu("Yeniden bağlan", (_, _) =>
        {
            SessionTabs.SelectedItem = tab;
            view.ReconnectWithSavedCredentials();
        }));
        sessionMenu.Items.Add(Menu("Sekmeyi kapat", (_, _) => CloseTab(tab)));
        header.ContextMenu = sessionMenu;
        refresh.Click += (_, e) =>
        {
            e.Handled = true;
            SessionTabs.SelectedItem = tab;
            view.ReconnectWithSavedCredentials();
        };
        Point? dragStart = null;
        grip.PreviewMouseLeftButtonDown += (_, e) => dragStart = e.GetPosition(SessionTabs);
        grip.PreviewMouseLeftButtonUp += (_, _) => dragStart = null;
        grip.MouseLeave += (_, _) => dragStart = null;
        grip.PreviewMouseMove += (_, e) =>
        {
            if (e.LeftButton != MouseButtonState.Pressed || dragStart is not Point start) return;
            var position = e.GetPosition(SessionTabs);
            if (Math.Abs(position.X - start.X) < SystemParameters.MinimumHorizontalDragDistance &&
                Math.Abs(position.Y - start.Y) < SystemParameters.MinimumVerticalDragDistance) return;
            dragStart = null;
            DragDrop.DoDragDrop(grip, tab, DragDropEffects.Move);
        };
        close.Click += (_, e) => { e.Handled = true; CloseTab(tab); };
        view.StateChanged += (_, state) =>
        {
            dot.Fill = view.IsConnected ? Brushes.LimeGreen : state == "Bağlanıyor" ? Brushes.Goldenrod : Brushes.IndianRed;
            StatusText.Text = $"{profile.Name}: {state}";
            RefreshTree();
        };
        SessionTabs.Items.Add(tab); SessionTabs.SelectedItem = tab; EmptyState.Visibility = Visibility.Collapsed;
    }

    private void CloseTab(TabItem tab)
    {
        if (!SessionTabs.Items.Contains(tab)) return;
        if (tab.Tag is ConnectionProfile p) _sessions.Remove(p.Id);
        SessionTabs.Items.Remove(tab);
        RefreshTree();
        EmptyState.Visibility = SessionTabs.Items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (SessionTabs.Items.Count == 0) StatusText.Text = "Hazır";
    }

    private async void NewConnection_Click(object sender, RoutedEventArgs e)
    {
        var profile = new ConnectionProfile();
        var editor = new ConnectionEditorWindow(profile, _protector) { Owner = this };
        if (editor.ShowDialog() == true) { _connections.Add(profile); await SaveAndRefreshAsync(); }
    }

    private async Task EditAsync(ConnectionProfile profile)
    {
        var editor = new ConnectionEditorWindow(profile, _protector) { Owner = this };
        if (editor.ShowDialog() == true) await SaveAndRefreshAsync();
    }

    private async Task DeleteAsync(ConnectionProfile profile)
    {
        if (MessageBox.Show($"'{profile.Name}' bağlantısı silinsin mi?", "Bağlantıyı sil", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        _connections.Remove(profile); _sessions.Remove(profile.Id); await SaveAndRefreshAsync();
    }

    private async Task SaveAndRefreshAsync() { await _store.SaveAsync(_connections); RefreshTree(); }
    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e) => RefreshTree();

    private void ToggleSidebar_Click(object sender, RoutedEventArgs e) => ToggleSidebar();
    private void ToggleSidebar()
    {
        var show = !_settings.SidebarVisible;
        SetSidebarVisibility(show);
        Sidebar.BeginAnimation(OpacityProperty, show ? new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(150)) { FillBehavior = FillBehavior.Stop } : null);
        _settings.SidebarVisible = show;
        _settingsStore.Save(_settings);
    }

    private void SetSidebarVisibility(bool show)
    {
        SidebarColumn.MinWidth = show ? 200 : 0;
        SidebarColumn.Width = new GridLength(show ? _settings.SidebarWidth : 0);
        Sidebar.Visibility = SidebarSplitter.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        SidebarToggle.Content = show ? "Paneli gizle" : "Paneli göster";
    }

    private void GridSplitter_DragCompleted(object sender, System.Windows.Controls.Primitives.DragCompletedEventArgs e)
    {
        if (!e.Canceled) SaveSidebarWidth();
    }

    private void SidebarSplitter_KeyUp(object sender, KeyEventArgs e)
    {
        if (e.Key is Key.Left or Key.Right) SaveSidebarWidth();
    }

    private void SaveSidebarWidth()
    {
        if (!_settings.SidebarVisible) return;
        _settings.SidebarWidth = Math.Clamp(SidebarColumn.Width.Value, 200, 520);
        _settingsStore.Save(_settings);
    }

    private void Window_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.B && Keyboard.Modifiers == ModifierKeys.Control) { ToggleSidebar(); e.Handled = true; }
        if (e.Key == Key.F11 && SessionTabs.SelectedItem is TabItem { Content: RdpSessionView view }) { view.ToggleFullScreen(); e.Handled = true; }
    }

    private void CheckUpdates_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new UpdateWindow(_updates) { Owner = this };
        if (dialog.ShowDialog() == true) ExitApplication();
    }

    private async void ImportJson_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = "Bağlantı paketi (*.json)|*.json" };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            var result = await _store.ImportAsync(dialog.FileName, () => RequestTransferPassphrase(false), _protector);
            if (result is null) return;
            var existingIds = _connections.Select(connection => connection.Id).ToHashSet();
            var added = result.Profiles.Where(connection => existingIds.Add(connection.Id)).ToList();
            if (added.Count > 0)
            {
                await _store.SaveAsync(_connections.Concat(added));
                foreach (var connection in added) _connections.Add(connection);
                RefreshTree();
            }
            var message = $"{added.Count} bağlantı aktarıldı. {result.Profiles.Count - added.Count} mevcut kayıt atlandı.";
            if (result.UnavailablePasswords > 0)
                message += $"\n{result.UnavailablePasswords} eski parola bu Windows hesabında açılamadı. Parolaları yeniden gir.";
            MessageBox.Show(this, message, "İçe aktarma tamamlandı");
        }
        catch (Exception ex) { MessageBox.Show("Dosya içe aktarılamadı:\n" + ex.Message, "İçe aktarma", MessageBoxButton.OK, MessageBoxImage.Error); }
    }
    private async void ExportJson_Click(object sender, RoutedEventArgs e)
    {
        var include = MessageBox.Show(this,
            "Kayıtlı parolalar da paylaşılsın mı?\n\nEvet: Bütün paket ayrı bir aktarım parolasıyla şifrelenir.\nHayır: Bağlantılar parolasız aktarılır.",
            "Bağlantıları dışa aktar", MessageBoxButton.YesNoCancel, MessageBoxImage.Question, MessageBoxResult.No);
        if (include == MessageBoxResult.Cancel) return;
        var passphrase = include == MessageBoxResult.Yes ? RequestTransferPassphrase(true) : null;
        if (include == MessageBoxResult.Yes && passphrase is null) return;
        var dialog = new SaveFileDialog { Filter = "Bağlantı paketi (*.json)|*.json", FileName = "rdp-baglantilari.json" };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            await _store.ExportAsync(dialog.FileName, _connections, passphrase, _protector);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Dışa aktarma başarısız", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private string? RequestTransferPassphrase(bool creating)
    {
        var dialog = new Window
        {
            Owner = this, Title = "Aktarım parolası", Width = 420, SizeToContent = SizeToContent.Height,
            ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterOwner
        };
        var panel = new StackPanel { Margin = new Thickness(18) };
        panel.Children.Add(new TextBlock
        {
            Text = creating ? "En az 12 karakterlik bir aktarım parolası belirle. Parolayı dosyadan ayrı bir kanalla paylaş."
                : "Bu paketi hazırlayan kişinin belirlediği aktarım parolasını gir.",
            TextWrapping = TextWrapping.Wrap
        });
        var password = new PasswordBox { Margin = new Thickness(0, 10, 0, 10), Padding = new Thickness(8) };
        AutomationProperties.SetName(password, "Aktarım parolası");
        panel.Children.Add(password);
        var confirm = new Button { Content = "Devam et", IsDefault = true, IsEnabled = false };
        password.PasswordChanged += (_, _) => confirm.IsEnabled = password.SecurePassword.Length >= (creating ? 12 : 1);
        confirm.Click += (_, _) => dialog.DialogResult = true;
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(new Button { Content = "İptal", IsCancel = true });
        buttons.Children.Add(confirm);
        panel.Children.Add(buttons);
        dialog.Content = panel;
        dialog.Loaded += (_, _) => password.Focus();
        return dialog.ShowDialog() == true ? password.Password : null;
    }
    private async void ImportRdp_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = "Uzak Masaüstü dosyası|*.rdp" }; if (dialog.ShowDialog() != true) return;
        var (profile, notice) = new RdpFileImporter().Import(dialog.FileName, _protector);
        var editor = new ConnectionEditorWindow(profile, _protector) { Owner = this };
        if (notice is not null) MessageBox.Show(this, notice, ".rdp içe aktarma", MessageBoxButton.OK, MessageBoxImage.Information);
        if (editor.ShowDialog() == true)
        {
            _connections.Add(profile);
            await SaveAndRefreshAsync();
        }
    }
    private void ToggleTheme_Click(object sender, RoutedEventArgs e)
    {
        _manualDark = !_manualDark;
        _settings.Theme = _manualDark ? "Dark" : "Light";
        ThemeService.Apply(Application.Current, _manualDark);
        _settingsStore.Save(_settings);
        RefreshTree();
    }
    private void Exit_Click(object sender, RoutedEventArgs e) => ExitApplication();

    private void ConnectionNode_MouseMove(object sender, System.Windows.Input.MouseEventArgs e) { if (e.LeftButton == MouseButtonState.Pressed && sender is TreeViewItem { Tag: ConnectionProfile p }) DragDrop.DoDragDrop((DependencyObject)sender, p, DragDropEffects.Move); }
    private async void ConnectionTree_Drop(object sender, System.Windows.DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(typeof(ConnectionProfile))) return;
        var profile = (ConnectionProfile)e.Data.GetData(typeof(ConnectionProfile));
        var target = (e.OriginalSource as DependencyObject)?.FindAncestor<TreeViewItem>();
        var group = target?.Tag as string ?? (target?.Parent as TreeViewItem)?.Tag as string;
        if (!string.IsNullOrWhiteSpace(group)) { profile.Group = group; await SaveAndRefreshAsync(); }
    }
    private void SessionTabs_DragOver(object sender, System.Windows.DragEventArgs e) => e.Effects = e.Data.GetDataPresent(typeof(TabItem)) ? DragDropEffects.Move : DragDropEffects.None;
    private void SessionTabs_Drop(object sender, System.Windows.DragEventArgs e)
    {
        if (e.Data.GetData(typeof(TabItem)) is not TabItem source) return;
        var target = (e.OriginalSource as DependencyObject)?.FindAncestor<TabItem>(); if (target is null || target == source) return;
        var index = SessionTabs.Items.IndexOf(target); SessionTabs.Items.Remove(source); SessionTabs.Items.Insert(index, source); SessionTabs.SelectedItem = source;
    }
    private void SessionTabs_SelectionChanged(object sender, SelectionChangedEventArgs e) { }

    private void Window_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (!_allowClose && _settings.MinimizeToTray) { e.Cancel = true; Hide(); _tray.ShowBalloonTip(1500, Title, "Uygulama sistem tepsisinde çalışmaya devam ediyor.", System.Windows.Forms.ToolTipIcon.Info); return; }
        _sessions.CloseAll(); _tray.Visible = false; _tray.Dispose(); Application.Current.Shutdown();
    }
    internal byte OpenFromVpn(Guid id)
    {
        if (!IsLoaded || !IsEnabled || _allowClose || !_connectionsLoaded) return 2;
        var matches = _connections.Where(profile => profile.Id == id).Take(2).ToArray();
        if (id == Guid.Empty || matches.Length != 1) return 0;
        RestoreFromTray();
        OpenSession(matches[0]);
        return 1;
    }

    internal void RestoreFromTray()
    {
        if (_allowClose) return;
        if (!IsVisible) Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        var modal = OwnedWindows.OfType<Window>().FirstOrDefault(window => window.IsVisible && window.IsActive)
            ?? (!IsEnabled ? OwnedWindows.OfType<Window>().FirstOrDefault(window => window.IsVisible) : null);
        (modal ?? this).Activate();
    }
    private void ExitApplication() { _allowClose = true; Close(); }
}

internal static class VisualTreeExtensions
{
    public static T? FindAncestor<T>(this DependencyObject source) where T : DependencyObject
    {
        DependencyObject? current = source;
        while (current is not null) { if (current is T match) return match; current = VisualTreeHelper.GetParent(current); }
        return null;
    }
}
