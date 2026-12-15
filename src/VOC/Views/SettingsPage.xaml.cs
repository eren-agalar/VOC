using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
using VOC.Core.Models;
using VOC.Core.Services;
using VOC.Services;
using VOC.ViewModels;
using Wpf.Ui.Controls;

namespace VOC.Views;

public sealed record SettingsSection(string Name, SymbolRegular Icon, FrameworkElement Panel);

public partial class SettingsPage : Page
{
    private readonly SettingsViewModel _vm;
    private readonly SettingsService _settings;
    private readonly AppState _state;
    private ShortcutRow? _capturing;
    private bool _scrolling;

    public SettingsPage(SettingsViewModel vm, SettingsService settings, AppState state)
    {
        _vm = vm;
        _settings = settings;
        _state = state;
        DataContext = vm;
        InitializeComponent();
        Sections.ItemsSource = new List<SettingsSection>
        {
            new("Arayüz", SymbolRegular.PaintBrush24, PanelInterface),
            new("Video", SymbolRegular.Video24, PanelVideo),
            new("Ses", SymbolRegular.Speaker224, PanelAudio),
            new("Altyazı", SymbolRegular.Subtitles24, PanelSubtitle),
            new("Oynatma", SymbolRegular.PlayCircle24, PanelPlayback),
            new("Ağ / IPTV", SymbolRegular.Globe24, PanelNetwork),
            new("Kısayollar", SymbolRegular.Keyboard24, PanelShortcuts),
            new("Gelişmiş", SymbolRegular.Wrench24, PanelAdvanced),
        };
        Sections.SelectedIndex = 0;
        ShortcutList.ItemsSource = vm.ShortcutRows;
        DataPath.Text = AppPaths.Root;
        VersionText.Text = $"VOC {typeof(App).Assembly.GetName().Version?.ToString(3)}  •  MIT lisansı  •  Oynatma motoru: LibVLC (LGPL-2.1)";
        PreviewKeyDown += SettingsPage_PreviewKeyDown;
        IsVisibleChanged += (_, e) =>
        {
            if ((bool)e.NewValue) { _vm.Reload(); ShortcutList.ItemsSource = _vm.ShortcutRows; UpdateCacheInfo(); }
            else
            {
                StopCapture();
                Theme.Apply(_settings.Current.Interface.Theme, Application.Current.MainWindow);
            }
        };
        Scroller.ScrollChanged += Scroller_ScrollChanged;
    }

