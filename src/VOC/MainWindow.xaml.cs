using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Extensions.DependencyInjection;
using VOC.Core.Models;
using VOC.Core.Services;
using VOC.Services;
using VOC.Views;
using Wpf.Ui.Controls;

namespace VOC;

public partial class MainWindow : FluentWindow
{
    private readonly IServiceProvider _services;
    private readonly SettingsService _settings;
    private ShortcutMap _shortcuts;
    private WindowState _prevState;
    private bool _prevPaneOpen;

    public MainWindow(IServiceProvider services, SettingsService settings, AppState state)
    {
        _services = services;
        _settings = settings;
        _shortcuts = new ShortcutMap(settings.Current.Shortcuts);
        settings.Changed += () => _shortcuts = new ShortcutMap(settings.Current.Shortcuts);
        InitializeComponent();
        RootNavigation.SetServiceProvider(services);
        PreviewKeyDown += (_, e) => { if (HandleShortcutKey(e)) e.Handled = true; };
        RootNavigation.Navigated += (_, e) =>
        {
            if (e.Page is Page p && _settings.Current.Interface.RememberLastPage)
                _settings.Current.Interface.LastPage = p.GetType().Name;
        };
        Loaded += async (_, _) =>
        {
            var start = DevSnapshot.Page ?? (_settings.Current.Interface.RememberLastPage ? _settings.Current.Interface.LastPage : null);
            var type = start != null ? Type.GetType($"VOC.Views.{start}") : null;
            RootNavigation.Navigate(type ?? typeof(PlayerPage));
            if (state.Profiles.Active is { } p) await state.ActivateAsync(p);
        };
        Closing += (_, _) => _settings.Save();
    }

    public bool IsFullscreen { get; private set; }

    /// <summary>Ayarlar sayfası tuş yakalarken kısayollar devre dışı kalır.</summary>
    public bool SuspendShortcuts { get; set; }

    public PlayerPage Player => _services.GetRequiredService<PlayerPage>();

    public void NavigateToPlayer() => RootNavigation.Navigate(typeof(PlayerPage));

    public void OpenStartupArgs(string[] args)
    {
        var files = args.Where(a => System.IO.File.Exists(a) || System.IO.Directory.Exists(a)).ToList();
        var urls = args.Where(a => a.Contains("://")).ToList();
        if (files.Count > 0) { NavigateToPlayer(); Player.PlayPaths(files); }
        else if (urls.Count > 0) { NavigateToPlayer(); _services.GetRequiredService<PlayerService>().Play(MediaFiles.FromUrl(urls[0])); }
    }

    public void SetFullscreen(bool on)
    {
        if (on == IsFullscreen) return;
        IsFullscreen = on;
        if (on)
        {
            _prevState = WindowState;
            _prevPaneOpen = RootNavigation.IsPaneOpen;
            TitleBar.Visibility = Visibility.Collapsed;
            RootNavigation.IsPaneOpen = false;
            RootNavigation.IsPaneToggleVisible = false;
            RootNavigation.PaneDisplayMode = NavigationViewPaneDisplayMode.LeftMinimal;
            Player.SetEdgeToEdge(true);
            WindowState = WindowState.Normal; // Maximized→Normal→Maximized: görev çubuğunu da kaplasın
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            Topmost = true;
            WindowState = WindowState.Maximized;
        }
        else
        {
            Topmost = false;
            ResizeMode = ResizeMode.CanResize;
            WindowStyle = WindowStyle.SingleBorderWindow;
            WindowState = _prevState;
            TitleBar.Visibility = Visibility.Visible;
            RootNavigation.PaneDisplayMode = NavigationViewPaneDisplayMode.Left;
            RootNavigation.IsPaneToggleVisible = true;
            RootNavigation.IsPaneOpen = _prevPaneOpen;
            Player.SetEdgeToEdge(false);
        }
    }

    private static Mods ModsOf(ModifierKeys m)
        => (m.HasFlag(ModifierKeys.Control) ? Mods.Ctrl : 0) | (m.HasFlag(ModifierKeys.Shift) ? Mods.Shift : 0) | (m.HasFlag(ModifierKeys.Alt) ? Mods.Alt : 0);

    /// <summary>Kısayolu çalıştırır; işlendiyse true. Metin kutusunda yalnız Ctrl'li kısayollar ve Escape çalışır.</summary>
    public bool HandleShortcutKey(KeyEventArgs e)
    {
        if (SuspendShortcuts) return false;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        var mods = ModsOf(Keyboard.Modifiers);
        var action = _shortcuts.Resolve(key.ToString(), mods);
        if (action == null) return false;

        var inText = Keyboard.FocusedElement is System.Windows.Controls.Primitives.TextBoxBase or System.Windows.Controls.PasswordBox;
        if (inText && !mods.HasFlag(Mods.Ctrl) && action != PlayerAction.ExitFullscreen) return false;

        var onPlayer = RootNavigation.SelectedItem?.TargetPageType == typeof(PlayerPage) || IsFullscreen;
        if (action is PlayerAction.OpenFile or PlayerAction.OpenUrl)
        {
            NavigateToPlayer();
            Player.Execute(action.Value);
            return true;
        }
        if (!onPlayer) return false;
        Player.Execute(action.Value);
        return true;
    }
}
