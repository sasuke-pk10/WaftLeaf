using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.VisualTree;
using WaftLeaf.App.Notes;
using WaftLeaf.Core;

namespace WaftLeaf.App.Tests;

public class WritingTests
{
    static void Press(TestDesk t, PhysicalKey key, RawInputModifiers mods = RawInputModifiers.None)
    {
        t.Only.KeyPressQwerty(key, mods);
        TestDesk.Settle();
    }

    static string Text(TestDesk t) => t.Desk.Book.Notes[0].Text.ReplaceLineEndings("\n");

    [AvaloniaFact]
    public void 箇条書きを_打つだけで続けて_入れ子にして_終えられる()
    {
        using var t = new TestDesk();
        t.Desk.NewNote();
        t.Only.KeyTextInput("1. 買い物");
        Press(t, PhysicalKey.Enter);
        Press(t, PhysicalKey.Tab);
        t.Only.KeyTextInput("牛乳");
        Press(t, PhysicalKey.Enter);
        Press(t, PhysicalKey.Tab, RawInputModifiers.Shift);
        t.Only.KeyTextInput("掃除");
        Press(t, PhysicalKey.Enter);
        Press(t, PhysicalKey.Enter);
        t.Only.KeyTextInput("おわり");
        Assert.Equal("1. 買い物\n   1. 牛乳\n2. 掃除\nおわり", Text(t));
    }

    [AvaloniaFact]
    public void 手助けで付いた印は_CtrlZの1回で消え_ふつうの文字として消せる()
    {
        using var t = new TestDesk();
        t.Desk.NewNote();
        t.Only.KeyTextInput("- 牛乳");
        Press(t, PhysicalKey.Enter);
        Assert.Equal("- 牛乳\n- ", Text(t));
        Press(t, PhysicalKey.Backspace);
        Press(t, PhysicalKey.Backspace);
        Assert.Equal("- 牛乳\n", Text(t));

        t.Only.Write("- 牛乳");
        Press(t, PhysicalKey.Enter);
        Press(t, PhysicalKey.Z, RawInputModifiers.Control);
        Assert.Equal("- 牛乳", Text(t));
    }

    [AvaloniaFact]
    public void 日本語を変換している間は_案内文が重ならない()
    {
        using var t = new TestDesk();
        t.Desk.NewNote();
        TestDesk.Settle();
        var words = t.Only.GetVisualDescendants().OfType<NotePresenter>().Single();
        var guide = t.Only.GetVisualDescendants().OfType<TextBlock>().Single(b => b.Name == "PART_Placeholder");
        Assert.True(guide.IsVisible);
        words.PreeditText = "かいもの";
        t.Only.Save("変換中");
        Assert.False(guide.IsVisible);
        words.PreeditText = null;
        Assert.True(guide.IsVisible);
    }

    [AvaloniaFact]
    public async Task 選ばずにコピーすると_書いたままの全文が写る()
    {
        using var t = new TestDesk();
        t.Desk.NewNote();
        const string text = "# 買い物\n- [ ] 牛乳\n- **卵**";
        t.Only.Write(text);
        Press(t, PhysicalKey.C, RawInputModifiers.Control);
        Assert.Equal(text, await t.Only.Clipboard!.TryGetTextAsync());
    }

    [AvaloniaFact]
    public void 印の付いた付箋を_明るい紙と暗い紙で描ける()
    {
        using var t = new TestDesk();
        t.Desk.NewNote();
        t.Only.Height += 90;
        t.Only.Write("# 引っ越しの準備\n1. 荷造り\n   - [x] 本を箱に詰める\n   - [ ] 食器を包む、割れ物は新聞紙で二重に\n2. 役所へ **転出届**\n3. `ruby 3.4` の環境を移す\n> 鍵は管理人さんへ\nふつうの文");
        t.Only.Save("書式-明るい");
        t.Only.KeyPressQwerty(PhysicalKey.A, RawInputModifiers.Control);
        t.Only.Save("書式-選択");
        t.Desk.Settings.Brightness = PaperBrightness.Dark;
        t.Desk.ApplyBrightness();
        t.Only.Save("書式-暗い");
        Assert.StartsWith("# 引っ越し", t.Desk.Book.Notes[0].Text);
    }
}
