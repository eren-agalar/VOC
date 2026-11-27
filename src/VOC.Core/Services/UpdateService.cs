using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace VOC.Core.Services;

/// <param name="Sha256">GitHub'ın verdiği özet (küçük harf hex); verilmediyse null.</param>
public sealed record UpdateInfo(Version Version, string Tag, string Notes, string AssetName, string Url, long Size, string? Sha256);

/// <summary>GitHub Releases üzerinden yeni sürüm denetimi ve kurulum dosyasını güvenli indirme.</summary>
public sealed partial class UpdateService
{
    private static readonly HashSet<string> TrustedHosts = new(StringComparer.OrdinalIgnoreCase)
    {
        "github.com", "objects.githubusercontent.com", "release-assets.githubusercontent.com",
    };

    private readonly HttpClient _http;
    private readonly string _repo;
    private readonly string _apiBase;
    private readonly HashSet<string> _trusted;
    private readonly bool _allowHttp;

    /// <param name="apiBase">Yalnız geliştirme testleri için değiştirilir (sahte sunucu); o sunucu da güvenilir sayılır.</param>
    public UpdateService(HttpClient http, string repo, string apiBase = "https://api.github.com")
    {
        _http = http;
        _repo = repo;
        _apiBase = apiBase.TrimEnd('/');
        _trusted = new HashSet<string>(TrustedHosts, StringComparer.OrdinalIgnoreCase);
        var api = new Uri(_apiBase);
        if (!api.Host.Equals("api.github.com", StringComparison.OrdinalIgnoreCase))
        {
            _trusted.Add(api.Host);
            _allowHttp = api.Scheme == "http";
        }
    }

    [GeneratedRegex(@"(\d+)(?:\.(\d+))?(?:\.(\d+))?")]
    private static partial Regex VersionRx();

    /// <summary>"v1.2.3", "1.2", "V2.0.1-beta" → Version (3 parça).</summary>
    public static Version? ParseVersion(string tag)
    {
        var m = VersionRx().Match(tag);
        if (!m.Success) return null;
        int P(int i) => m.Groups[i].Success ? int.Parse(m.Groups[i].Value) : 0;
        return new Version(P(1), P(2), P(3));
    }

    private static Version Normalize(Version v) => new(v.Major, Math.Max(0, v.Minor), Math.Max(0, v.Build));

    /// <summary>
    /// En son sürümü denetler. Daha yeni ve güvenilir bir kurulum dosyası varsa bilgisini, yoksa null döner.
    /// Ağ hatasında istisna fırlatır; çağıran çevrimdışı kullanıma izin verip vermeyeceğine karar verir.
    /// </summary>
    public async Task<UpdateInfo?> CheckAsync(Version current, CancellationToken ct)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, $"{_apiBase}/repos/{_repo}/releases/latest");
        req.Headers.UserAgent.ParseAdd("VOC-Updater/1.0");
        req.Headers.Accept.ParseAdd("application/vnd.github+json");
        using var resp = await _http.SendAsync(req, ct).ConfigureAwait(false);
        if (resp.StatusCode == System.Net.HttpStatusCode.NotFound) return null; // henüz sürüm yok
        resp.EnsureSuccessStatusCode();
        await using var s = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        using var doc = await JsonDocument.ParseAsync(s, cancellationToken: ct).ConfigureAwait(false);
        var root = doc.RootElement;
        if (root.TryGetProperty("draft", out var d) && d.ValueKind == JsonValueKind.True) return null;
        if (root.TryGetProperty("prerelease", out var p) && p.ValueKind == JsonValueKind.True) return null;

        var tag = root.Str("tag_name") ?? "";
        if (ParseVersion(tag) is not { } latest || latest <= Normalize(current)) return null;

        if (!root.TryGetProperty("assets", out var assets) || assets.ValueKind != JsonValueKind.Array) return null;
        foreach (var a in assets.EnumerateArray())
        {
            var name = a.Str("name") ?? "";
            if (!name.StartsWith("VOC-Setup", StringComparison.OrdinalIgnoreCase) || !name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                continue;
            var url = a.Str("browser_download_url");
            if (url == null || !Uri.TryCreate(url, UriKind.Absolute, out var uri) || (uri.Scheme != "https" && !(_allowHttp && uri.Scheme == "http")) || !_trusted.Contains(uri.Host))
                continue;
            var digest = a.Str("digest");
            var sha = digest != null && digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase) ? digest[7..].ToLowerInvariant() : null;
            return new UpdateInfo(latest, tag, root.Str("body") ?? "", name, url, a.Long("size") ?? 0, sha);
        }
        return null;
    }

    /// <summary>Kurulum dosyasını indirir; boyut ve SHA-256 tutmazsa dosyayı silip InvalidDataException fırlatır.</summary>
    public async Task<string> DownloadAsync(UpdateInfo info, string dir, IProgress<double>? progress, CancellationToken ct)
    {
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, Path.GetFileName(info.AssetName));
        var tmp = path + ".part";
        try
        {
            using (var req = new HttpRequestMessage(HttpMethod.Get, info.Url))
            {
                req.Headers.UserAgent.ParseAdd("VOC-Updater/1.0");
                using var resp = await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
                resp.EnsureSuccessStatusCode();
                var total = resp.Content.Headers.ContentLength ?? info.Size;
                await using var src = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
                await using var dst = File.Create(tmp);
                var buf = new byte[81920];
                long done = 0;
                int n;
                while ((n = await src.ReadAsync(buf, ct).ConfigureAwait(false)) > 0)
                {
                    await dst.WriteAsync(buf.AsMemory(0, n), ct).ConfigureAwait(false);
                    done += n;
                    if (total > 0) progress?.Report(Math.Min(1, (double)done / total));
                }
            }

            var len = new FileInfo(tmp).Length;
            if (info.Size > 0 && len != info.Size)
                throw new InvalidDataException("İndirilen dosyanın boyutu beklenenden farklı.");
            if (info.Sha256 != null)
            {
                await using var fs = File.OpenRead(tmp);
                var hash = Convert.ToHexString(await SHA256.HashDataAsync(fs, ct).ConfigureAwait(false)).ToLowerInvariant();
                if (hash != info.Sha256) throw new InvalidDataException("İndirilen dosya doğrulanamadı (SHA-256 uyuşmuyor).");
            }
            File.Move(tmp, path, true);
            progress?.Report(1);
            return path;
        }
        catch
        {
            try { if (File.Exists(tmp)) File.Delete(tmp); } catch (IOException) { }
            throw;
        }
    }
}
