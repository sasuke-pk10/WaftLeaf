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
        Assert.Equal(1, t.Platform.ReturnedFocus);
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

    [AvaloniaFact]
    public void 確認でやめるに移ってEnterを押すと_剥がれない()
    {
        using var t = new TestDesk();
        t.Desk.NewNote();
        Press(t, PhysicalKey.D, RawInputModifiers.Control);
        Press(t, PhysicalKey.Tab);
        Press(t, PhysicalKey.Enter);
        Assert.Empty(t.Desk.Book.Trash);
        Assert.False(t.Only.IsConfirming);
    }

    [AvaloniaFact]
    public void 確認をやめてすぐ開き直しても_紙は消えない()
    {
        using var t = new TestDesk();
        t.Platform.ReduceMotion = false;
        t.Desk.NewNote();
        TestDesk.Settle(700);
        t.Only.AskPeel();
        TestDesk.Settle(300);
        t.Only.CancelPeel();
        TestDesk.Settle(40);
        t.Only.AskPeel();
        TestDesk.Settle(300);
        using var sprite = t.Only.TakeSprite();
        using var drawn = new SkiaSharp.SKBitmap(260, 210);
        using (var canvas = new SkiaSharp.SKCanvas(drawn)) sprite.Draw(canvas, Paper.Motion.At(Paper.MotionKind.Paste, 1, 260, 210));
        Assert.Equal(255, drawn.GetPixel(130, 105).Alpha);
    }

    [AvaloniaFact]
    public void CtrlEで_書いている付箋の紙が次の色になり_保存される()
    {
        using var t = new TestDesk();
        t.Desk.NewNote();
        var before = t.Desk.Book.Notes[0].Paper;
        Press(t, PhysicalKey.E, RawInputModifiers.Control);
        var next = Paper.Papers.After(before).Key;
        Assert.NotEqual(before, next);
        Assert.Equal(next, Assert.Single(new NoteFile(t.Directory).Load().Book.Notes).Paper);
    }

    [AvaloniaFact]
    public void CtrlTabで_次の付箋へ移る()
    {
        using var t = new TestDesk();
        for (var i = 0; i < 3; i++) t.Desk.NewNote();
        TestDesk.Settle();
        var writing = t.Desk.Book.LastUsed()!.Id;
        var (next, back) = (t.Desk.Book.NextVisible(writing)!.Id, t.Desk.Book.NextVisible(writing, true)!.Id);
        Key(PhysicalKey.Tab, RawInputModifiers.Control);
        Assert.Equal(next, t.Desk.Book.LastUsed()!.Id);
        Key(PhysicalKey.Tab, RawInputModifiers.Control | RawInputModifiers.Shift);
        Key(PhysicalKey.Tab, RawInputModifiers.Control | RawInputModifiers.Shift);
        Assert.Equal(back, t.Desk.Book.LastUsed()!.Id);

        // 使い始めた付箋が、最後に使った付箋になる
        void Key(PhysicalKey key, RawInputModifiers mods)
        {
            t.Desk.OpenNotes.Single(w => w.NoteId == t.Desk.Book.LastUsed()!.Id).KeyPressQwerty(key, mods);
            TestDesk.Settle();
        }
    }

    [AvaloniaFact]
    public async Task 外したモニターにあった付箋は_見える所へ出しても元の場所を覚えていて_動かせば新しい場所を覚える()
    {
        using var t = new TestDesk();
        var away = new NotePlace(9000, 300, 260, 210);
        var id = t.Desk.Book.Add(DateTimeOffset.Now, "遠くの画面", "icho", away).Id;
        t.Desk.Start();
        await TestDesk.WaitAsync(700);
        Assert.True(t.Only.Position.X < 9000);
        t.Only.Position += new Avalonia.PixelVector(-40, 0);
        await TestDesk.WaitAsync(700);
        Assert.Equal(away, t.Desk.Book.Find(id)!.Place);

        var bar = new Avalonia.Point(150, 20);
        t.Only.MouseDown(bar, MouseButton.Left);
        t.Only.MouseMove(bar + new Avalonia.Point(-30, 10), RawInputModifiers.LeftMouseButton);
        TestDesk.Settle();
        Assert.Equal((t.Only.Position.X, t.Only.Position.Y), (t.Desk.Book.Find(id)!.Place.X, t.Desk.Book.Find(id)!.Place.Y));
    }

    [AvaloniaFact]
    public void 隠した付箋だけを_まとめて出せる()
    {
        using var t = new TestDesk();
        for (var i = 0; i < 3; i++) t.Desk.NewNote();
        foreach (var n in t.Desk.Book.Notes.Take(2)) t.Desk.Hide(n.Id);
        t.Desk.ShowAll();
        Assert.Equal(3, t.Desk.OpenNotes.Count);
        Assert.All(new NoteFile(t.Directory).Load().Book.Notes, n => Assert.False(n.IsHidden));
    }

    [AvaloniaFact]
    public void 起動したときに_期限の過ぎた付箋はゴミ箱から消える()
    {
        using var t = new TestDesk();
        t.Desk.Book.Peel(t.Desk.Book.Add(DateTimeOffset.Now, "古い", "icho", default).Id, DateTimeOffset.Now.AddHours(-13));
        t.Desk.Start();
        Assert.Empty(t.Desk.Book.Trash);
    }

    static void HideNew(TestDesk t, params string[] texts)
    {
        foreach (var text in texts)
        {
            t.Desk.NewNote();
            var id = t.Desk.Book.LastUsed()!.Id;
            t.Desk.OpenNotes.First(w => w.NoteId == id).Write(text);
            t.Desk.Hide(id);
            TestDesk.Settle();
        }
    }

    static string Leaf(TestDesk t)
    {
        t.Desk.FocusLast();
        TestDesk.Settle();
        return t.Desk.Book.Find(t.Desk.Writing!.Value)!.Text;
    }

    [AvaloniaFact]
    public void 最後の付箋へを続けて押すと_隠した付箋が新しい順に1枚ずつ出て_通り過ぎた付箋はしおりへ戻る()
    {
        using var t = new TestDesk();
        HideNew(t, "古い", "中", "新しい");
        var returned = t.Platform.ReturnedFocus;
        Assert.Equal(["新しい", "中", "古い", "新しい"], new[] { Leaf(t), Leaf(t), Leaf(t), Leaf(t) });
        Assert.Single(t.Desk.OpenNotes);
        Assert.Equal(2, t.Desk.Book.Notes.Count(n => n.IsHidden));
        Assert.Equal(returned, t.Platform.ReturnedFocus);
    }

    [AvaloniaFact]
    public void めくって止めた付箋だけが_最後に使った付箋になり_通り過ぎた順は変わらない()
    {
        using var t = new TestDesk();
        HideNew(t, "古い", "中", "新しい");
        Leaf(t); Leaf(t); Leaf(t);
        t.Desk.Hide(t.Only.NoteId);
        TestDesk.Settle();
        Assert.Equal(["古い", "新しい", "中"], t.Desk.Book.Notes.Select(n => n.Text));
        Assert.Equal("古い", Leaf(t));
    }

    [AvaloniaTheory]
    [InlineData("書く")]
    [InlineData("色を変える")]
    [InlineData("動かす")]
    public void めくった付箋を使ったら_次へ進んでも出たまま残る(string use)
    {
        using var t = new TestDesk();
        HideNew(t, "古い", "新しい");
        Leaf(t);
        if (use == "書く") t.Only.KeyTextInput("！");
        else if (use == "動かす") t.Desk.SetPlace(t.Only.NoteId, t.Only.Place with { X = 40 });
        else t.Desk.SetPaper(t.Only.NoteId, "kasumi");
        Assert.Equal("古い", Leaf(t));
        Assert.Equal(2, t.Desk.OpenNotes.Count);
    }

    [AvaloniaFact]
    public void 初めから出ていた付箋は_めくってもしまわれない()
    {
        using var t = new TestDesk();
        HideNew(t, "隠した");
        t.Desk.NewNote();
        TestDesk.Settle();
        t.Only.KeyTextInput("出ている");
        Assert.Equal("隠した", Leaf(t));
        Assert.Equal("隠した", Leaf(t));
        Assert.Equal(2, t.Desk.OpenNotes.Count);
    }

    static void Press(TestDesk t, PhysicalKey key, RawInputModifiers mods = RawInputModifiers.None)
    {
        t.Only.KeyPressQwerty(key, mods);
        TestDesk.Settle();
    }
}
