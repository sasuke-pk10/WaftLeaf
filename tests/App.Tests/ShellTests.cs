using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using WaftLeaf.App.Board;
using WaftLeaf.App.Notes;
using WaftLeaf.Core;

namespace WaftLeaf.App.Tests;

public class ShellTests
{
    [AvaloniaFact]
    public void 初めての起動では_書き方の付箋が1枚だけ出る()
    {
        using var t = new TestDesk();
        using var shell = new Shell(t.Desk);
        shell.Start(background: false);
        Assert.Contains("Alt+Shift+S", t.Desk.Book.Find(t.Only.NoteId)!.Text);
        Assert.Null(shell.OpenBoard);
        t.Only.Save("welcome");
    }

    [AvaloniaFact]
    public void 付箋をすべて隠して終えた後は_自分で開いたときだけ一覧を出す()
    {
        using var t = new TestDesk();
        t.Desk.NewNote();
        t.Desk.Hide(t.Only.NoteId);
        t.Reopen();
        using (var shell = new Shell(t.Desk)) { shell.Start(background: true); Assert.Null(shell.OpenBoard); }
        t.Desk = new(t.Directory, t.Platform, TimeProvider.System);
        using (var shell = new Shell(t.Desk)) { shell.Start(background: false); Assert.NotNull(shell.OpenBoard); }
    }

    [AvaloniaFact]
    public async Task 更新が見つかると一度だけ知らせ_あとでを選べば黙る()
    {
        using var t = new TestDesk();
        using var shell = new Shell(t.Desk);
        t.Platform.NextCheck = UpdateCheck.Available;
        await shell.Updates.CheckAsync();
        var notice = shell.OpenNotice!;
        notice.Save("notice-update");
        Click(notice, "あとで");
        Assert.Null(shell.OpenNotice);
        await shell.Updates.CheckAsync();
        Assert.Null(shell.OpenNotice);
    }

    [AvaloniaFact]
    public async Task 全画面の最中は知らせない()
    {
        using var t = new TestDesk();
        using var shell = new Shell(t.Desk);
        (t.Platform.NextCheck, t.Platform.IsQuiet) = (UpdateCheck.Available, true);
        await shell.Updates.CheckAsync();
        Assert.Null(shell.OpenNotice);
    }

    [AvaloniaFact]
    public void ほかのアプリに取られたキーは_起動したときに知らせて設定へ案内する()
    {
        using var t = new TestDesk();
        t.Platform.Taken.Add(Hotkey.Parse("Alt+Shift+S")!.Value);
        using var shell = new Shell(t.Desk);
        shell.Start(background: true);
        shell.OpenNotice!.Save("notice-hotkey");
        Click(shell.OpenNotice!, "設定を開く");
        Assert.Equal(BoardTab.Settings, shell.OpenBoard!.Tab);
    }

    [AvaloniaFact]
    public void 変えたキーは_付箋の中でもすぐ効く()
    {
        using var t = new TestDesk();
        using var shell = new Shell(t.Desk);
        t.Desk.NewNote();
        shell.SetHotkeys([new(HotkeyAction.Hide, Hotkey.Parse("Ctrl+H")!.Value)]);
        t.Only.KeyPressQwerty(PhysicalKey.W, RawInputModifiers.Control);
        Assert.Single(t.Desk.OpenNotes);
        t.Only.KeyPressQwerty(PhysicalKey.H, RawInputModifiers.Control);
        Assert.Empty(t.Desk.OpenNotes);
    }

    [AvaloniaFact]
    public void 保持時間を短くして消える付箋があれば_確かめてから変える()
    {
        using var t = new TestDesk();
        using var shell = new Shell(t.Desk);
        var old = t.Desk.Book.Add(DateTimeOffset.Now, "2時間前に剥がした", "icho", new(0, 0, 260, 210));
        t.Desk.Book.Peel(old.Id, DateTimeOffset.Now.AddHours(-2));
        shell.ShowBoard(BoardTab.Settings);
        TestDesk.Settle(20);
        shell.OpenBoard!.Settings.GetVisualDescendants().OfType<RadioButton>().First(b => Equals(b.Tag, TrashRetention.OneHour)).IsChecked = true;
        Assert.Single(t.Desk.Book.Trash);
        Assert.Equal(TrashRetention.TwelveHours, t.Desk.Settings.TrashRetention);
        Click(shell.OpenBoard!, "短くする");
        Assert.Empty(t.Desk.Book.Trash);
        Assert.Equal(TrashRetention.OneHour, t.Desk.Settings.TrashRetention);
    }

    [AvaloniaFact]
    public void ゴミ箱から戻しても_一覧の操作は途切れない()
    {
        using var t = new TestDesk();
        using var shell = new Shell(t.Desk);
        t.Desk.NewNote();
        var id = t.Only.NoteId;
        t.Desk.Peel(id);
        shell.ShowBoard(BoardTab.Trash);
        TestDesk.Settle(20);
        t.Desk.Restore(id);
        TestDesk.Settle(20);
        Assert.False(t.Only.IsActive);
        Assert.True(shell.OpenBoard!.IsActive);
    }

    [AvaloniaFact]
    public void 書いている付箋ごと全部隠すと_元のアプリへ戻る()
    {
        using var t = new TestDesk();
        t.Desk.NewNote();
        TestDesk.Settle();
        t.Desk.ToggleAll();
        Assert.Equal(1, t.Platform.ReturnedFocus);
        t.Desk.ToggleAll();
        Assert.False(t.Only.IsActive);
    }

    [AvaloniaFact]
    public void 低い画面では_一覧が収まる高さになる()
    {
        using var t = new TestDesk();
        using var shell = new Shell(t.Desk);
        var board = new BoardWindow(shell);
        board.FitTo(new(0, 0, 1920, 1032, 2));
        Assert.Equal(516, board.Height);
        board.Close();
    }

    static void Click(Window window, string label)
    {
        TestDesk.Settle(20);
        var button = window.GetVisualDescendants().OfType<Button>().First(b => Equals(b.Content, label) && b.IsEffectivelyVisible);
        var at = button.TranslatePoint(new(button.Bounds.Width / 2, button.Bounds.Height / 2), window)!.Value;
        window.MouseDown(at, MouseButton.Left);
        window.MouseUp(at, MouseButton.Left);
        TestDesk.Settle(20);
    }
}
