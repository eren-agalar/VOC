namespace VOC.Core.Models;

public enum MediaKind { Live, Movie, Series }

/// <summary>Listelerde gösterilen tek bir içerik (kanal, film veya dizi).</summary>
/// <param name="Id">Kararlı kimlik (M3U: URL hash'i, Xtream: "live:101" gibi).</param>
/// <param name="Url">Oynatılabilir adres; Xtream dizilerinde boş (bölümler ayrıca yüklenir).</param>
public sealed record MediaItem(
    string Id, string Name, string Url, string? Logo, string Group, MediaKind Kind, string? EpgId)
{
    /// <summary>Xtream sayısal kimliği (stream_id / series_id); M3U'da null.</summary>
    public int? XtreamId { get; init; }
    public string? ContainerExtension { get; init; }
    public string? Rating { get; init; }
    public string? Year { get; init; }
}

public sealed record M3uResult(IReadOnlyList<MediaItem> Items, string? EpgUrl);
