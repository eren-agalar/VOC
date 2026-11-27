using CommunityToolkit.Mvvm.ComponentModel;
using VOC.Core.Models;
using VOC.Core.Services;
using VOC.Services;

namespace VOC.ViewModels;

public sealed record EpisodeRow(XtreamEpisode Episode, string Url, string SeriesName)
{
    public string Title => string.IsNullOrWhiteSpace(Episode.Title) ? $"Bölüm {Episode.EpisodeNum}" : Episode.Title;
    public string Number => $"{Episode.EpisodeNum}";
    public string Key => $"episode:{Episode.Id}";
}

/// <summary>Film/dizi detay paneli. Xtream'de ek bilgi ve dizi bölümleri sunucudan yüklenir.</summary>
public sealed partial class DetailViewModel(AppState state) : ObservableObject
{
    private CancellationTokenSource? _cts;
    private Dictionary<int, List<XtreamEpisode>> _seasons = new();

    [ObservableProperty] private ItemRow? _row;
    [ObservableProperty] private string? _plot;
    [ObservableProperty] private string? _info;
    [ObservableProperty] private string? _people;
    [ObservableProperty] private string? _poster;
    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] private string? _error;
    [ObservableProperty] private IReadOnlyList<int> _seasonNumbers = [];
    [ObservableProperty] private int _selectedSeason;
    [ObservableProperty] private IReadOnlyList<EpisodeRow> _episodes = [];
    [ObservableProperty] private string? _resumeText;

    public bool IsSeries => Row?.Item.Kind == MediaKind.Series;

    public async Task LoadAsync(ItemRow? row)
    {
        _cts?.Cancel();
        var cts = _cts = new CancellationTokenSource();
        Row = row;
        Plot = Info = People = Error = ResumeText = null;
        Poster = row?.Logo;
        SeasonNumbers = [];
        Episodes = [];
        OnPropertyChanged(nameof(IsSeries));
        if (row == null) return;

        var item = row.Item;
        Info = string.Join("  •  ", new[] { item.Year, item.Rating is { } r ? "★ " + r : null, item.Group }.Where(s => !string.IsNullOrEmpty(s)));
        if (item.Kind == MediaKind.Movie && state.Library.GetResume(state.ResumeKey(item.Id)) is { } pos)
            ResumeText = $"Kaldığınız yer: {(pos.TotalHours >= 1 ? pos.ToString(@"h\:mm\:ss") : pos.ToString(@"m\:ss"))}";

        var x = state.Xtream;
        if (x == null || item.XtreamId is not int id)
        {
            if (item.Kind == MediaKind.Series)
                Episodes = [new EpisodeRow(new XtreamEpisode { Id = item.Id, Title = item.Name, EpisodeNum = 1 }, item.Url, item.Name)];
            return;
        }

        IsLoading = true;
        try
        {
            if (item.Kind == MediaKind.Movie)
            {
                var v = await x.GetVodInfoAsync(id, cts.Token);
                if (cts.IsCancellationRequested) return;
                Plot = v.Plot;
                Poster = v.Image ?? Poster;
                var rating = string.IsNullOrWhiteSpace(v.Rating) ? item.Rating : v.Rating;
                Info = string.Join("  •  ", new[] { v.ReleaseDate is { Length: >= 4 } d ? d[..4] : item.Year, rating is { Length: > 0 } ? "★ " + rating : null, v.Duration, v.Genre }
                    .Where(s => !string.IsNullOrEmpty(s)));
                People = string.Join("\n", new[] { v.Director is { Length: > 0 } dir ? "Yönetmen: " + dir : null, v.Cast is { Length: > 0 } c ? "Oyuncular: " + c : null }.Where(s => s != null));
            }
            else if (item.Kind == MediaKind.Series)
            {
                var s = await x.GetSeriesInfoAsync(id, cts.Token);
                if (cts.IsCancellationRequested) return;
                Plot = s.Plot;
                Poster = s.Cover ?? Poster;
                Info = string.Join("  •  ", new[] { s.ReleaseDate is { Length: >= 4 } d ? d[..4] : item.Year, s.Rating is { Length: > 0 } r2 ? "★ " + r2 : null, s.Genre }.Where(t => !string.IsNullOrEmpty(t)));
                _seasons = s.Seasons;
                SeasonNumbers = s.Seasons.Keys.Order().ToList();
                SelectedSeason = SeasonNumbers.FirstOrDefault();
                if (SeasonNumbers.Count == 0) Error = "Bu dizi için bölüm bulunamadı.";
            }
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            Error = ErrorText.For(e);
        }
        catch (OperationCanceledException) { }
        finally
        {
            if (!cts.IsCancellationRequested) IsLoading = false;
        }
    }

    partial void OnSelectedSeasonChanged(int value)
    {
        var x = state.Xtream;
        if (x == null || Row == null || !_seasons.TryGetValue(value, out var eps)) { Episodes = []; return; }
        Episodes = eps.Select(e => new EpisodeRow(e, x.EpisodeUrl(e.Id, e.ContainerExtension), Row.Name)).ToList();
    }

    public PlayRequest EpisodeRequest(EpisodeRow e)
        => new(e.Url, $"{e.SeriesName} — S{SelectedSeason:00}E{e.Episode.EpisodeNum:00} {e.Title}", MediaKind.Series, state.ResumeKey(e.Key)) { Source = Row?.Item };
}
