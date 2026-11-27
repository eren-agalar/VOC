using System.Text.Json.Serialization;

namespace VOC.Core.Models;

public enum ProfileKind { M3u, Xtream }

public sealed record PlaylistProfile
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Name { get; init; } = "";
    public ProfileKind Kind { get; init; }
    /// <summary>M3U: http(s) adresi veya yerel dosya yolu.</summary>
    public string? Url { get; init; }
    public string? Server { get; init; }
    public string? User { get; init; }
    /// <summary>Yalnız bellekte düz metin; diske <see cref="ProtectedPassword"/> olarak yazılır.</summary>
    [JsonIgnore] public string? Password { get; init; }
    public string? ProtectedPassword { get; init; }
}

public sealed class Catalog
{
    public List<MediaItem> Live { get; set; } = new();
    public List<MediaItem> Movies { get; set; } = new();
    public List<MediaItem> Series { get; set; } = new();
    public string? EpgUrl { get; set; }
    public XtreamAccountInfo? Account { get; set; }
    public DateTimeOffset FetchedAt { get; set; }
    /// <summary>Yenileme başarısız olup eski önbellek döndüyse hata mesajı.</summary>
    [JsonIgnore] public string? StaleReason { get; set; }

    public List<MediaItem> Of(MediaKind k) => k switch
    {
        MediaKind.Live => Live,
        MediaKind.Movie => Movies,
        _ => Series,
    };

    /// <summary>Gruplar, listede ilk görüldükleri sırayla.</summary>
    public List<string> Groups(MediaKind k)
    {
        var seen = new HashSet<string>();
        var result = new List<string>();
        foreach (var i in Of(k)) if (seen.Add(i.Group)) result.Add(i.Group);
        return result;
    }
}
