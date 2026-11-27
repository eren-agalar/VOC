using VOC.Core.Models;
using VOC.Core.Services;

namespace VOC.Tests;

public class XtreamClientTests
{
    private static (XtreamClient c, FakeHttp h) Make(string user = "u", string pass = "p", string server = "http://srv.example.com:8080")
    {
        var h = new FakeHttp();
        return (new XtreamClient(new HttpClient(h), server, user, pass), h);
    }

    [Theory]
    [InlineData("srv.example.com:8080", "http://srv.example.com:8080")]
    [InlineData("http://srv.example.com:8080/", "http://srv.example.com:8080")]
    [InlineData("  https://srv.example.com  ", "https://srv.example.com")]
    [InlineData("http://srv.example.com:8080/player_api.php", "http://srv.example.com:8080")]
    public void NormalizeServer_Works(string input, string expected)
        => Assert.Equal(expected, XtreamClient.NormalizeServer(input));

    [Fact]
    public async Task Authenticate_ReadsAccountInfo()
    {
        var (c, h) = Make();
        h.Responses[""] = "auth";
        var a = await c.AuthenticateAsync(default);
        Assert.Equal("Active", a.Status);
        Assert.Equal(2, a.MaxConnections);
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1798761600), a.ExpiresAt);
        Assert.Equal("http://srv.example.com:8080/player_api.php?username=u&password=p", h.Requests[0].ToString());
    }

    [Fact]
    public async Task Authenticate_AuthZero_Throws()
    {
        var (c, h) = Make();
        h.Responses[""] = "auth_fail";
        await Assert.ThrowsAsync<XtreamAuthException>(() => c.AuthenticateAsync(default));
    }

    [Fact]
    public async Task SpecialCharsInCredentials_AreEscaped()
    {
        var (c, h) = Make(user: "a@b", pass: "p#&+ x");
        await c.GetLiveCategoriesAsync(default);
        Assert.Contains("username=a%40b&password=p%23%26%2B%20x&action=get_live_categories", h.Requests[0].AbsoluteUri);
        Assert.Equal("http://srv.example.com:8080/live/a%40b/p%23%26%2B%20x/101.ts", c.LiveUrl(101, LiveFormat.Ts));
    }

    [Fact]
    public async Task Categories_AcceptNumberOrStringIds()
    {
        var (c, h) = Make();
        h.Responses["get_live_categories"] = "live_categories";
        var cats = await c.GetLiveCategoriesAsync(default);
        Assert.Equal(["1", "2"], cats.Select(x => x.Id));
        Assert.Equal("Spor", cats[1].Name);
    }

    [Fact]
    public async Task LiveStreams_FlexibleFields()
    {
        var (c, h) = Make();
        h.Responses["get_live_streams"] = "live_streams";
        var s = await c.GetLiveStreamsAsync(default);
        Assert.Equal([101, 102, 103], s.Select(x => x.StreamId));
        Assert.Equal("2", s[1].CategoryId);
        Assert.Null(s[1].EpgChannelId);
        Assert.Null(s[2].CategoryId);
    }

    [Fact]
    public async Task VodStreams_RatingNumberOrEmpty()
    {
        var (c, h) = Make();
        h.Responses["get_vod_streams"] = "vod_streams";
        var v = await c.GetVodStreamsAsync(default);
        Assert.Equal("8.8", v[0].Rating);
        Assert.Equal("", v[1].Rating);
        Assert.Equal("mkv", v[0].ContainerExtension);
        Assert.Equal("http://srv.example.com:8080/movie/u/p/5001.mkv", c.MovieUrl(5001, "mkv"));
    }

    [Fact]
    public async Task SeriesInfo_ObjectEpisodes_GroupedBySeason()
    {
        var (c, h) = Make();
        h.Responses["get_series_info"] = "series_info";
        var info = await c.GetSeriesInfoAsync(7001, default);
        Assert.Equal([1, 2], info.Seasons.Keys.OrderBy(k => k));
        Assert.Equal(2, info.Seasons[1].Count);
        Assert.Equal("9002", info.Seasons[1][1].Id);
        Assert.Equal(2, info.Seasons[1][1].EpisodeNum);
        Assert.Equal("Dram", info.Genre);
        Assert.Equal("http://srv.example.com:8080/series/u/p/9001.mkv", c.EpisodeUrl("9001", "mkv"));
        Assert.Contains("action=get_series_info&series_id=7001", h.Requests[0].Query);
    }

    [Fact]
    public async Task SeriesInfo_ArrayEpisodes_AndEmptyObject()
    {
        var (c, h) = Make();
        h.Responses["get_series_info"] = "series_info_array";
        Assert.Single((await c.GetSeriesInfoAsync(1, default)).Seasons[1]);
        h.Responses["get_series_info"] = "series_info_empty";
        Assert.Empty((await c.GetSeriesInfoAsync(1, default)).Seasons);
    }

    [Fact]
    public async Task VodInfo_ReadsDetails()
    {
        var (c, h) = Make();
        h.Responses["get_vod_info"] = "vod_info";
        var v = await c.GetVodInfoAsync(5001, default);
        Assert.Equal("Rüya içinde rüya", v.Plot);
        Assert.Equal("8.8", v.Rating);
        Assert.Equal("C. Nolan", v.Director);
    }

    [Fact]
    public async Task ShortEpg_DecodesBase64AndTimestamps()
    {
        var (c, h) = Make();
        h.Responses["get_short_epg"] = "short_epg";
        var e = await c.GetShortEpgAsync(101, default);
        Assert.Equal("Haberler", e[0].Title);
        Assert.Equal("Gündün haberleri", e[0].Description);
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1795773600), e[0].Start);
        Assert.Equal("Dizi", e[1].Title);
        Assert.Contains("action=get_short_epg&stream_id=101", h.Requests[0].Query);
    }

    [Fact]
    public async Task NonArrayResponse_ReturnsEmptyList()
    {
        var (c, h) = Make();
        h.Responses["get_live_streams"] = "auth_fail"; // nesne döner
        Assert.Empty(await c.GetLiveStreamsAsync(default));
    }

    [Fact]
    public void ToMediaItem_MapsLiveWithCategoryName()
    {
        var (c, _) = Make();
        var s = new XtreamLiveStream { StreamId = 101, Name = "TRT 1", StreamIcon = "http://logo/trt1.png", EpgChannelId = "trt1.tr", CategoryId = "1" };
        var m = c.ToMediaItem(s, new Dictionary<string, string> { ["1"] = "Ulusal" }, LiveFormat.Hls);
        Assert.Equal("live:101", m.Id);
        Assert.Equal("Ulusal", m.Group);
        Assert.Equal(MediaKind.Live, m.Kind);
        Assert.Equal("http://srv.example.com:8080/live/u/p/101.m3u8", c.ResolveUrl(m, LiveFormat.Hls));
        Assert.Equal(101, m.XtreamId);
    }
}
