using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using WaftLeaf.App.Guide;
using WaftLeaf.Core;

namespace WaftLeaf.App.Tests;

public class GuideTests
{
    static (Shell Shell, GuideWindow Guide) First(TestDesk t)
    {
        var shell = new Shell(t.Desk);
        shell.Start(background: false);
        TestDesk.Settle(50);
        return (shell, shell.OpenGuide!);
    }

    static T Find<T>(GuideWindow guide, string name) where T : Control => guide.FindControl<T>(name)!;
    static string Heading(GuideWindow guide) => Find<TextBlock>(guide, "Heading").Text!;

    static void Click(GuideWindow guide, string name)
    {
        TestDesk.Settle(20);
        var b = Find<Button>(guide, name);
        Assert.True(b.IsEffectivelyVisible && b.IsEffectivelyEnabled, name);
        var at = b.TranslatePoint(new(b.Bounds.Width / 2, b.Bounds.Height / 2), guide)!.Value;
        guide.MouseMove(at);
        guide.MouseDown(at, MouseButton.Left);
        guide.MouseUp(at, MouseButton.Left);
        TestDesk.Settle(20);
    }

    static Task PraisedAsync() => TestDesk.WaitAsync(1100);

    static void Press(Window w, PhysicalKey key, RawInputModifiers mods = RawInputModifiers.None)
    {
        w.KeyPressQwerty(key, mods);
        TestDesk.Settle(20);
    }

    [AvaloniaFact]
    public async Task 本物の付箋で順に試すと_最後まで進む()
    {
        using var t = new TestDesk();
        var (shell, guide) = First(t);
        using var _ = shell;
        Assert.Equal("出す", Heading(guide));
        guide.Save("guide-1-new");
        Assert.Contains("ようこそ", t.Desk.Book.Find(t.Only.NoteId)!.Text);

        t.Platform.Press(HotkeyAction.NewNote);
        TestDesk.Settle(20);
        var note = t.Desk.OpenNotes.Single(w => w.NoteId == t.Desk.Writing);
        TestDesk.Settle(300);
        guide.Save("guide-did");
        await PraisedAsync();
        Assert.Equal("隠す", Heading(guide));
        guide.Save("guide-2-hide");

        Press(note, PhysicalKey.W, RawInputModifiers.Control);
        await PraisedAsync();
        Assert.Equal("戻す", Heading(guide));
        guide.Save("guide-3-return");

        t.Platform.Press(HotkeyAction.Shelf);
        TestDesk.Settle(20);
        Press(t.Desk.OpenBookmarks.Single(), PhysicalKey.Enter);
        await PraisedAsync();
        Assert.Equal("剥がす", Heading(guide));
        guide.Save("guide-4-peel");

        var back = t.Desk.OpenNotes.Single(w => w.NoteId == t.Desk.Writing);
        Press(back, PhysicalKey.D, RawInputModifiers.Control);
        Press(back, PhysicalKey.Enter);
        await PraisedAsync();
        Assert.Equal(LessonStep.Done, guide.Step);
        guide.Save("guide-5-done");
        t.Platform.Press(HotkeyAction.LastNote);
        TestDesk.Settle(20);
        guide.Save("guide-5-done-keys");
        Press(guide, PhysicalKey.Enter);
        Assert.Null(shell.OpenGuide);
        Assert.Contains("ようこそ", t.Desk.Book.Find(t.Only.NoteId)!.Text);
    }

    [AvaloniaFact]
    public async Task 代わりにやるだけでも_最後まで進む()
    {
        using var t = new TestDesk();
        t.Desk.Settings.Brightness = PaperBrightness.Dark;
        var (shell, guide) = First(t);
        using var _ = shell;
        foreach (var step in new[] { LessonStep.Hide, LessonStep.Return, LessonStep.Peel, LessonStep.Done })
        {
            Click(guide, "Act");
            Assert.False(Find<Button>(guide, "Act").IsEnabled);
            await PraisedAsync();
            Assert.Equal(step, guide.Step);
            guide.Save($"guide-dark-{step}");
        }
        Assert.Equal("はじめての付箋", Assert.Single(t.Desk.Book.Trash).Text);
        Assert.Single(t.Desk.OpenNotes);
    }

