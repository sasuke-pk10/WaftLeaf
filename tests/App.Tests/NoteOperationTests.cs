using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using WaftLeaf.Core;

namespace WaftLeaf.App.Tests;

public class NoteOperationTests
{
    [AvaloniaFact]
    public void 新しい付箋は_出すたびに色が変わり_一巡する()
    {
        using var t = new TestDesk();
        for (var i = 0; i < 7; i++) t.Desk.NewNote();
        var papers = t.Desk.Book.Notes.Select(n => n.Paper).Reverse().ToList();
        Assert.Equal(6, papers.Take(6).Distinct().Count());
        Assert.Equal(papers[0], papers[6]);
    }

    [AvaloniaFact]
    public void 新しい付箋は_出した直後から打った文字を受け取る()
    {
        using var t = new TestDesk();
        t.Platform.ReduceMotion = false;
        t.Desk.NewNote();
        t.Only.KeyTextInput("牛乳");
        Assert.Equal("牛乳", Assert.Single(t.Desk.Book.Notes).Text);
        TestDesk.Settle(600);
        t.Only.KeyTextInput("とたまご");
        Assert.Equal("牛乳とたまご", t.Desk.Book.Notes[0].Text);
    }

    [AvaloniaFact]
    public void CtrlDのあとEnterで剥がれ_ゴミ箱から元に戻せる()
    {
        using var t = new TestDesk();
        t.Desk.NewNote();
        t.Only.KeyTextInput("消す予定");
        Press(t, PhysicalKey.D, RawInputModifiers.Control);
        Assert.Empty(t.Desk.Book.Trash);

        Press(t, PhysicalKey.Enter);
        Assert.Empty(t.Desk.OpenNotes);
        var peeled = Assert.Single(t.Desk.Book.Trash);

        t.Desk.Restore(peeled.Id);
        Assert.Equal("消す予定", t.Desk.Book.Find(t.Only.NoteId)!.Text);
    }

    [AvaloniaFact]
    public void 確認でEscを押すと_剥がれずに続きを書ける()
    {
        using var t = new TestDesk();
        t.Desk.NewNote();
        t.Only.KeyTextInput("残す");
        Press(t, PhysicalKey.D, RawInputModifiers.Control);
        Press(t, PhysicalKey.Escape);
        TestDesk.Settle();
        t.Only.KeyTextInput("！");
        Assert.Equal("残す！", Assert.Single(t.Desk.Book.Notes).Text);
        Assert.False(t.Only.IsConfirming);
    }

    [AvaloniaFact]
    public void 確認中に打った文字は_付箋に入らない()
    {
        using var t = new TestDesk();
        t.Desk.NewNote();
        Press(t, PhysicalKey.D, RawInputModifiers.Control);
        t.Only.KeyTextInput("x");
        Assert.Equal("", t.Desk.Book.Notes[0].Text);
    }

    [AvaloniaFact]
    public void CtrlWで隠すと_それまで使っていたアプリへ戻り_最後の付箋へで再び出る()
    {
        using var t = new TestDesk();
        t.Desk.NewNote();
        t.Only.KeyTextInput("メモ");
        Press(t, PhysicalKey.W, RawInputModifiers.Control);
        Assert.Empty(t.Desk.OpenNotes);
        Assert.Equal(1, t.Platform.ReturnedFocus);

        t.Desk.FocusLast();
        Assert.Equal("メモ", t.Desk.Book.Find(t.Only.NoteId)!.Text);
    }

    [AvaloniaFact]
    public void 終了して起動し直しても_見えていた付箋だけが元の場所に出る()
    {
        using var t = new TestDesk();
        t.Desk.NewNote();
        t.Only.KeyTextInput("見える");
        var place = t.Desk.Book.Notes[0].Place;
        t.Desk.NewNote();
        t.Desk.Hide(t.Desk.Book.LastUsed()!.Id);

        t.Reopen();
        var note = t.Desk.Book.Find(t.Only.NoteId)!;
        Assert.Equal(("見える", place), (note.Text, note.Place));
        Assert.Equal(2, t.Desk.Book.Notes.Count);
    }

    [AvaloniaFact]
    public void 剥がす動きの途中で落ちても_剥がしたことは残っている()
    {
        using var t = new TestDesk();
        t.Platform.ReduceMotion = false;
        t.Desk.NewNote();
        t.Desk.Peel(t.Only.NoteId);
        Assert.Single(new NoteFile(t.Directory).Load().Book.Trash);
    }

    [AvaloniaFact]
    public void 動きを見せる設定でも_剥がした付箋のウィンドウは最後に残らない()
    {
        using var t = new TestDesk();
        t.Platform.ReduceMotion = false;
        t.Desk.NewNote();
        var window = t.Only;
        TestDesk.Settle(500);
        window.AskPeel();
        TestDesk.Settle(300);
        t.Desk.Peel(window.NoteId);
        TestDesk.Settle(900);
        Assert.False(window.IsVisible);
    }

    [AvaloniaFact]
    public void 全部隠すと全部出すで_すべての付箋が往復する()
    {
        using var t = new TestDesk();
        for (var i = 0; i < 3; i++) t.Desk.NewNote();
        t.Desk.ToggleAll();
        Assert.Empty(t.Desk.OpenNotes);
        t.Desk.ToggleAll();
        Assert.Equal(3, t.Desk.OpenNotes.Count);
    }

    static void Press(TestDesk t, PhysicalKey key, RawInputModifiers mods = RawInputModifiers.None)
    {
        t.Only.KeyPressQwerty(key, mods);
        TestDesk.Settle();
    }
}
