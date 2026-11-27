using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace VOC;

/// <summary>Geliştirme yardımcısı: VOC_SNAPSHOT=dosya.png ortam değişkeni varsa pencereyi PNG olarak kaydedip kapanır.
/// VOC_SNAPSHOT_PAGE sayfa tipi adı, VOC_SNAPSHOT_THEME Dark/Light.</summary>
internal static class DevSnapshot
{
    public static bool Enabled => !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("VOC_SNAPSHOT"));
    public static string? Page => Environment.GetEnvironmentVariable("VOC_SNAPSHOT_PAGE");
    public static string? ThemeName => Environment.GetEnvironmentVariable("VOC_SNAPSHOT_THEME");

    public static void Schedule(Window window)
    {
        var path = Environment.GetEnvironmentVariable("VOC_SNAPSHOT")!;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(double.TryParse(Environment.GetEnvironmentVariable("VOC_SNAPSHOT_DELAY"), out var d) ? d : 2.5) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            var el = (FrameworkElement)window.Content;
            var bmp = new RenderTargetBitmap((int)el.ActualWidth, (int)el.ActualHeight, 96, 96, PixelFormats.Pbgra32);
            var bg = new DrawingVisual();
            using (var dc = bg.RenderOpen())
                dc.DrawRectangle(ApplicationBackground(), null, new Rect(0, 0, el.ActualWidth, el.ActualHeight));
            bmp.Render(bg);
            bmp.Render(el);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(bmp));
            using (var fs = File.Create(path)) enc.Save(fs);
            Application.Current.Shutdown();
        };
        timer.Start();
    }

    private static Brush ApplicationBackground() =>
        Application.Current.TryFindResource("ApplicationBackgroundBrush") as Brush ?? Brushes.Black;
}