    [AvaloniaFact]
    public void 途中で終えると_控えの付箋を残して閉じ_次の起動では出ない()
    {
        using var t = new TestDesk();
        var (shell, guide) = First(t);
        Press(guide, PhysicalKey.Escape);
        Assert.NotNull(shell.OpenGuide);
        Click(guide, "Quit");
        Assert.Null(shell.OpenGuide);
        Assert.Equal(t.Only.NoteId, t.Desk.Writing);
        t.Desk.SaveNow();
        t.Desk = new(t.Directory, t.Platform, TimeProvider.System);
        using var again = new Shell(t.Desk);
        again.Start(background: false);
        Assert.Null(again.OpenGuide);
    }

    [AvaloniaFact]
    public async Task 次へで場面を飛ばしても_先に何をすればよいかが分かり_行き止まりにならない()
    {
        using var t = new TestDesk();
        var (shell, guide) = First(t);
        using var _ = shell;
        Click(guide, "Skip");
        Assert.Equal("隠す", Heading(guide));
        Click(guide, "Skip");
        Assert.Equal("戻す", Heading(guide));
        Assert.Equal("付箋を1枚隠してから", Find<TextBlock>(guide, "First").Text);
        guide.Save("guide-hide-first");
        t.Desk.Hide(t.Only.NoteId);
        TestDesk.Settle(20);
        Assert.False(Find<TextBlock>(guide, "First").IsVisible);
        Click(guide, "Skip");
        Assert.Equal("付箋を出してから", Find<TextBlock>(guide, "First").Text);
        Click(guide, "Act");
        await PraisedAsync();
        Assert.Equal(LessonStep.Done, guide.Step);
        Assert.False(Find<Button>(guide, "Skip").IsVisible || Find<Button>(guide, "Quit").IsVisible);
    }

    [AvaloniaTheory]
    [InlineData("Skip")]
    [InlineData("Again")]
    [InlineData("Quit")]
    [InlineData("")]
    public void 書いている途中で案内を押しても_続きは付箋に入る(string button)
    {
        using var t = new TestDesk();
        var (shell, guide) = First(t);
        using var _ = shell;
        t.Platform.TakeFocus(t.Only);
        TestDesk.Settle(20);
        Find<Button>(guide, "Again").IsVisible = true;
        if (button.Length > 0) Click(guide, button);
        else
        {
            var before = guide.Position;
            guide.MouseDown(new(100, 200), MouseButton.Left);
            guide.MouseMove(new(130, 190));
            guide.MouseUp(new(130, 190), MouseButton.Left);
            Assert.NotEqual(before, guide.Position);
        }
        t.Only.KeyTextInput("続き ");
        Assert.EndsWith("続き ", t.Desk.Book.Find(t.Only.NoteId)!.Text);
        Assert.Equal(button == "Skip" ? LessonStep.Hide : LessonStep.New, guide.Step);
    }

    [AvaloniaFact]
    public async Task 代わりに剥がすのは_案内が出した付箋だけ()
    {
        using var t = new TestDesk();
        var (shell, guide) = First(t);
        using var _ = shell;
        var memo = t.Desk.NewNote();
        memo.Write("大事なメモ");
        await PraisedAsync();
        Click(guide, "Skip");
        Click(guide, "Skip");
        Click(guide, "Act");
        Assert.Equal("はじめての付箋", Assert.Single(t.Desk.Book.Trash).Text);
        Assert.Equal(2, t.Desk.OpenNotes.Count);
        Assert.Equal(memo.NoteId, t.Desk.Writing);
        Assert.Equal(0, t.Platform.ReturnedFocus);

        // 書いている途中でキーで答えても、書いていた付箋へ戻る
        await PraisedAsync();
        t.Platform.Press(HotkeyAction.LastNote);
        TestDesk.Settle(20);
        Press(guide, PhysicalKey.Enter);
        Assert.Null(shell.OpenGuide);
        Assert.Equal(memo.NoteId, t.Desk.Writing);
        Assert.Equal(0, t.Platform.ReturnedFocus);
    }

