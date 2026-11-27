using System.IO;
using System.Windows;
using LibVLCSharp.Shared;
using VOC.Core.Models;
using VOC.Core.Services;

namespace VOC.Services;

public sealed record TrackInfo(int Id, string Name);

/// <summary>LibVLC MediaPlayer sarmalayıcısı. Tüm olaylar UI thread'ine aktarılır.</summary>
public sealed class PlayerService : IDisposable
{
    private readonly SettingsService _settings;
    private readonly LibraryStore _library;
    private string[] _options = [];
    private int _ticks;
    private LibVLC? _vlc;
    private Media? _media;
    private PlayRequest? _current;
    private readonly System.Windows.Threading.DispatcherTimer _resumeTimer;

    public PlayerService(SettingsService settings, LibraryStore library)
    {
        _settings = settings;
        _library = library;
        Queue = new PlayQueue { Repeat = settings.Current.Playback.EndOfPlaylist == EndOfPlaylist.Repeat };
        EnsureEngine();
        _resumeTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        _resumeTimer.Tick += (_, _) =>
        {
            SaveResume();
            // Çökme ya da elektrik kesintisinde son izlenenler ve konumlar kaybolmasın.
            if (_current != null && ++_ticks % 6 == 0) _library.Save();
        };
        _resumeTimer.Start();
    }

    public MediaPlayer Player { get; private set; } = null!;
    public PlayQueue Queue { get; }
    public PlayRequest? Current => _current;
    public bool IsLive => _current?.Kind == MediaKind.Live;

    /// <summary>Motor yeniden oluşturulduğunda (ayar değişikliği) VideoView yeniden bağlanmalı.</summary>
    public event Action? EngineRecreated;
    public event Action? StateChanged;
    public event Action<float>? PositionChanged;
    public event Action<TimeSpan>? TimeChanged;
    public event Action? TracksChanged;
    public event Action<string>? Error;
    public event Action? MediaChanged;
    /// <summary>Yeni medya başlarken kaldığı yer bulunduysa (konum).</summary>
    public event Action<TimeSpan>? ResumeAvailable;

    private Task _chain = Task.CompletedTask;
    private readonly object _chainLock = new();

    /// <summary>
    /// Engelleyici LibVLC çağrılarını (Stop, medya değiştirme) arka planda sırayla çalıştırır.
    /// UI thread'inde çağrılırsa video çıkışı pencere mesajı beklerken kilitlenme olur.
    /// </summary>
    private Task Enqueue(Action a)
    {
        lock (_chainLock)
        {
            _chain = _chain.ContinueWith(_ =>
            {
                try { a(); }
                catch (Exception e) { Ui(() => Error?.Invoke("Oynatma hatası: " + e.Message)); }
            }, CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);
            return _chain;
        }
    }

    private static void Ui(Action a)
    {
        var d = Application.Current?.Dispatcher;
        if (d == null) return;
        if (d.CheckAccess()) a(); else d.BeginInvoke(a);
    }

