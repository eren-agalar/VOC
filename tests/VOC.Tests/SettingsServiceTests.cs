using VOC.Core.Models;
using VOC.Core.Services;

namespace VOC.Tests;

public class SettingsServiceTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "voc-test-" + Guid.NewGuid());
    public void Dispose() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }

    [Fact]
    public void Load_WhenFileMissing_ReturnsDefaults()
    {
        var s = new SettingsService(_dir).Current;
        Assert.Equal(AppTheme.System, s.Interface.Theme);
        Assert.Equal("Windows-1254", s.Subtitle.Encoding);
        Assert.Equal(24, s.Network.RefreshHours);
        Assert.Equal(1500, s.Network.CachingMs);
        Assert.Equal(LiveFormat.Ts, s.Network.LiveFormat);
        Assert.Equal(3, s.Interface.HideControlsSeconds);
        Assert.Equal(HardwareDecoding.Auto, s.Video.HardwareDecoding);
        Assert.Equal(10, s.Playback.SeekStepSeconds);
    }

    [Fact]
    public void SaveThenLoad_RoundTrips()
    {
        var a = new SettingsService(_dir);
        a.Current.Interface.Theme = AppTheme.Light;
        a.Current.Audio.DefaultVolume = 42;
        a.Current.Advanced.ExtraLibVlcOptions = "--no-osd";
        a.Save();
        var b = new SettingsService(_dir).Current;
        Assert.Equal(AppTheme.Light, b.Interface.Theme);
        Assert.Equal(42, b.Audio.DefaultVolume);
        Assert.Equal("--no-osd", b.Advanced.ExtraLibVlcOptions);
    }

    [Fact]
    public void Load_CorruptJson_FallsBackToDefaults()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(Path.Combine(_dir, "settings.json"), "{ bozuk");
        var s = new SettingsService(_dir).Current;
        Assert.Equal(AppTheme.System, s.Interface.Theme);
    }

    [Fact]
    public void ResetToDefaults_RestoresDefaultsAndRaisesChanged()
    {
        var svc = new SettingsService(_dir);
        svc.Current.Network.CachingMs = 9999;
        var raised = false;
        svc.Changed += () => raised = true;
        svc.ResetToDefaults();
        Assert.Equal(1500, svc.Current.Network.CachingMs);
        Assert.True(raised);
    }

    [Fact]
    public void BuildLibVlcOptions_MapsValues()
    {
        var svc = new SettingsService(_dir);
        svc.Current.Video.HardwareDecoding = HardwareDecoding.D3D11;
        svc.Current.Advanced.ExtraLibVlcOptions = "--no-osd --verbose=0";
        var o = svc.BuildLibVlcOptions();
        Assert.Contains("--network-caching=1500", o);
        Assert.Contains("--subsdec-encoding=Windows-1254", o);
        Assert.Contains("--avcodec-hw=d3d11va", o);
        Assert.Equal(new[] { "--no-osd", "--verbose=0" }, o[^2..]);

        svc.Current.Video.HardwareDecoding = HardwareDecoding.Off;
        Assert.Contains("--avcodec-hw=none", svc.BuildLibVlcOptions());
    }

    [Fact]
    public void CloneAndApply_EditsDoNotLeakUntilApplied()
    {
        var svc = new SettingsService(_dir);
        var draft = svc.Clone();
        draft.Network.CachingMs = 4000;
        Assert.Equal(1500, svc.Current.Network.CachingMs);
        svc.Apply(draft);
        Assert.Equal(4000, svc.Current.Network.CachingMs);
        Assert.Equal(4000, new SettingsService(_dir).Current.Network.CachingMs);
    }

    [Fact]
    public void ExportImport_RoundTrips()
    {
        var svc = new SettingsService(_dir);
        svc.Current.Audio.DefaultVolume = 33;
        var file = Path.Combine(_dir, "disari.json");
        svc.Export(file);
        var other = new SettingsService(Path.Combine(_dir, "b"));
        Assert.True(other.Import(file));
        Assert.Equal(33, other.Current.Audio.DefaultVolume);
        File.WriteAllText(file, "bozuk");
        Assert.False(other.Import(file));
    }
}
