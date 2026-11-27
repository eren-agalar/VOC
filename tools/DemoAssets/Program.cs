// README ekran görüntüleri için telifsiz demo görselleri üretir:
//   art.png (video karesi), logo_<id>.png (kanal logoları), poster_<id>.png (film/dizi afişleri)
//   ve docs/images/banner.png (README başlığı).
// Kullanım: dotnet run --project tools/DemoAssets -- <repo kökü>
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

var root = Path.GetFullPath(args.Length > 0 ? args[0] : ".");
var outDir = Path.Combine(root, "tools", "demo-assets");
Directory.CreateDirectory(outDir);
Directory.CreateDirectory(Path.Combine(root, "docs", "images"));
var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "tools", "demo-content.json"))).RootElement;
var font = new Typeface(new FontFamily("Segoe UI Variable Display, Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
var fontSemi = new Typeface(new FontFamily("Segoe UI Variable Display, Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);

Save(Path.Combine(outDir, "art.png"), 1920, 1080, DrawArt);

int sid = 100, hueIdx = 0;
foreach (var cat in doc.GetProperty("live").EnumerateObject())
    foreach (var name in cat.Value.EnumerateArray())
    {
        sid++;
        var n = name.GetString()!;
        var h = (hueIdx++ * 47) % 360;
        Save(Path.Combine(outDir, $"logo_{sid}.png"), 240, 150, dc => DrawLogo(dc, n, h));
    }

int i = 0;
foreach (var m in doc.GetProperty("movies").EnumerateArray())
{
    var title = m[0].GetString()!; var genre = m[1].GetString()!;
    Save(Path.Combine(outDir, $"poster_{5000 + i}.png"), 400, 600, dc => DrawPoster(dc, title, genre, (i * 61 + 250) % 360));
    i++;
}
i = 0;
foreach (var s in doc.GetProperty("series").EnumerateArray())
{
    var title = s[0].GetString()!; var genre = s[1].GetString()!;
    Save(Path.Combine(outDir, $"poster_{7000 + i}.png"), 400, 600, dc => DrawPoster(dc, title, genre, (i * 73 + 200) % 360));
    i++;
}

Save(Path.Combine(root, "docs", "images", "banner.png"), 1600, 520, DrawBanner);
Console.WriteLine("ok " + outDir);

// ---------------- çizimler ----------------

Color Hsl(double h, double s, double l)
{
    h /= 360;
    double q = l < 0.5 ? l * (1 + s) : l + s - l * s, p = 2 * l - q;
    double Hue(double t) { if (t < 0) t += 1; if (t > 1) t -= 1; return t < 1.0 / 6 ? p + (q - p) * 6 * t : t < 0.5 ? q : t < 2.0 / 3 ? p + (q - p) * (2.0 / 3 - t) * 6 : p; }
    return Color.FromRgb((byte)(Hue(h + 1.0 / 3) * 255), (byte)(Hue(h) * 255), (byte)(Hue(h - 1.0 / 3) * 255));
}

FormattedText Text(string s, double size, Brush b, Typeface? tf = null)
    => new(s, CultureInfo.GetCultureInfo("tr-TR"), FlowDirection.LeftToRight, tf ?? font, size, b, 1.0);

Geometry Mountains(double w, double baseY, double amp, int seed, double freq)
{
    var rnd = new Random(seed);
    var g = new StreamGeometry();
    using var c = g.Open();
    c.BeginFigure(new Point(0, 2000), true, true);
    double ph1 = rnd.NextDouble() * 6, ph2 = rnd.NextDouble() * 6;
    for (double x = 0; x <= w; x += 8)
    {
        var y = baseY - amp * (0.55 * Math.Sin(x * freq + ph1) + 0.3 * Math.Sin(x * freq * 2.7 + ph2) + 0.15 * Math.Sin(x * freq * 7.1));
        c.LineTo(new Point(x, y), true, true);
    }
    c.LineTo(new Point(w, 2000), true, true);
    return g;
}

void DrawArt(DrawingContext dc)
{
    double w = 1920, h = 1080;
    var sky = new LinearGradientBrush(new GradientStopCollection
    {
        new(Color.FromRgb(0x0B, 0x06, 0x24), 0), new(Color.FromRgb(0x3B, 0x16, 0x6E), 0.45),
        new(Color.FromRgb(0xC0, 0x3A, 0x8C), 0.78), new(Color.FromRgb(0xFF, 0x9A, 0x76), 1),
    }, 90);
    dc.DrawRectangle(sky, null, new Rect(0, 0, w, h));
    var rnd = new Random(7);
    for (int k = 0; k < 260; k++)
    {
        var y = rnd.NextDouble() * h * 0.55;
        dc.DrawEllipse(new SolidColorBrush(Color.FromArgb((byte)rnd.Next(60, 230), 255, 255, 255)), null,
            new Point(rnd.NextDouble() * w, y), rnd.NextDouble() * 1.6 + 0.4, rnd.NextDouble() * 1.6 + 0.4);
    }
    var sunGlow = new RadialGradientBrush(Color.FromArgb(160, 255, 200, 160), Color.FromArgb(0, 255, 120, 160));
    dc.DrawEllipse(sunGlow, null, new Point(1240, 640), 420, 420);
    dc.DrawEllipse(new LinearGradientBrush(Color.FromRgb(255, 236, 190), Color.FromRgb(255, 140, 150), 90), null, new Point(1240, 640), 150, 150);
    (double baseY, double amp, int seed, Color col, double f)[] layers =
    [
        (700, 120, 1, Color.FromRgb(0x5A, 0x22, 0x8C), 0.004),
        (790, 110, 2, Color.FromRgb(0x3E, 0x17, 0x6A), 0.006),
        (880, 90, 3, Color.FromRgb(0x26, 0x0E, 0x48), 0.008),
        (980, 70, 4, Color.FromRgb(0x12, 0x07, 0x26), 0.011),
    ];
    foreach (var l in layers) dc.DrawGeometry(new SolidColorBrush(l.col), null, Mountains(w, l.baseY, l.amp, l.seed, l.f));
}

void DrawLogo(DrawingContext dc, string name, double hue)
{
    var bg = new LinearGradientBrush(Hsl(hue, 0.75, 0.52), Hsl(hue + 40, 0.8, 0.38), 35);
    dc.DrawRoundedRectangle(bg, null, new Rect(0, 0, 240, 150), 26, 26);
    var words = name.Split(' ');
    var label = words.Length > 1 && words[^1].Length <= 3 ? string.Join(" ", words[..^1]) : name;
    var size = 46.0;
    var ft = Text(label, size, Brushes.White);
    while (ft.Width > 200 && size > 18) { size -= 2; ft = Text(label, size, Brushes.White); }
    dc.DrawText(ft, new Point((240 - ft.Width) / 2, (150 - ft.Height) / 2 - (words.Length > 1 && words[^1].Length <= 3 ? 10 : 0)));
    if (words.Length > 1 && words[^1].Length <= 3)
    {
        var sub = Text(words[^1], 22, new SolidColorBrush(Color.FromArgb(220, 255, 255, 255)), fontSemi);
        dc.DrawText(sub, new Point((240 - sub.Width) / 2, 98));
    }
}

void DrawPoster(DrawingContext dc, string title, string genre, double hue)
{
    var bg = new LinearGradientBrush(new GradientStopCollection
    {
        new(Hsl(hue, 0.6, 0.18), 0), new(Hsl(hue + 30, 0.7, 0.35), 0.6), new(Hsl(hue + 60, 0.8, 0.55), 1),
    }, 70);
    dc.DrawRectangle(bg, null, new Rect(0, 0, 400, 600));
    var rnd = new Random(title.GetHashCode());
    for (int k = 0; k < 5; k++)
        dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(28, 255, 255, 255)), null,
            new Point(rnd.Next(0, 400), rnd.Next(60, 420)), rnd.Next(60, 180), rnd.Next(60, 180));
    dc.DrawGeometry(new SolidColorBrush(Color.FromArgb(120, 0, 0, 0)), null, Mountains(400, 470, 40, title.Length, 0.02));
    var shade = new LinearGradientBrush(Color.FromArgb(0, 0, 0, 0), Color.FromArgb(220, 0, 0, 0), 90);
    dc.DrawRectangle(shade, null, new Rect(0, 330, 400, 270));
    var upper = title.ToUpper(CultureInfo.GetCultureInfo("tr-TR"));
    var size = 46.0;
    double LongestWord(double sz) => upper.Split(' ').Max(w => Text(w, sz, Brushes.White).Width);
    while (LongestWord(size) > 350 && size > 20) size -= 2;
    var ft = Text(upper, size, Brushes.White);
    ft.MaxTextWidth = 350;
    while (ft.Height > 130 && size > 20) { size -= 2; ft = Text(upper, size, Brushes.White); ft.MaxTextWidth = 350; }
    dc.DrawText(ft, new Point(26, 560 - ft.Height - 34));
    dc.DrawText(Text(genre.ToUpper(CultureInfo.GetCultureInfo("tr-TR")), 18, new SolidColorBrush(Color.FromArgb(200, 255, 255, 255)), fontSemi), new Point(28, 540));
}

void DrawBanner(DrawingContext dc)
{
    double w = 1600, h = 520;
    var bg = new LinearGradientBrush(new GradientStopCollection
    {
        new(Color.FromRgb(0x0E, 0x08, 0x1F), 0), new(Color.FromRgb(0x1E, 0x0F, 0x3C), 0.55), new(Color.FromRgb(0x3A, 0x10, 0x3A), 1),
    }, 20);
    dc.DrawRoundedRectangle(bg, null, new Rect(0, 0, w, h), 36, 36);
    dc.PushClip(new RectangleGeometry(new Rect(0, 0, w, h), 36, 36));
    dc.DrawEllipse(new RadialGradientBrush(Color.FromArgb(110, 0x7C, 0x3A, 0xED), Color.FromArgb(0, 0x7C, 0x3A, 0xED)), null, new Point(320, 120), 520, 420);
    dc.DrawEllipse(new RadialGradientBrush(Color.FromArgb(100, 0xEC, 0x48, 0x99), Color.FromArgb(0, 0xEC, 0x48, 0x99)), null, new Point(1380, 470), 560, 420);
    var rnd = new Random(3);
    for (int k = 0; k < 90; k++)
        dc.DrawEllipse(new SolidColorBrush(Color.FromArgb((byte)rnd.Next(40, 160), 255, 255, 255)), null, new Point(rnd.NextDouble() * w, rnd.NextDouble() * h), 1.2, 1.2);
    dc.Pop();

    var icon = new BitmapImage(new Uri(Path.Combine(root, "src", "VOC", "Assets", "voc.png")));
    dc.DrawImage(icon, new Rect(170, 130, 260, 260));

    var grad = new LinearGradientBrush(Color.FromRgb(0xA7, 0x8B, 0xFA), Color.FromRgb(0xF4, 0x72, 0xB6), 0);
    var title = Text("VOC", 168, grad);
    dc.DrawText(title, new Point(500, 92));
    dc.DrawText(Text("Modern medya oynatıcı + IPTV istemcisi", 44, Brushes.White, fontSemi), new Point(510, 300));
    dc.DrawText(Text("LibVLC gücü  •  M3U & Xtream  •  Canlı TV, Film, Dizi  •  Koyu / açık tema", 26,
        new SolidColorBrush(Color.FromArgb(190, 255, 255, 255)), fontSemi), new Point(512, 372));
}

void Save(string path, int w, int h, Action<DrawingContext> draw)
{
    var dv = new DrawingVisual();
    using (var dc = dv.RenderOpen()) draw(dc);
    var bmp = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
    bmp.Render(dv);
    var enc = new PngBitmapEncoder();
    enc.Frames.Add(BitmapFrame.Create(bmp));
    using var fs = File.Create(path);
    enc.Save(fs);
}
