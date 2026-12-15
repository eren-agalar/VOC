using System.Diagnostics;
using System.IO;
using System.Windows.Threading;
using LibVLCSharp.Shared;
using VOC.Core.Services;

namespace VOC.Services;

/// <summary>Yalnız tanılama açıkken çalışır. Adres, dosya adı veya hesap bilgisi kaydetmez.</summary>
internal sealed class PlaybackTiming
{
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(25) };
    private readonly string _source;
    private long _opening = -1, _buffering = -1, _playing = -1;

    public PlaybackTiming(Media media, string source)
    {
        _source = source;
        media.StateChanged += (_, e) =>
        {
            if (e.State == VLCState.Opening) Interlocked.CompareExchange(ref _opening, _clock.ElapsedMilliseconds, -1);
            if (e.State == VLCState.Playing) Interlocked.CompareExchange(ref _playing, _clock.ElapsedMilliseconds, -1);
        };
        // Playing olayı ilk görüntüden önce gelebilir. Sayaç yalnız ilk kareye kadar izlenir.
        _timer.Tick += (_, _) =>
        {
            if (media.Statistics.DisplayedPictures > 0) Finish("video");
            else if (_clock.Elapsed >= TimeSpan.FromSeconds(20)) Finish("no-frame");
        };
        _timer.Start();
    }

    public void Buffering() => Interlocked.CompareExchange(ref _buffering, _clock.ElapsedMilliseconds, -1);

    public void Finish(string result)
    {
        if (!_timer.IsEnabled) return;
        _timer.Stop();
        var frame = result == "video" ? _clock.ElapsedMilliseconds : -1;
        var line = $"{DateTimeOffset.UtcNow:O} source={_source} result={result} openingMs={_opening} " +
                   $"bufferingMs={_buffering} playingMs={_playing} firstFrameMs={frame}";
        try
        {
            Directory.CreateDirectory(AppPaths.Logs);
            File.AppendAllText(Path.Combine(AppPaths.Logs, "playback.log"), line + Environment.NewLine);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}
