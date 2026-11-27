namespace VOC.Core.Services;

public static class AppPaths
{
    /// <summary>Veri klasörü. VOC_DATA_DIR ortam değişkeni (test/taşınabilir kullanım) varsayılanı geçersiz kılar.</summary>
    public static string Root { get; } = Environment.GetEnvironmentVariable("VOC_DATA_DIR") is { Length: > 0 } d
        ? d
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "VOC");
    public static string Cache => Path.Combine(Root, "cache");
    public static string Logs => Path.Combine(Root, "logs");
}
