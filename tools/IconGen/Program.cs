// VOC simge üreticisi: Assets/voc.svg ile aynı geometriyi PNG/ICO olarak basar.
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

var outDir = args.Length > 0 ? args[0] : ".";
int[] sizes = [16, 24, 32, 48, 64, 128, 256];
var pngs = new List<byte[]>();
foreach (var s in sizes)
{
    var png = Render(s);
    pngs.Add(png);
    if (s == 256) File.WriteAllBytes(Path.Combine(outDir, "voc.png"), png);
}
WriteIco(Path.Combine(outDir, "voc.ico"), sizes, pngs);
Console.WriteLine("ok");

static byte[] Render(int size)
{
    var dv = new DrawingVisual();
    using (var dc = dv.RenderOpen())
    {
        dc.PushTransform(new ScaleTransform(size / 256.0, size / 256.0));
        Draw(dc);
        dc.Pop();
    }
    var bmp = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
    bmp.Render(dv);
    var enc = new PngBitmapEncoder();
    enc.Frames.Add(BitmapFrame.Create(bmp));
    using var ms = new MemoryStream();
    enc.Save(ms);
    return ms.ToArray();
}

static void Draw(DrawingContext dc)
{
    // Yuvarlatılmış üçgen gövde
    var tri = Geometry.Parse("M128,34 L222,214 L34,214 Z");
    var round = tri.GetWidenedPathGeometry(new Pen(Brushes.Black, 36) { LineJoin = PenLineJoin.Round });
    Geometry body = new CombinedGeometry(GeometryCombineMode.Union, tri, round);
    // Negatif boşluk: oynat üçgeni
    var play = Geometry.Parse("M110,128 L110,190 L162,159 Z");
    var playRound = play.GetWidenedPathGeometry(new Pen(Brushes.Black, 10) { LineJoin = PenLineJoin.Round });
    var playAll = new CombinedGeometry(GeometryCombineMode.Union, play, playRound);
    body = new CombinedGeometry(GeometryCombineMode.Exclude, body, playAll);

    var grad = new LinearGradientBrush(
        (Color)ColorConverter.ConvertFromString("#7C3AED"),
        (Color)ColorConverter.ConvertFromString("#EC4899"),
        new Point(0.15, 0.1), new Point(0.9, 1));
    dc.DrawGeometry(grad, null, body);

    // İki çapraz şerit (gövdeye kırpılmış)
    var stripes = new GeometryGroup();
    stripes.Children.Add(new RectangleGeometry(new Rect(0, 92, 256, 16)));
    stripes.Children.Add(new RectangleGeometry(new Rect(0, 198, 256, 13)));
    stripes.Transform = new RotateTransform(-12, 128, 150);
    var clipped = new CombinedGeometry(GeometryCombineMode.Intersect, body, stripes);
    dc.DrawGeometry(new SolidColorBrush(Color.FromArgb(235, 255, 255, 255)), null, clipped);
}

static void WriteIco(string path, int[] sizes, List<byte[]> pngs)
{
    using var fs = File.Create(path);
    using var w = new BinaryWriter(fs);
    w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length);
    int offset = 6 + 16 * sizes.Length;
    for (int i = 0; i < sizes.Length; i++)
    {
        w.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
        w.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
        w.Write((byte)0); w.Write((byte)0);
        w.Write((short)1); w.Write((short)32);
        w.Write(pngs[i].Length); w.Write(offset);
        offset += pngs[i].Length;
    }
    foreach (var p in pngs) w.Write(p);
}
