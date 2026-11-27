using System.Net.Http;
using CommunityToolkit.Mvvm.ComponentModel;
using VOC.Core.Models;
using VOC.Core.Services;

namespace VOC.Services;

/// <summary>Aktif profil ve kataloğu tutan uygulama durumu.</summary>
public sealed partial class AppState : ObservableObject
{
    private readonly CatalogService _catalogs;
    private readonly HttpClient _http;
    private CancellationTokenSource? _loadCts;

    public AppState(ProfileStore profiles, LibraryStore library, CatalogService catalogs, EpgService epg, SettingsService settings, HttpClient http)
    {
        Profiles = profiles;
        Library = library;
        _catalogs = catalogs;
        Epg = epg;
        Settings = settings;
        _http = http;
        Epg.Enabled = settings.Current.Network.EpgEnabled;
        settings.Changed += () => Epg.Enabled = settings.Current.Network.EpgEnabled;
    }

    public ProfileStore Profiles { get; }
    public LibraryStore Library { get; }
    public EpgService Epg { get; }
    public SettingsService Settings { get; }
    public CatalogService Catalogs => _catalogs;

    public PlaylistProfile? ActiveProfile => Profiles.Active;

    [ObservableProperty] private Catalog? _catalog;
    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] private string? _loadError;

    public XtreamClient? Xtream { get; private set; }

    /// <summary>Kaldığı yer anahtarı; farklı sunuculardaki aynı numaralı içerikler karışmasın diye profile bağlıdır.</summary>
    public string ResumeKey(string itemId) => ActiveProfile is { } p ? $"{p.Id:N}:{itemId}" : itemId;

    /// <summary>Katalog değiştiğinde (yeni profil, yenileme) tetiklenir.</summary>
    public event Action? CatalogChanged;

    public async Task ActivateAsync(PlaylistProfile? profile, bool forceRefresh = false)
    {
        _loadCts?.Cancel();
        var cts = _loadCts = new CancellationTokenSource();
        Profiles.ActiveId = profile?.Id;
        Profiles.Save();
        LoadError = null;
        Xtream = profile?.Kind == ProfileKind.Xtream ? _catalogs.CreateXtream(profile) : null;
        Epg.Reset(Xtream);
        if (profile == null)
        {
            IsLoading = false; // iptal edilen önceki yükleme bu bayrağı sıfırlamaz
            Catalog = null;
            CatalogChanged?.Invoke();
            return;
        }

        IsLoading = true;
        try
        {
            var c = await _catalogs.LoadAsync(profile, forceRefresh, cts.Token);
            if (cts.IsCancellationRequested) return;
            Catalog = c;
            LoadError = c.StaleReason is { } r ? $"Liste yenilenemedi, önbellekteki sürüm gösteriliyor. ({r})" : null;
            CatalogChanged?.Invoke();
            if (c.EpgUrl is { } epgUrl && Settings.Current.Network.EpgEnabled)
                _ = LoadXmltvAsync(epgUrl, cts.Token);
        }
        catch (OperationCanceledException) when (cts.IsCancellationRequested) { }
        catch (Exception e)
        {
            Catalog = null;
            LoadError = ErrorText.For(e);
            CatalogChanged?.Invoke();
        }
        finally
        {
            if (!cts.IsCancellationRequested) IsLoading = false;
        }
    }

    private async Task LoadXmltvAsync(string url, CancellationToken ct)
    {
        try
        {
            await Epg.LoadXmltvAsync(_http, url, ct);
            CatalogChanged?.Invoke();
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            // EPG isteğe bağlı; hata kanal listesini etkilemez.
        }
        catch (OperationCanceledException) { }
    }
}
