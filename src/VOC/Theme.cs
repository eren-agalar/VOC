using System.Windows;
using System.Windows.Media;
using VOC.Core.Models;
using Wpf.Ui.Appearance;

namespace VOC;

public static class Theme
{
    public static readonly Color Accent = (Color)ColorConverter.ConvertFromString("#8B5CF6");

    private static bool _watching;

    private static Color Hex(string s) => (Color)ColorConverter.ConvertFromString(s);

    public static void Apply(AppTheme theme, Window? window = null)
    {
        var resolved = theme switch
        {
            AppTheme.Dark => ApplicationTheme.Dark,
            AppTheme.Light => ApplicationTheme.Light,
            _ => ApplicationThemeManager.GetSystemTheme() == SystemTheme.Light ? ApplicationTheme.Light : ApplicationTheme.Dark,
        };
        ApplicationThemeManager.Apply(resolved, Wpf.Ui.Controls.WindowBackdropType.Mica, false);
        // Vurgu tonları iki temada da aynı koyu mor ailesinden seçilir ve vurgu üstündeki yazı beyazdır.
        // (Varsayılan hesaplama koyu temada açık lila üretiyor; seçili satırlarda beyaz yazı okunmuyordu.)
        ApplicationAccentColorManager.Apply(Accent, Hex("#7C3AED"), Hex("#6D28D9"), Hex("#5B21B6"));
        var res = Application.Current.Resources;
        res["TextOnAccentFillColorPrimary"] = Colors.White;
        res["TextOnAccentFillColorSecondary"] = Color.FromArgb(0xE0, 0xFF, 0xFF, 0xFF);
        res["TextOnAccentFillColorPrimaryBrush"] = new SolidColorBrush(Colors.White);
        res["TextOnAccentFillColorSecondaryBrush"] = new SolidColorBrush(Color.FromArgb(0xE0, 0xFF, 0xFF, 0xFF));
        if (window == null) return;
        if (theme == AppTheme.System && !_watching)
        {
            if (window.IsLoaded) SystemThemeWatcher.Watch(window);
            else window.Loaded += (_, _) => SystemThemeWatcher.Watch(window);
            _watching = true;
        }
        else if (theme != AppTheme.System && _watching && window.IsLoaded)
        {
            SystemThemeWatcher.UnWatch(window);
            _watching = false;
        }
    }
}
