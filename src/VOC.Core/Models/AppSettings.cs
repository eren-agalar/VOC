namespace VOC.Core.Models;

public enum LiveFormat { Ts, Hls }
public enum CacheProfile { LowLatency, Balanced, Stable }
public enum HardwareDecoding { Auto, D3D11, Dxva2, Off }
public enum AspectRatio { Default, R16x9, R4x3, R21x9, Fill }
public enum DeinterlaceMode { Off, Auto, On }
public enum EndOfPlaylist { Stop, Repeat }

public sealed class AppSettings
{
    public InterfaceSettings Interface { get; set; } = new();
    public VideoSettings Video { get; set; } = new();
    public AudioSettings Audio { get; set; } = new();
    public SubtitleSettings Subtitle { get; set; } = new();
    public PlaybackSettings Playback { get; set; } = new();
    public NetworkSettings Network { get; set; } = new();
    /// <summary>Eylem adı → tuş ("Ctrl+O"). Boşsa varsayılanlar kullanılır.</summary>
    public Dictionary<string, string> Shortcuts { get; set; } = new();
    public AdvancedSettings Advanced { get; set; } = new();
}

public sealed class InterfaceSettings
{
    public AppTheme Theme { get; set; } = AppTheme.System;
    public int HideControlsSeconds { get; set; } = 3;
    public bool SingleInstance { get; set; } = true;
    public bool RememberLastPage { get; set; } = true;
    public bool FitWindowToVideo { get; set; }
    public string? LastPage { get; set; }
}

public sealed class VideoSettings
{
    public HardwareDecoding HardwareDecoding { get; set; } = HardwareDecoding.Auto;
    public AspectRatio AspectRatio { get; set; } = AspectRatio.Default;
    public DeinterlaceMode Deinterlace { get; set; } = DeinterlaceMode.Auto;
    public string DeinterlaceMethod { get; set; } = "yadif";
    public bool PreventScreenSaver { get; set; } = true;
}

public sealed class AudioSettings
{
    public int DefaultVolume { get; set; } = 80;
    /// <summary>Ses yükseltme üst sınırı: 100, 125 veya 200.</summary>
    public int MaxVolume { get; set; } = 125;
    public string PreferredLanguage { get; set; } = "tur";
    public bool Normalize { get; set; }
}

public sealed class SubtitleSettings
{
    public bool AutoLoad { get; set; } = true;
    public string PreferredLanguage { get; set; } = "tur";
    public string Encoding { get; set; } = "Windows-1254";
    public int FontSize { get; set; } = 0; // 0 = otomatik
    public string Color { get; set; } = "#FFFFFF";
    public bool Outline { get; set; } = true;
}

public sealed class PlaybackSettings
{
    public bool Resume { get; set; } = true;
    public EndOfPlaylist EndOfPlaylist { get; set; } = EndOfPlaylist.Stop;
    public int SeekStepSeconds { get; set; } = 10;
    public double DefaultRate { get; set; } = 1.0;
}

public sealed class NetworkSettings
{
    public NetworkSettings() => ApplyProfile(CacheProfile.Balanced);

    // Yalnız süreler saklanır, böylece eski ayarlar ve özel değerler korunur.
    public void ApplyProfile(CacheProfile profile) => (CachingMs, LiveCachingMs) = profile switch
    {
        CacheProfile.LowLatency => (500, 1000),
        CacheProfile.Balanced => (750, 1500),
        CacheProfile.Stable => (1500, 3000),
        _ => throw new ArgumentOutOfRangeException(nameof(profile)),
    };

    public int CachingMs { get; set; }
    public int LiveCachingMs { get; set; }
    public string UserAgent { get; set; } = "VOC/1.0";
    public LiveFormat LiveFormat { get; set; } = LiveFormat.Ts;
    public int RefreshHours { get; set; } = 24;
    public bool EpgEnabled { get; set; } = true;
    public int TimeoutSeconds { get; set; } = 20;
}

public sealed class AdvancedSettings
{
    public string ExtraLibVlcOptions { get; set; } = "";
    public bool Logging { get; set; }
}
