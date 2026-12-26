using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using WaftLeaf.App.Paper;
using WaftLeaf.App.Shelf;
using WaftLeaf.Core;

namespace WaftLeaf.App.Tests;

public class BookmarkTests
{
    static BookmarkWindow Hide(TestDesk t, int count)
    {
        for (var i = 0; i < count; i++)
        {
            t.Desk.NewNote();
            var id = t.Desk.Book.Notes[0].Id;
            t.Desk.OpenNotes.Single(n => n.NoteId == id).Write($"付箋 {i + 1}\nここに本文が続きます");
            t.Desk.Hide(id);
        }
        TestDesk.Settle(30);
        return Assert.Single(t.Desk.OpenBookmarks);
    }

    [AvaloniaFact]
    public void 隠すと左端にしおりが残り_クリック1回で戻って_しおりは消える()
    {
        using var t = new TestDesk();
        var shelf = Hide(t, 1);
        shelf.Save("bookmark-one");
        Assert.Equal(0, shelf.Position.X);
        Click(shelf, new(5, 20));
        Assert.Equal("付箋 1\nここに本文が続きます", t.Desk.Book.Find(t.Only.NoteId)!.Text);
        Assert.Empty(t.Desk.OpenBookmarks);
    }

    [AvaloniaFact]
    public async Task 乗せると札に伸びて中身が読め_離れると元の細さに戻る()
    {
        foreach (var dark in new[] { false, true })
        {
            using var t = new TestDesk();
            t.Desk.Settings.Brightness = dark ? PaperBrightness.Dark : PaperBrightness.Light;
            var shelf = Hide(t, 5);
            shelf.Save(dark ? "bookmark-five-dark" : "bookmark-five");
            var narrow = shelf.Width;
            shelf.MouseMove(new(5, 20));
            await TestDesk.WaitAsync(300);
            Assert.True(shelf.IsOpen);
            shelf.Save(dark ? "bookmark-open-dark" : "bookmark-open");
            shelf.MouseMove(new(-50, -50));
            await TestDesk.WaitAsync(700);
            Assert.False(shelf.IsOpen);
            Assert.Equal(narrow, shelf.Width);
        }
    }

    [AvaloniaFact]
    public void 何十枚隠しても長くならず_残りは一覧で探せる()
    {
        using var t = new TestDesk();
        using var shell = new Shell(t.Desk);
        shell.Start(background: true);
        var tall = Hide(t, 6).Height;
        var shelf = Hide(t, 24);
        Assert.Equal(tall, shelf.Height);
        shelf.Save("bookmark-many");
        var more = shelf.GetVisualDescendants().OfType<Button>().Single(b => Equals(b.Content, "+25"));
        Click(shelf, more.TranslatePoint(new(5, 8), shelf)!.Value);
        Assert.NotNull(shell.OpenBoard);
    }

    [AvaloniaFact]
    public void 上下に引くと場所が変わり_付箋は戻らず_次の起動でも同じ高さに出る()
    {
        using var t = new TestDesk();
        var shelf = Hide(t, 2);
        var from = shelf.Position.Y;
        shelf.MouseDown(new(5, 20), MouseButton.Left);
        for (var i = 1; i <= 10; i++) shelf.MouseMove(new(5, 30));
        shelf.MouseUp(new(5, 30), MouseButton.Left);
        TestDesk.Settle(20);
        Assert.Empty(t.Desk.OpenNotes);
        Assert.True(shelf.Position.Y > from);
        var moved = shelf.Position.Y;
        t.Reopen();
        Assert.Equal(moved, Assert.Single(t.Desk.OpenBookmarks).Position.Y);
    }