    [AvaloniaFact]
    public async Task 案内が出した付箋でも_書き足してあれば代わりに剥がさない()
    {
        using var t = new TestDesk();
        var (shell, guide) = First(t);
        using var _ = shell;
        Click(guide, "Act");
        await PraisedAsync();
        var note = t.Desk.OpenNotes.Single(w => w.NoteId == t.Desk.Writing);
        note.KeyTextInput("に書いたメモ");
        Click(guide, "Skip");
        Click(guide, "Skip");
        Click(guide, "Act");
        Assert.Equal("はじめての付箋", Assert.Single(t.Desk.Book.Trash).Text);
        Assert.Equal("はじめての付箋に書いたメモ", t.Desk.Book.Find(note.NoteId)!.Text);
    }

    [AvaloniaFact]
    public void 開いたまま次へで進んでも_終わりの場面は_Enterで閉じる()
    {
        using var t = new TestDesk();
        var (shell, guide) = First(t);
        using var _ = shell;
        for (var i = 0; i < 4; i++) Click(guide, "Skip");
        Assert.True(guide.IsActive);
        Press(guide, PhysicalKey.Enter);
        Assert.Null(shell.OpenGuide);
    }

    [AvaloniaFact]
    public async Task 付箋を使っていない間は_付箋の中のキーを勧めない()
    {
        using var t = new TestDesk();
        var (shell, guide) = First(t);
        using var _ = shell;
        Click(guide, "Act");
        await PraisedAsync();
        Assert.False(Find<TextBlock>(guide, "First").IsVisible);
        t.Platform.TakeFocus(guide);
        TestDesk.Settle(20);
        Assert.True(Find<TextBlock>(guide, "First").IsVisible);
        guide.Save("guide-click-first");
    }

    [AvaloniaFact]
    public void ほかのアプリに取られたキーは勧めず_設定で変えると表示も変わる()
    {
        using var t = new TestDesk();
        t.Platform.Taken.Add(Hotkey.Parse("Alt+Shift+S")!.Value);
        var (shell, guide) = First(t);
        using var _ = shell;
        Assert.True(Find<Border>(guide, "Taken").IsVisible);
        Assert.False(Find<WrapPanel>(guide, "Keys").IsVisible);
        guide.Save("guide-taken");
        t.Platform.TakeFocus(t.Only);
        TestDesk.Settle(20);
        // 先に、使えないキーのお知らせに答える
        t.Platform.Press(HotkeyAction.LastNote);
        TestDesk.Settle(20);
        Press(shell.OpenNotice!, PhysicalKey.Escape);
        Assert.Null(shell.OpenNotice);
        t.Platform.Press(HotkeyAction.LastNote);
        TestDesk.Settle(20);
        Assert.True(guide.IsActive && Find<Button>(guide, "Act").IsFocused);
        guide.Save("guide-taken-keys");
        shell.SetHotkeys([new(HotkeyAction.NewNote, Hotkey.Parse("Ctrl+Shift+F9")!.Value)]);
        TestDesk.Settle(20);
        Assert.False(Find<Border>(guide, "Taken").IsVisible);
        Assert.Contains(Find<WrapPanel>(guide, "Keys").Children.OfType<Border>(), b => ((TextBlock)b.Child!).Text == "F9");
        guide.Save("guide-longer-key");
    }

    [AvaloniaFact]
    public async Task 見本は決まった回数で止まり_もう一度見られる()
    {
        using var t = new TestDesk();
        t.Platform.ReduceMotion = false;
        var (shell, guide) = First(t);
        using var _ = shell;
        var demo = Find<DemoView>(guide, "Demo");
        Assert.False(demo.IsOver || Find<Button>(guide, "Again").IsVisible);
        TestDesk.Settle(650);
        guide.Save("guide-moving");
        await Task.Delay(5000);
        TestDesk.Settle(50);
        Assert.True(demo.IsOver);
        guide.Save("guide-again");
        Click(guide, "Again");
        Assert.False(demo.IsOver);
    }
}
