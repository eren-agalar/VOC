using VOC.Core.Services;

namespace VOC.Tests;

public class VideoLaunchTests
{
    [Theory]
    [InlineData("Kısa film.MP4")]
    [InlineData("film.mkv")]
    [InlineData("film.webm")]
    [InlineData("film.MOV")]
    [InlineData("film.m2ts")]
    [InlineData("film.avi")]
    [InlineData("film.mxf")]
    public void VideoFilesOpenWithoutNavigation(string name)
    {
        Assert.True(MediaFiles.IsVideoLaunch([name]));
        Assert.True(MediaFiles.IsVideoLaunch(["altyazı.srt", name, "ikinci.mp4"]));
    }

    [Theory]
    [InlineData("ses.mp3")]
    [InlineData("ses.flac")]
    [InlineData("altyazı.vtt")]
    [InlineData("liste.m3u8")]
    [InlineData("https://example.org/film.mp4")]
    [InlineData("film.mp4.bak")]
    public void OtherSourcesKeepNavigation(string source)
        => Assert.False(MediaFiles.IsVideoLaunch([source]));

    [Fact]
    public void UsesFirstMediaAndIgnoresDirectoriesNamedLikeVideos()
    {
        Assert.False(MediaFiles.IsVideoLaunch([]));
        Assert.False(MediaFiles.IsVideoLaunch(["ses.mp3", "film.mp4"]));
        var folder = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.mp4");
        Directory.CreateDirectory(folder);
        try { Assert.False(MediaFiles.IsVideoLaunch([folder])); }
        finally { Directory.Delete(folder); }
    }
}
