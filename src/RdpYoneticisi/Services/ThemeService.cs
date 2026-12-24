using Microsoft.Win32;
using System.Windows;
using System.Windows.Media;

namespace RdpYoneticisi.Services;

public static class ThemeService
{
    public static bool IsSystemDark()
    {
        try { return (int?)Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 0) == 0; }
        catch { return true; }
    }

    public static void Apply(System.Windows.Application app, bool? dark = null)
    {
        var useDark = dark ?? IsSystemDark();
        app.Resources["ConnectedBrush"] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(useDark ? "#72D99D" : "#166534"));
        app.Resources["WindowBrush"] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(useDark ? "#111318" : "#F3F5F8"));
        app.Resources["SurfaceBrush"] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(useDark ? "#191C23" : "#FFFFFF"));
        app.Resources["Surface2Brush"] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(useDark ? "#242832" : "#E9EDF4"));
        app.Resources["TextBrush"] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(useDark ? "#F5F7FB" : "#171A21"));
        app.Resources["MutedBrush"] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(useDark ? "#AAB2C2" : "#5F6878"));
        app.Resources["BorderBrush"] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(useDark ? "#343946" : "#D4DAE5"));
        app.Resources["SelectedCardBrush"] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(useDark ? "#233857" : "#E7EFFF"));
        app.Resources["SelectedCardBorderBrush"] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(useDark ? "#6794E2" : "#6C93DC"));
    }
}
