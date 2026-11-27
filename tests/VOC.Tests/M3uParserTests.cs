using System.Diagnostics;
using System.Text;
using VOC.Core.Models;
using VOC.Core.Services;

namespace VOC.Tests;

public class M3uParserTests
{
    private static M3uResult Sample()
    {
        using var r = new StreamReader(Path.Combine(AppContext.BaseDirectory, "Fixtures", "sample.m3u"), Encoding.UTF8, true);
        return M3uParser.Parse(r);
    }

    [Fact]
    public void Parse_ReadsAttributesAndName()
    {
        var trt = Sample().Items[0];
        Assert.Equal("TRT 1 HD", trt.Name);
        Assert.Equal("trt1.tr", trt.EpgId);
        Assert.Equal("http://logo/trt1.png", trt.Logo);
        Assert.Equal("Ulusal", trt.Group);
        Assert.Equal("http://srv.example.com:8080/live/u/p/101.ts", trt.Url);
        Assert.Equal(MediaKind.Live, trt.Kind);
    }

    [Fact]
    public void Parse_HeaderEpgUrl() => Assert.Equal("http://epg.example.com/guide.xml.gz", Sample().EpgUrl);

    [Fact]
    public void Parse_XTvgUrlAlsoAccepted()
    {
        var r = M3uParser.Parse(new StringReader("#EXTM3U x-tvg-url=\"http://e/x.xml\"\n#EXTINF:-1,A\nhttp://a/1.ts\n"));
        Assert.Equal("http://e/x.xml", r.EpgUrl);
    }

    [Fact]
    public void Parse_NameWithCommaKeepsEverythingAfterFirstAttributeComma()
        => Assert.Equal("Haber, Gündem ve Analiz", Sample().Items[1].Name);

    [Fact]
    public void Parse_UnquotedAttributeAndExtGrp()
    {
        var item = Sample().Items[2];
        Assert.Equal("Grupsuz Kanal", item.Name);
        Assert.Equal("http://logo/x.png", item.Logo);
        Assert.Equal("Belgesel", item.Group);
    }

    [Fact]
    public void Parse_ClassifiesMoviesAndSeriesByUrl()
    {
        var items = Sample().Items;
        Assert.Equal(MediaKind.Movie, items.Single(i => i.Name == "Inception (2010)").Kind);
        Assert.Equal(MediaKind.Series, items.Single(i => i.Name == "Dizi S01 E01").Kind);
    }

    [Fact]
    public void Parse_UrlWithoutExtinfIsKeptWithUrlAsName()
    {
        var orphan = Sample().Items.Single(i => i.Url == "http://srv.example.com/orphan.ts");
        Assert.Equal("orphan.ts", orphan.Name);
        Assert.Equal("Diğer", orphan.Group);
    }

    [Fact]
    public void Parse_MissingGroupBecomesDiger_AndBlankLinesSkipped()
    {
        var item = Sample().Items.Single(i => i.Name == "Hiç Grubu Yok");
        Assert.Equal("Diğer", item.Group);
        Assert.Equal("http://srv.example.com/live/u/p/104.ts", item.Url);
        Assert.Equal(7, Sample().Items.Count);
    }

    [Fact]
    public void Parse_IdIsStableForSameUrl()
        => Assert.Equal(Sample().Items[0].Id, Sample().Items[0].Id);

    [Fact]
    public void Parse_100kEntries_Under2Seconds()
    {
        var sb = new StringBuilder("#EXTM3U\n");
        for (int i = 0; i < 100_000; i++)
            sb.Append("#EXTINF:-1 tvg-id=\"c").Append(i).Append("\" tvg-logo=\"http://l/").Append(i)
              .Append(".png\" group-title=\"G").Append(i % 50).Append("\",Kanal ").Append(i)
              .Append("\nhttp://s/live/u/p/").Append(i).Append(".ts\n");
        var text = sb.ToString();
        var sw = Stopwatch.StartNew();
        var r = M3uParser.Parse(new StringReader(text));
        sw.Stop();
        Assert.Equal(100_000, r.Items.Count);
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(2), sw.Elapsed.ToString());
    }
}
