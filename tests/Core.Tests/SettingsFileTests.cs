using WaftLeaf.Core;

namespace WaftLeaf.Core.Tests;

public sealed class SettingsFileTests : IDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("waftleaf").FullName;
    public void Dispose() => Directory.Delete(_dir, true);

    [Fact]
    public void 変更した設定が読み直しても残る()
    {
        var s = new AppSettings { TrashRetention = TrashRetention.SevenDays, CheckUpdates = false, BookmarkSide = ShelfSide.Right, BookmarkHeight = 0.62 };
        s.Hotkeys[HotkeyAction.NewNote] = Hotkey.Parse("Ctrl+Shift+F9")!.Value;
        new SettingsFile(_dir).Save(s);

        var loaded = new SettingsFile(_dir).Load();
        Assert.Equal((TrashRetention.SevenDays, false), (loaded.TrashRetention, loaded.CheckUpdates));
        Assert.Equal((ShelfSide.Right, 0.62), (loaded.BookmarkSide, loaded.BookmarkHeight));
        Assert.Equal("Ctrl+Shift+F9", loaded.Hotkeys[HotkeyAction.NewNote].ToString());
        Assert.Equal("Alt+Shift+W", loaded.Hotkeys[HotkeyAction.Board].ToString());
    }

    [Theory]
    [InlineData("NewNote")]
    [InlineData("Peel")]
    public void 後の版で増えたキーが_使う人の決めたキーと重なるなら_増えたほうが空いているキーへ移る(string mine)
    {
        File.WriteAllText(Path.Combine(_dir, "settings.json"), $$$"""{"hotkeys":{"{{{mine}}}":"Alt+Shift+A"}}""");
        var keys = new SettingsFile(_dir).Load().Hotkeys;
        Assert.Equal("Alt+Shift+A", keys[Enum.Parse<HotkeyAction>(mine)].ToString());
        Assert.Equal("Alt+Shift+X", keys[HotkeyAction.Shelf].ToString());
        Assert.Equal(keys.Count, keys.Values.Distinct().Count());
    }

    [Theory]
    [InlineData("壊れた")]
    [InlineData("""{"trashRetention":"Forever","hotkeys":{"NewNote":"S"}}""")]
    [InlineData("null")]
    public void 読めない値があっても_標準の設定で起動できる(string content)
    {
        File.WriteAllText(Path.Combine(_dir, "settings.json"), content);
        var s = new SettingsFile(_dir).Load();
        Assert.Equal(TimeSpan.FromHours(12), s.TrashRetention.ToTimeSpan());
        Assert.Equal("Alt+Shift+S", s.Hotkeys[HotkeyAction.NewNote].ToString());
    }
}
