using System.Text;
using VOC.Core.Models;

namespace VOC.Core.Services;

/// <summary>Bir profilin içerik kataloğunu indirir, önbelleğe alır ve RefreshHours dolunca yeniler.</summary>
public sealed class CatalogService
{
    private readonly HttpClient _http;
    private readonly string _cacheDir;
    private readonly SettingsService _settings;
    private readonly Func<DateTimeOffset> _clock;

    public CatalogService(HttpClient http, string cacheDir, SettingsService settings, Func<DateTimeOffset>? clock = null)
    {
        _http = http;
        _cacheDir = cacheDir;
        _settings = settings;
        _clock = clock ?? (() => DateTimeOffset.UtcNow);
    }

    public XtreamClient CreateXtream(PlaylistProfile p)
        => new(_http, p.Server ?? "", p.User ?? "", p.Password ?? "");

    private string CachePath(Guid id) => Path.Combine(_cacheDir, id.ToString("N"), "catalog.json");

    public async Task<Catalog> LoadAsync(PlaylistProfile p, bool forceRefresh, CancellationToken ct)
    {
        var path = CachePath(p.Id);
        // Büyük katalog (on binlerce kayıt) UI thread'ini dondurmasın diye arka planda okunur.
        var cached = await Task.Run(() => JsonFile.Read<Catalog>(path), ct).ConfigureAwait(false);
        var maxAge = TimeSpan.FromHours(Math.Max(1, _settings.Current.Network.RefreshHours));
        if (!forceRefresh && cached != null && _clock() - cached.FetchedAt < maxAge)
            return cached;

        try
        {
            var fresh = p.Kind == ProfileKind.Xtream ? await FetchXtreamAsync(p, ct).ConfigureAwait(false)
                                                     : await FetchM3uAsync(p, ct).ConfigureAwait(false);
            fresh.FetchedAt = _clock();
            await Task.Run(() => JsonFile.Write(path, fresh), ct).ConfigureAwait(false);
            return fresh;
        }
        catch (Exception e) when (cached != null && e is not OperationCanceledException and not XtreamAuthException)
        {
            cached.StaleReason = ErrorText.For(e);
            return cached;
        }
    }

    public void ClearCache(Guid? profileId = null)
    {
        var dir = profileId is { } id ? Path.Combine(_cacheDir, id.ToString("N")) : _cacheDir;
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
    }

    private async Task<Catalog> FetchM3uAsync(PlaylistProfile p, CancellationToken ct)
    {
        var url = p.Url?.Trim() ?? throw new InvalidOperationException("Liste adresi boş.");
        M3uResult r;
        if (url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            using var resp = await _http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
            resp.EnsureSuccessStatusCode();
            await using var s = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            using var reader = new StreamReader(s, Encoding.UTF8, true);
            r = await Task.Run(() => M3uParser.Parse(reader), ct).ConfigureAwait(false);
        }
        else
        {
            r = await Task.Run(() =>
            {
                using var reader = new StreamReader(url, Encoding.UTF8, true);
                return M3uParser.Parse(reader, Path.GetDirectoryName(Path.GetFullPath(url)));
            }, ct).ConfigureAwait(false);
        }
        var c = new Catalog { EpgUrl = r.EpgUrl };
        foreach (var i in r.Items) c.Of(i.Kind).Add(i);
        return c;
    }

    private async Task<Catalog> FetchXtreamAsync(PlaylistProfile p, CancellationToken ct)
    {
        var x = CreateXtream(p);
        var account = await x.AuthenticateAsync(ct).ConfigureAwait(false);
        var liveCats = x.GetLiveCategoriesAsync(ct);
        var vodCats = x.GetVodCategoriesAsync(ct);
        var serCats = x.GetSeriesCategoriesAsync(ct);
        var live = x.GetLiveStreamsAsync(ct);
        var vod = x.GetVodStreamsAsync(ct);
        var ser = x.GetSeriesAsync(ct);
        await Task.WhenAll(liveCats, vodCats, serCats, live, vod, ser).ConfigureAwait(false);

        static Dictionary<string, string> Map(IReadOnlyList<XtreamCategory> cats)
        {
            var d = new Dictionary<string, string>();
            foreach (var c in cats) d.TryAdd(c.Id, c.Name);
            return d;
        }

        var format = _settings.Current.Network.LiveFormat;
        var lc = Map(liveCats.Result); var vc = Map(vodCats.Result); var sc = Map(serCats.Result);
        return new Catalog
        {
            Account = account,
            Live = live.Result.Select(s => x.ToMediaItem(s, lc, format)).ToList(),
            Movies = vod.Result.Select(s => x.ToMediaItem(s, vc)).ToList(),
            Series = ser.Result.Select(s => x.ToMediaItem(s, sc)).ToList(),
        };
    }
}

public static class ErrorText
{
    /// <summary>Kullanıcıya gösterilecek Türkçe hata metni.</summary>
    public static string For(Exception e) => e switch
    {
        XtreamAuthException a => a.Message,
        HttpRequestException { StatusCode: { } code } => $"Sunucu hata döndürdü ({(int)code}).",
        HttpRequestException => "Sunucuya bağlanılamadı. Adresi ve internet bağlantınızı kontrol edin.",
        TaskCanceledException => "Sunucu zamanında yanıt vermedi.",
        System.Text.Json.JsonException => "Sunucudan gelen yanıt okunamadı.",
        FileNotFoundException or DirectoryNotFoundException => "Liste dosyası bulunamadı.",
        InvalidOperationException i => i.Message,
        _ => "Beklenmeyen hata: " + e.Message,
    };
}
