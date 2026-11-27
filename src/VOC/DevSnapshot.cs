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
    private static readonly string NL = Environment.NewLine;
    public static bool Enabled => !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("VOC_SNAPSHOT"));
    public static string? Page => Environment.GetEnvironmentVariable("VOC_SNAPSHOT_PAGE");
    public static string? ThemeName => Environment.GetEnvironmentVariable("VOC_SNAPSHOT_THEME");

    public static void Schedule(Window window)
    {
        var path = Path.GetFullPath(Environment.GetEnvironmentVariable("VOC_SNAPSHOT")!);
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

            // Video karesi (LibVLC anlık görüntüsü) ve video üstü katman penceresi ayrı çizilir.
            var player = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions
                .GetRequiredService<Services.PlayerService>(App.Services);
            var layer = new DrawingVisual();
            using (var dc = layer.RenderOpen())
            {
                var video = FindVideoView(el);
                var framePath = path + ".frame.png";
                if (video != null && video.IsVisible && player.Current != null && player.TakeSnapshot(framePath))
                {
                    System.Threading.Thread.Sleep(300);
                    if (File.Exists(framePath))
                    {
                        var img = new BitmapImage();
                        img.BeginInit(); img.CacheOption = BitmapCacheOption.OnLoad; img.UriSource = new Uri(framePath); img.EndInit();
                        var origin = video.TranslatePoint(new Point(0, 0), el);
                        var scale = Math.Min(video.ActualWidth / img.PixelWidth, video.ActualHeight / img.PixelHeight);
                        double w = img.PixelWidth * scale, h = img.PixelHeight * scale;
                        dc.DrawImage(img, new Rect(origin.X + (video.ActualWidth - w) / 2, origin.Y + (video.ActualHeight - h) / 2, w, h));
                    }
                }
                foreach (Window w in Application.Current.Windows)
                {
                    if (w == window || !w.IsVisible || w.Content is not FrameworkElement c) continue;
                    var p = window.PointFromScreen(c.PointToScreen(new Point(0, 0)));
                    dc.DrawRectangle(new VisualBrush(c), null, new Rect(p.X, p.Y, c.ActualWidth, c.ActualHeight));
                }
            }
            bmp.Render(layer);
            File.WriteAllText(path + ".state.txt",
                $"state={player.Player.State} playing={player.Player.IsPlaying} time={player.Player.Time} length={player.Player.Length} " +
                $"video={player.Player.VideoTrackCount} audio={player.Player.AudioTrackCount} title={player.Current?.Title}" + NL +
                string.Join(NL, Application.Current.Windows.Cast<Window>().Select(w => $"win {w.GetType().Name} vis={w.IsVisible} L={w.Left} T={w.Top} W={w.ActualWidth} H={w.ActualHeight}")) +
                (FindVideoView(el) is { } vv ? NL + $"videoview screen={vv.PointToScreen(new Point(0, 0))} size={vv.ActualWidth}x{vv.ActualHeight}" : ""));
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(bmp));
            using (var fs = File.Create(path)) enc.Save(fs);
            Application.Current.Shutdown();
        };
        timer.Start();
    }

    private static LibVLCSharp.WPF.VideoView? FindVideoView(DependencyObject root)
    {
        if (root is LibVLCSharp.WPF.VideoView v) return v;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            if (FindVideoView(VisualTreeHelper.GetChild(root, i)) is { } found) return found;
        return null;
    }

    private static Brush ApplicationBackground() =>
        Application.Current.TryFindResource("ApplicationBackgroundBrush") as Brush ?? Brushes.Black;
}
