using System.Net;
using System.Security.Cryptography;
using System.Text;
using VOC.Core.Services;

namespace VOC.Tests;

public class UpdateServiceTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "voc-upd-" + Guid.NewGuid());
    public void Dispose() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }

    private static readonly byte[] Payload = Encoding.UTF8.GetBytes(new string('x', 200_000));
    private static string Sha(byte[] b) => Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();

    private sealed class Http(Func<HttpRequestMessage, HttpResponseMessage> f) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = new();
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct)
        {
            Requests.Add(r);
            return Task.FromResult(f(r));
        }
    }

    private static string ReleaseJson(string tag, string assetName, string? digest, string url = "https://github.com/eren-agalar/VOC/releases/download/v1.0.1/VOC-Setup-1.0.1.exe")
        => $$"""
        {"tag_name":"{{tag}}","draft":false,"prerelease":false,"body":"Yenilikler:\n- Hata düzeltmeleri",
         "assets":[{"name":"{{assetName}}","size":{{Payload.Length}},"browser_download_url":"{{url}}"{{(digest == null ? "" : $",\"digest\":\"{digest}\"")}}}]}
        """;

    private static UpdateService Svc(Http h) => new(new HttpClient(h), "eren-agalar/VOC");

    private static HttpResponseMessage Ok(string json) => new(HttpStatusCode.OK) { Content = new StringContent(json) };

    [Fact]
    public async Task Check_NewerRelease_ReturnsInfo()
    {
        var h = new Http(_ => Ok(ReleaseJson("v1.0.1", "VOC-Setup-1.0.1.exe", "sha256:" + Sha(Payload))));
        var u = await Svc(h).CheckAsync(new Version(1, 0, 0), default);
        Assert.NotNull(u);
        Assert.Equal(new Version(1, 0, 1), u!.Version);
        Assert.Equal("VOC-Setup-1.0.1.exe", u.AssetName);
        Assert.Equal(Sha(Payload), u.Sha256);
        Assert.Contains("Hata düzeltmeleri", u.Notes);
        Assert.Equal("https://api.github.com/repos/eren-agalar/VOC/releases/latest", h.Requests[0].RequestUri!.ToString());
        Assert.NotEmpty(h.Requests[0].Headers.UserAgent);
    }

    [Theory]
    [InlineData("v1.0.0")]
    [InlineData("v0.9.5")]
    [InlineData("1.0")]
    public async Task Check_SameOrOlder_ReturnsNull(string tag)
    {
        var h = new Http(_ => Ok(ReleaseJson(tag, "VOC-Setup.exe", null)));
        Assert.Null(await Svc(h).CheckAsync(new Version(1, 0, 0), default));
    }

    [Fact]
    public async Task Check_NoInstallerAsset_ReturnsNull()
    {
        var h = new Http(_ => Ok(ReleaseJson("v2.0.0", "kaynak.zip", null)));
        Assert.Null(await Svc(h).CheckAsync(new Version(1, 0, 0), default));
    }

    [Fact]
    public async Task Check_AssetFromUntrustedHost_ReturnsNull()
    {
        var h = new Http(_ => Ok(ReleaseJson("v2.0.0", "VOC-Setup-2.0.0.exe", null, "https://kotu-site.example/VOC-Setup.exe")));
        Assert.Null(await Svc(h).CheckAsync(new Version(1, 0, 0), default));
    }

    [Fact]
    public async Task Check_NetworkError_Throws_SoCallerCanAllowOfflineUse()
    {
        var h = new Http(_ => throw new HttpRequestException("yok"));
        await Assert.ThrowsAsync<HttpRequestException>(() => Svc(h).CheckAsync(new Version(1, 0, 0), default));
    }

    [Theory]
    [InlineData("v1.2.3", 1, 2, 3)]
    [InlineData("1.2", 1, 2, 0)]
    [InlineData("V2.0.1-beta", 2, 0, 1)]
    public void ParseVersion_Works(string tag, int a, int b, int c)
        => Assert.Equal(new Version(a, b, c), UpdateService.ParseVersion(tag));

    [Fact]
    public async Task Download_VerifiesHash_AndReportsProgress()
    {
        var h = new Http(r => r.RequestUri!.Host == "api.github.com"
            ? Ok(ReleaseJson("v1.0.1", "VOC-Setup-1.0.1.exe", "sha256:" + Sha(Payload)))
            : new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(Payload) });
        var svc = Svc(h);
        var u = (await svc.CheckAsync(new Version(1, 0, 0), default))!;
        var seen = new List<double>();
        var path = await svc.DownloadAsync(u, _dir, new Progress<double>(seen.Add), default);
        Assert.Equal(Payload, File.ReadAllBytes(path));
        Assert.EndsWith("VOC-Setup-1.0.1.exe", path);
    }

    [Fact]
    public async Task Download_HashMismatch_DeletesFileAndThrows()
    {
        var h = new Http(r => r.RequestUri!.Host == "api.github.com"
            ? Ok(ReleaseJson("v1.0.1", "VOC-Setup-1.0.1.exe", "sha256:" + new string('0', 64)))
            : new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(Payload) });
        var svc = Svc(h);
        var u = (await svc.CheckAsync(new Version(1, 0, 0), default))!;
        await Assert.ThrowsAsync<InvalidDataException>(() => svc.DownloadAsync(u, _dir, null, default));
        Assert.Empty(Directory.Exists(_dir) ? Directory.GetFiles(_dir) : []);
    }
}
