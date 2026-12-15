using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using LibVLCSharp.Shared;
using Microsoft.Win32;
using VOC.Core.Models;
using VOC.Core.Services;
using VOC.Services;
using Wpf.Ui.Controls;
using MenuItem = System.Windows.Controls.MenuItem;

namespace VOC.Views;

public partial class PlayerPage : Page
{
    private static readonly double[] Rates = [0.25, 0.5, 0.75, 1, 1.25, 1.5, 2, 3, 4];
    private readonly PlayerService _player;
    private readonly SettingsService _settings;
    private readonly AppState _state;
    private readonly DispatcherTimer _hideTimer;
    private bool _seekDragging;
    private bool _updatingVolume;
    private Action? _bannerAction;
    private TimeSpan? _pendingResume;
    private FrameworkElement? _previewSlot;
    private Action? _watchPreview;
    private bool _syncQueued;
    private bool _controlsVisible;
    private System.Drawing.Point _hiddenAt;
    private readonly MainWindow _window;

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out System.Drawing.Point point);

    public PlayerPage(PlayerService player, SettingsService settings, AppState state)
    {
        _player = player;
        _settings = settings;
        _state = state;
        InitializeComponent();
        Controls.BlackVideoBackground.Attach(Video, VideoMargins);

        // Sayfalar yalnız alanın yerini belirler. VideoView ilk yüklenmeden önce ana pencereye
        // taşınır ve gezinirken hiç sökülmez. Böylece LibVLC yayını yeniden açmaz.
        var window = _window = (MainWindow)Application.Current.MainWindow;
        Root.Children.Remove(Video);
        Video.Visibility = Visibility.Hidden;
        Video.Width = Video.Height = 1;
        window.VideoLayer.Children.Add(Video);
        _player.Attach(Video);
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible) SetPreview(null, null);
            else PositionVideo();
        };
        Root.Loaded += (_, _) => PositionVideo();
        window.VideoLayer.LayoutUpdated += (_, _) => PositionVideo();
        window.LocationChanged += (_, _) => QueueOverlaySync();
        window.StateChanged += (_, _) => { UpdateMaximizeButton(); QueueOverlaySync(); };
        window.ContentRendered += (_, _) => QueueOverlaySync();
        Video.SizeChanged += (_, _) => QueueOverlaySync();
        Video.Loaded += (_, _) => { PositionVideo(); QueueOverlaySync(); };
        Video.IsVisibleChanged += (_, _) => QueueOverlaySync();
        _player.StateChanged += UpdateState;
        _player.MediaChanged += OnMediaChanged;
        _player.PositionChanged += p => { if (!_seekDragging) SeekBar.Value = p * SeekBar.Maximum; };
        _player.TimeChanged += t =>
        {
            TimeText.Text = Fmt(t);
            var len = _player.Length;
            if (len > 0) DurationText.Text = Fmt(TimeSpan.FromMilliseconds(len));
        };
        _player.Error += msg => ShowBanner(msg, "Tekrar dene", () => _player.Retry(), true);
        _player.ResumeAvailable += pos =>
        {
            _pendingResume = pos;
            ShowBanner($"Kaldığınız yerden devam edilsin mi? ({Fmt(pos)})", "Devam et", () =>
            {
                if (_pendingResume is { } p) _player.SeekTo(p);
                _pendingResume = null;
            }, false);
        };
        _player.Queue.Changed += RefreshQueue;
        _player.TracksChanged += FitWindowToVideo;
        _settings.Changed += ApplySettings;

        _hideTimer = new DispatcherTimer();
        _hideTimer.Tick += (_, _) =>
        {
            if (!_seekDragging && !TopBar.IsMouseOver && !BottomBar.IsMouseOver && !PlaylistPanel.IsMouseOver && !Banner.IsMouseOver)
                SetControlsVisible(false);
        };
        ApplySettings();
        UpdateState();
        RefreshQueue();
    }

    public void ShowPreview(FrameworkElement slot, Action watch) => SetPreview(slot, watch);

    private void SetPreview(FrameworkElement? slot, Action? watch)
    {
        if (_previewSlot != null) _previewSlot.IsVisibleChanged -= PreviewVisibilityChanged;
        _previewSlot = slot;
        _watchPreview = watch;
        if (slot != null) slot.IsVisibleChanged += PreviewVisibilityChanged;
        PreviewOverlay.Visibility = slot == null ? Visibility.Collapsed : Visibility.Visible;
        Overlay.Visibility = slot == null ? Visibility.Visible : Visibility.Collapsed;
        PositionVideo();
    }

    private void PreviewVisibilityChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if ((bool)e.NewValue) return;
        Dispatcher.BeginInvoke(() =>
        {
            // Oynatıcıya geçerken SetPreview alanı devralır. Başka sayfalarda sesi durdur.
            if (_previewSlot != sender || _previewSlot.IsVisible) return;
            SetPreview(null, null);
            _player.Stop();
        }, DispatcherPriority.ContextIdle);
    }

    private void Preview_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2) _watchPreview?.Invoke();
    }

    private void PositionVideo()
    {
        var slot = _previewSlot ?? Root;
        if (!slot.IsVisible || !slot.IsLoaded || slot.ActualWidth <= 0 || slot.ActualHeight <= 0 ||
            Video.Parent is not Canvas layer || !layer.IsLoaded)
        {
            Video.Visibility = Visibility.Hidden;
            return;
        }
        // Maximized FluentWindow içeriğinin çevresinde boyutlandırma payı bırakır.
        // Tam ekranda video ve üst katman pencerenin tamamını kaplamalı.
        if (slot == Root && _window.IsFullscreen) slot = _window;
        var point = slot.TranslatePoint(new Point(), layer);
        if (Canvas.GetLeft(Video) == point.X && Canvas.GetTop(Video) == point.Y &&
            Video.Width == slot.ActualWidth && Video.Height == slot.ActualHeight && Video.IsVisible) return;
        Canvas.SetLeft(Video, point.X);
        Canvas.SetTop(Video, point.Y);
        Video.Width = slot.ActualWidth;
        Video.Height = slot.ActualHeight;
        Video.Visibility = Visibility.Visible;
        QueueOverlaySync();
    }

    /// <summary>
    /// LibVLCSharp'ın video üstü katman penceresi yalnız ana pencere taşınınca/boyutlanınca yer değiştirir.
    /// VideoView pencere içinde kaydığında (menü paneli, başlık çubuğu, tam ekran) katmanı elle hizalar.
    /// </summary>
    private void QueueOverlaySync()
    {
        if (_syncQueued) return;
        _syncQueued = true;
        Dispatcher.BeginInvoke(() => { _syncQueued = false; SyncOverlayWindow(); }, DispatcherPriority.ContextIdle);
    }

    private void SyncOverlayWindow()
    {
        if (Window.GetWindow(SurfaceContent) is not { } w || w == Application.Current.MainWindow) return;
        // LibVLCSharp denetimleri ayrı bir pencereye çizer. VideoView gizlendiğinde
        // bu pencereyi de gizle ki gezinilen sayfanın üstünde kalmasın.
        if (!Video.IsVisible)
        {
            if (w.IsVisible) w.Hide();
            return;
        }
        if (PresentationSource.FromVisual(Video) is not { CompositionTarget: { } ct }) return;
        if (!w.IsVisible && !Dispatcher.HasShutdownStarted) { w.ShowActivated = false; w.Show(); }
        var p = ct.TransformFromDevice.Transform(Video.PointToScreen(new Point(0, 0)));
        if (Math.Abs(w.Left - p.X) > 0.5) w.Left = p.X;
        if (Math.Abs(w.Top - p.Y) > 0.5) w.Top = p.Y;
        if (Math.Abs(w.Width - Video.ActualWidth) > 0.5) w.Width = Video.ActualWidth;
        if (Math.Abs(w.Height - Video.ActualHeight) > 0.5) w.Height = Video.ActualHeight;
    }

    private static string Fmt(TimeSpan t) => t.TotalHours >= 1 ? t.ToString(@"h\:mm\:ss") : t.ToString(@"m\:ss");

    private void ApplySettings()
    {
        var shortcuts = new ShortcutMap(_settings.Current.Shortcuts);
        FileKey.Text = shortcuts.Gesture(PlayerAction.OpenFile);
        UrlKey.Text = shortcuts.Gesture(PlayerAction.OpenUrl);
        PlayKey.Text = shortcuts.Gesture(PlayerAction.PlayPause).Replace("Space", "Boşluk");
        FullKey.Text = shortcuts.Gesture(PlayerAction.Fullscreen);
        BackToApp.ToolTip = $"VOC'a dön ({shortcuts.Gesture(PlayerAction.ExitFullscreen)})";
        _hideTimer.Interval = TimeSpan.FromSeconds(Math.Max(1, _settings.Current.Interface.HideControlsSeconds));
        VolumeBar.Maximum = _settings.Current.Audio.MaxVolume;
        if (_player.Volume > VolumeBar.Maximum) _player.SetVolume((int)VolumeBar.Maximum);
    }

    // ---- durum ----

    private void UpdateState()
    {
        var playing = _player.Player.IsPlaying;
        PlayPauseIcon.Symbol = playing ? SymbolRegular.Pause24 : SymbolRegular.Play24;
        EmptyState.Visibility = _player.Current == null && !_window.IsVideoOnly ? Visibility.Visible : Visibility.Collapsed;

        _updatingVolume = true;
        VolumeBar.Value = _player.Volume;
        _updatingVolume = false;
        VolumeText.Text = _player.Player.Mute ? "Sessiz" : $"%{_player.Volume}";
        MuteButton.Icon = new SymbolIcon(_player.Player.Mute || _player.Volume == 0 ? SymbolRegular.SpeakerMute24 : SymbolRegular.Speaker224);
        RateButton.Content = $"{_player.Player.Rate:0.##}×";

        if (playing && _controlsVisible) _hideTimer.Start();
        else if (!playing)
        {
            _hideTimer.Stop();
            if (!_player.IsStarting && _player.Player.State is VLCState.Paused or VLCState.Ended or VLCState.Error)
                SetControlsVisible(true);
        }
        if (playing && Banner.Visibility == Visibility.Visible && _bannerAction != null && BannerIcon.Symbol == SymbolRegular.ErrorCircle24)
            Banner.Visibility = Visibility.Collapsed;
    }

    private void OnMediaChanged()
    {
        var cur = _player.Current;
        TitleText.Text = cur?.Title ?? "";
        SubtitleText.Text = cur?.Source?.Group ?? (cur != null && !cur.Url.Contains("://") ? Path.GetDirectoryName(cur.Url) : "");
        var live = _player.IsLive;
        SeekRow.Visibility = live ? Visibility.Collapsed : Visibility.Visible;
        LiveBadge.Visibility = live ? Visibility.Visible : Visibility.Collapsed;
        TimeText.Text = DurationText.Text = "0:00";
        SeekBar.Value = 0;
        Banner.Visibility = Visibility.Collapsed;
        _pendingResume = null;
        if (cur == null)
        {
            if (_window.IsFullscreen) _window.SetFullscreen(false);
            _window.ExitVideoOnly();
        }
        if (_window.IsVideoOnly || cur == null) PlaylistPanel.Visibility = Visibility.Collapsed;
        SetControlsVisible(!_window.IsVideoOnly);
        _fitted = false;
        UpdateFavorite();
        QueueList.SelectedIndex = _player.Queue.Index;
        if (cur?.Source != null && _state.ActiveProfile is { } p) _state.Library.AddRecent(p.Id, cur.Source);
        UpdateState();
    }

    /// <summary>Oynatıcı sayfasının video yüzeyi (başka sayfalardan buraya oynatmak için).</summary>
    public LibVLCSharp.WPF.VideoView VideoSurface => Video;

    private bool _fitted;

    /// <summary>"Pencereyi videoya uydur": yerel videoda pencereyi video boyutuna (ekranın en fazla %85'i) getirir.</summary>
    private void FitWindowToVideo()
    {
        if (_fitted || !_settings.Current.Interface.FitWindowToVideo || _player.IsLive || _player.Current == null) return;
        if (Application.Current.MainWindow is not MainWindow { IsFullscreen: false, WindowState: WindowState.Normal } mw) return;
        uint w = 0, h = 0;
        if (!_player.Player.Size(0, ref w, ref h) || w == 0 || h == 0) return;
        _fitted = true;
        var area = SystemParameters.WorkArea;
        var chromeW = mw.ActualWidth - Video.ActualWidth;
        var chromeH = mw.ActualHeight - Video.ActualHeight;
        var scale = Math.Min(1, Math.Min(area.Width * 0.85 / (w + chromeW), area.Height * 0.85 / (h + chromeH)));
        mw.Width = Math.Max(mw.MinWidth, w * scale + chromeW);
        mw.Height = Math.Max(mw.MinHeight, h * scale + chromeH);
        mw.Left = area.Left + (area.Width - mw.Width) / 2;
        mw.Top = area.Top + (area.Height - mw.Height) / 2;
    }

    private void UpdateFavorite()
    {
        var src = _player.Current?.Source;
        var p = _state.ActiveProfile;
        FavoriteButton.Visibility = src != null && p != null ? Visibility.Visible : Visibility.Collapsed;
        if (src != null && p != null)
        {
            var fav = _state.Library.IsFavorite(p.Id, src.Id);
            FavoriteButton.Icon = new SymbolIcon(SymbolRegular.Star24, filled: fav);
            FavoriteButton.ToolTip = fav ? "Favorilerden çıkar" : "Favorilere ekle";
        }
    }

    private void RefreshQueue()
    {
        QueueList.ItemsSource = null;
        QueueList.ItemsSource = _player.Queue.Items;
        QueueList.SelectedIndex = _player.Queue.Index;
        RepeatButton.Opacity = _settings.Current.Playback.EndOfPlaylist == EndOfPlaylist.Repeat ? 1 : 0.5;
    }

    // ---- kontrol çubuğunu gizleme ----

    private void SetControlsVisible(bool visible)
    {
        _hideTimer.Stop();
        _controlsVisible = visible && _player.Current != null;
        TopBar.Visibility = BottomBar.Visibility = _controlsVisible ? Visibility.Visible : Visibility.Collapsed;
        if (_pendingResume != null) Banner.Visibility = TopBar.Visibility;
        Overlay.Cursor = visible || _player.Current == null ? null : Cursors.None;
        if (!visible) GetCursorPos(out _hiddenAt);
        if (_controlsVisible && _player.Player.IsPlaying) _hideTimer.Start();
    }

    private void Overlay_MouseMove(object sender, MouseEventArgs e)
    {
        if (_player.Current == null) return;
        // WPF pencere oluşturulurken ve yerleşim değişirken de MouseMove gönderebilir.
        if (!_controlsVisible && GetCursorPos(out var pos) &&
            Math.Abs(pos.X - _hiddenAt.X) < 4 && Math.Abs(pos.Y - _hiddenAt.Y) < 4) return;
        SetControlsVisible(true);
    }

    private void Overlay_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        Overlay.Focus();
        if (e.OriginalSource != Overlay) return; // yalnız boş video alanı
        if (e.ClickCount == 2 && _player.Current != null) ToggleFullscreen();
        else if (e.ClickCount == 1 && _player.Current != null) _player.TogglePause();
    }

    private void Overlay_MouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (_player.Current == null) return;
        _player.ChangeVolume(e.Delta > 0 ? 5 : -5);
    }

    private void Overlay_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        var compact = e.NewSize.Width < 1000;
        VolumeText.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
        VolumeBar.Width = compact ? 66 : 110;
        _player.FillAspect = $"{(int)e.NewSize.Width}:{(int)Math.Max(1, e.NewSize.Height)}";
        if (_settings.Current.Video.AspectRatio == AspectRatio.Fill) _player.ApplyAspect(AspectRatio.Fill);
    }

    private void Overlay_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (Application.Current.MainWindow is MainWindow mw && mw.HandleShortcutKey(e)) e.Handled = true;
    }

    // ---- açma ----

    public void OpenFiles()
    {
        var dlg = new OpenFileDialog { Filter = MediaFiles.OpenFilter, Multiselect = true, Title = "Medya dosyası aç" };
        if (dlg.ShowDialog() == true) PlayPaths(dlg.FileNames);
    }

    public void OpenUrl()
    {
        var url = InputDialog.Show("Ağ adresi aç", "Oynatılacak adres (http, https, rtsp, rtmp, udp...)", placeholder: "https://ornek.com/yayin.m3u8");
        if (url == null) return;
        if (!url.Contains("://")) url = "http://" + url;
        _window.ExitVideoOnly();
        _player.PlayIn(Video, MediaFiles.FromUrl(url));
    }

    public void PlayPaths(IEnumerable<string> paths, bool fromWindows = false)
    {
        var all = paths.ToList();
        var subs = all.Where(p => MediaFiles.Subtitles.Contains(Path.GetExtension(p))).ToList();
        var items = MediaFiles.Expand(all);
        if (items.Count > 0)
        {
            if (!fromWindows) _window.ExitVideoOnly();
            if (subs.Count > 0) items[0] = items[0] with { Subtitles = subs };
            _player.Queue.Clear();
            _player.Queue.AddRange(items);
            _player.PlayQueueIndexIn(Video, 0);
        }
        else if (subs.Count > 0 && _player.Current != null)
            foreach (var s in subs) _player.LoadSubtitle(s);
        if (items.Count == 0 && subs.Count == 0)
            ShowBanner("Desteklenen bir medya dosyası bulunamadı.", null, null, true);
    }

    private void OpenFile_Click(object sender, RoutedEventArgs e) => OpenFiles();
    private void OpenUrl_Click(object sender, RoutedEventArgs e) => OpenUrl();

    private void OpenFolder_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFolderDialog { Title = "Klasör aç" };
        if (dlg.ShowDialog() == true) PlayPaths([dlg.FolderName]);
    }

    private void Overlay_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void Overlay_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] files) return;
        var onlySubs = files.All(f => MediaFiles.Subtitles.Contains(Path.GetExtension(f)));
        if (onlySubs && _player.Current != null)
        {
            foreach (var f in files) _player.LoadSubtitle(f);
            ShowBanner("Altyazı yüklendi.", null, null, false);
        }
        else PlayPaths(files);
    }

    // ---- kontroller ----

    private void PlayPause_Click(object sender, RoutedEventArgs e) => _player.TogglePause();
    private void Back_Click(object sender, RoutedEventArgs e) => _player.Seek(-TimeSpan.FromSeconds(_settings.Current.Playback.SeekStepSeconds));
    private void Forward_Click(object sender, RoutedEventArgs e) => _player.Seek(TimeSpan.FromSeconds(_settings.Current.Playback.SeekStepSeconds));
    private void Previous_Click(object sender, RoutedEventArgs e) => _player.Previous();
    private void Next_Click(object sender, RoutedEventArgs e) => _player.Next();
    private void Mute_Click(object sender, RoutedEventArgs e) => _player.ToggleMute();
    private void Fullscreen_Click(object sender, RoutedEventArgs e) => ToggleFullscreen();

    private void Favorite_Click(object sender, RoutedEventArgs e)
    {
        if (_player.Current?.Source is { } src && _state.ActiveProfile is { } p)
        {
            _state.Library.ToggleFavorite(p.Id, src);
            _state.Library.Save();
            UpdateFavorite();
        }
    }

    public void ApplyWindowMode()
    {
        if (_window.IsVideoOnly) EmptyState.Visibility = Visibility.Collapsed;
        WindowActions.Visibility = BackToApp.Visibility = _window.IsVideoOnly && !_window.IsFullscreen
            ? Visibility.Visible : Visibility.Collapsed;
        FullscreenButton.Icon = new SymbolIcon(_window.IsFullscreen ? SymbolRegular.FullScreenMinimize24 : SymbolRegular.FullScreenMaximize24);
        UpdateMaximizeButton();
        SetControlsVisible(!_window.IsVideoOnly);
    }

    private void UpdateMaximizeButton()
    {
        var maximized = _window.WindowState == WindowState.Maximized;
        MaximizeButton.ToolTip = maximized ? "Önceki boyuta dön" : "Ekranı kapla";
        MaximizeButton.Icon = new SymbolIcon(maximized ? SymbolRegular.SquareMultiple16 : SymbolRegular.Square16);
    }

    public void ToggleFullscreen() => _window.SetFullscreen(!_window.IsFullscreen);

    private void BackToApp_Click(object sender, RoutedEventArgs e) => _window.ExitVideoOnly();
    private void Minimize_Click(object sender, RoutedEventArgs e) => SystemCommands.MinimizeWindow(_window);
    private void Close_Click(object sender, RoutedEventArgs e) => _window.Close();
    private void Maximize_Click(object sender, RoutedEventArgs e)
    {
        if (_window.WindowState == WindowState.Maximized) SystemCommands.RestoreWindow(_window);
        else SystemCommands.MaximizeWindow(_window);
    }

    private void Title_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (!_window.IsVideoOnly || _window.IsFullscreen) return;
        e.Handled = true;
        if (e.ClickCount == 2) Maximize_Click(sender, e);
        else _window.DragMove();
    }

    private void VolumeBar_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_updatingVolume) return;
        _player.SetVolume((int)e.NewValue);
        if (_player.Player.Mute && e.NewValue > 0) _player.Player.Mute = false;
    }

    private void SeekBar_DragStarted(object sender, System.Windows.Controls.Primitives.DragStartedEventArgs e) => _seekDragging = true;

    private void SeekBar_DragCompleted(object sender, System.Windows.Controls.Primitives.DragCompletedEventArgs e)
    {
        _seekDragging = false;
        _player.SeekFraction(SeekBar.Value / SeekBar.Maximum);
    }

    private void SeekBar_MouseUp(object sender, MouseButtonEventArgs e)
    {
        if (!_seekDragging) _player.SeekFraction(SeekBar.Value / SeekBar.Maximum);
    }

    private static void ShowMenu(FrameworkElement target, IEnumerable<MenuItem> items)
    {
        var menu = new ContextMenu { PlacementTarget = target, Placement = System.Windows.Controls.Primitives.PlacementMode.Top };
        foreach (var i in items) menu.Items.Add(i);
        if (menu.Items.Count == 0) menu.Items.Add(new MenuItem { Header = "Seçenek yok", IsEnabled = false });
        menu.IsOpen = true;
    }

    private static MenuItem Item(string header, bool check, Action onClick)
    {
        var m = new MenuItem { Header = header, IsCheckable = true, IsChecked = check };
        m.Click += (_, _) => onClick();
        return m;
    }

    private void RateButton_Click(object sender, RoutedEventArgs e)
        => ShowMenu((FrameworkElement)sender, Rates.Select(r => Item($"{r:0.##}×", Math.Abs(_player.Player.Rate - r) < 0.01, () => { _player.SetRate(r); UpdateState(); })));

    private void AudioTracks_Click(object sender, RoutedEventArgs e)
        => ShowMenu((FrameworkElement)sender, _player.AudioTracks.Select(t => Item(t.Name, t.Id == _player.CurrentAudioTrack, () => _player.SetAudioTrack(t.Id))));

    private void Subtitles_Click(object sender, RoutedEventArgs e)
    {
        var items = _player.SubtitleTracks.Select(t => Item(t.Name, t.Id == _player.CurrentSubtitleTrack, () => _player.SetSubtitleTrack(t.Id))).ToList();
        var load = new MenuItem { Header = "Altyazı dosyası yükle…" };
        load.Click += (_, _) =>
        {
            var dlg = new OpenFileDialog { Filter = MediaFiles.SubtitleFilter, Title = "Altyazı dosyası" };
            if (dlg.ShowDialog() == true) _player.LoadSubtitle(dlg.FileName);
        };
        items.Add(load);
        ShowMenu((FrameworkElement)sender, items);
    }

    private void Aspect_Click(object sender, RoutedEventArgs e)
    {
        var cur = _settings.Current.Video.AspectRatio;
        (AspectRatio A, string N)[] opts = [(AspectRatio.Default, "Varsayılan"), (AspectRatio.R16x9, "16:9"), (AspectRatio.R4x3, "4:3"), (AspectRatio.R21x9, "21:9"), (AspectRatio.Fill, "Pencereyi doldur")];
        ShowMenu((FrameworkElement)sender, opts.Select(o => Item(o.N, o.A == cur, () =>
        {
            _settings.Current.Video.AspectRatio = o.A;
            _settings.Save();
            _player.ApplyAspect(o.A);
        })));
    }

    // ---- oynatma listesi ----

    private void PlaylistToggle_Click(object sender, RoutedEventArgs e)
        => PlaylistPanel.Visibility = PlaylistPanel.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;

    private void QueueList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (QueueList.SelectedIndex >= 0) _player.PlayQueueIndex(QueueList.SelectedIndex);
    }

    private void QueueList_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Delete && QueueList.SelectedIndex >= 0) { _player.Queue.RemoveAt(QueueList.SelectedIndex); e.Handled = true; }
        else if (e.Key == Key.Enter && QueueList.SelectedIndex >= 0) { _player.PlayQueueIndex(QueueList.SelectedIndex); e.Handled = true; }
    }

    private void Shuffle_Click(object sender, RoutedEventArgs e) => _player.Queue.Shuffle();

    private void Repeat_Click(object sender, RoutedEventArgs e)
    {
        var pb = _settings.Current.Playback;
        pb.EndOfPlaylist = pb.EndOfPlaylist == EndOfPlaylist.Repeat ? EndOfPlaylist.Stop : EndOfPlaylist.Repeat;
        _player.Queue.Repeat = pb.EndOfPlaylist == EndOfPlaylist.Repeat;
        _settings.Save();
        RefreshQueue();
    }

    private void ClearQueue_Click(object sender, RoutedEventArgs e)
    {
        _player.Clear();
    }

    // ---- bant ----

    public void ShowBanner(string text, string? action, Action? onAction, bool isError)
    {
        if (isError) _pendingResume = null;
        BannerText.Text = text;
        BannerIcon.Symbol = isError ? SymbolRegular.ErrorCircle24 : SymbolRegular.Info24;
        _bannerAction = onAction;
        BannerAction.Content = action;
        BannerAction.Visibility = action == null ? Visibility.Collapsed : Visibility.Visible;
        Banner.Visibility = Visibility.Visible;
        if (_pendingResume != null && !_controlsVisible) Banner.Visibility = Visibility.Collapsed;
        else SetControlsVisible(true);
    }

    private void BannerAction_Click(object sender, RoutedEventArgs e)
    {
        Banner.Visibility = Visibility.Collapsed;
        _bannerAction?.Invoke();
    }

    private void BannerClose_Click(object sender, RoutedEventArgs e)
    {
        Banner.Visibility = Visibility.Collapsed;
        _pendingResume = null;
    }

    // ---- kısayollar ----

    public void Execute(PlayerAction a)
    {
        var step = TimeSpan.FromSeconds(_settings.Current.Playback.SeekStepSeconds);
        switch (a)
        {
            case PlayerAction.PlayPause: _player.TogglePause(); break;
            case PlayerAction.SeekForward: _player.Seek(step); break;
            case PlayerAction.SeekBackward: _player.Seek(-step); break;
            case PlayerAction.SeekForwardLong: _player.Seek(TimeSpan.FromSeconds(60)); break;
            case PlayerAction.SeekBackwardLong: _player.Seek(TimeSpan.FromSeconds(-60)); break;
            case PlayerAction.VolumeUp: _player.ChangeVolume(5); break;
            case PlayerAction.VolumeDown: _player.ChangeVolume(-5); break;
            case PlayerAction.Mute: _player.ToggleMute(); break;
            case PlayerAction.Fullscreen:
                if (_player.Current != null) ToggleFullscreen();
                return;
            case PlayerAction.ExitFullscreen:
                if (_window.IsFullscreen) ToggleFullscreen();
                else _window.ExitVideoOnly();
                return;
            case PlayerAction.Next: _player.Next(); break;
            case PlayerAction.Previous: _player.Previous(); break;
            case PlayerAction.OpenFile: OpenFiles(); break;
            case PlayerAction.OpenUrl: OpenUrl(); break;
        }
        SetControlsVisible(true);
    }
}
