using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VOC.Core.Models;
using VOC.Core.Services;
using VOC.Services;

namespace VOC.ViewModels;

public sealed record CategoryRow(string? Group, string Name, int Count)
{
    public string CountText => Count.ToString("N0", System.Globalization.CultureInfo.GetCultureInfo("tr-TR"));
}

/// <summary>Listedeki bir içerik satırı; canlı kanallarda EPG bilgisi tembel yüklenir.</summary>
public sealed partial class ItemRow(MediaItem item) : ObservableObject
{
    public MediaItem Item { get; } = item;
    public string Name => Item.Name;
    public string? Logo => Item.Logo;
    public string Group => Item.Group;
    public string? Meta => string.Join("  •  ", new[] { Item.Year, Item.Rating is { } r ? "★ " + r : null }.Where(s => !string.IsNullOrEmpty(s)));
    public bool EpgRequested;
    [ObservableProperty] private string? _now;
    [ObservableProperty] private string? _next;
    [ObservableProperty] private double _progress;
    [ObservableProperty] private bool _isFavorite;
}

/// <summary>Canlı TV / Filmler / Diziler sayfalarının ortak modeli: kategori, arama ve filtrelenmiş liste.</summary>
public abstract partial class BrowserViewModel : ObservableObject
{
    protected readonly AppState State;
    private CancellationTokenSource? _filterCts;
    private CancellationTokenSource? _searchDelay;

    protected BrowserViewModel(AppState state, MediaKind kind)
    {
        State = state;
        Kind = kind;
        state.CatalogChanged += Rebuild;
        state.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(AppState.IsLoading) or nameof(AppState.LoadError) or nameof(AppState.Catalog))
            {
                OnPropertyChanged(nameof(IsLoading));
                OnPropertyChanged(nameof(LoadError));
                OnPropertyChanged(nameof(EmptyText));
            }
        };
        Rebuild();
    }

    public MediaKind Kind { get; }
    public bool IsLoading => State.IsLoading;
    public string? LoadError => State.LoadError;
    public bool HasProfile => State.ActiveProfile != null;

    public ObservableCollection<CategoryRow> Categories { get; } = new();
    [ObservableProperty] private CategoryRow? _selectedCategory;
    [ObservableProperty] private string _search = "";
    [ObservableProperty] private IReadOnlyList<ItemRow> _items = [];
    [ObservableProperty] private ItemRow? _selectedItem;
    [ObservableProperty] private string _countText = "";

    public string? EmptyText =>
        State.ActiveProfile == null ? "Henüz bir liste eklenmedi. Listeler sayfasından M3U adresi ya da Xtream hesabı ekleyin."
        : State.IsLoading ? null
        : State.LoadError != null && State.Catalog == null ? State.LoadError
        : Items.Count == 0 ? (string.IsNullOrWhiteSpace(Search) ? "Bu bölümde içerik yok." : "Aramayla eşleşen içerik bulunamadı.")
        : null;

    private IReadOnlyList<MediaItem> Source => State.Catalog?.Of(Kind) ?? (IReadOnlyList<MediaItem>)[];

    private void Rebuild()
    {
        var src = Source;
        var prev = SelectedCategory?.Group;
        Categories.Clear();
        Categories.Add(new CategoryRow(null, "Tümü", src.Count));
        foreach (var (g, c) in CatalogFilter.GroupCounts(src)) Categories.Add(new CategoryRow(g, g, c));
        SelectedCategory = Categories.FirstOrDefault(c => c.Group == prev) ?? Categories[0];
        OnPropertyChanged(nameof(HasProfile));
        Refilter();
    }

    partial void OnSelectedCategoryChanged(CategoryRow? value) => Refilter();

    partial void OnSearchChanged(string value)
    {
        _searchDelay?.Cancel();
        var cts = _searchDelay = new CancellationTokenSource();
        Task.Delay(300, cts.Token).ContinueWith(t => { if (!t.IsCanceled) Refilter(); },
            CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.FromCurrentSynchronizationContext());
    }

    protected async void Refilter()
    {
        _filterCts?.Cancel();
        var cts = _filterCts = new CancellationTokenSource();
        var src = Source;
        var group = SelectedCategory?.Group;
        var q = Search;
        var profile = State.ActiveProfile?.Id;
        var favs = profile is { } pid ? State.Library.Favorites(pid).Select(f => f.Id).ToHashSet() : new HashSet<string>();
        try
        {
            var rows = await Task.Run(() =>
            {
                var list = CatalogFilter.Apply(src, group, q, cts.Token);
                return list.Select(i => new ItemRow(i) { IsFavorite = favs.Contains(i.Id) }).ToList();
            }, cts.Token);
            if (cts.IsCancellationRequested) return;
            Items = rows;
            CountText = rows.Count == 0 ? "" : $"{rows.Count:N0} içerik";
            OnPropertyChanged(nameof(EmptyText));
        }
        catch (OperationCanceledException) { }
    }

    [RelayCommand]
    private Task Refresh() => State.ActiveProfile is { } p ? State.ActivateAsync(p, true) : Task.CompletedTask;

    [RelayCommand]
    public void ToggleFavorite(ItemRow? row)
    {
        row ??= SelectedItem;
        if (row == null || State.ActiveProfile is not { } p) return;
        row.IsFavorite = State.Library.ToggleFavorite(p.Id, row.Item);
        State.Library.Save();
    }

    /// <summary>Oynatma isteği; dizide boş (bölüm seçilmeli).</summary>
    public static PlayRequest ToRequest(MediaItem i)
    {
        // Xtream adresi kimlik bilgisi içerdiği için kaydedilmez; güncel hesapla burada üretilir.
        var state = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<AppState>(App.Services);
        var url = state.Xtream?.ResolveUrl(i, state.Settings.Current.Network.LiveFormat) ?? i.Url;
        return new(url, i.Name, i.Kind, i.Kind == MediaKind.Live ? null : state.ResumeKey(i.Id)) { Source = i };
    }
}

public sealed class LiveTvViewModel(AppState state) : BrowserViewModel(state, MediaKind.Live)
{
    /// <summary>Görünen satırın "şu an / sırada" bilgisini bir kez yükler.</summary>
    public async void RequestEpg(ItemRow row)
    {
        if (row.EpgRequested) return;
        row.EpgRequested = true;
        try { await UpdateEpg(row); }
        catch (Exception) { row.EpgRequested = false; } // EPG isteğe bağlı; hata uygulamayı etkilemesin
    }

    public async Task UpdateEpg(ItemRow row)
    {
        var now = DateTimeOffset.Now;
        var (n, x) = await State.Epg.GetNowNextAsync(row.Item, now);
        row.Now = n == null ? null : $"{n.Start.ToLocalTime():HH:mm}  {n.Title}";
        row.Next = x == null ? null : $"{x.Start.ToLocalTime():HH:mm}  {x.Title}";
        row.Progress = n == null ? 0 : Math.Clamp((now - n.Start) / (n.End - n.Start), 0, 1) * 100;
    }
}

public sealed class MoviesViewModel(AppState state) : BrowserViewModel(state, MediaKind.Movie);

public sealed class SeriesViewModel(AppState state) : BrowserViewModel(state, MediaKind.Series);
