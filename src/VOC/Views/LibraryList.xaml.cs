using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Extensions.DependencyInjection;
using VOC.Core.Models;
using VOC.Services;
using VOC.ViewModels;

namespace VOC.Views;

public sealed record LibraryRow(MediaItem Item)
{
    public string Name => Item.Name;
    public string? Logo => Item.Logo;
    public string Group => Item.Group;
    public string KindText => Item.Kind switch { MediaKind.Live => "Kanal", MediaKind.Movie => "Film", _ => "Dizi" };
}

public partial class LibraryList : UserControl
{
    private AppState _state = null!;
    private PlayerService _player = null!;
    private bool _favorites;

    public LibraryList()
    {
        InitializeComponent();
    }

    public void Init(bool favorites)
    {
        _favorites = favorites;
        _state = App.Services.GetRequiredService<AppState>();
        _player = App.Services.GetRequiredService<PlayerService>();
        Heading.Text = favorites ? "Favoriler" : "Son İzlenenler";
        IsVisibleChanged += (_, e) => { if ((bool)e.NewValue) Reload(); };
        _state.CatalogChanged += Reload;
    }

    private MediaKind? Filter =>
        FilterLive.IsChecked == true ? MediaKind.Live : FilterMovie.IsChecked == true ? MediaKind.Movie : FilterSeries.IsChecked == true ? MediaKind.Series : null;

    private void Reload()
    {
        if (_state == null) return;
        var p = _state.ActiveProfile;
        IEnumerable<MediaItem> src = p == null ? [] : _favorites ? _state.Library.Favorites(p.Id) : _state.Library.Recents(p.Id);
        if (Filter is { } k) src = src.Where(i => i.Kind == k);
        var rows = src.Select(i => new LibraryRow(i)).ToList();
        List.ItemsSource = rows;
        CountText.Text = rows.Count > 0 ? $"{rows.Count} içerik" : "";
        EmptyText.Text = p == null ? "Önce Listeler sayfasından bir liste ekleyin."
            : rows.Count > 0 ? ""
            : _favorites ? "Henüz favori yok. Kanal ve filmlerdeki yıldız simgesiyle ekleyebilirsiniz."
            : "Henüz izlenen bir içerik yok.";
        EmptyText.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Filter_Checked(object sender, RoutedEventArgs e) => Reload();

    private void Open(LibraryRow? row)
    {
        if (row == null || Application.Current.MainWindow is not MainWindow mw) return;
        var item = row.Item;
        if (item.Kind == MediaKind.Series)
        {
            mw.RootNavigation.Navigate(typeof(SeriesPage));
            App.Services.GetRequiredService<SeriesPage>().Select(item);
            return;
        }
        _player.PlayIn(mw.Player.VideoSurface, BrowserViewModel.ToRequest(item));
        mw.NavigateToPlayer();
    }

    private void List_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject d && ItemsControl.ContainerFromElement(List, d) is ListBoxItem { DataContext: LibraryRow r }) Open(r);
    }

    private void List_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) { Open(List.SelectedItem as LibraryRow); e.Handled = true; }
    }

    private void Remove_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: LibraryRow row } || _state.ActiveProfile is not { } p) return;
        if (_favorites) _state.Library.ToggleFavorite(p.Id, row.Item);
        else _state.Library.RemoveRecent(p.Id, row.Item.Id);
        _state.Library.Save();
        Reload();
    }
}
