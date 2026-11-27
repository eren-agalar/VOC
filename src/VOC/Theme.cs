using System.Windows;
using System.Windows.Media;
using VOC.Core.Models;
using Wpf.Ui.Appearance;

namespace VOC;

public static class Theme
{
    public static readonly Color Accent = (Color)ColorConverter.ConvertFromString("#8B5CF6");

    private static bool _watching;

    public static void Apply(AppTheme theme, Window? window = null)
    {
        var resolved = theme switch
        {
            AppTheme.Dark => ApplicationTheme.Dark,
            AppTheme.Light => ApplicationTheme.Light,
            _ => ApplicationThemeManager.GetSystemTheme() == SystemTheme.Light ? ApplicationTheme.Light : ApplicationTheme.Dark,
        };
        ApplicationThemeManager.Apply(resolved, Wpf.Ui.Controls.WindowBackdropType.Mica, false);
        ApplicationAccentColorManager.Apply(Accent, resolved, false);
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
