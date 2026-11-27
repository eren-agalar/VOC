using System.Text;
using System.Text.Json;
using VOC.Core.Models;

namespace VOC.Core.Services;

public sealed class XtreamClient
{
    private readonly HttpClient _http;
    private readonly string _user;
    private readonly string _pass;

    public XtreamClient(HttpClient http, string server, string user, string pass)
    {
        _http = http;
        Server = NormalizeServer(server);
        _user = user;
        _pass = pass;
    }

    public string Server { get; }

    public static string NormalizeServer(string server)
    {
        var s = server.Trim();
        if (!s.Contains("://")) s = "http://" + s;
        var i = s.IndexOf("/player_api.php", StringComparison.OrdinalIgnoreCase);
        if (i >= 0) s = s[..i];
        return s.TrimEnd('/');
    }

    private string ApiUrl(string? action, string? extra = null)
    {
        var sb = new StringBuilder(Server).Append("/player_api.php?username=")
            .Append(Uri.EscapeDataString(_user)).Append("&password=").Append(Uri.EscapeDataString(_pass));
        if (action != null) sb.Append("&action=").Append(action);
        if (extra != null) sb.Append('&').Append(extra);
        return sb.ToString();
    }

    private string Seg(string kind, string id, string ext)
        => $"{Server}/{kind}/{Uri.EscapeDataString(_user)}/{Uri.EscapeDataString(_pass)}/{id}.{ext}";

    public string LiveUrl(int id, LiveFormat f) => Seg("live", id.ToString(), f == LiveFormat.Hls ? "m3u8" : "ts");
    public string MovieUrl(int id, string? ext) => Seg("movie", id.ToString(), string.IsNullOrEmpty(ext) ? "mp4" : ext);
    public string EpisodeUrl(string id, string? ext) => Seg("series", id, string.IsNullOrEmpty(ext) ? "mp4" : ext);

    private async Task<JsonDocument> GetAsync(string url, CancellationToken ct)
    {
        using var resp = await _http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        resp.EnsureSuccessStatusCode();
        await using var s = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        return await JsonDocument.ParseAsync(s, cancellationToken: ct).ConfigureAwait(false);
    }

    private async Task<IReadOnlyList<T>> GetListAsync<T>(string action, CancellationToken ct)
    {
        using var doc = await GetAsync(ApiUrl(action), ct).ConfigureAwait(false);
        if (doc.RootElement.ValueKind != JsonValueKind.Array) return [];
        var list = new List<T>(doc.RootElement.GetArrayLength());
        foreach (var el in doc.RootElement.EnumerateArray())
        {
            if (el.ValueKind != JsonValueKind.Object) continue;
            var item = el.Deserialize<T>();
            if (item != null) list.Add(item);
        }
        return list;
    }

    public async Task<XtreamAccountInfo> AuthenticateAsync(CancellationToken ct)
    {
        using var doc = await GetAsync(ApiUrl(null), ct).ConfigureAwait(false);
        var u = doc.RootElement.Obj("user_info");
        if (u.Str("auth") != "1")
            throw new XtreamAuthException("Kullanıcı adı veya şifre hatalı.");
        var exp = u.Long("exp_date");
        return new XtreamAccountInfo
        {
            Status = u.Str("status") ?? "",
            ExpiresAt = exp is > 0 ? DateTimeOffset.FromUnixTimeSeconds(exp.Value) : null,
            MaxConnections = (int)(u.Long("max_connections") ?? 0),
            ActiveConnections = (int)(u.Long("active_cons") ?? 0),
            IsTrial = u.Str("is_trial") == "1",
        };
    }

    public Task<IReadOnlyList<XtreamCategory>> GetLiveCategoriesAsync(CancellationToken ct) => GetListAsync<XtreamCategory>("get_live_categories", ct);
    public Task<IReadOnlyList<XtreamCategory>> GetVodCategoriesAsync(CancellationToken ct) => GetListAsync<XtreamCategory>("get_vod_categories", ct);
    public Task<IReadOnlyList<XtreamCategory>> GetSeriesCategoriesAsync(CancellationToken ct) => GetListAsync<XtreamCategory>("get_series_categories", ct);
    public Task<IReadOnlyList<XtreamLiveStream>> GetLiveStreamsAsync(CancellationToken ct) => GetListAsync<XtreamLiveStream>("get_live_streams", ct);
    public Task<IReadOnlyList<XtreamVodStream>> GetVodStreamsAsync(CancellationToken ct) => GetListAsync<XtreamVodStream>("get_vod_streams", ct);
    public Task<IReadOnlyList<XtreamSeries>> GetSeriesAsync(CancellationToken ct) => GetListAsync<XtreamSeries>("get_series", ct);

    public async Task<XtreamVodInfo> GetVodInfoAsync(int id, CancellationToken ct)
    {
        using var doc = await GetAsync(ApiUrl("get_vod_info", $"vod_id={id}"), ct).ConfigureAwait(false);
        var i = doc.RootElement.Obj("info");
        return new XtreamVodInfo
        {
            Plot = i.Str("plot") ?? i.Str("description"),
            Genre = i.Str("genre"),
            ReleaseDate = i.Str("releasedate") ?? i.Str("release_date"),
            Rating = i.Str("rating"),
            Image = i.Str("movie_image") ?? i.Str("cover_big"),
            Duration = i.Str("duration"),
            Director = i.Str("director"),
            Cast = i.Str("cast") ?? i.Str("actors"),
        };
    }

