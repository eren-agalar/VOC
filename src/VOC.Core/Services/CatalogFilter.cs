using System.Globalization;
using System.Text;
using VOC.Core.Models;

namespace VOC.Core.Services;

public static class CatalogFilter
{
    /// <summary>Aramada büyük/küçük harf ve Türkçe karakter farkını yok sayan sadeleştirme (İ/I/ı → i, ş → s, ü → u ...).</summary>
    public static string Normalize(string s)
    {
        var sb = new StringBuilder(s.Length);
        foreach (var ch in s.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark) continue;
            var c = ch switch { 'İ' or 'I' or 'ı' => 'i', _ => char.ToLowerInvariant(ch) };
            sb.Append(c);
        }
        return sb.ToString();
    }

    public static List<MediaItem> Apply(IReadOnlyList<MediaItem> items, string? group, string? query, CancellationToken ct = default)
    {
        var q = string.IsNullOrWhiteSpace(query) ? null : Normalize(query.Trim());
        var result = new List<MediaItem>();
        for (int i = 0; i < items.Count; i++)
        {
            if ((i & 4095) == 0) ct.ThrowIfCancellationRequested();
            var it = items[i];
            if (group != null && it.Group != group) continue;
            if (q != null && !Normalize(it.Name).Contains(q, StringComparison.Ordinal)) continue;
            result.Add(it);
        }
        return result;
    }

    public static List<(string Group, int Count)> GroupCounts(IReadOnlyList<MediaItem> items)
    {
        var order = new List<string>();
        var counts = new Dictionary<string, int>();
        foreach (var i in items)
        {
            if (counts.TryGetValue(i.Group, out var c)) counts[i.Group] = c + 1;
            else { counts[i.Group] = 1; order.Add(i.Group); }
        }
        return order.Select(g => (g, counts[g])).ToList();
    }
}
