using System.Globalization;
using System.IO.Compression;
using System.Xml;
using VOC.Core.Models;

namespace VOC.Core.Services;

public static class XmltvParser
{
    /// <summary>XMLTV akışını kanal kimliği → başlangıca göre sıralı program listesi olarak okur. Gzip otomatik algılanır.</summary>
    public static Dictionary<string, List<EpgEntry>> Parse(Stream input)
    {
        var s = input.CanSeek ? input : Buffer(input);
        int b1 = s.ReadByte(), b2 = s.ReadByte();
        s.Seek(-2 + (b1 < 0 ? 1 : 0) + (b2 < 0 ? 1 : 0), SeekOrigin.Current);
        Stream src = b1 == 0x1F && b2 == 0x8B ? new GZipStream(s, CompressionMode.Decompress) : s;

        var result = new Dictionary<string, List<EpgEntry>>(StringComparer.OrdinalIgnoreCase);
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, IgnoreWhitespace = true, IgnoreComments = true };
        using var r = XmlReader.Create(src, settings);
        while (r.ReadToFollowing("programme"))
        {
            var ch = r.GetAttribute("channel");
            var start = ParseTime(r.GetAttribute("start"));
            var stop = ParseTime(r.GetAttribute("stop"));
            string? title = null, desc = null;
            using (var sub = r.ReadSubtree())
            {
                sub.Read(); // <programme>
                sub.Read();
                while (!sub.EOF)
                {
                    // ReadElementContentAsString okuyucuyu bir sonraki düğüme taşır; ayrıca Read() çağrılmamalı.
                    if (sub.NodeType == XmlNodeType.Element && sub.Name == "title" && title == null) title = sub.ReadElementContentAsString();
                    else if (sub.NodeType == XmlNodeType.Element && sub.Name == "desc" && desc == null) desc = sub.ReadElementContentAsString();
                    else sub.Read();
                }
            }
            if (ch == null || start == null || stop == null) continue;
            if (!result.TryGetValue(ch, out var list)) result[ch] = list = new();
            list.Add(new EpgEntry(start.Value, stop.Value, title ?? "", string.IsNullOrWhiteSpace(desc) ? null : desc));
        }
        foreach (var l in result.Values) l.Sort((a, b) => a.Start.CompareTo(b.Start));
        return result;
    }

    private static MemoryStream Buffer(Stream input)
    {
        var ms = new MemoryStream();
        input.CopyTo(ms);
        ms.Position = 0;
        return ms;
    }

    /// <summary>"20261127120000 +0300" veya "20261127120000" (UTC kabul edilir).</summary>
    public static DateTimeOffset? ParseTime(string? v)
    {
        if (string.IsNullOrWhiteSpace(v) || v.Length < 14) return null;
        if (!DateTime.TryParseExact(v[..14], "yyyyMMddHHmmss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt))
            return null;
        var offset = TimeSpan.Zero;
        var rest = v[14..].Trim();
        if (rest.Length == 5 && (rest[0] == '+' || rest[0] == '-')
            && int.TryParse(rest.AsSpan(1, 2), out var hh) && int.TryParse(rest.AsSpan(3, 2), out var mm))
        {
            offset = new TimeSpan(hh, mm, 0);
            if (rest[0] == '-') offset = -offset;
        }
        return new DateTimeOffset(dt, offset);
    }
}
