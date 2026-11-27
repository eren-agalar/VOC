using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Extensions.DependencyInjection;
using VOC.Core.Models;
using VOC.Services;
using VOC.ViewModels;

namespace VOC.Views;

public partial class VodBrowser : UserControl
{
    private BrowserViewModel? _vm;
    private PlayerService? _player;

    public VodBrowser()
    {
        InitializeComponent();
    }

    public DetailViewModel Detail { get; private set; } = null!;

    public void Init(BrowserViewModel vm, string heading, string searchHint)
    {
        _vm = vm;
        _player = App.Services.GetRequiredService<PlayerService>();
        Detail = new DetailViewModel(App.Services.GetRequiredService<AppState>());
        DataContext = vm;
        DetailPanel.DataContext = Detail;
        Heading.Text = heading;
        SearchBox.PlaceholderText = searchHint;
        PlayButton.Visibility = vm.Kind == MediaKind.Series ? Visibility.Collapsed : Visibility.Visible;
        vm.PropertyChanged += async (_, e) =>
        {
            if (e.PropertyName == nameof(BrowserViewModel.SelectedItem)) await Detail.LoadAsync(vm.SelectedItem);
        };
    }

    private static void GoToPlayer()
    {
        if (Application.Current.MainWindow is MainWindow mw) mw.NavigateToPlayer();
    }

    private void PlayMovie()
    {
        if (_vm?.SelectedItem is not { } row || row.Item.Kind != MediaKind.Movie) return;
        if (Application.Current.MainWindow is not MainWindow mw) return;
        _player!.PlayIn(mw.Player.VideoSurface, BrowserViewModel.ToRequest(row.Item));
        GoToPlayer();
    }

    private void PlayEpisode(int index)
    {
        var eps = Detail.Episodes;
        if (index < 0 || index >= eps.Count) return;
        _player!.Queue.Clear();
        _player.Queue.AddRange(eps.Select(Detail.EpisodeRequest));
        if (Application.Current.MainWindow is MainWindow mw) _player.PlayQueueIndexIn(mw.Player.VideoSurface, index);
        GoToPlayer();
    }

    private void Play_Click(object sender, RoutedEventArgs e) => PlayMovie();

    private void Favorite_Click(object sender, RoutedEventArgs e) => _vm?.ToggleFavorite(_vm.SelectedItem);

    private void Grid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject d && ItemsControl.ContainerFromElement(Grid, d) is ListBoxItem) PlayMovie();
    }

    private void Grid_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) { PlayMovie(); e.Handled = true; }
    }

    private void EpisodeList_MouseDoubleClick(object sender, MouseButtonEventArgs e) => PlayEpisode(EpisodeList.SelectedIndex);

    private void EpisodeList_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) { PlayEpisode(EpisodeList.SelectedIndex); e.Handled = true; }
    }

    /// <summary>Favori/son listesinden gelen içeriği seçili hale getirir.</summary>
    public void Select(MediaItem item)
    {
        if (_vm == null) return;
        _vm.Search = "";
        _vm.SelectedCategory = _vm.Categories.FirstOrDefault();
        var row = _vm.Items.FirstOrDefault(r => r.Item.Id == item.Id) ?? new ItemRow(item);
        _vm.SelectedItem = row;
    }
}
