using System.Net;
using VOC.Core.Models;
using VOC.Core.Services;

namespace VOC.Tests;

public class StoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "voc-test-" + Guid.NewGuid());
    public void Dispose() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }

    private static MediaItem Item(string id) => new(id, "Ad " + id, "http://a/" + id, null, "G", MediaKind.Live, null);

    [Fact]
    public void ProfileStore_DoesNotWritePlainPassword_AndRoundTrips()
    {
        var s = new ProfileStore(_dir);
        var p = new PlaylistProfile { Name = "Benim IPTV", Kind = ProfileKind.Xtream, Server = "http://srv", User = "u", Password = "Gizli$ifre-123" };
        s.Add(p);
        s.ActiveId = p.Id;
        s.Save();
        var raw = File.ReadAllText(Path.Combine(_dir, "profiles.json"));
        Assert.DoesNotContain("Gizli$ifre-123", raw);

        var loaded = new ProfileStore(_dir);
        Assert.Equal("Gizli$ifre-123", loaded.All.Single().Password);
        Assert.Equal(p.Id, loaded.ActiveId);
    }

    [Fact]
    public void ProfileStore_UpdateAndRemove()
    {
        var s = new ProfileStore(_dir);
        var p = new PlaylistProfile { Name = "A", Kind = ProfileKind.M3u, Url = "http://x/list.m3u" };
        s.Add(p);
        s.ActiveId = p.Id;
        s.Update(p with { Name = "B" });
        Assert.Equal("B", s.All.Single().Name);
        s.Remove(p.Id);
        Assert.Empty(s.All);
        Assert.Null(s.ActiveId);
    }

    [Fact]
    public void Library_ToggleFavorite_PerProfile()
    {
        var lib = new LibraryStore(_dir);
        var p1 = Guid.NewGuid(); var p2 = Guid.NewGuid();
        Assert.True(lib.ToggleFavorite(p1, Item("1")));
        Assert.True(lib.IsFavorite(p1, "1"));
        Assert.False(lib.IsFavorite(p2, "1"));
        Assert.False(lib.ToggleFavorite(p1, Item("1")));
        Assert.Empty(lib.Favorites(p1));
    }

    [Fact]
    public void Library_Recents_NewestFirst_NoDuplicates_Max50_Persisted()
    {
        var lib = new LibraryStore(_dir);
        var p = Guid.NewGuid();
        for (int i = 0; i < 60; i++) lib.AddRecent(p, Item(i.ToString()));
        lib.AddRecent(p, Item("10"));
        var r = lib.Recents(p);
        Assert.Equal(50, r.Count);
        Assert.Equal("10", r[0].Id);
        Assert.Single(r, x => x.Id == "10");
        lib.Save();
        Assert.Equal("10", new LibraryStore(_dir).Recents(p)[0].Id);
    }

    [Fact]
    public void Library_Resume_SaveGetClear()
    {
        var lib = new LibraryStore(_dir);
        lib.SaveResume("movie:1", TimeSpan.FromSeconds(754));
        Assert.Equal(TimeSpan.FromSeconds(754), lib.GetResume("movie:1"));
        lib.ClearResume("movie:1");
        Assert.Null(lib.GetResume("movie:1"));
    }

    private sealed class CountingHttp(string body) : HttpMessageHandler
    {
        public int Calls;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct)
        {
            Calls++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) });
        }
    }

    private const string M3u = "#EXTM3U url-tvg=\"http://e/g.xml\"\n#EXTINF:-1 group-title=\"Ulusal\",TRT 1\nhttp://s/live/u/p/1.ts\n#EXTINF:-1 group-title=\"Filmler\",Film\nhttp://s/movie/u/p/2.mp4\n#EXTINF:-1 group-title=\"Spor\",Spor\nhttp://s/live/u/p/3.ts\n";

    [Fact]
    public async Task Catalog_M3u_SplitsKinds_GroupsInOrder_AndCaches()
    {
        var http = new CountingHttp(M3u);
        var settings = new SettingsService(_dir);
        var now = DateTimeOffset.UtcNow;
        var cat = new CatalogService(new HttpClient(http), Path.Combine(_dir, "cache"), settings, () => now);
        var p = new PlaylistProfile { Name = "L", Kind = ProfileKind.M3u, Url = "http://x/list.m3u" };

        var c = await cat.LoadAsync(p, false, default);
        Assert.Equal(2, c.Live.Count);
        Assert.Single(c.Movies);
        Assert.Equal(["Ulusal", "Spor"], c.Groups(MediaKind.Live));
        Assert.Equal("http://e/g.xml", c.EpgUrl);

        await cat.LoadAsync(p, false, default);
        Assert.Equal(1, http.Calls); // önbellekten

        await cat.LoadAsync(p, true, default);
        Assert.Equal(2, http.Calls); // zorla yenile

        now = now.AddHours(25);
        await cat.LoadAsync(p, false, default);
        Assert.Equal(3, http.Calls); // 24 saat aşıldı
    }

    [Fact]
    public async Task Catalog_M3u_LocalFile()
    {
        Directory.CreateDirectory(_dir);
        var path = Path.Combine(_dir, "yerel.m3u");
        File.WriteAllText(path, M3u);
        var cat = new CatalogService(new HttpClient(new CountingHttp("")), Path.Combine(_dir, "cache"), new SettingsService(_dir));
        var c = await cat.LoadAsync(new PlaylistProfile { Name = "Y", Kind = ProfileKind.M3u, Url = path }, false, default);
        Assert.Equal(2, c.Live.Count);
    }

    [Fact]
    public async Task Catalog_Xtream_UsesCategoryNamesAndLiveFormat()
    {
        var h = new FakeHttp();
        h.Responses[""] = "auth";
        h.Responses["get_live_categories"] = "live_categories";
        h.Responses["get_live_streams"] = "live_streams";
        h.Responses["get_vod_streams"] = "vod_streams";
        h.Responses["get_series"] = "series";
        var settings = new SettingsService(_dir);
        settings.Current.Network.LiveFormat = LiveFormat.Hls;
        var cat = new CatalogService(new HttpClient(h), Path.Combine(_dir, "cache"), settings);
        var c = await cat.LoadAsync(new PlaylistProfile { Name = "X", Kind = ProfileKind.Xtream, Server = "srv.example.com:8080", User = "u", Password = "p" }, false, default);
        Assert.Equal("Ulusal", c.Live[0].Group);
        Assert.EndsWith("/live/u/p/101.m3u8", cat.CreateXtream(new PlaylistProfile { Server = "srv.example.com:8080", User = "u", Password = "p" }).ResolveUrl(c.Live[0], LiveFormat.Hls));
        Assert.Equal(2, c.Movies.Count);
        Assert.Single(c.Series);
        Assert.Equal(2, c.Account!.MaxConnections);
    }
}