    private void EnsureEngine()
    {
        var opts = _settings.BuildLibVlcOptions();
        if (_vlc != null && opts.SequenceEqual(_options)) return;
        var hadPlayer = Player != null;
        int volume = hadPlayer ? Volume : _settings.Current.Audio.DefaultVolume;
        if (hadPlayer)
        {
            var oldPlayer = Player!;
            var oldVlc = _vlc;
            if (BoundView != null) BoundView.MediaPlayer = null;
            Enqueue(() => { oldPlayer.Stop(); oldPlayer.Dispose(); oldVlc?.Dispose(); });
        }
        _options = opts;
        try
        {
            _vlc = new LibVLC(opts);
        }
        catch (Exception)
        {
            // Ek parametreler hatalıysa varsayılanlarla dene.
            _vlc = new LibVLC();
            Ui(() => Error?.Invoke("Gelişmiş LibVLC parametreleri geçersiz; varsayılanlar kullanılıyor."));
        }
        if (_settings.Current.Advanced.Logging)
        {
            Directory.CreateDirectory(AppPaths.Logs);
            _vlc.SetLogFile(Path.Combine(AppPaths.Logs, $"libvlc-{DateTime.Now:yyyyMMdd-HHmmss}.log"));
        }
        Player = new MediaPlayer(_vlc) { EnableHardwareDecoding = _settings.Current.Video.HardwareDecoding != HardwareDecoding.Off };
        Player.Volume = volume;
        Volume = volume;
        Player.Playing += (_, _) => Ui(() =>
        {
            _startPending = false;
            _paused = false;
            if (_repause) { _repause = false; Player.SetPause(true); }
            if (Player.Volume != Volume) Player.Volume = Volume; // yeni ses çıkışı istenen seviyede başlasın
            StateChanged?.Invoke();
        });
        Player.Paused += (_, _) => Ui(() => { _paused = true; StateChanged?.Invoke(); });
        Player.Stopped += (_, _) => Ui(() => StateChanged?.Invoke());
        Player.LengthChanged += (_, e) => Interlocked.Exchange(ref _length, e.Length);
        Player.SeekableChanged += (_, e) => _seekable = e.Seekable != 0;
        Player.Buffering += (_, _) => { };
        Player.PositionChanged += (_, e) => Ui(() => PositionChanged?.Invoke(e.Position));
        Player.TimeChanged += (_, e) =>
        {
            Interlocked.Exchange(ref _time, e.Time);
            Ui(() => TimeChanged?.Invoke(TimeSpan.FromMilliseconds(e.Time)));
        };
        Player.ESAdded += (_, _) => Ui(() => TracksChanged?.Invoke());
        Player.ESDeleted += (_, _) => Ui(() => TracksChanged?.Invoke());
        Player.ESSelected += (_, _) => Ui(() => TracksChanged?.Invoke());
        Player.VolumeChanged += (_, _) => Ui(() => StateChanged?.Invoke());
        Player.Muted += (_, _) => Ui(() => StateChanged?.Invoke());
        Player.Unmuted += (_, _) => Ui(() => StateChanged?.Invoke());
        Player.EncounteredError += (_, _) => Ui(() =>
        {
            Error?.Invoke(IsLive ? "Yayın açılamadı. Kanal şu an yayında olmayabilir." : "Medya açılamadı.");
            StateChanged?.Invoke();
        });
        Player.EndReached += (_, _) => Ui(OnEndReached);
        if (hadPlayer)
        {
            if (BoundView != null) BoundView.MediaPlayer = Player;
            EngineRecreated?.Invoke();
        }
    }

    private void OnEndReached()
    {
        if (_current?.ResumeKey is { } key) _library.ClearResume(key);
        Queue.Repeat = _settings.Current.Playback.EndOfPlaylist == EndOfPlaylist.Repeat;
        var next = Queue.Next();
        if (next != null) Start(next, null);
        else StateChanged?.Invoke();
    }

    // LibVLC durum okuyucuları (Time, Length, IsSeekable) oynatıcı kilidini alır; arka planda Stop sürerken
    // UI thread'inden çağrılırsa kilitlenme riski olur. Bu yüzden değerler olaylardan önbelleğe alınır.
    private long _time;
    private long _length;
    private volatile bool _seekable;
    private bool _paused;
    private bool _repause;
    private bool _startPending;
    private TimeSpan? _pendingStartAt;

    /// <summary>Oynatma konumu (ms), olaylardan.</summary>
    public long Time => Interlocked.Read(ref _time);
    /// <summary>Süre (ms; bilinmiyorsa 0), olaylardan.</summary>
    public long Length => Interlocked.Read(ref _length);
    public bool IsSeekable => _seekable;

    /// <summary>
    /// Görüntüyü hedef VideoView'a bağlayıp yeni bir istek çalar. Önceki medya yeniden açılmaz;
    /// hedef henüz yüklenmediyse oynatma yüklenince başlar (aksi halde LibVLC kendi penceresini açar).
    /// </summary>
    public void PlayIn(LibVLCSharp.WPF.VideoView target, PlayRequest request, TimeSpan? startAt = null, bool replaceQueue = true)
    {
        if (replaceQueue) Queue.ReplaceWith(request);
        Bind(target, stopCurrent: true);
        WhenLoaded(target, () => Start(request, startAt));
    }

    /// <summary>Sıradaki bir öğeyi hedef görünümde çalar.</summary>
    public void PlayQueueIndexIn(LibVLCSharp.WPF.VideoView target, int index)
    {
        if (Queue.JumpTo(index) is not { } r) return;
        PlayIn(target, r, null, replaceQueue: false);
    }

    private void Bind(LibVLCSharp.WPF.VideoView target, bool stopCurrent)
    {
        if (BoundView == target && target.MediaPlayer == Player) return;
        if (stopCurrent && _current != null) { var p = Player; Enqueue(p.Stop); }
        if (BoundView != null && BoundView != target) BoundView.MediaPlayer = null;
        BoundView = target;
        target.MediaPlayer = Player;
    }

