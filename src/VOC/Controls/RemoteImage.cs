using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace VOC.Controls;

/// <summary>
/// Logo/afiş adresini küçük boyutta çözülmüş bir görüntüye çevirir (ConverterParameter = piksel genişliği).
/// Görüntüler WPF tarafından arka planda indirilir; son kullanılanlar bellekte tutulur.
/// </summary>
public sealed class RemoteImageConverter : IValueConverter
{
    private const int MaxCache = 600;
    private static readonly Dictionary<string, ImageSource> Cache = new();
    private static readonly LinkedList<string> Order = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not string url || string.IsNullOrWhiteSpace(url)) return null;
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || (uri.Scheme != "http" && uri.Scheme != "https" && uri.Scheme != "file"))
            return null;
        var width = int.TryParse(parameter?.ToString(), out var w) ? w : 96;
        var key = width + "|" + url;
        if (Cache.TryGetValue(key, out var hit)) return hit;
        try
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.UriSource = uri;
            bmp.DecodePixelWidth = width;
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
            bmp.EndInit();
            bmp.DownloadFailed += (_, _) => Cache.Remove(key);
            bmp.DecodeFailed += (_, _) => Cache.Remove(key);
            Cache[key] = bmp;
            Order.AddLast(key);
            if (Order.Count > MaxCache)
            {
                Cache.Remove(Order.First!.Value);
                Order.RemoveFirst();
            }
            return bmp;
        }
        catch (Exception)
        {
            return null;
        }
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>Adın baş harfi (logo yokken yer tutucu).</summary>
public sealed class InitialConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is string s && s.Trim().Length > 0 ? char.ToUpper(s.Trim()[0], new CultureInfo("tr-TR")).ToString() : "?";

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

public sealed class NullToVisibilityConverter : IValueConverter
{
    public bool Invert { get; set; }

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var empty = value is null || (value is string s && string.IsNullOrWhiteSpace(s));
        return empty ^ Invert ? System.Windows.Visibility.Collapsed : System.Windows.Visibility.Visible;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}
