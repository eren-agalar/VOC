using System.Security.Cryptography;
using System.Text;
using VOC.Core.Models;

namespace VOC.Core.Services;

public sealed class ProfileStore
{
    private sealed class FileModel
    {
        public List<PlaylistProfile> Profiles { get; set; } = new();
        public Guid? ActiveId { get; set; }
    }

    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("VOC.profiles.v1");
    private readonly string _path;
    private readonly List<PlaylistProfile> _all;

    public ProfileStore(string dir)
    {
        _path = Path.Combine(dir, "profiles.json");
        var f = JsonFile.Read<FileModel>(_path) ?? new FileModel();
        _all = f.Profiles.Select(p => p with { Password = Unprotect(p.ProtectedPassword), ProtectedPassword = null }).ToList();
        ActiveId = f.ActiveId is { } id && _all.Any(p => p.Id == id) ? id : null;
    }

    public IReadOnlyList<PlaylistProfile> All => _all;
    public Guid? ActiveId { get; set; }
    public PlaylistProfile? Active => _all.FirstOrDefault(p => p.Id == ActiveId);
    public event Action? Changed;

    public void Add(PlaylistProfile p) { _all.Add(p); Changed?.Invoke(); }

    public void Update(PlaylistProfile p)
    {
        var i = _all.FindIndex(x => x.Id == p.Id);
        if (i >= 0) _all[i] = p;
        Changed?.Invoke();
    }

    public void Remove(Guid id)
    {
        _all.RemoveAll(p => p.Id == id);
        if (ActiveId == id) ActiveId = null;
        Changed?.Invoke();
    }

    public void Save()
    {
        var f = new FileModel
        {
            ActiveId = ActiveId,
            Profiles = _all.Select(p => p with { ProtectedPassword = Protect(p.Password) }).ToList(),
        };
        JsonFile.Write(_path, f);
    }

    private static string? Protect(string? plain)
        => string.IsNullOrEmpty(plain) ? null
           : Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(plain), Entropy, DataProtectionScope.CurrentUser));

    private static string? Unprotect(string? b64)
    {
        if (string.IsNullOrEmpty(b64)) return null;
        try { return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(b64), Entropy, DataProtectionScope.CurrentUser)); }
        catch (Exception e) when (e is CryptographicException or FormatException) { return null; }
    }
}
