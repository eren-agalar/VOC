using System.IO;
using VOC.Core.Models;
using VOC.Core.Services;

namespace VOC.Services;

public static class MediaFiles
{
    public static readonly HashSet<string> VideoAudio = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mp4", ".mkv", ".avi", ".mov", ".wmv", ".flv", ".webm", ".m4v", ".mpg", ".mpeg", ".ts", ".m2ts", ".mts",
        ".3gp", ".ogv", ".vob", ".divx", ".rm", ".rmvb", ".asf", ".f4v",
        ".mp3", ".flac", ".wav", ".aac", ".m4a", ".ogg", ".opus", ".wma", ".ac3", ".dts", ".mka", ".ape",
    };

    public static readonly HashSet<string> Subtitles = new(StringComparer.OrdinalIgnoreCase) { ".srt", ".ass", ".ssa", ".vtt", ".sub" };
    public static readonly HashSet<string> Playlists = new(StringComparer.OrdinalIgnoreCase) { ".m3u", ".m3u8" };

    public const string OpenFilter =
        "Medya dosyaları|*.mp4;*.mkv;*.avi;*.mov;*.wmv;*.flv;*.webm;*.m4v;*.mpg;*.mpeg;*.ts;*.m2ts;*.mts;*.3gp;*.ogv;*.vob;*.mp3;*.flac;*.wav;*.aac;*.m4a;*.ogg;*.opus;*.wma;*.mka;*.m3u;*.m3u8|Tüm dosyalar|*.*";

    public const string SubtitleFilter = "Altyazı|*.srt;*.ass;*.ssa;*.vtt;*.sub|Tüm dosyalar|*.*";

    public static PlayRequest FromPath(string path)
        => new(path, Path.GetFileNameWithoutExtension(path), MediaKind.Movie, path);

    public static PlayRequest FromUrl(string url)
    {
        var kind = M3uParser.Classify(url) == MediaKind.Live && !HasMediaExtension(url) ? MediaKind.Live : MediaKind.Movie;
        var name = Uri.TryCreate(url, UriKind.Absolute, out var u) && u.Segments.Length > 0 ? Uri.UnescapeDataString(u.Segments[^1]) : url;
        return new PlayRequest(url, string.IsNullOrWhiteSpace(name) || name == "/" ? url : name, kind, kind == MediaKind.Live ? null : url);
    }

    private static bool HasMediaExtension(string url)
    {
        var q = url.IndexOfAny(['?', '#']);
        var p = q >= 0 ? url[..q] : url;
        var ext = Path.GetExtension(p);
        return !string.IsNullOrEmpty(ext) && VideoAudio.Contains(ext) && !ext.Equals(".ts", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Dosya/klasör listesini çalınabilir isteklere çevirir. Klasörler (alt klasörsüz) ad sırasıyla açılır, M3U dosyaları içerikleriyle genişletilir.</summary>
    public static List<PlayRequest> Expand(IEnumerable<string> paths)
    {
        var list = new List<PlayRequest>();
        foreach (var p in paths)
        {
            if (Directory.Exists(p))
            {
                list.AddRange(Directory.EnumerateFiles(p)
                    .Where(f => VideoAudio.Contains(Path.GetExtension(f)))
                    .Order(StringComparer.CurrentCultureIgnoreCase)
                    .Select(FromPath));
            }
            else if (File.Exists(p))
            {
                var ext = Path.GetExtension(p);
                if (Playlists.Contains(ext))
                {
                    using var r = new StreamReader(p);
                    // Listedeki göreli yollar, listenin bulunduğu klasöre göre çözülür.
                    foreach (var i in M3uParser.Parse(r, Path.GetDirectoryName(Path.GetFullPath(p))).Items)
                        list.Add(new PlayRequest(i.Url, i.Name, i.Kind, i.Kind == MediaKind.Live ? null : i.Url));
                }
                else if (!Subtitles.Contains(ext))
                {
                    list.Add(FromPath(p));
                }
            }
        }
        return list;
    }
}