    private void Sections_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_scrolling || Sections.SelectedItem is not SettingsSection s) return;
        var offset = s.Panel.TranslatePoint(new Point(0, 0), Panels).Y;
        Scroller.ScrollToVerticalOffset(offset);
    }

    /// <summary>Kaydırırken soldaki bölüm seçimini görünen bölüme göre günceller.</summary>
    private void Scroller_ScrollChanged(object sender, ScrollChangedEventArgs e)
    {
        if (Sections.ItemsSource is not List<SettingsSection> list) return;
        var current = list.LastOrDefault(s => s.Panel.TranslatePoint(new Point(0, 0), Panels).Y <= Scroller.VerticalOffset + 40) ?? list[0];
        if (Scroller.VerticalOffset >= Scroller.ScrollableHeight - 1) current = list[^1];
        _scrolling = true;
        Sections.SelectedItem = current;
        _scrolling = false;
    }

    private void Theme_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        // Önizleme: tema seçimi hemen uygulanır, Kaydet ile kalıcı olur.
        if (sender is ComboBox { SelectedValue: AppTheme t } && IsLoaded)
            Theme.Apply(t, Application.Current.MainWindow);
    }

    private void CacheProfile_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: CacheProfile profile }) return;
        _vm.Draft.Network.ApplyProfile(profile);
        VodCache.GetBindingExpression(ComboBox.SelectedValueProperty)?.UpdateTarget();
        LiveCache.GetBindingExpression(ComboBox.SelectedValueProperty)?.UpdateTarget();
        StatusText.Text = "Önbellek süreleri değiştirildi. Uygulamak için Kaydet'e basın.";
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        StopCapture();
        _vm.Save();
        ShortcutList.ItemsSource = _vm.ShortcutRows;
        StatusText.Text = "Ayarlar kaydedildi. Video, ses, altyazı ve ağ ayarları bir sonraki medya açılışında uygulanır.";
    }

    private void Reset_Click(object sender, RoutedEventArgs e)
    {
        StopCapture();
        _vm.ResetToDefaults();
        ShortcutList.ItemsSource = _vm.ShortcutRows;
        Theme.Apply(_vm.Draft.Interface.Theme, Application.Current.MainWindow);
        StatusText.Text = "Varsayılan değerler yüklendi. Kalıcı olması için Kaydet'e basın.";
    }

    // ---- kısayol yakalama ----

    private void Shortcut_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: ShortcutRow row }) return;
        StopCapture();
        _capturing = row;
        row.IsCapturing = true;
        row.Gesture = "Bir tuşa basın…";
        ShortcutMessage.Text = "";
        if (Application.Current.MainWindow is MainWindow mw) mw.SuspendShortcuts = true;
        Focus();
        Keyboard.Focus(this);
    }

    private void StopCapture()
    {
        if (_capturing != null)
        {
            _capturing.Gesture = _vm.Shortcuts.Gesture(_capturing.Action);
            _capturing.IsCapturing = false;
            _capturing = null;
        }
        if (Application.Current.MainWindow is MainWindow mw) mw.SuspendShortcuts = false;
    }

    private void SettingsPage_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (_capturing == null) return;
        e.Handled = true;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift or Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin)
            return; // değiştirici tuşun kendisi değil, birlikte basılan tuş beklenir
        if (key == Key.Escape && Keyboard.Modifiers == ModifierKeys.None && _capturing.Action != PlayerAction.ExitFullscreen)
        {
            StopCapture();
            return;
        }
        var m = Keyboard.Modifiers;
        var mods = (m.HasFlag(ModifierKeys.Control) ? Mods.Ctrl : 0) | (m.HasFlag(ModifierKeys.Shift) ? Mods.Shift : 0) | (m.HasFlag(ModifierKeys.Alt) ? Mods.Alt : 0);
        if (_vm.Shortcuts.ConflictFor(_capturing.Action, key.ToString(), mods) is { } other)
        {
            ShortcutMessage.Text = $"{ShortcutMap.Format(key.ToString(), mods)} zaten \"{ShortcutMap.Labels[other]}\" için kullanılıyor.";
            return;
        }
        _vm.Shortcuts.Rebind(_capturing.Action, key.ToString(), mods);
        ShortcutMessage.Text = "Kalıcı olması için Kaydet'e basın.";
        StopCapture();
    }

    // ---- gelişmiş ----

    private void UpdateCacheInfo()
    {
        long bytes = 0;
        if (Directory.Exists(AppPaths.Cache))
            bytes = new DirectoryInfo(AppPaths.Cache).EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length);
        CacheInfo.Text = $"İndirilen kanal/film listeleri: {bytes / 1024.0 / 1024.0:0.0} MB";
    }

    private void OpenLogs_Click(object sender, RoutedEventArgs e)
    {
        Directory.CreateDirectory(AppPaths.Logs);
        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{AppPaths.Logs}\"") { UseShellExecute = true });
    }

    private async void ClearCache_Click(object sender, RoutedEventArgs e)
    {
        _state.Catalogs.ClearCache();
        UpdateCacheInfo();
        StatusText.Text = "Önbellek temizlendi; etkin liste yeniden indiriliyor.";
        if (_state.ActiveProfile is { } p) await _state.ActivateAsync(p, true);
        UpdateCacheInfo();
    }

    private void Export_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog { Filter = "VOC ayarları|*.json", FileName = "voc-ayarlar.json" };
        if (dlg.ShowDialog() != true) return;
        _settings.Export(dlg.FileName);
        StatusText.Text = "Ayarlar dışa aktarıldı.";
    }

    private void Import_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Filter = "VOC ayarları|*.json|Tüm dosyalar|*.*" };
        if (dlg.ShowDialog() != true) return;
        if (_settings.Import(dlg.FileName))
        {
            _vm.Reload();
            ShortcutList.ItemsSource = _vm.ShortcutRows;
            StatusText.Text = "Ayarlar içe aktarıldı.";
        }
        else StatusText.Text = "Dosya okunamadı; geçerli bir VOC ayar dosyası seçin.";
    }
}
