using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using VOC.Services;
using VOC.ViewModels;

namespace VOC.Views;

public partial class LiveTvPage : Page
{
    private readonly LiveTvViewModel _vm;
    private readonly PlayerService _player;
    private readonly DispatcherTimer _epgTimer;

    public LiveTvPage(LiveTvViewModel vm, PlayerService player)
    {
        _vm = vm;
        _player = player;
        DataContext = vm;
        InitializeComponent();
        IsVisibleChanged += (_, e) =>
        {
            if ((bool)e.NewValue) { _epgTimer!.Start(); return; }
            _epgTimer!.Stop();
        };
        _epgTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
        _epgTimer.Tick += async (_, _) =>
        {
            try { if (_vm.SelectedItem is { } r) await _vm.UpdateEpg(r); }
            catch (Exception) { /* EPG isteğe bağlı */ }
        };
    }

    /// <summary>
    /// Sanallaştırılmış listede kaplar yeniden kullanıldığında Loaded tekrar tetiklenmez, ama DataContext değişir.
    /// Bu yüzden EPG isteği satırın veri bağlamı değiştiğinde yapılır.
    /// </summary>
    private void ChannelRow_DataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.NewValue is ItemRow row) _vm.RequestEpg(row);
    }

    /// <summary>İlk oluşturulan satırlarda DataContextChanged gelmeyebilir; yüklenince de istenir.</summary>
    private void ChannelRow_Loaded(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: ItemRow row }) _vm.RequestEpg(row);
    }

    private void Channels_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_vm.SelectedItem is not { } row || Application.Current.MainWindow is not MainWindow mw) return;
        mw.Player.ShowPreview(PreviewSlot, Watch);
        if (!_player.IsActiveChannel(row.Item.Id))
            _player.PlayIn(mw.Player.VideoSurface, BrowserViewModel.ToRequest(row.Item));
        _vm.RequestEpg(row);
    }

    private void Watch()
    {
        if (_vm.SelectedItem is not { } row) return;
        if (Application.Current.MainWindow is not MainWindow mw) return;
        if (!_player.IsActiveChannel(row.Item.Id)) _player.PlayIn(mw.Player.VideoSurface, BrowserViewModel.ToRequest(row.Item));
        QueueSiblings(row);
        mw.NavigateToPlayer();
    }

    /// <summary>Oynatıcıda N/P ile kanal değiştirilebilsin diye görünen listeyi sıraya koyar.</summary>
    private void QueueSiblings(ItemRow row)
    {
        var items = _vm.Items;
        if (items.Count > 5000) return;
        var idx = 0;
        while (idx < items.Count && items[idx] != row) idx++;
        if (idx == items.Count) return;
        _player.Queue.Clear();
        _player.Queue.AddRange(items.Select(r => BrowserViewModel.ToRequest(r.Item)));
        _player.Queue.JumpTo(idx);
    }

    private void Channels_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject d && ItemsControl.ContainerFromElement(Channels, d) is ListBoxItem) Watch();
    }

    private void Channels_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) { Watch(); e.Handled = true; }
    }

    private void Watch_Click(object sender, RoutedEventArgs e) => Watch();

}