    [AvaloniaFact]
    public async Task 右端に出しても_内側へ伸びて端から離れず_クリックで戻る()
    {
        using var t = new TestDesk();
        t.Desk.Settings.BookmarkSide = ShelfSide.Right;
        var shelf = Hide(t, 7);
        int Right() => shelf.Position.X + (int)Math.Round(shelf.Width * shelf.DesktopScaling);
        var edge = shelf.Screens.Primary!.WorkingArea.Right;
        shelf.Save("bookmark-right");
        Assert.Equal(edge, Right());
        shelf.MouseMove(new(shelf.Width - 4, 20));
        await TestDesk.WaitAsync(400);
        shelf.Save("bookmark-right-open");
        Assert.True(shelf.IsOpen);
        Assert.Equal(edge, Right());
        Click(shelf, new(shelf.Width - 100, 20));
        Assert.Equal("付箋 7\nここに本文が続きます", t.Desk.Book.Find(t.Only.NoteId)!.Text);
    }

    [AvaloniaFact]
    public void 設定で端を変えると_出ているしおりもすぐ移る()
    {
        using var t = new TestDesk();
        Hide(t, 1);
        t.Desk.Settings.BookmarkSide = ShelfSide.Right;
        t.Desk.RefreshBookmarks();
        Assert.True(Assert.Single(t.Desk.OpenBookmarks).Position.X > 0);
    }

    [AvaloniaFact]
    public async Task 全画面の最中は引っ込み_終わるとまた出る()
    {
        using var t = new TestDesk();
        var shelf = Hide(t, 1);
        shelf.Withdraw(true);
        Assert.False(shelf.IsVisible);
        shelf.Withdraw(false);
        Assert.True(shelf.IsVisible);

        t.Platform.IsQuiet = true;
        await TestDesk.WaitAsync(1300);
        Assert.False(shelf.IsVisible);
    }

    static (Shell Shell, BookmarkWindow Shelf) Pick(TestDesk t, int count)
    {
        var shell = new Shell(t.Desk);
        shell.Start(background: true);
        TestDesk.Settle(20);
        foreach (var n in t.Desk.Book.Notes.ToList()) { t.Desk.Peel(n.Id); t.Desk.DeleteForever(n.Id); }
        var shelf = Hide(t, count);
        t.Platform.Press(HotkeyAction.Shelf);
        TestDesk.Settle(20);
        return (shell, shelf);
    }

    static string Picked(TestDesk t) => t.Desk.OpenBookmarks.Single(w => w.IsPicking).Picked is { } id ? t.Desk.Book.Find(id)!.Text.Split('\n')[0] : "";

    static void Press(Window w, params PhysicalKey[] keys)
    {
        foreach (var key in keys) w.KeyPressQwerty(key, RawInputModifiers.None);
        TestDesk.Settle(20);
    }

    [AvaloniaFact]
    public void キーで開いて矢印で選び_Enterでその1枚だけが戻って書ける()
    {
        using var t = new TestDesk();
        var (shell, shelf) = Pick(t, 3);
        using var _ = shell;
        Assert.True(shelf.IsOpen);
        Assert.Equal("付箋 3", Picked(t));
        Press(shelf, PhysicalKey.ArrowDown);
        Assert.Equal("付箋 2", Picked(t));
        shelf.Save("bookmark-pick");
        Press(shelf, PhysicalKey.Enter);
        Assert.StartsWith("付箋 2", t.Desk.Book.Find(t.Only.NoteId)!.Text);
        Assert.Equal(t.Only.NoteId, t.Desk.Writing);
        Assert.Equal(2, t.Desk.Book.Notes.Count(n => n.IsHidden));
        Assert.False(shelf.IsPicking || shelf.IsOpen);
    }

