using System.Windows.Controls;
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

    /// <summary>VOC_TEST_STEPS: ';' ile ayrılmış adımlar (live N, watch, movie N, series N, nav Sayfa, wait S,
    /// width N, normal, open Dosya, inside Dosya, key Eylem).</summary>
    public static async Task RunStepsAsync(Window window)
    {
        var steps = Environment.GetEnvironmentVariable("VOC_TEST_STEPS");
        if (string.IsNullOrWhiteSpace(steps)) return;
        var sp = App.Services;
        T Get<T>() where T : notnull => Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<T>(sp);
        var mw = (MainWindow)window;
        foreach (var raw in steps.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var parts = raw.Split(' ', 2);
            var arg = parts.Length > 1 ? parts[1] : "";
            int.TryParse(arg, out var n);
            switch (parts[0])
            {
                case "wait": await Task.Delay(TimeSpan.FromSeconds(double.Parse(arg, System.Globalization.CultureInfo.InvariantCulture))); break;
                case "nav": mw.Navigate(Type.GetType($"VOC.Views.{arg}")!); break;
                case "width": mw.Width = n; break;
                case "normal": mw.OpenStartupArgs([]); break;
                case "open": mw.OpenStartupArgs([arg]); break;
                case "inside": mw.Player.PlayPaths([arg]); break;
                case "live": { var vm = Get<ViewModels.LiveTvViewModel>(); vm.SelectedItem = vm.Items[n]; break; }
                case "movie": { var vm = Get<ViewModels.MoviesViewModel>(); vm.SelectedItem = vm.Items[n]; break; }
                case "series": { var vm = Get<ViewModels.SeriesViewModel>(); vm.SelectedItem = vm.Items[n]; break; }
                case "search": { var vm = Get<ViewModels.LiveTvViewModel>(); vm.Search = arg; break; }
                case "watch": typeof(Views.LiveTvPage).GetMethod("Watch", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(Get<Views.LiveTvPage>(), null); break;
                case "key": mw.Player.Execute(Enum.Parse<Core.Services.PlayerAction>(arg)); break;
                case "playmovie":
                {
                    var vm = Get<ViewModels.MoviesViewModel>(); vm.SelectedItem = vm.Items[n];
                    var browser = (Views.VodBrowser)typeof(Views.MoviesPage).GetField("Browser", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(Get<Views.MoviesPage>())!;
                    typeof(Views.VodBrowser).GetMethod("PlayMovie", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(browser, null);
                    break;
                }
            }
            await Task.Delay(150);
        }
    }

    public static void Schedule(Window window)
    {
        _ = RunStepsAsync(window);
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
            var dump = new System.Text.StringBuilder();
            void Walk(DependencyObject d, int depth)
            {
                if (depth > 40) return;
                if (d is FrameworkElement fe && fe.Name == "DetailPanel")
                {
                    dump.AppendLine($"DetailPanel dc={fe.DataContext?.GetType().Name} h={fe.ActualHeight}");
                    foreach (var ch in LogicalTreeHelper.GetChildren(fe).OfType<FrameworkElement>())
                        foreach (var c2 in LogicalTreeHelper.GetChildren(ch).OfType<FrameworkElement>())
                            dump.AppendLine($"  {c2.GetType().Name} fg={(c2 as TextBlock)?.Foreground} op={c2.Opacity} vis={c2.Visibility} dc={c2.DataContext?.GetType().Name} actual={c2.ActualWidth}x{c2.ActualHeight}");
                }
                for (int i = 0; i < VisualTreeHelper.GetChildrenCount(d); i++) Walk(VisualTreeHelper.GetChild(d, i), depth + 1);
            }
            Walk(el, 0);
            var live = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<ViewModels.LiveTvViewModel>(App.Services);
            foreach (var r in live.Items) dump.AppendLine($"epg {r.Name} req={r.EpgRequested} now={r.Now}");
            File.WriteAllText(path + ".dump.txt", dump.ToString());
            var mw = (MainWindow)window;
            var page = mw.PageHost.Content as Views.PlayerPage;
            File.WriteAllText(path + ".state.txt",
                $"page={mw.PageHost.Content?.GetType().Name} header={mw.ShellHeader.IsVisible} videoOnly={mw.IsVideoOnly} fullscreen={mw.IsFullscreen} " +
                $"controls={page?.TopBar.IsVisible == true || page?.BottomBar.IsVisible == true} banner={page?.Banner.IsVisible == true}" + NL +
                $"state={player.Player.State} playing={player.Player.IsPlaying} time={player.Player.Time} length={player.Player.Length} " +
                $"video={player.Player.VideoTrackCount} audio={player.Player.AudioTrackCount} subtitle={player.CurrentSubtitleTrack} title={player.Current?.Title}" + NL +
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
