using VOC.Core.Models;

namespace VOC.Core.Services;

/// <summary>Oynatıcıya verilen istek.</summary>
/// <param name="ResumeKey">Kaldığı yer anahtarı (IPTV: içerik Id, yerel: dosya yolu); null ise kaydedilmez.</param>
public sealed record PlayRequest(string Url, string Title, MediaKind Kind, string? ResumeKey)
{
    /// <summary>IPTV içeriğinden geldiyse kaynak öğe (son izlenenler/favori için).</summary>
    public MediaItem? Source { get; init; }
    /// <summary>Videoyla birlikte seçilen yerel altyazılar. Görüntü alanı hazır olana kadar istekle tutulur.</summary>
    public IReadOnlyList<string> Subtitles { get; init; } = [];
}

public sealed class PlayQueue
{
    private readonly List<PlayRequest> _items = new();

    public IReadOnlyList<PlayRequest> Items => _items;
    public int Index { get; private set; } = -1;
    public bool Repeat { get; set; }
    public PlayRequest? Current => Index >= 0 && Index < _items.Count ? _items[Index] : null;
    public event Action? Changed;

    public void AddRange(IEnumerable<PlayRequest> items)
    {
        _items.AddRange(items);
        if (Index < 0 && _items.Count > 0) Index = 0;
        Changed?.Invoke();
    }

    public void ReplaceWith(PlayRequest item)
    {
        _items.Clear();
        _items.Add(item);
        Index = 0;
        Changed?.Invoke();
    }

    public void Clear() { _items.Clear(); Index = -1; Changed?.Invoke(); }

    public PlayRequest? JumpTo(int index)
    {
        if (index < 0 || index >= _items.Count) return null;
        Index = index;
        Changed?.Invoke();
        return Current;
    }

    public void RemoveAt(int index)
    {
        if (index < 0 || index >= _items.Count) return;
        _items.RemoveAt(index);
        if (index < Index || Index >= _items.Count) Index--;
        if (_items.Count == 0) Index = -1;
        else if (Index < 0) Index = 0;
        Changed?.Invoke();
    }

    /// <summary>Sonraki öğe; sondaysa Repeat açık değilse null (ve konum değişmez).</summary>
    public PlayRequest? Next()
    {
        if (_items.Count == 0) return null;
        if (Index + 1 < _items.Count) Index++;
        else if (Repeat) Index = 0;
        else return null;
        Changed?.Invoke();
        return Current;
    }

    public PlayRequest? Previous()
    {
        if (_items.Count == 0) return null;
        if (Index > 0) Index--;
        else if (Repeat) Index = _items.Count - 1;
        else return null;
        Changed?.Invoke();
        return Current;
    }

    /// <summary>Karıştırır; çalan öğe başa alınır.</summary>
    public void Shuffle(Random? rnd = null)
    {
        if (_items.Count < 2) return;
        rnd ??= Random.Shared;
        var cur = Current;
        if (cur != null) _items.RemoveAt(Index);
        for (int i = _items.Count - 1; i > 0; i--)
        {
            int j = rnd.Next(i + 1);
            (_items[i], _items[j]) = (_items[j], _items[i]);
        }
        if (cur != null) _items.Insert(0, cur);
        Index = 0;
        Changed?.Invoke();
    }
}

[Flags]
public enum Mods { None = 0, Ctrl = 1, Shift = 2, Alt = 4 }

public enum PlayerAction
{
    PlayPause, SeekForward, SeekBackward, SeekForwardLong, SeekBackwardLong,
    VolumeUp, VolumeDown, Mute, Fullscreen, ExitFullscreen, Next, Previous, OpenFile, OpenUrl,
}

/// <summary>Klavye kısayolları. Tuş adları WPF Key adlarıyla aynıdır ("Space", "Left", "O").</summary>
public sealed class ShortcutMap
{
    public static readonly IReadOnlyDictionary<PlayerAction, string> Defaults = new Dictionary<PlayerAction, string>
    {
        [PlayerAction.PlayPause] = "Space",
        [PlayerAction.SeekForward] = "Right",
        [PlayerAction.SeekBackward] = "Left",
        [PlayerAction.SeekForwardLong] = "Shift+Right",
        [PlayerAction.SeekBackwardLong] = "Shift+Left",
        [PlayerAction.VolumeUp] = "Up",
        [PlayerAction.VolumeDown] = "Down",
        [PlayerAction.Mute] = "M",
        [PlayerAction.Fullscreen] = "F",
        [PlayerAction.ExitFullscreen] = "Escape",
        [PlayerAction.Next] = "N",
        [PlayerAction.Previous] = "P",
        [PlayerAction.OpenFile] = "Ctrl+O",
        [PlayerAction.OpenUrl] = "Ctrl+N",
    };

