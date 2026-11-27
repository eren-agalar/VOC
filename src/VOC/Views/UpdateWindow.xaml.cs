using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using VOC.Core.Services;
using Wpf.Ui.Controls;

namespace VOC.Views;

/// <summary>
/// Açılışta "denetleniyor" ekranı; yeni sürüm varsa zorunlu güncelleme ekranı.
/// Güncelleme varken pencere kapatılırsa uygulama da kapanır (güncellemeden kullanım yok).
/// </summary>
public partial class UpdateWindow : FluentWindow
{
    private readonly UpdateService _service;
    private UpdateInfo? _info;
    private bool _mandatory;
    private bool _handingOff;
    private CancellationTokenSource? _cts;

    public UpdateWindow(UpdateService service)
    {
        _service = service;
        InitializeComponent();
        Closing += OnClosing;
        if (Environment.GetEnvironmentVariable("VOC_TOPMOST") == "1") Topmost = true; // geliştirme ekran görüntüsü
    }

    public void ShowChecking()
    {
        Heading.Text = "VOC açılıyor";
        SubHeading.Text = "Güncellemeler denetleniyor…";
        CheckingPanel.Visibility = Visibility.Visible;
        UpdatePanel.Visibility = ErrorPanel.Visibility = Visibility.Collapsed;
    }

    /// <summary>Zorunlu güncellemeyi başlatır: indirir, doğrular, kurulumu çalıştırır ve uygulamayı kapatır.</summary>
    public async void StartUpdate(UpdateInfo info)
    {
        _info = info;
        _mandatory = true;
        Heading.Text = $"Yeni sürüm: VOC {info.Version.ToString(3)}";
        SubHeading.Text = $"Kullandığın sürüm: {typeof(App).Assembly.GetName().Version?.ToString(3)}";
        NotesText.Text = CleanNotes(info.Notes);
        CheckingPanel.Visibility = ErrorPanel.Visibility = Visibility.Collapsed;
        UpdatePanel.Visibility = Visibility.Visible;
        Progress.Value = 0;
        PercentText.Text = "";
        StatusText.Text = "İndiriliyor…";

        _cts = new CancellationTokenSource();
        try
        {
            var dir = Path.Combine(Path.GetTempPath(), "VOC-Update");
            var sizeMb = info.Size / 1024.0 / 1024.0;
            var progress = new Progress<double>(p =>
            {
                Progress.Value = p;
                PercentText.Text = $"%{p * 100:0}";
                StatusText.Text = sizeMb > 0 ? $"İndiriliyor…  {p * sizeMb:0.0} / {sizeMb:0.0} MB" : "İndiriliyor…";
            });
            var file = await _service.DownloadAsync(info, dir, progress, _cts.Token);
            StatusText.Text = "Kurulum başlatılıyor…";
            Launch(file);
        }
        catch (OperationCanceledException) { }
        catch (Win32Exception e) when (e.NativeErrorCode == 1223)
        {
            ShowError("Kurulum için yönetici izni verilmedi. Güncellemeyi tamamlamak için izin vermen gerekiyor.");
        }
        catch (Exception e)
        {
            ShowError(e is InvalidDataException ? e.Message + " Dosya bozuk ya da değiştirilmiş olabilir." : "Güncelleme indirilemedi: " + VOC.Core.Services.ErrorText.For(e));
        }
    }

    private void Launch(string installer)
    {
        if (Environment.GetEnvironmentVariable("VOC_UPDATE_DRYRUN") is { Length: > 0 } marker)
        {
            File.WriteAllText(marker, installer); // geliştirme testi: kurulumu çalıştırma
        }
        else
        {
            // /UPDATE=1: kurulum bitince VOC'u yeniden açar (installer/VOC.iss).
            Process.Start(new ProcessStartInfo(installer, "/SILENT /SUPPRESSMSGBOXES /NORESTART /CLOSEAPPLICATIONS /UPDATE=1")
            {
                UseShellExecute = true,
            });
        }
        _handingOff = true;
        Application.Current.Shutdown();
    }

    private void ShowError(string message)
    {
        ErrorText.Text = message;
        UpdatePanel.Visibility = Visibility.Collapsed;
        ErrorPanel.Visibility = Visibility.Visible;
    }

    private static string CleanNotes(string md)
    {
        var lines = md.Replace("\r", "").Split('\n')
            .Select(l => l.TrimStart('#', ' ').Replace("**", "").Replace("`", ""))
            .Select(l => l.StartsWith("- ") || l.StartsWith("* ") ? "•  " + l[2..] : l);
        var text = string.Join("\n", lines).Trim();
        return text.Length == 0 ? "Hata düzeltmeleri ve iyileştirmeler." : text;
    }

    private void Retry_Click(object sender, RoutedEventArgs e)
    {
        if (_info != null) StartUpdate(_info);
    }

    private void Exit_Click(object sender, RoutedEventArgs e) => Application.Current.Shutdown();

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (_handingOff || !_mandatory) return;
        // Güncelleme zorunlu: pencereyi kapatmak uygulamadan çıkmak demektir.
        _cts?.Cancel();
        Application.Current.Shutdown();
    }
}
