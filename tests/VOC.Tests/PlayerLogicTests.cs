using VOC.Core.Models;
using VOC.Core.Services;

namespace VOC.Tests;

public class PlayerLogicTests
{
    private static PlayRequest R(string n) => new("file:///" + n, n, MediaKind.Movie, null);

    [Fact]
    public void Queue_NextPrevious_StopsAtEnd()
    {
        var q = new PlayQueue();
        q.AddRange([R("a"), R("b"), R("c")]);
        Assert.Equal("a", q.Current!.Title);
        Assert.Equal("b", q.Next()!.Title);
        Assert.Equal("c", q.Next()!.Title);
        Assert.Null(q.Next());
        Assert.Equal("c", q.Current!.Title);
        Assert.Equal("b", q.Previous()!.Title);
    }

    [Fact]
    public void Queue_Repeat_WrapsAround()
    {
        var q = new PlayQueue { Repeat = true };
        q.AddRange([R("a"), R("b")]);
        q.Next();
        Assert.Equal("a", q.Next()!.Title);
        Assert.Equal("b", q.Previous()!.Title);
    }

    [Fact]
    public void Queue_Shuffle_KeepsAllItemsAndCurrentFirst()
    {
        var q = new PlayQueue();
        q.AddRange(Enumerable.Range(0, 30).Select(i => R(i.ToString())));
        q.JumpTo(5);
        q.Shuffle(new Random(1));
        Assert.Equal("5", q.Current!.Title);
        Assert.Equal(0, q.Index);
        Assert.Equal(30, q.Items.Select(i => i.Title).Distinct().Count());
    }

    [Fact]
    public void Queue_ReplaceWith_ResetsIndex()
    {
        var q = new PlayQueue();
        q.AddRange([R("a"), R("b")]);
        q.Next();
        q.ReplaceWith(R("z"));
        Assert.Equal("z", q.Current!.Title);
        Assert.Single(q.Items);
    }

    [Fact]
    public void Shortcuts_DefaultsMatchSpec()
    {
        var m = new ShortcutMap();
        Assert.Equal(PlayerAction.PlayPause, m.Resolve("Space", Mods.None));
        Assert.Equal(PlayerAction.SeekForward, m.Resolve("Right", Mods.None));
        Assert.Equal(PlayerAction.SeekBackward, m.Resolve("Left", Mods.None));
        Assert.Equal(PlayerAction.SeekForwardLong, m.Resolve("Right", Mods.Shift));
        Assert.Equal(PlayerAction.SeekBackwardLong, m.Resolve("Left", Mods.Shift));
        Assert.Equal(PlayerAction.VolumeUp, m.Resolve("Up", Mods.None));
        Assert.Equal(PlayerAction.VolumeDown, m.Resolve("Down", Mods.None));
        Assert.Equal(PlayerAction.Mute, m.Resolve("M", Mods.None));
        Assert.Equal(PlayerAction.Fullscreen, m.Resolve("F", Mods.None));
        Assert.Equal(PlayerAction.ExitFullscreen, m.Resolve("Escape", Mods.None));
        Assert.Equal(PlayerAction.Next, m.Resolve("N", Mods.None));
        Assert.Equal(PlayerAction.Previous, m.Resolve("P", Mods.None));
        Assert.Equal(PlayerAction.OpenFile, m.Resolve("O", Mods.Ctrl));
        Assert.Equal(PlayerAction.OpenUrl, m.Resolve("N", Mods.Ctrl));
        Assert.Null(m.Resolve("Q", Mods.None));
    }

    [Fact]
    public void Shortcuts_Rebind_RejectsConflict_AndPersistsToSettings()
    {
        var m = new ShortcutMap();
        Assert.False(m.Rebind(PlayerAction.Mute, "Space", Mods.None)); // PlayPause'a ait
        Assert.True(m.Rebind(PlayerAction.Mute, "K", Mods.None));
        Assert.Equal(PlayerAction.Mute, m.Resolve("K", Mods.None));
        Assert.Null(m.Resolve("M", Mods.None));

        var saved = m.ToSettings();
        Assert.Equal("K", saved["Mute"]);
        var restored = new ShortcutMap(saved);
        Assert.Equal(PlayerAction.Mute, restored.Resolve("K", Mods.None));
        Assert.Equal("Ctrl+O", restored.Gesture(PlayerAction.OpenFile));
    }

    [Theory]
    [InlineData("Ctrl+Shift+O", "O", Mods.Ctrl | Mods.Shift)]
    [InlineData("Space", "Space", Mods.None)]
    [InlineData("Alt+Enter", "Enter", Mods.Alt)]
    public void Shortcuts_ParseGesture(string text, string key, Mods mods)
    {
        Assert.True(ShortcutMap.TryParse(text, out var k, out var m));
        Assert.Equal(key, k);
        Assert.Equal(mods, m);
        Assert.Equal(text, ShortcutMap.Format(k, m));
    }

    [Theory]
    [InlineData(0, 5400, false)]       // başta
    [InlineData(20, 5400, false)]      // 30 sn'den az
    [InlineData(600, 5400, true)]
    [InlineData(5360, 5400, false)]    // son 60 sn
    [InlineData(600, 0, false)]        // süre bilinmiyor (canlı)
    public void ResumePolicy_ShouldSave(double pos, double dur, bool expected)
        => Assert.Equal(expected, ResumePolicy.ShouldSave(TimeSpan.FromSeconds(pos), TimeSpan.FromSeconds(dur)));
}