    public static readonly IReadOnlyDictionary<PlayerAction, string> Labels = new Dictionary<PlayerAction, string>
    {
        [PlayerAction.PlayPause] = "Oynat / Duraklat",
        [PlayerAction.SeekForward] = "İleri sar",
        [PlayerAction.SeekBackward] = "Geri sar",
        [PlayerAction.SeekForwardLong] = "Uzun ileri sar (60 sn)",
        [PlayerAction.SeekBackwardLong] = "Uzun geri sar (60 sn)",
        [PlayerAction.VolumeUp] = "Sesi artır",
        [PlayerAction.VolumeDown] = "Sesi azalt",
        [PlayerAction.Mute] = "Sessiz",
        [PlayerAction.Fullscreen] = "Tam ekran",
        [PlayerAction.ExitFullscreen] = "Tam ekrandan çık",
        [PlayerAction.Next] = "Sonraki",
        [PlayerAction.Previous] = "Önceki",
        [PlayerAction.OpenFile] = "Dosya aç",
        [PlayerAction.OpenUrl] = "Ağ adresi aç",
    };

    private readonly Dictionary<PlayerAction, (string Key, Mods Mods)> _map = new();

    public ShortcutMap(IReadOnlyDictionary<string, string>? saved = null)
    {
        foreach (var (a, g) in Defaults)
        {
            var text = saved != null && saved.TryGetValue(a.ToString(), out var s) ? s : g;
            if (!TryParse(text, out var k, out var m)) TryParse(g, out k, out m);
            _map[a] = (k, m);
        }
    }

    public PlayerAction? Resolve(string key, Mods mods)
    {
        foreach (var (a, g) in _map)
            if (g.Mods == mods && string.Equals(g.Key, key, StringComparison.OrdinalIgnoreCase)) return a;
        return null;
    }

    public string Gesture(PlayerAction a) => Format(_map[a].Key, _map[a].Mods);

    /// <summary>Yeni tuş atar; başka eyleme aitse false döner ve değişiklik yapmaz.</summary>
    public bool Rebind(PlayerAction action, string key, Mods mods)
    {
        var owner = Resolve(key, mods);
        if (owner != null && owner != action) return false;
        _map[action] = (key, mods);
        return true;
    }

    public PlayerAction? ConflictFor(PlayerAction action, string key, Mods mods)
        => Resolve(key, mods) is { } o && o != action ? o : null;

    public Dictionary<string, string> ToSettings()
        => _map.ToDictionary(kv => kv.Key.ToString(), kv => Format(kv.Value.Key, kv.Value.Mods));

    public static bool TryParse(string text, out string key, out Mods mods)
    {
        key = ""; mods = Mods.None;
        var parts = text.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0) return false;
        foreach (var p in parts[..^1])
        {
            switch (p.ToLowerInvariant())
            {
                case "ctrl": mods |= Mods.Ctrl; break;
                case "shift": mods |= Mods.Shift; break;
                case "alt": mods |= Mods.Alt; break;
                default: return false;
            }
        }
        key = parts[^1];
        return true;
    }

    public static string Format(string key, Mods mods)
    {
        var s = "";
        if (mods.HasFlag(Mods.Ctrl)) s += "Ctrl+";
        if (mods.HasFlag(Mods.Shift)) s += "Shift+";
        if (mods.HasFlag(Mods.Alt)) s += "Alt+";
        return s + key;
    }
}

public static class ResumePolicy
{
    /// <summary>Konum 30 sn'den büyük ve sondan 60 sn'den uzaksa kaydedilir. Süre bilinmiyorsa (canlı) kaydedilmez.</summary>
    public static bool ShouldSave(TimeSpan position, TimeSpan duration)
        => duration > TimeSpan.Zero && position > TimeSpan.FromSeconds(30) && position < duration - TimeSpan.FromSeconds(60);
}
