using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using VOC.Core.Models;
using VOC.Core.Services;
using VOC.Services;
using Wpf.Ui.Controls;

namespace VOC.Views;

public sealed record ProfileRow(PlaylistProfile Profile, bool IsActive, string? Status)
{
    public string Name => Profile.Name;
    public string Detail => Profile.Kind == ProfileKind.Xtream
        ? $"Xtream  •  {Profile.Server}  •  {Profile.User}"
        : $"M3U  •  {Profile.Url}";
    public SymbolRegular Icon => Profile.Kind == ProfileKind.Xtream ? SymbolRegular.Server24 : SymbolRegular.DocumentBulletList24;
    public Visibility ActiveVisibility => IsActive ? Visibility.Visible : Visibility.Collapsed;
    public Visibility ActivateVisibility => IsActive ? Visibility.Collapsed : Visibility.Visible;
    public Brush Border => IsActive ? (Brush)Application.Current.Resources["VocGradient"] : Brushes.Transparent;
}

public partial class ProfilesPage : Page
{
    private readonly AppState _state;
    private PlaylistProfile? _editing;
    private Guid _draftId = Guid.NewGuid(); // test ve kayıt aynı önbelleği kullansın

    public ProfilesPage(AppState state)
    {
        _state = state;
        InitializeComponent();
        state.CatalogChanged += Reload;
        state.PropertyChanged += (_, e) => { if (e.PropertyName is nameof(AppState.IsLoading)) Reload(); };
        IsVisibleChanged += (_, e) => { if ((bool)e.NewValue) Reload(); };
        Reload();
    }

    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    private string? StatusFor(PlaylistProfile p)
    {
        if (p.Id != _state.ActiveProfile?.Id) return null;
        if (_state.IsLoading) return "Liste yükleniyor…";
        if (_state.LoadError != null && _state.Catalog == null) return "⚠ " + _state.LoadError;
        var c = _state.Catalog;
        if (c == null) return null;
        var parts = new List<string> { $"{c.Live.Count:N0} kanal", $"{c.Movies.Count:N0} film", $"{c.Series.Count:N0} dizi" };
        if (c.Account is { } a)
        {
            if (a.ExpiresAt is { } exp) parts.Add($"bitiş {exp.ToLocalTime().ToString("dd.MM.yyyy", Tr)}");
            if (a.MaxConnections > 0) parts.Add($"bağlantı {a.ActiveConnections}/{a.MaxConnections}");
            if (!string.IsNullOrEmpty(a.Status)) parts.Add(a.Status == "Active" ? "hesap etkin" : $"durum: {a.Status}");
        }
        parts.Add($"güncelleme {c.FetchedAt.ToLocalTime().ToString("dd.MM HH:mm", Tr)}");
        var s = string.Join("  •  ", parts);
        return _state.LoadError != null ? s + "\n⚠ " + _state.LoadError : s;
    }

