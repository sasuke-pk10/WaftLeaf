using WaftLeaf.Core;

namespace WaftLeaf.Core.Tests;

public class HotkeyTests
{
    [Theory]
    [InlineData("Alt+Shift+S", KeyMods.Alt | KeyMods.Shift, 0x53)]
    [InlineData("shift + alt + s", KeyMods.Alt | KeyMods.Shift, 0x53)]
    [InlineData("Ctrl+Alt+Left", KeyMods.Ctrl | KeyMods.Alt, 0x25)]
    [InlineData("Ctrl+F5", KeyMods.Ctrl, 0x74)]
    public void 文字列から読み取れる(string text, KeyMods mods, int vk) => Assert.Equal(new Hotkey(mods, vk), Hotkey.Parse(text));

    [Theory]
    [InlineData("S")]
    [InlineData("Shift+S")]
    [InlineData("Alt+Shift")]
    [InlineData("Win+S")]
    [InlineData("Alt+F4")]
    [InlineData("")]
    public void 文字入力やWindowsの操作を奪うキーは使えない(string text) => Assert.Null(Hotkey.Parse(text));

    [Fact]
    public void 表示した文字列を読み直すと同じキーになる() =>
        Assert.All(AppSettings.DefaultHotkeys.Values, k => Assert.Equal(k, Hotkey.Parse(k.ToString())));

    [Fact]
    public void 既定のキーはLiltSpaceの既定のキーと重ならない() =>
        Assert.All(AppSettings.DefaultHotkeys.Values, k => Assert.False(k.IsLiltSpaceDefault));

    [Theory]
    [InlineData("Ctrl+Alt+N")]
    [InlineData("Ctrl+Alt+Shift+Right")]
    public void LiltSpaceの既定のキーを見分ける(string text) => Assert.True(Hotkey.Parse(text)!.Value.IsLiltSpaceDefault);
}
