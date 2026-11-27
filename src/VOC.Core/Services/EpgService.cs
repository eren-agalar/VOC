using System.Collections.Concurrent;
using VOC.Core.Models;

namespace VOC.Core.Services;

/// <summary>Kanallar için "şu an / sırada" bilgisi. Xtream'de get_short_epg, M3U'da XMLTV kullanılır.</summary>
public sealed class EpgService
{
    private static readonly TimeSpan XtreamCacheTtl = TimeSpan.FromMinutes(10);
    /// <summary>Sağlayıcıyı yormamak için aynı anda en fazla bu kadar EPG isteği.</summary>
    public const int MaxConcurrentRequests = 4;
    private readonly SemaphoreSlim _gate = new(MaxConcurrentRequests);
    private Dictionary<string, List<EpgEntry>> _xmltv = new();
    private readonly ConcurrentDictionary<int, (DateTimeOffset At, IReadOnlyList<EpgEntry> List)> _xtreamCache = new();
    private XtreamClient? _xtream;

    public bool Enabled { get; set; } = true;

    /// <summary>Aktif profil değiştiğinde çağrılır; önceki EPG verisi temizlenir.</summary>
    public void Reset(XtreamClient? xtream)
    {
        _xtream = xtream;
        _xmltv = new();
        _xtreamCache.Clear();
    }

    public void LoadXmltv(Stream s) => _xmltv = XmltvParser.Parse(s);

    public async Task LoadXmltvAsync(HttpClient http, string url, CancellationToken ct)
    {
        await using var s = await http.GetStreamAsync(url, ct).ConfigureAwait(false);
        var ms = new MemoryStream();
        await s.CopyToAsync(ms, ct).ConfigureAwait(false);
        ms.Position = 0;
        var parsed = await Task.Run(() => XmltvParser.Parse(ms), ct).ConfigureAwait(false);
        _xmltv = parsed;
    }

    public async Task<(EpgEntry? Now, EpgEntry? Next)> GetNowNextAsync(MediaItem item, DateTimeOffset now, CancellationToken ct = default)
    {
        if (!Enabled || item.Kind != MediaKind.Live) return (null, null);
        if (item.EpgId != null && _xmltv.TryGetValue(item.EpgId, out var list))
            return NowNext(list, now);
        if (_xtream != null && item.XtreamId is int id)
        {
            if (!_xtreamCache.TryGetValue(id, out var c) || now - c.At > XtreamCacheTtl)
            {
                await _gate.WaitAsync(ct).ConfigureAwait(false);
                try
                {
                    // Bekleme sırasında başka bir istek aynı kanalı yüklemiş olabilir.
                    if (_xtreamCache.TryGetValue(id, out var fresh) && now - fresh.At <= XtreamCacheTtl) c = fresh;
                    else
                    {
                        IReadOnlyList<EpgEntry> list2;
                        // Geçici ağ hatalarında bir kez daha dene.
                        try { list2 = await _xtream.GetShortEpgAsync(id, ct).ConfigureAwait(false); }
                        catch (Exception e) when (e is not OperationCanceledException || !ct.IsCancellationRequested)
                        { list2 = await _xtream.GetShortEpgAsync(id, ct).ConfigureAwait(false); }
                        c = (now, list2);
                    }
                }
                catch (Exception e) when (e is not OperationCanceledException || !ct.IsCancellationRequested)
                {
                    // EPG isteğe bağlıdır: hiçbir hata kanal listesini ya da uygulamayı etkilememeli.
                    // Hata kısa süre önbellekte kalır (1 dk sonra yeniden denenir), 10 dk değil.
                    c = (now - XtreamCacheTtl + TimeSpan.FromMinutes(1), []);
                }
                finally
                {
                    _gate.Release();
                }
                _xtreamCache[id] = c;
            }
            return NowNext(c.List, now);
        }
        return (null, null);
    }

    public static (EpgEntry? Now, EpgEntry? Next) NowNext(IReadOnlyList<EpgEntry> list, DateTimeOffset now)
    {
        for (int i = 0; i < list.Count; i++)
        {
            var e = list[i];
            if (e.Start <= now && now < e.End)
                return (e, i + 1 < list.Count ? list[i + 1] : null);
            if (e.Start > now)
                return (null, e);
        }
        return (null, null);
    }
}