    private void Reload()
    {
        var rows = _state.Profiles.All.Select(p => new ProfileRow(p, p.Id == _state.ActiveProfile?.Id, StatusFor(p))).ToList();
        ProfileList.ItemsSource = rows;
        EmptyState.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Kind_Checked(object sender, RoutedEventArgs e)
    {
        if (XtreamFields == null) return;
        var x = KindXtream.IsChecked == true;
        XtreamFields.Visibility = x ? Visibility.Visible : Visibility.Collapsed;
        M3uFields.Visibility = x ? Visibility.Collapsed : Visibility.Visible;
    }

    private void ClearForm()
    {
        _editing = null;
        _draftId = Guid.NewGuid();
        FormTitle.Text = "Yeni liste";
        NameBox.Text = ServerBox.Text = UserBox.Text = UrlBox.Text = "";
        PassBox.Password = "";
        KindXtream.IsChecked = true;
        ResultBox.Visibility = Visibility.Collapsed;
        SaveButton.Content = "Kaydet ve etkinleştir";
    }

    private void New_Click(object sender, RoutedEventArgs e)
    {
        ClearForm();
        NameBox.Focus();
    }

    private PlaylistProfile? BuildFromForm()
    {
        var name = NameBox.Text.Trim();
        var isX = KindXtream.IsChecked == true;
        if (isX && (string.IsNullOrWhiteSpace(ServerBox.Text) || string.IsNullOrWhiteSpace(UserBox.Text) || string.IsNullOrEmpty(PassBox.Password)))
        {
            ShowResult("Sunucu adresi, kullanıcı adı ve şifre gerekli.", false);
            return null;
        }
        if (!isX && string.IsNullOrWhiteSpace(UrlBox.Text))
        {
            ShowResult("M3U adresi ya da dosya yolu gerekli.", false);
            return null;
        }
        if (name.Length == 0) name = isX ? XtreamClient.NormalizeServer(ServerBox.Text).Split("://")[^1] : "M3U listesi";
        var baseP = _editing ?? new PlaylistProfile { Id = _draftId };
        return baseP with
        {
            Name = name,
            Kind = isX ? ProfileKind.Xtream : ProfileKind.M3u,
            Server = isX ? XtreamClient.NormalizeServer(ServerBox.Text) : null,
            User = isX ? UserBox.Text.Trim() : null,
            Password = isX ? PassBox.Password : null,
            Url = isX ? null : UrlBox.Text.Trim(),
        };
    }

    private void ShowResult(string text, bool ok)
    {
        ResultText.Text = text;
        ResultBox.Background = new SolidColorBrush(ok ? Color.FromArgb(0x33, 0x22, 0xC5, 0x5E) : Color.FromArgb(0x33, 0xEC, 0x48, 0x99));
        ResultBox.Visibility = Visibility.Visible;
    }

    private void SetBusy(bool b)
    {
        Busy.Visibility = b ? Visibility.Visible : Visibility.Collapsed;
        SaveButton.IsEnabled = TestButton.IsEnabled = !b;
    }

    private async void Test_Click(object sender, RoutedEventArgs e)
    {
        if (BuildFromForm() is not { } p) return;
        SetBusy(true);
        try
        {
            if (p.Kind == ProfileKind.Xtream)
            {
                var a = await _state.Catalogs.CreateXtream(p).AuthenticateAsync(default);
                var exp = a.ExpiresAt is { } d ? $", bitiş {d.ToLocalTime().ToString("dd.MM.yyyy", Tr)}" : "";
                ShowResult($"Bağlantı başarılı. Hesap: {a.Status}{exp}, en fazla {a.MaxConnections} bağlantı.", true);
            }
            else
            {
                var c = await _state.Catalogs.LoadAsync(p, true, default);
                ShowResult($"Liste okundu: {c.Live.Count:N0} kanal, {c.Movies.Count:N0} film, {c.Series.Count:N0} dizi.", true);
            }
        }
        catch (Exception ex)
        {
            ShowResult(ErrorText.For(ex), false);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        if (BuildFromForm() is not { } p) return;
        if (_state.Profiles.All.Any(x => x.Id == p.Id)) _state.Profiles.Update(p);
        else _state.Profiles.Add(p);
        _state.Profiles.Save();
        ClearForm();
        Reload();
        await _state.ActivateAsync(p, true);
        Reload();
    }

    private static PlaylistProfile? ProfileOf(object sender) => (sender as FrameworkElement)?.DataContext is ProfileRow r ? r.Profile : null;

    private async void Activate_Click(object sender, RoutedEventArgs e)
    {
        if (ProfileOf(sender) is { } p) await _state.ActivateAsync(p);
    }

    private async void Refresh_Click(object sender, RoutedEventArgs e)
    {
        if (ProfileOf(sender) is { } p) await _state.ActivateAsync(p, true);
    }

    private void Edit_Click(object sender, RoutedEventArgs e)
    {
        if (ProfileOf(sender) is not { } p) return;
        _editing = p;
        FormTitle.Text = "Listeyi düzenle";
        SaveButton.Content = "Kaydet";
        NameBox.Text = p.Name;
        KindXtream.IsChecked = p.Kind == ProfileKind.Xtream;
        KindM3u.IsChecked = p.Kind == ProfileKind.M3u;
        ServerBox.Text = p.Server ?? "";
        UserBox.Text = p.User ?? "";
        PassBox.Password = p.Password ?? "";
        UrlBox.Text = p.Url ?? "";
        ResultBox.Visibility = Visibility.Collapsed;
    }

    private async void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (ProfileOf(sender) is not { } p) return;
        var box = new Wpf.Ui.Controls.MessageBox
        {
            Title = "Listeyi sil",
            Content = $"\"{p.Name}\" listesi, favorileri ve son izlenenleriyle birlikte silinecek. Emin misiniz?",
            PrimaryButtonText = "Sil",
            CloseButtonText = "Vazgeç",
        };
        if (await box.ShowDialogAsync() != Wpf.Ui.Controls.MessageBoxResult.Primary) return;
        var wasActive = _state.ActiveProfile?.Id == p.Id;
        _state.Profiles.Remove(p.Id);
        _state.Library.RemoveProfile(p.Id);
        _state.Library.Save();
        _state.Catalogs.ClearCache(p.Id);
        _state.Profiles.Save();
        if (_editing?.Id == p.Id) ClearForm();
        if (wasActive) await _state.ActivateAsync(_state.Profiles.All.FirstOrDefault());
        Reload();
    }

    private void Browse_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Filter = "M3U listesi|*.m3u;*.m3u8|Tüm dosyalar|*.*", Title = "M3U dosyası seç" };
        if (dlg.ShowDialog() == true) UrlBox.Text = dlg.FileName;
    }
}