    public async Task<XtreamSeriesInfo> GetSeriesInfoAsync(int seriesId, CancellationToken ct)
    {
        using var doc = await GetAsync(ApiUrl("get_series_info", $"series_id={seriesId}"), ct).ConfigureAwait(false);
        var root = doc.RootElement;
        var i = root.Obj("info");
        var result = new XtreamSeriesInfo
        {
            Name = i.Str("name") ?? "",
            Cover = i.Str("cover"),
            Plot = i.Str("plot"),
            Genre = i.Str("genre"),
            ReleaseDate = i.Str("releaseDate") ?? i.Str("release_date"),
            Rating = i.Str("rating"),
        };

        void AddSeason(int fallbackSeason, JsonElement arr)
        {
            if (arr.ValueKind != JsonValueKind.Array) return;
            foreach (var e in arr.EnumerateArray())
            {
                if (e.ValueKind != JsonValueKind.Object) continue;
                var ep = e.Deserialize<XtreamEpisode>()!;
                var season = ep.Season > 0 ? ep.Season : fallbackSeason;
                if (!result.Seasons.TryGetValue(season, out var list)) result.Seasons[season] = list = new();
                list.Add(ep);
            }
        }

        var eps = root.Obj("episodes");
        if (eps.ValueKind == JsonValueKind.Object)
        {
            foreach (var p in eps.EnumerateObject())
                AddSeason(int.TryParse(p.Name, out var n) ? n : 1, p.Value);
        }
        else if (eps.ValueKind == JsonValueKind.Array)
        {
            int idx = 1;
            foreach (var arr in eps.EnumerateArray()) AddSeason(idx++, arr);
        }
        foreach (var l in result.Seasons.Values) l.Sort((a, b) => a.EpisodeNum.CompareTo(b.EpisodeNum));
        return result;
    }

    public async Task<IReadOnlyList<EpgEntry>> GetShortEpgAsync(int streamId, CancellationToken ct)
    {
        using var doc = await GetAsync(ApiUrl("get_short_epg", $"stream_id={streamId}"), ct).ConfigureAwait(false);
        var listings = doc.RootElement.Obj("epg_listings");
        if (listings.ValueKind != JsonValueKind.Array) return [];
        var list = new List<EpgEntry>();
        foreach (var e in listings.EnumerateArray())
        {
            var start = e.Long("start_timestamp");
            var stop = e.Long("stop_timestamp");
            if (start is null || stop is null) continue;
            list.Add(new EpgEntry(
                DateTimeOffset.FromUnixTimeSeconds(start.Value),
                DateTimeOffset.FromUnixTimeSeconds(stop.Value),
                DecodeB64(e.Str("title")) ?? "",
                DecodeB64(e.Str("description")) is { Length: > 0 } d ? d : null));
        }
        return list;
    }

    private static string? DecodeB64(string? s)
    {
        if (string.IsNullOrEmpty(s)) return s;
        try { return Encoding.UTF8.GetString(Convert.FromBase64String(s)); }
        catch (FormatException) { return s; }
    }

    private static string GroupOf(string? catId, IReadOnlyDictionary<string, string> cats)
        => catId != null && cats.TryGetValue(catId, out var n) && n.Length > 0 ? n : M3uParser.DefaultGroup;

    private static string? NullIfEmpty(string? s) => string.IsNullOrWhiteSpace(s) ? null : s;

    /// <summary>
    /// Oynatılabilir adres. Xtream öğelerinde adres kimlik bilgisi içerdiği için diske yazılmaz;
    /// oynatma anında güncel kullanıcı adı/şifreyle burada üretilir. Diğer öğelerde kayıtlı adres döner.
    /// </summary>
    public string ResolveUrl(MediaItem item, LiveFormat f)
    {
        if (item.XtreamId is not int id) return item.Url;
        if (item.Id.StartsWith("live:", StringComparison.Ordinal)) return LiveUrl(id, f);
        if (item.Id.StartsWith("movie:", StringComparison.Ordinal)) return MovieUrl(id, item.ContainerExtension);
        return item.Url;
    }

    // Not: format parametresi geriye dönük uyumluluk için duruyor; adres ResolveUrl ile üretilir.
    public MediaItem ToMediaItem(XtreamLiveStream s, IReadOnlyDictionary<string, string> cats, LiveFormat f)
        => new($"live:{s.StreamId}", s.Name, "", NullIfEmpty(s.StreamIcon), GroupOf(s.CategoryId, cats), MediaKind.Live, NullIfEmpty(s.EpgChannelId))
        { XtreamId = s.StreamId };

    public MediaItem ToMediaItem(XtreamVodStream s, IReadOnlyDictionary<string, string> cats)
        => new($"movie:{s.StreamId}", s.Name, "", NullIfEmpty(s.StreamIcon), GroupOf(s.CategoryId, cats), MediaKind.Movie, null)
        { XtreamId = s.StreamId, ContainerExtension = s.ContainerExtension, Rating = NullIfEmpty(s.Rating) };

    public MediaItem ToMediaItem(XtreamSeries s, IReadOnlyDictionary<string, string> cats)
        => new($"series:{s.SeriesId}", s.Name, "", NullIfEmpty(s.Cover), GroupOf(s.CategoryId, cats), MediaKind.Series, null)
        { XtreamId = s.SeriesId, Rating = NullIfEmpty(s.Rating), Year = s.ReleaseDate is { Length: >= 4 } y ? y[..4] : null };
}
