using System.Net;
using VOC.Core.Models;
using VOC.Core.Services;

namespace VOC.Tests;

/// <summary>Son incelemede bulunan hatalar için testler.</summary>
public class ReviewFixTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "voc-test-" + Guid.NewGuid());
    public void Dispose() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }

    // #1: Xtream kimlik bilgileri diske yazılan öğe adreslerinde bulunmamalı
    [Fact]
    public void XtreamMediaItems_DoNotEmbedCredentials_AndResolveAtPlayTime()
    {
        var x = new XtreamClient(new HttpClient(new FakeHttp()), "http://srv:8080", "kullanici", "GizliSifre");
        var live = x.ToMediaItem(new XtreamLiveStream { StreamId = 101, Name = "A" }, new Dictionary<string, string>(), LiveFormat.Ts);
        var movie = x.ToMediaItem(new XtreamVodStream { StreamId = 5, Name = "F", ContainerExtension = "mkv" }, new Dictionary<string, string>());
        Assert.DoesNotContain("GizliSifre", live.Url);
        Assert.DoesNotContain("GizliSifre", movie.Url);
        Assert.Equal("http://srv:8080/live/kullanici/GizliSifre/101.m3u8", x.ResolveUrl(live, LiveFormat.Hls));
        Assert.Equal("http://srv:8080/movie/kullanici/GizliSifre/5.mkv", x.ResolveUrl(movie, LiveFormat.Ts));
        var m3u = new MediaItem("id", "M", "http://other/x.ts", null, "G", MediaKind.Live, null);
        Assert.Equal("http://other/x.ts", x.ResolveUrl(m3u, LiveFormat.Ts));
    }

    [Fact]
    public async Task XtreamCatalogCache_DoesNotContainPassword()
    {
        var h = new FakeHttp();
        h.Responses[""] = "auth";
        h.Responses["get_live_streams"] = "live_streams";
        h.Responses["get_vod_streams"] = "vod_streams";
        var cat = new CatalogService(new HttpClient(h), Path.Combine(_dir, "cache"), new SettingsService(_dir));
        var p = new PlaylistProfile { Name = "X", Kind = ProfileKind.Xtream, Server = "srv", User = "u", Password = "GizliSifre" };
        await cat.LoadAsync(p, false, default);
        var file = Directory.GetFiles(Path.Combine(_dir, "cache"), "catalog.json", SearchOption.AllDirectories).Single();
        Assert.DoesNotContain("GizliSifre", File.ReadAllText(file));
    }

    // #2: hatalı/elle düzenlenmiş ayarlar oynatmayı çökertmemeli
    [Fact]
    public void BuildLibVlcOptions_InvalidColorAndNullSections_DoNotThrow()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(Path.Combine(_dir, "settings.json"), """{"Subtitle":{"Color":"kirmizi"},"Audio":null,"Network":null}""");
        var svc = new SettingsService(_dir);
        var o = svc.BuildLibVlcOptions();
        Assert.Contains("--freetype-color=16777215", o);
        Assert.Equal(80, svc.Current.Audio.DefaultVolume);
        Assert.Equal(1500, svc.Current.Network.CachingMs);
    }

    // #13: bozuk dosya sessizce silinip üzerine yazılmamalı
    [Fact]
    public void CorruptProfiles_AreBackedUpBeforeOverwrite()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(Path.Combine(_dir, "profiles.json"), "{ bozuk");
        var s = new ProfileStore(_dir);
        s.Save();
        Assert.Single(Directory.GetFiles(_dir, "profiles.json.bozuk-*"));
    }

    // #9: yerel M3U'daki göreli yollar listenin klasörüne göre çözülmeli
    [Fact]
    public void M3u_RelativeEntriesResolvedAgainstBaseDir()
    {
        var baseDir = Path.Combine(_dir, "muzik");
        var r = M3uParser.Parse(new StringReader("#EXTM3U\n#EXTINF:-1,Şarkı\nalbum\\sarki.mp3\nhttp://a/b.ts\nC:\\tam\\yol.mkv\n"), baseDir);
        Assert.Equal(Path.Combine(baseDir, "album", "sarki.mp3"), r.Items[0].Url);
        Assert.Equal("http://a/b.ts", r.Items[1].Url);
        Assert.Equal("C:\\tam\\yol.mkv", r.Items[2].Url);
    }

    private sealed class SlowCountingHttp : HttpMessageHandler
    {
        private int _current;
        public int Max;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct)
        {
            var c = Interlocked.Increment(ref _current);
            lock (this) Max = Math.Max(Max, c);
            await Task.Delay(40, ct);
            Interlocked.Decrement(ref _current);
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(FakeHttp.Fixture("short_epg")) };
        }
    }

    // #5: kaydırırken yüzlerce eşzamanlı EPG isteği gönderilmemeli
    [Fact]
    public async Task Epg_LimitsConcurrentXtreamRequests()
    {
        var h = new SlowCountingHttp();
        var svc = new EpgService();
        svc.Reset(new XtreamClient(new HttpClient(h), "http://s", "u", "p"));
        var items = Enumerable.Range(1, 30).Select(i => new MediaItem($"live:{i}", "K", "", null, "G", MediaKind.Live, null) { XtreamId = i });
        await Task.WhenAll(items.Select(i => svc.GetNowNextAsync(i, DateTimeOffset.Now)));
        Assert.InRange(h.Max, 1, EpgService.MaxConcurrentRequests);
    }

    private sealed class ThrowingHttp : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct)
            => throw new InvalidOperationException("beklenmeyen");
    }

    // #11: EPG hatası uygulamaya sızmamalı
    [Fact]
    public async Task Epg_UnexpectedErrors_ReturnNulls()
    {
        var svc = new EpgService();
        svc.Reset(new XtreamClient(new HttpClient(new ThrowingHttp()), "http://s", "u", "p"));
        var item = new MediaItem("live:1", "K", "", null, "G", MediaKind.Live, null) { XtreamId = 1 };
        Assert.Equal((null, null), await svc.GetNowNextAsync(item, DateTimeOffset.Now));
    }
}

public class EpgRetryTests
{
    private sealed class FlakyHttp : HttpMessageHandler
    {
        public int Calls;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct)
        {
            if (Interlocked.Increment(ref Calls) == 1) throw new HttpRequestException("geçici");
            return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = new StringContent(FakeHttp.Fixture("short_epg")) });
        }
    }

    [Fact]
    public async Task Epg_TransientFailure_IsRetried()
    {
        var h = new FlakyHttp();
        var svc = new EpgService();
        svc.Reset(new XtreamClient(new HttpClient(h), "http://s", "u", "p"));
        var item = new MediaItem("live:1", "K", "", null, "G", MediaKind.Live, null) { XtreamId = 1 };
        var at = DateTimeOffset.FromUnixTimeSeconds(1795773600 + 60);
        var (now, _) = await svc.GetNowNextAsync(item, at);
        Assert.Equal("Haberler", now?.Title);
    }
}
