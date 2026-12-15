using VOC.Core.Models;

namespace VOC.Core.Services;

public sealed class SettingsService
{
    private readonly string _path;

    public SettingsService(string dir)
    {
        _path = Path.Combine(dir, "settings.json");
        Current = Normalize(JsonFile.Read<AppSettings>(_path) ?? new AppSettings());
    }

    /// <summary>Elle düzenlenmiş/içe aktarılmış dosyada eksik (null) bölümleri varsayılanla doldurur.</summary>
    private static AppSettings Normalize(AppSettings s)
    {
        s.Interface ??= new(); s.Video ??= new(); s.Audio ??= new(); s.Subtitle ??= new();
        s.Playback ??= new(); s.Network ??= new(); s.Shortcuts ??= new(); s.Advanced ??= new();
        s.Subtitle.Encoding ??= "Windows-1254";
        s.Subtitle.Color ??= "#FFFFFF";
        s.Network.UserAgent ??= "VOC/1.0";
        s.Advanced.ExtraLibVlcOptions ??= "";
        return s;
    }

    private static int ParseColor(string? hex)
        => int.TryParse(hex?.TrimStart('#'), System.Globalization.NumberStyles.HexNumber, null, out var v) ? v & 0xFFFFFF : 0xFFFFFF;

    public AppSettings Current { get; private set; }
    public event Action? Changed;

    public void Save()
    {
        JsonFile.Write(_path, Current);
        Changed?.Invoke();
    }

    /// <summary>Düzenleme için bağımsız kopya.</summary>
    public AppSettings Clone()
        => System.Text.Json.JsonSerializer.Deserialize<AppSettings>(
               System.Text.Json.JsonSerializer.Serialize(Current, JsonFile.Options), JsonFile.Options)!;

    /// <summary>Düzenlenen kopyayı etkin ayar yapar ve kaydeder.</summary>
    public void Apply(AppSettings settings)
    {
        Current = settings;
        Save();
    }

    public void Export(string path) => JsonFile.Write(path, Current);

    public bool Import(string path)
    {
        var s = JsonFile.Read<AppSettings>(path, backupCorrupt: false);
        if (s == null) return false;
        Apply(Normalize(s));
        return true;
    }

    public void ResetToDefaults()
    {
        Current = new AppSettings();
        Changed?.Invoke();
    }

    public string[] BuildMediaOptions(Uri uri, MediaKind kind)
    {
        if (uri.IsFile) return [];
        var network = Current.Network;
        var live = kind == MediaKind.Live;
        var options = new List<string> { $":network-caching={(live ? network.LiveCachingMs : network.CachingMs)}" };
        if (live) options.Add($":live-caching={network.LiveCachingMs}");
        if (uri.Scheme is "http" or "https")
        {
            options.Add($":http-user-agent={network.UserAgent}");
            options.Add(":http-reconnect");
        }
        return options.ToArray();
    }

    public string[] BuildLibVlcOptions()
    {
        var s = Current;
        var o = new List<string>
        {
            $"--subsdec-encoding={s.Subtitle.Encoding}",
            "--avcodec-hw=" + s.Video.HardwareDecoding switch
            {
                HardwareDecoding.D3D11 => "d3d11va",
                HardwareDecoding.Dxva2 => "dxva2",
                HardwareDecoding.Off => "none",
                _ => "any",
            },
        };
        if (s.Subtitle.AutoLoad) o.Add("--sub-autodetect-file"); else o.Add("--no-sub-autodetect-file");
        if (s.Subtitle.FontSize > 0) o.Add($"--freetype-fontsize={s.Subtitle.FontSize}");
        o.Add($"--freetype-color={ParseColor(s.Subtitle.Color)}");
        o.Add(s.Subtitle.Outline ? "--freetype-outline-thickness=4" : "--freetype-outline-thickness=0");
        if (!string.IsNullOrWhiteSpace(s.Audio.PreferredLanguage)) o.Add($"--audio-language={s.Audio.PreferredLanguage}");
        if (!string.IsNullOrWhiteSpace(s.Subtitle.PreferredLanguage)) o.Add($"--sub-language={s.Subtitle.PreferredLanguage}");
        if (s.Audio.Normalize) o.Add("--audio-filter=normvol");
        o.Add(s.Video.Deinterlace switch
        {
            DeinterlaceMode.Off => "--deinterlace=0",
            DeinterlaceMode.On => "--deinterlace=1",
            _ => "--deinterlace=-1",
        });
        o.Add($"--deinterlace-mode={s.Video.DeinterlaceMethod}");
        if (!s.Video.PreventScreenSaver) o.Add("--no-disable-screensaver");
        o.Add("--no-video-title-show");
        if (s.Advanced.Logging) o.Add("--verbose=1"); 
        o.AddRange(s.Advanced.ExtraLibVlcOptions.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        return o.ToArray();
    }
}
