using WaftLeaf.Core;

namespace WaftLeaf.Core.Tests;

public class HotkeyActionTests
{
    [Fact]
    public void 初期のキーは_割り当て可能で_互いにもLiltSpaceとも重ならない()
    {
        var keys = AppSettings.DefaultHotkeys;
        Assert.All(Enum.GetValues<HotkeyAction>(), a => Assert.True(keys[a].Fits(a), $"{a}"));
        Assert.Equal(keys.Count, keys.Values.Distinct().Count());
        Assert.DoesNotContain(keys.Values, k => k.IsLiltSpaceDefault);
    }

    [Theory]
    [InlineData("Ctrl+C", HotkeyAction.Hide, false)]
    [InlineData("Ctrl+L", HotkeyAction.Hide, false)]
    [InlineData("Ctrl+Z", HotkeyAction.Peel, false)]
    [InlineData("Ctrl+Shift+Left", HotkeyAction.NextNote, false)]
    [InlineData("Alt+C", HotkeyAction.Hide, true)]
    [InlineData("Ctrl+Alt+C", HotkeyAction.Hide, true)]
    [InlineData("Ctrl+Tab", HotkeyAction.NextNote, true)]
    [InlineData("Ctrl+Tab", HotkeyAction.NewNote, false)]
    [InlineData("Ctrl+C", HotkeyAction.NewNote, false)]
    [InlineData("Ctrl+Shift+N", HotkeyAction.NewNote, true)]
    public void 文字の編集やアプリの切り替えに使うキーは割り当てられない(string key, HotkeyAction action, bool ok) =>
        Assert.Equal(ok, Hotkey.Parse(key)!.Value.Fits(action));

    [Fact]
    public void 付箋の上だけで使うキーも_変えたものが残る()
    {
        var dir = Directory.CreateTempSubdirectory("waftleaf").FullName;
        var s = new AppSettings { Brightness = PaperBrightness.Dark };
        s.Hotkeys[HotkeyAction.Hide] = Hotkey.Parse("Ctrl+H")!.Value;
        new SettingsFile(dir).Save(s);
        var loaded = new SettingsFile(dir).Load();
        Assert.Equal(("Ctrl+H", "Ctrl+Tab", PaperBrightness.Dark), (loaded.Hotkeys[HotkeyAction.Hide].ToString(), loaded.Hotkeys[HotkeyAction.NextNote].ToString(), loaded.Brightness));
        Directory.Delete(dir, true);
    }
}