    private static void WhenLoaded(FrameworkElement target, Action a)
    {
        if (target.IsLoaded) { Ui(a); return; }
        RoutedEventHandler? h = null;
        h = (_, _) => { target.Loaded -= h; a(); };
        target.Loaded += h;
    }

    /// <summary>Oynatmayı durdurur ve oynatıcıyı boş duruma getirir.</summary>
    public void Clear()
    {
        Stop();
        Queue.Clear();
        _current = null;
        MediaChanged?.Invoke();
        StateChanged?.Invoke();
    }

    /// <summary>Tek bir öğeyi çalar (sırayı değiştirir).</summary>
    public void Play(PlayRequest request, TimeSpan? startAt = null)
    {
        Queue.ReplaceWith(request);
        Start(request, startAt);
    }

    public void PlayQueueIndex(int index)
    {
        if (Queue.JumpTo(index) is { } r) Start(r, null);
    }

    public void Next() { if (Queue.Next() is { } r) Start(r, null); }
    public void Previous() { if (Queue.Previous() is { } r) Start(r, null); }

    public void Retry() { if (_current != null) Start(_current, null); }

    private void Start(PlayRequest r, TimeSpan? startAt)
    {
        SaveResume();
        EnsureEngine();
        _current = r;
        var old = _media;
        Uri? uri = null;
        try { uri = r.Url.Contains("://") ? (Uri.TryCreate(r.Url, UriKind.Absolute, out var u) ? u : null) : new Uri(Path.GetFullPath(r.Url)); }
        catch (Exception e) when (e is ArgumentException or NotSupportedException or PathTooLongException or UriFormatException) { }
        if (uri == null)
        {
            _current = r;
            MediaChanged?.Invoke();
            Error?.Invoke("Adres geçersiz, açılamadı.");
            return;
        }
        _startPending = true;
        _pendingStartAt = startAt;
        _paused = false;
        Interlocked.Exchange(ref _time, startAt is { } st && st > TimeSpan.Zero ? (long)st.TotalMilliseconds : 0);
        Interlocked.Exchange(ref _length, 0);
        _seekable = false;
        _media = new Media(_vlc!, uri);
        var net = _settings.Current.Network;
        _media.AddOption($":network-caching={(r.Kind == MediaKind.Live ? net.LiveCachingMs : net.CachingMs)}");
        _media.AddOption($":http-user-agent={net.UserAgent}");
        _media.AddOption(":http-reconnect");
        if (startAt is { } s && s > TimeSpan.Zero) _media.AddOption($":start-time={s.TotalSeconds:0}");
        var media = _media;
        var player = Player;
        var rate = (float)_settings.Current.Playback.DefaultRate;
        var aspect = _settings.Current.Video.AspectRatio;
        Enqueue(() =>
        {
            player.Play(media);
            player.SetRate(rate);
            old?.Dispose();
        });
        ApplyAspect(aspect);
        MediaChanged?.Invoke();

        if (startAt == null && _settings.Current.Playback.Resume && r.ResumeKey is { } key && _library.GetResume(key) is { } pos)
            ResumeAvailable?.Invoke(pos);
    }

    public void SeekTo(TimeSpan t)
    {
        if (_current == null) return;
        if (IsSeekable) Player.Time = (long)t.TotalMilliseconds;
        else Start(_current, t); // medya daha açılmadıysa başlangıç konumuyla yeniden aç
    }

    public void TogglePause()
    {
        if (_startPending) return; // açılıyor: ikinci kez başlatma
        if (_paused) Player.SetPause(false);
        else if (Player.IsPlaying) Player.SetPause(true);
        else if (_current != null) Start(_current, null);
    }

    public void Stop()
    {
        SaveResume();
        var p = Player;
        Enqueue(p.Stop);
    }

    public void Seek(TimeSpan delta)
    {
        if (!IsSeekable) return;
        var t = Math.Max(0, Time + (long)delta.TotalMilliseconds);
        if (Length > 0) t = Math.Min(t, Length - 500);
        Interlocked.Exchange(ref _time, t);
        Player.Time = t;
    }

    public void SeekFraction(double f) { if (IsSeekable) Player.Position = (float)Math.Clamp(f, 0, 1); }

    public int MaxVolume => _settings.Current.Audio.MaxVolume;

    /// <summary>
    /// İstenen ses seviyesi. Sesi olmayan medyada LibVLC 0/-1 döndürdüğü için gösterge buradan okunur.
    /// </summary>
    public int Volume { get; private set; }

