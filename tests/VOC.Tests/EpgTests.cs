using System.IO.Compression;
using System.Text;
using VOC.Core.Models;
using VOC.Core.Services;

namespace VOC.Tests;

public class EpgTests
{
    private const string Xml = """
        <?xml version="1.0" encoding="UTF-8"?>
        <tv>
          <channel id="trt1.tr"><display-name>TRT 1</display-name></channel>
          <programme start="20261127120000 +0300" stop="20261127130000 +0300" channel="trt1.tr">
            <title lang="tr">Öğle Haberleri</title><desc>Günün özeti</desc>
          </programme>
          <programme start="20261127130000 +0300" stop="20261127150000 +0300" channel="trt1.tr">
            <title>Film</title>
          </programme>
          <programme start="20261127100000 +0000" stop="20261127110000 +0000" channel="other">
            <title>Başka</title>
          </programme>
        </tv>
        """;

    [Fact]
    public void Parse_ReadsProgrammesWithOffsets()
    {
        var d = XmltvParser.Parse(new MemoryStream(Encoding.UTF8.GetBytes(Xml)));
        var p = d["trt1.tr"][0];
        Assert.Equal(new DateTimeOffset(2026, 11, 27, 12, 0, 0, TimeSpan.FromHours(3)), p.Start);
        Assert.Equal("Öğle Haberleri", p.Title);
        Assert.Equal("Günün özeti", p.Description);
        Assert.Equal(2, d["trt1.tr"].Count);
        Assert.Single(d["other"]);
    }

    [Fact]
    public void Parse_GzipDetectedByMagicBytes()
    {
        var ms = new MemoryStream();
        using (var gz = new GZipStream(ms, CompressionLevel.Fastest, true))
            gz.Write(Encoding.UTF8.GetBytes(Xml));
        ms.Position = 0;
        Assert.Equal(2, XmltvParser.Parse(ms)["trt1.tr"].Count);
    }

    [Fact]
    public void NowNext_PicksCurrentAndFollowing()
    {
        var list = XmltvParser.Parse(new MemoryStream(Encoding.UTF8.GetBytes(Xml)))["trt1.tr"];
        var now = new DateTimeOffset(2026, 11, 27, 12, 30, 0, TimeSpan.FromHours(3));
        var (n, x) = EpgService.NowNext(list, now);
        Assert.Equal("Öğle Haberleri", n!.Title);
        Assert.Equal("Film", x!.Title);
    }

    [Fact]
    public void NowNext_EmptyOrPast_ReturnsNulls()
    {
        Assert.Equal((null, null), EpgService.NowNext([], DateTimeOffset.Now));
        var old = new List<EpgEntry> { new(DateTimeOffset.Now.AddHours(-3), DateTimeOffset.Now.AddHours(-2), "Eski", null) };
        Assert.Equal((null, null), EpgService.NowNext(old, DateTimeOffset.Now));
    }

    [Fact]
    public async Task GetNowNext_M3uItemUsesLoadedXmltv_UnknownChannelNulls()
    {
        var svc = new EpgService();
        svc.LoadXmltv(new MemoryStream(Encoding.UTF8.GetBytes(Xml)));
        var now = new DateTimeOffset(2026, 11, 27, 12, 30, 0, TimeSpan.FromHours(3));
        var item = new MediaItem("x", "TRT 1", "http://a", null, "Ulusal", MediaKind.Live, "trt1.tr");
        Assert.Equal("Öğle Haberleri", (await svc.GetNowNextAsync(item, now)).Now!.Title);
        var unknown = item with { EpgId = "yok" };
        Assert.Equal((null, null), await svc.GetNowNextAsync(unknown, now));
    }
}
