using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Extensions.DependencyInjection;
using VOC.Core.Models;
using VOC.Core.Services;
using VOC.Services;
using VOC.Views;
using FluentWindow = Wpf.Ui.Controls.FluentWindow;

namespace VOC;

public partial class MainWindow : FluentWindow
{
    private readonly IServiceProvider _services;
    private readonly SettingsService _settings;
    private ShortcutMap _shortcuts;
    private WindowState _prevState;
    private readonly Dictionary<Type, RadioButton> _sections;
    private Type? _currentPage;
    private bool? _compact;

    public MainWindow(IServiceProvider services, SettingsService settings, AppState state)
    {
        _services = services;
        _settings = settings;
        _shortcuts = new ShortcutMap(settings.Current.Shortcuts);
        settings.Changed += () => _shortcuts = new ShortcutMap(settings.Current.Shortcuts);
        InitializeComponent();
        _sections = Sections.Children.OfType<RadioButton>().Concat(Tools.Children.OfType<RadioButton>())
            .ToDictionary(button => (Type)button.Tag);
        SizeChanged += (_, _) => UpdateHeaderLayout();
        PageHost.Navigated += (_, _) => PageHost.RemoveBackEntry();
        PreviewKeyDown += (_, e) => { if (HandleShortcutKey(e)) e.Handled = true; };
        Loaded += async (_, _) =>
        {
            UpdateHeaderLayout();
            if (!OpenStartupArgs(StartupArgs))
            {
                ShellHeader.Visibility = Visibility.Visible;
                var start = DevSnapshot.Page ?? (_settings.Current.Interface.RememberLastPage ? _settings.Current.Interface.LastPage : null);
                Navigate(_sections.Keys.FirstOrDefault(t => t.Name == start) ?? typeof(PlayerPage));
            }
            StartupArgs = [];
            await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            if (!IsLoaded) return;
            if (state.Profiles.Active is { } p) await state.ActivateAsync(p);
        };
        Closing += (_, _) => _settings.Save();
    }

    public bool IsFullscreen { get; private set; }
    public bool IsVideoOnly { get; private set; }

    /// <summary>Ayarlar sayfası tuş yakalarken kısayollar devre dışı kalır.</summary>
    public bool SuspendShortcuts { get; set; }

    public PlayerPage Player => _services.GetRequiredService<PlayerPage>();

    private void UpdateHeaderLayout()
    {
        var compact = ActualWidth < 1120;
        if (_compact == compact) return;
        _compact = compact;
        Resources["SectionIconVisibility"] = compact ? Visibility.Collapsed : Visibility.Visible;
        Resources["SectionPadding"] = new Thickness(compact ? 8 : 12, 0, compact ? 8 : 12, 0);
    }

    private void Section_Checked(object sender, RoutedEventArgs e) => Navigate((Type)((RadioButton)sender).Tag);

    public void NavigateToPlayer() => Navigate(typeof(PlayerPage));

    internal void Navigate(Type page)
    {
        if (_currentPage == page) return;
        if (page != typeof(PlayerPage)) ExitVideoOnly();
        PageHost.Navigate(_services.GetRequiredService(page));
        _currentPage = page;
        _sections[page].IsChecked = true;
        if (!IsVideoOnly && _settings.Current.Interface.RememberLastPage)
            _settings.Current.Interface.LastPage = page.Name;
    }

    internal string[] StartupArgs { private get; set; } = [];

    public bool OpenStartupArgs(string[] args)
    {
        if (args.Length == 0)
        {
            if (IsFullscreen) SetFullscreen(false);
            ExitVideoOnly();
            return false;
        }
        var paths = args.Select(a => a.StartsWith("file:", StringComparison.OrdinalIgnoreCase) &&
            Uri.TryCreate(a, UriKind.Absolute, out var uri) && uri.IsFile ? uri.LocalPath : a).ToList();
        var files = paths.Where(a => !a.Contains("://") && (System.IO.File.Exists(a) || System.IO.Directory.Exists(a))).ToList();
        var url = paths.FirstOrDefault(a => a.Contains("://"));
        if (files.Count == 0 && url == null) return false;
        var subtitlesOnly = files.Count > 0 && files.All(f => MediaFiles.Subtitles.Contains(System.IO.Path.GetExtension(f)));
        if (!IsVideoOnly || !subtitlesOnly)
        {
            IsVideoOnly = MediaFiles.IsVideoLaunch(files);
            UpdateWindowMode();
        }
        if (files.Count > 0) Player.PlayPaths(files, fromWindows: true);
        else _services.GetRequiredService<PlayerService>().PlayIn(Player.VideoSurface, MediaFiles.FromUrl(url!));
        NavigateToPlayer();
        return true;
    }

    public void ExitVideoOnly()
    {
        if (!IsVideoOnly) return;
        IsVideoOnly = false;
        UpdateWindowMode();
    }

    private void UpdateWindowMode()
    {
        ShellHeader.Visibility = IsVideoOnly || IsFullscreen ? Visibility.Collapsed : Visibility.Visible;
        if (IsVideoOnly || _currentPage == typeof(PlayerPage)) Player.ApplyWindowMode();
    }

    public void SetFullscreen(bool on)
    {
        if (on == IsFullscreen) return;
        IsFullscreen = on;
        if (on)
        {
            _prevState = WindowState;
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
        }
        UpdateWindowMode();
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

        var onPlayer = _currentPage == typeof(PlayerPage) || IsFullscreen;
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