    [AvaloniaFact]
    public void 並びきらない付箋も_送って選べて_端では反対側へ回る()
    {
        using var t = new TestDesk();
        t.Desk.Settings.Brightness = PaperBrightness.Dark;
        var (shell, shelf) = Pick(t, 8);
        using var _ = shell;
        Press(shelf, PhysicalKey.ArrowUp);
        Assert.Equal("付箋 1", Picked(t));
        shelf.Save("bookmark-pick-many");
        Press(shelf, PhysicalKey.ArrowUp, PhysicalKey.ArrowUp);
        Assert.Equal("付箋 3", Picked(t));
        Press(shelf, PhysicalKey.End, PhysicalKey.ArrowDown);
        Assert.Equal("付箋 8", Picked(t));
        Press(shelf, PhysicalKey.End, PhysicalKey.Enter);
        Assert.StartsWith("付箋 1", t.Desk.Book.Find(t.Only.NoteId)!.Text);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Escかもう一度同じキーでやめると_何も出さずに元のアプリへ戻る(bool again)
    {
        using var t = new TestDesk();
        var (shell, shelf) = Pick(t, 2);
        using var _ = shell;
        var returned = t.Platform.ReturnedFocus;
        if (again) t.Platform.Press(HotkeyAction.Shelf);
        else Press(shelf, PhysicalKey.Escape);
        TestDesk.Settle(20);
        Assert.False(shelf.IsPicking || shelf.IsOpen);
        Assert.Empty(t.Desk.OpenNotes);
        Assert.Equal(returned + 1, t.Platform.ReturnedFocus);

        // 戻る先のアプリがなく、しおりが前に残ったままでも、続く Enter で出してしまわない
        Press(shelf, PhysicalKey.Enter, PhysicalKey.Space);
        Assert.Empty(t.Desk.OpenNotes);
    }

    [AvaloniaFact]
    public void 付箋を書いている途中でやめると_その付箋へ戻る()
    {
        using var t = new TestDesk();
        var (shell, shelf) = Pick(t, 1);
        using var _ = shell;
        Press(shelf, PhysicalKey.Escape);
        t.Desk.NewNote();
        TestDesk.Settle(20);
        var writing = t.Desk.Writing;
        t.Platform.Press(HotkeyAction.Shelf);
        TestDesk.Settle(20);
        Assert.Null(t.Desk.Writing);
        Press(shelf, PhysicalKey.Escape);
        Assert.Equal(writing, t.Desk.Writing);
    }

    [AvaloniaFact]
    public void 選んでいる途中で全部出しても_隠した付箋がないときに押しても_困らない()
    {
        using var t = new TestDesk();
        var (shell, _) = Pick(t, 2);
        using var _ = shell;
        t.Platform.Press(HotkeyAction.ToggleAll);
        TestDesk.Settle(20);
        Assert.Empty(t.Desk.OpenBookmarks);
        t.Platform.Press(HotkeyAction.Shelf);
        TestDesk.Settle(20);
        Assert.False(t.Desk.IsPickingBookmark);
    }

    [AvaloniaFact]
    public void 書いている途中でしおりを引いても_続きは付箋に入る()
    {
        using var t = new TestDesk();
        var shelf = Hide(t, 2);
        t.Desk.NewNote();
        TestDesk.Settle(20);
        t.Only.KeyTextInput("前");
        shelf.MouseDown(new(5, 20), MouseButton.Left);
        for (var i = 1; i <= 10; i++) shelf.MouseMove(new(5, 30));
        shelf.MouseUp(new(5, 30), MouseButton.Left);
        TestDesk.Settle(20);
        t.Only.KeyTextInput("後");
        Assert.Equal("前後", t.Desk.Book.Find(t.Only.NoteId)!.Text);
    }

    [Fact]
    public void 隠す動きは_しおりの上で終わる()
    {
        var travel = new Vector(-900, 120);
        var end = Motion.At(MotionKind.Hide, 1, 260, 210, travel);
        Assert.Equal((-900, 120), (Math.Round(end.X), Math.Round(end.Y)));
        Assert.Equal(0, end.Opacity, 3);
        var start = Motion.At(MotionKind.Call, 0, 260, 210, travel);
        Assert.Equal((-900, 120), (Math.Round(start.X), Math.Round(start.Y)));
    }

    static void Click(Window w, Point at)
    {
        w.MouseMove(at);
        w.MouseDown(at, MouseButton.Left);
        w.MouseUp(at, MouseButton.Left);
        TestDesk.Settle(20);
    }
}
