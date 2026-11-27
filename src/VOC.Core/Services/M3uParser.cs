using VOC.Core.Models;

namespace VOC.Core.Services;

public static class M3uParser
{
    public const string DefaultGroup = "Diğer";

    /// <param name="baseDir">Yerel liste dosyasının klasörü; göreli dosya yolları buna göre çözülür.</param>
    public static M3uResult Parse(TextReader reader, string? baseDir = null)
    {
        var items = new List<MediaItem>();
        string? epgUrl = null;
        Dictionary<string, string>? attrs = null;
        string? name = null;
        string? extGrp = null;

        string? line;
        bool first = true;
        while ((line = reader.ReadLine()) != null)
        {
            if (first) { line = line.TrimStart('﻿'); first = false; }
            line = line.Trim();
            if (line.Length == 0) continue;

            if (line.StartsWith("#EXTM3U", StringComparison.OrdinalIgnoreCase))
            {
                var h = ParseAttributes(line, "#EXTM3U".Length, out _);
                epgUrl = h.GetValueOrDefault("url-tvg") ?? h.GetValueOrDefault("x-tvg-url");
                if (epgUrl != null && epgUrl.Contains(',')) epgUrl = epgUrl.Split(',')[0];
            }
            else if (line.StartsWith("#EXTINF:", StringComparison.OrdinalIgnoreCase))
            {
                attrs = ParseAttributes(line, "#EXTINF:".Length, out name);
                extGrp = null;
            }
            else if (line.StartsWith("#EXTGRP:", StringComparison.OrdinalIgnoreCase))
            {
                extGrp = line["#EXTGRP:".Length..].Trim();
            }
            else if (line[0] == '#')
            {
                // Desteklenmeyen etiket (#EXTVLCOPT vb.): yok say.
            }
            else
            {
                var url = line;
                if (baseDir != null && !url.Contains("://") && !Path.IsPathRooted(url))
                    url = Path.GetFullPath(Path.Combine(baseDir, url));
                var group = attrs?.GetValueOrDefault("group-title");
                if (string.IsNullOrWhiteSpace(group)) group = string.IsNullOrWhiteSpace(extGrp) ? DefaultGroup : extGrp;
                var display = !string.IsNullOrWhiteSpace(name) ? name!
                    : attrs?.GetValueOrDefault("tvg-name") is { Length: > 0 } tn ? tn
                    : FileNameOf(url);
                var logo = attrs?.GetValueOrDefault("tvg-logo");
                items.Add(new MediaItem(
                    StableId.Of(url), display, url,
                    string.IsNullOrWhiteSpace(logo) ? null : logo,
                    group!, Classify(url),
                    attrs?.GetValueOrDefault("tvg-id") is { Length: > 0 } id ? id : null));
                attrs = null; name = null; extGrp = null;
            }
        }
        return new M3uResult(items, epgUrl);
    }

    public static MediaKind Classify(string url)
    {
        if (url.Contains("/movie/", StringComparison.OrdinalIgnoreCase)) return MediaKind.Movie;
        if (url.Contains("/series/", StringComparison.OrdinalIgnoreCase)) return MediaKind.Series;
        return MediaKind.Live;
    }

    private static string FileNameOf(string url)
    {
        var q = url.IndexOfAny(['?', '#']);
        var path = q >= 0 ? url[..q] : url;
        var slash = path.LastIndexOf('/');
        var n = slash >= 0 ? path[(slash + 1)..] : path;
        return n.Length > 0 ? Uri.UnescapeDataString(n) : url;
    }

    /// <summary>"-1 key="v" key2=v2,Ad" biçimini okur. Ad, öznitelikleri bitiren ilk tırnak dışı virgülden sonrasıdır.</summary>
    private static Dictionary<string, string> ParseAttributes(string line, int start, out string? name)
    {
        var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        name = null;
        int i = start, n = line.Length;
        // süre belirteci (-1 / 0 / 123.4)
        while (i < n && line[i] != ' ' && line[i] != ',' && line[i] != '\t') i++;
        while (i < n)
        {
            char c = line[i];
            if (c == ' ' || c == '\t') { i++; continue; }
            if (c == ',') { name = line[(i + 1)..].Trim(); return d; }
            int ks = i;
            while (i < n && line[i] != '=' && line[i] != ' ' && line[i] != ',') i++;
            var key = line[ks..i];
            if (i >= n || line[i] != '=') { if (i < n && line[i] == ',') continue; continue; }
            i++; // '='
            string value;
            if (i < n && line[i] == '"')
            {
                int vs = ++i;
                while (i < n && line[i] != '"') i++;
                value = line[vs..Math.Min(i, n)];
                if (i < n) i++;
            }
            else
            {
                int vs = i;
                while (i < n && line[i] != ' ' && line[i] != ',' && line[i] != '\t') i++;
                value = line[vs..i];
            }
            if (key.Length > 0) d[key] = value;
        }
        return d;
    }
}
