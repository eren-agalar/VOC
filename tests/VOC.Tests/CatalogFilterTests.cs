using VOC.Core.Models;
using VOC.Core.Services;

namespace VOC.Tests;

public class CatalogFilterTests
{
    private static MediaItem I(string name, string group) => new(name, name, "http://x/" + name, null, group, MediaKind.Live, null);

    private static readonly List<MediaItem> Items =
    [
        I("TRT 1 HD", "Ulusal"), I("İSTANBUL TV", "Yerel"), I("Şok Kanal", "Eğlence"), I("ISTANBUL SPOR", "Spor"), I("Haber Türk", "Haber"),
    ];

    [Fact]
    public void Apply_NoFilter_ReturnsAll() => Assert.Equal(5, CatalogFilter.Apply(Items, null, "").Count);

    [Fact]
    public void Apply_ByGroup() => Assert.Equal(["Haber Türk"], CatalogFilter.Apply(Items, "Haber", "").Select(i => i.Name));

    [Theory]
    [InlineData("trt", "TRT 1 HD")]
    [InlineData("istanbul tv", "İSTANBUL TV")]
    [InlineData("sok", "Şok Kanal")]
    [InlineData("türk", "Haber Türk")]
    [InlineData("turk", "Haber Türk")]
    public void Apply_SearchIsCaseAndTurkishInsensitive(string q, string expected)
        => Assert.Contains(expected, CatalogFilter.Apply(Items, null, q).Select(i => i.Name));

    [Fact]
    public void Apply_IstanbulMatchesDottedAndDotlessCapitalI()
        => Assert.Equal(2, CatalogFilter.Apply(Items, null, "istanbul").Count);

    [Fact]
    public void Apply_GroupAndSearchCombined()
        => Assert.Equal(["ISTANBUL SPOR"], CatalogFilter.Apply(Items, "Spor", "ist").Select(i => i.Name));

    [Fact]
    public void Counts_PerGroupInFirstSeenOrder()
    {
        var c = CatalogFilter.GroupCounts(Items);
        Assert.Equal(["Ulusal", "Yerel", "Eğlence", "Spor", "Haber"], c.Select(x => x.Group));
        Assert.All(c, x => Assert.Equal(1, x.Count));
    }
}
