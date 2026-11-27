using System.IO;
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

    public PlayerPage(PlayerService player, SettingsService settings, AppState state)
    {
        _player = player;
        _settings = settings;
        _state = state;
        InitializeComponent();
        Controls.BlackVideoBackground.Attach(Video);

        IsVisibleChanged += (_, e) => { if ((bool)e.NewValue) _player.MoveVideoTo(Video); };
        Video.LayoutUpdated += (_, _) => QueueOverlaySync();
        Loaded += (_, _) =>
        {
            if (Application.Current.MainWindow is { } mw)
            {
                mw.LocationChanged += (_, _) => QueueOverlaySync();
                mw.SizeChanged += (_, _) => QueueOverlaySync();
                mw.StateChanged += (_, _) => QueueOverlaySync();
                mw.ContentRendered += (_, _) => QueueOverlaySync();
            }
            QueueOverlaySync();
            // LibVLCSharp katmanı kendi konumunu gecikmeli ayarlayabiliyor; bir kez daha hizala.
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
            t.Tick += (_, _) => { t.Stop(); SyncOverlayWindow(); };
            t.Start();
        };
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
        _hideTimer.Tick += (_, _) => SetControlsVisible(false);
        ApplySettings();
        UpdateState();
        RefreshQueue();
    }

    /// <summary>
    /// LibVLCSharp'ın video üstü katman penceresi yalnız ana pencere taşınınca/boyutlanınca yer değiştirir.
    /// VideoView pencere içinde kaydığında (menü paneli, başlık çubuğu, tam ekran) katmanı elle hizalar.
    /// </summary>
    private void QueueOverlaySync() => Dispatcher.BeginInvoke(SyncOverlayWindow, DispatcherPriority.ContextIdle);

    private void SyncOverlayWindow()
    {
        if (!Video.IsVisible || PresentationSource.FromVisual(Video) is not { CompositionTarget: { } ct }) return;
        if (Window.GetWindow(Overlay) is not { } w || w == Application.Current.MainWindow) return;
        var p = ct.TransformFromDevice.Transform(Video.PointToScreen(new Point(0, 0)));
        if (Math.Abs(w.Left - p.X) > 0.5) w.Left = p.X;
        if (Math.Abs(w.Top - p.Y) > 0.5) w.Top = p.Y;
        if (Math.Abs(w.Width - Video.ActualWidth) > 0.5) w.Width = Video.ActualWidth;
        if (Math.Abs(w.Height - Video.ActualHeight) > 0.5) w.Height = Video.ActualHeight;
    }

    private static string Fmt(TimeSpan t) => t.TotalHours >= 1 ? t.ToString(@"h\:mm\:ss") : t.ToString(@"m\:ss");

    private void ApplySettings()
    {
        _hideTimer.Interval = TimeSpan.FromSeconds(Math.Max(1, _settings.Current.Interface.HideControlsSeconds));
        VolumeBar.Maximum = _settings.Current.Audio.MaxVolume;
        if (_player.Volume > VolumeBar.Maximum) _player.SetVolume((int)VolumeBar.Maximum);
    }

    // ---- durum ----

    private bool HasMedia => _player.Current != null && _player.Player.State is not (VLCState.Stopped or VLCState.NothingSpecial or VLCState.Ended);

    private void UpdateState()
    {
        var playing = _player.Player.IsPlaying;
        PlayPauseIcon.Symbol = playing ? SymbolRegular.Pause24 : SymbolRegular.Play24;
        EmptyState.Visibility = _player.Current == null ? Visibility.Visible : Visibility.Collapsed;
        Overlay.Background = _player.Current == null ? null : new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(1, 0, 0, 0));
        if (_player.Current == null) Overlay.SetResourceReference(Panel.BackgroundProperty, "ApplicationBackgroundBrush");
        TopBar.Visibility = BottomBar.Visibility = _player.Current == null ? Visibility.Collapsed : Visibility.Visible;

        _updatingVolume = true;
        VolumeBar.Value = _player.Volume;
        _updatingVolume = false;
        VolumeText.Text = _player.Player.Mute ? "Sessiz" : $"%{_player.Volume}";
        MuteButton.Icon = new SymbolIcon(_player.Player.Mute || _player.Volume == 0 ? SymbolRegular.SpeakerMute24 : SymbolRegular.Speaker224);
        RateButton.Content = $"{_player.Player.Rate:0.##}×";

        if (playing) _hideTimer.Start(); else { _hideTimer.Stop(); SetControlsVisible(true); }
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

    private void SetControlsVisible(bool v)
    {
        if (_player.Current == null) v = true;
        var vis = v ? Visibility.Visible : Visibility.Collapsed;
        if (_player.Current != null) { TopBar.Visibility = vis; BottomBar.Visibility = vis; }
        Overlay.Cursor = v ? null : Cursors.None;
    }

    private void Overlay_MouseMove(object sender, MouseEventArgs e)
    {
        SetControlsVisible(true);
        if (_player.Player.IsPlaying && !PlaylistPanel.IsMouseOver && !BottomBar.IsMouseOver)
        {
            _hideTimer.Stop();
            _hideTimer.Start();
        }
        else _hideTimer.Stop();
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
        _player.Play(MediaFiles.FromUrl(url));
    }

    public void PlayPaths(IEnumerable<string> paths)
    {
        var all = paths.ToList();
        var subs = all.Where(p => MediaFiles.Subtitles.Contains(Path.GetExtension(p))).ToList();
        var items = MediaFiles.Expand(all);
        if (items.Count > 0)
        {
            _player.Queue.Clear();
            _player.Queue.AddRange(items);
            _player.PlayQueueIndex(0);
        }
        if (subs.Count > 0 && _player.Current != null)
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

    /// <summary>Tam ekranda gezinme çerçevesinin iç boşluklarını yok sayıp pencereyi doldurur.</summary>
    public void SetEdgeToEdge(bool on)
    {
        Root.Margin = new Thickness(0);
        if (!on) return;
        Dispatcher.BeginInvoke(() =>
        {
            if (Application.Current.MainWindow is not { } mw || !IsLoaded) return;
            var p = TranslatePoint(new Point(0, 0), mw);
            var right = mw.ActualWidth - p.X - ActualWidth;
            var bottom = mw.ActualHeight - p.Y - ActualHeight;
            Root.Margin = new Thickness(-p.X, -p.Y, -right, -bottom);
        }, DispatcherPriority.Loaded);
    }

    public void ToggleFullscreen()
    {
        if (Application.Current.MainWindow is MainWindow mw)
        {
            mw.SetFullscreen(!mw.IsFullscreen);
            FullscreenButton.Icon = new SymbolIcon(mw.IsFullscreen ? SymbolRegular.FullScreenMinimize24 : SymbolRegular.FullScreenMaximize24);
        }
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
        BannerText.Text = text;
        BannerIcon.Symbol = isError ? SymbolRegular.ErrorCircle24 : SymbolRegular.Info24;
        _bannerAction = onAction;
        BannerAction.Content = action;
        BannerAction.Visibility = action == null ? Visibility.Collapsed : Visibility.Visible;
        Banner.Visibility = Visibility.Visible;
        SetControlsVisible(true);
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
            case PlayerAction.Fullscreen: if (_player.Current != null) ToggleFullscreen(); break;
            case PlayerAction.ExitFullscreen:
                if (Application.Current.MainWindow is MainWindow { IsFullscreen: true }) ToggleFullscreen();
                break;
            case PlayerAction.Next: _player.Next(); break;
            case PlayerAction.Previous: _player.Previous(); break;
            case PlayerAction.OpenFile: OpenFiles(); break;
            case PlayerAction.OpenUrl: OpenUrl(); break;
        }
        SetControlsVisible(true);
    }
}
