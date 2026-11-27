using VOC.Core.Models;

namespace VOC.Core.Services;

/// <summary>Favoriler ve son izlenenler (profil bazında) ile kaldığı yer bilgisi.</summary>
public sealed class LibraryStore
{
    public const int MaxRecents = 50;

    private sealed class FileModel
    {
        public Dictionary<Guid, List<MediaItem>> Favorites { get; set; } = new();
        public Dictionary<Guid, List<MediaItem>> Recents { get; set; } = new();
        public Dictionary<string, double> Resume { get; set; } = new();
    }

    private readonly string _path;
    private readonly FileModel _m;

    public LibraryStore(string dir)
    {
        _path = Path.Combine(dir, "library.json");
        _m = JsonFile.Read<FileModel>(_path) ?? new FileModel();
    }

    public event Action? Changed;

    private static List<MediaItem> Get(Dictionary<Guid, List<MediaItem>> d, Guid p)
        => d.TryGetValue(p, out var l) ? l : d[p] = new();

    /// <summary>Favori durumunu değiştirir; yeni durum (favori mi) döner.</summary>
    public bool ToggleFavorite(Guid profile, MediaItem item)
    {
        var l = Get(_m.Favorites, profile);
        var removed = l.RemoveAll(x => x.Id == item.Id) > 0;
        if (!removed) l.Insert(0, item);
        Changed?.Invoke();
        return !removed;
    }

    public bool IsFavorite(Guid profile, string itemId)
        => _m.Favorites.TryGetValue(profile, out var l) && l.Exists(x => x.Id == itemId);

    public IReadOnlyList<MediaItem> Favorites(Guid profile) => Get(_m.Favorites, profile);

    public void AddRecent(Guid profile, MediaItem item)
    {
        var l = Get(_m.Recents, profile);
        l.RemoveAll(x => x.Id == item.Id);
        l.Insert(0, item);
        if (l.Count > MaxRecents) l.RemoveRange(MaxRecents, l.Count - MaxRecents);
        Changed?.Invoke();
    }

    public IReadOnlyList<MediaItem> Recents(Guid profile) => Get(_m.Recents, profile);

    public void RemoveRecent(Guid profile, string itemId)
    {
        Get(_m.Recents, profile).RemoveAll(x => x.Id == itemId);
        Changed?.Invoke();
    }

    public void RemoveProfile(Guid profile)
    {
        _m.Favorites.Remove(profile);
        _m.Recents.Remove(profile);
    }

    public void SaveResume(string key, TimeSpan position) => _m.Resume[key] = position.TotalSeconds;
    public TimeSpan? GetResume(string key) => _m.Resume.TryGetValue(key, out var s) ? TimeSpan.FromSeconds(s) : null;
    public void ClearResume(string key) => _m.Resume.Remove(key);

    public void Save() => JsonFile.Write(_path, _m);
}
