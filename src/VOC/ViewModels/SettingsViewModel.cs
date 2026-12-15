using CommunityToolkit.Mvvm.ComponentModel;
using VOC.Core.Models;
using VOC.Core.Services;

namespace VOC.ViewModels;

public sealed record Option(object Value, string Label);

public sealed partial class ShortcutRow(PlayerAction action, string label, string gesture) : ObservableObject
{
    public PlayerAction Action { get; } = action;
    public string Label { get; } = label;
    [ObservableProperty] private string _gesture = gesture;
    [ObservableProperty] private bool _isCapturing;
}

/// <summary>Ayarlar sayfası: ayarların bir kopyası üzerinde çalışır, Kaydet ile uygulanır.</summary>
public sealed partial class SettingsViewModel : ObservableObject
{
    private readonly SettingsService _settings;

    public SettingsViewModel(SettingsService settings)
    {
        _settings = settings;
        Reload();
    }

    [ObservableProperty] private AppSettings _draft = null!;
    public ShortcutMap Shortcuts { get; private set; } = null!;
    public List<ShortcutRow> ShortcutRows { get; private set; } = [];

    public void Reload()
    {
        Draft = _settings.Clone();
        Shortcuts = new ShortcutMap(Draft.Shortcuts);
        ShortcutRows = Enum.GetValues<PlayerAction>()
            .Select(a => new ShortcutRow(a, ShortcutMap.Labels[a], Shortcuts.Gesture(a))).ToList();
        OnPropertyChanged(nameof(ShortcutRows));
    }

    public void Save()
    {
        Draft.Shortcuts = Shortcuts.ToSettings();
        _settings.Apply(Draft);
        Reload();
    }

    public void ResetToDefaults()
    {
        Draft = new AppSettings();
        Shortcuts = new ShortcutMap();
        ShortcutRows = Enum.GetValues<PlayerAction>()
            .Select(a => new ShortcutRow(a, ShortcutMap.Labels[a], Shortcuts.Gesture(a))).ToList();
        OnPropertyChanged(nameof(ShortcutRows));
    }

    public static List<Option> Themes { get; } = [new(AppTheme.System, "Sistemi izle"), new(AppTheme.Dark, "Koyu"), new(AppTheme.Light, "Açık")];
    public static List<Option> HideSeconds { get; } = new[] { 2, 3, 4, 5, 8, 10 }.Select(i => new Option(i, $"{i} saniye")).ToList();
    public static List<Option> HwDecoding { get; } = [new(HardwareDecoding.Auto, "Otomatik"), new(HardwareDecoding.D3D11, "Direct3D 11"), new(HardwareDecoding.Dxva2, "DXVA2"), new(HardwareDecoding.Off, "Kapalı")];
    public static List<Option> Aspects { get; } = [new(AspectRatio.Default, "Varsayılan"), new(AspectRatio.R16x9, "16:9"), new(AspectRatio.R4x3, "4:3"), new(AspectRatio.R21x9, "21:9"), new(AspectRatio.Fill, "Pencereyi doldur")];
    public static List<Option> Deinterlaces { get; } = [new(DeinterlaceMode.Off, "Kapalı"), new(DeinterlaceMode.Auto, "Otomatik"), new(DeinterlaceMode.On, "Açık")];
    public static List<Option> DeinterlaceMethods { get; } = new[] { "yadif", "yadif2x", "blend", "bob", "linear", "x", "mean", "discard" }.Select(m => new Option(m, m)).ToList();
    public static List<Option> MaxVolumes { get; } = [new(100, "%100"), new(125, "%125"), new(200, "%200")];
    public static List<Option> Languages { get; } = [new("tur", "Türkçe"), new("eng", "İngilizce"), new("ger", "Almanca"), new("fre", "Fransızca"), new("ara", "Arapça"), new("", "Belirtilmedi")];
    public static List<Option> Encodings { get; } = new[] { "Windows-1254", "UTF-8", "ISO-8859-9", "Windows-1252", "ISO-8859-1", "Windows-1256", "Windows-1251" }.Select(e => new Option(e, e)).ToList();
    public static List<Option> FontSizes { get; } = new[] { new Option(0, "Otomatik") }.Concat(new[] { 14, 18, 22, 26, 30, 36, 44 }.Select(i => new Option(i, $"{i} px"))).ToList();
    public static List<Option> Colors { get; } = [new("#FFFFFF", "Beyaz"), new("#FFFF00", "Sarı"), new("#00FFFF", "Camgöbeği"), new("#00FF00", "Yeşil"), new("#FFC0CB", "Pembe")];
    public static List<Option> EndModes { get; } = [new(EndOfPlaylist.Stop, "Dur"), new(EndOfPlaylist.Repeat, "Baştan tekrarla")];
    public static List<Option> SeekSteps { get; } = new[] { 5, 10, 15, 30, 60 }.Select(i => new Option(i, $"{i} saniye")).ToList();
    public static List<Option> Rates { get; } = new[] { 0.5, 0.75, 1.0, 1.25, 1.5, 2.0 }.Select(r => new Option(r, $"{r:0.##}×")).ToList();
    public static List<Option> LiveFormats { get; } = [new(LiveFormat.Ts, "MPEG-TS (.ts)"), new(LiveFormat.Hls, "HLS (.m3u8)")];
    public static List<Option> RefreshHours { get; } = [new(6, "6 saat"), new(12, "12 saat"), new(24, "24 saat"), new(48, "2 gün"), new(168, "1 hafta")];
    public static List<Option> CachingValues { get; } = new[] { 300, 500, 750, 1000, 1500, 3000, 5000, 10000 }.Select(i => new Option(i, $"{i} ms")).ToList();
    public static List<Option> Timeouts { get; } = new[] { 10, 20, 30, 60 }.Select(i => new Option(i, $"{i} saniye")).ToList();
}