    public void SetVolume(int v)
    {
        Volume = Math.Clamp(v, 0, MaxVolume);
        Player.Volume = Volume;
        StateChanged?.Invoke();
    }

    public void ChangeVolume(int delta) => SetVolume(Volume + delta);
    public void ToggleMute() => Player.Mute = !Player.Mute;
    public void SetRate(double rate) => Player.SetRate((float)rate);

    public IReadOnlyList<TrackInfo> AudioTracks => Player.AudioTrackDescription.Select(t => new TrackInfo(t.Id, t.Name ?? $"Kanal {t.Id}")).ToList();
    public IReadOnlyList<TrackInfo> SubtitleTracks => Player.SpuDescription.Select(t => new TrackInfo(t.Id, t.Id == -1 ? "Kapalı" : t.Name ?? $"Altyazı {t.Id}")).ToList();
    public int CurrentAudioTrack => Player.AudioTrack;
    public int CurrentSubtitleTrack => Player.Spu;
    public void SetAudioTrack(int id) => Player.SetAudioTrack(id);
    public void SetSubtitleTrack(int id) => Player.SetSpu(id);

    public bool LoadSubtitle(string path)
        => Player.AddSlave(MediaSlaveType.Subtitle, new Uri(Path.GetFullPath(path)).AbsoluteUri, true);

    public void ApplyAspect(AspectRatio a)
    {
        Player.Scale = 0;
        Player.AspectRatio = a switch
        {
            AspectRatio.R16x9 => "16:9",
            AspectRatio.R4x3 => "4:3",
            AspectRatio.R21x9 => "21:9",
            _ => null,
        };
        if (a == AspectRatio.Fill && Player.Media != null)
        {
            // pencereyi doldur: oranı pencereye göre ayarla (VideoView boyutu PlayerPage'de verilir)
            Player.AspectRatio = FillAspect;
        }
    }

    /// <summary>"Doldur" modu için PlayerPage'in güncel en-boy oranı ("1280:720").</summary>
    public string? FillAspect { get; set; }

    public void SaveResume()
    {
        if (_current?.ResumeKey is not { } key || Player == null || !_settings.Current.Playback.Resume) return;
        if (_startPending) return; // yeni medya henüz başlamadı; eski konum yazılmasın
        var len = TimeSpan.FromMilliseconds(Math.Max(0, Length));
        var pos = TimeSpan.FromMilliseconds(Math.Max(0, Time));
        if (ResumePolicy.ShouldSave(pos, len)) _library.SaveResume(key, pos);
        else if (len > TimeSpan.Zero && pos >= len - TimeSpan.FromSeconds(60)) _library.ClearResume(key);
    }

    /// <summary>Görüntünün çizildiği VideoView.</summary>
    public LibVLCSharp.WPF.VideoView? BoundView { get; private set; }

    /// <summary>
    /// Görüntüyü başka bir VideoView'a taşır. LibVLC çizim penceresini oynatma sırasında değiştiremediği için
    /// çalan medya hedef yüklendikten sonra kaldığı yerden yeniden başlatılır.
    /// </summary>
    public void MoveVideoTo(LibVLCSharp.WPF.VideoView target)
    {
        if (BoundView == target && target.MediaPlayer == Player) return;
        // LibVLC durumu yerine kendi izlediğimiz durum: kuyruktaki Play henüz çalışmamış olabilir.
        var restart = _current != null && (_startPending || Player.IsPlaying || _paused);
        // Bekleyen başlatmada istenen konum korunur (null ise kaldığı yer önerisi yeniden gösterilir).
        TimeSpan? at = _startPending ? _pendingStartAt
            : IsLive ? TimeSpan.Zero
            : TimeSpan.FromMilliseconds(Time);
        var wasPaused = _paused && !IsLive;
        Bind(target, stopCurrent: restart);
        if (!restart) return;
        var req = _current!;
        WhenLoaded(target, () =>
        {
            Start(req, at);
            _repause = wasPaused; // oynamaya başlayınca yeniden duraklat (Playing olayında)
        });
    }

    public bool TakeSnapshot(string path) => Player.TakeSnapshot(0, path, 0, 0);

    public void Dispose()
    {
        SaveResume();
        _library.Save();
        _resumeTimer.Stop();
        var p = Player;
        var m = _media;
        var v = _vlc;
        // Kapanışta kilitlenmeyi önlemek için en fazla 2 sn bekle.
        Enqueue(() => { p?.Stop(); p?.Dispose(); m?.Dispose(); v?.Dispose(); }).Wait(TimeSpan.FromSeconds(2));
    }
}
