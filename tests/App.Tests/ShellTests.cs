using System.IO;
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
        shell.Start(background: true);
        Assert.Null(shell.OpenGuide);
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

    [AvaloniaFact]
    public async Task お知らせは_最後の付箋へのキーで移り_EnterとEscで答えられる()
    {
        using var t = new TestDesk();
        using var shell = new Shell(t.Desk);
        shell.ListenHotkeys();
        t.Desk.NewNote();
        TestDesk.Settle();
        Assert.True(t.Only.IsActive);
        t.Platform.NextCheck = UpdateCheck.Available;
        await shell.Updates.CheckAsync();
        t.Platform.Press(HotkeyAction.LastNote);
        TestDesk.Settle(20);
        var notice = shell.OpenNotice!;
        Assert.True(notice.IsActive);
        notice.Save("notice-active");
        notice.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        TestDesk.Settle();
        Assert.Null(shell.OpenNotice);
        Assert.False(shell.Updates.ShouldNotify);
        // 書いていた付箋へ戻る。続きの文字がほかのアプリに入らない
        Assert.True(t.Only.IsActive);
        Assert.Equal(0, t.Platform.ReturnedFocus);
    }

    [AvaloniaFact]
    public async Task ほかのアプリからお知らせに答えると_そのアプリへ戻る()
    {
        using var t = new TestDesk();
        using var shell = new Shell(t.Desk);
        shell.ListenHotkeys();
        t.Platform.NextCheck = UpdateCheck.Available;
        await shell.Updates.CheckAsync();
        t.Platform.Press(HotkeyAction.LastNote);
        TestDesk.Settle(20);
        shell.OpenNotice!.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        TestDesk.Settle();
        Assert.Equal(1, t.Platform.ReturnedFocus);
    }

    [AvaloniaFact]
    public void お知らせへ移るキーが使えないときは_そのキーを案内しない()
    {
        using var t = new TestDesk();
        t.Platform.Taken.Add(Hotkey.Parse("Alt+Shift+Z")!.Value);
        using var shell = new Shell(t.Desk);
        shell.Start(background: true);
        Assert.False(shell.OpenNotice!.FindControl<TextBlock>("Key")!.IsVisible);
    }

    [AvaloniaFact]
    public void 付箋を保存できない間は_設定の失敗のお知らせで隠さない()
    {
        using var t = new TestDesk();
        using var shell = new Shell(t.Desk);
        t.Desk.NewNote();
        t.BlockSaving(true);
        t.Only.Write("大事なこと");
        t.Desk.SaveNow();
        TestDesk.Settle();
        var settings = Path.Combine(t.Directory, "settings.json");
        File.Delete(settings);
        Directory.CreateDirectory(settings);
        t.Desk.SaveSettings();
        TestDesk.Settle();
        Assert.Contains("付箋を保存", shell.OpenNotice!.FindControl<TextBlock>("Heading")!.Text);

        // 付箋が直っても設定が書けなければ、続けて設定のほうを知らせる
        t.BlockSaving(false);
        Click(shell.OpenNotice!, "もう一度保存");
        Assert.Contains("設定を保存", shell.OpenNotice!.FindControl<TextBlock>("Heading")!.Text);
        Directory.Delete(settings);
    }

    [AvaloniaFact]
    public async Task お知らせでEnterを押すと_進み具合の見える設定を開いて更新を始める()
    {
        using var t = new TestDesk();
        using var shell = new Shell(t.Desk);
        shell.ListenHotkeys();
        t.Platform.NextCheck = UpdateCheck.Available;
        await shell.Updates.CheckAsync();
        t.Platform.Press(HotkeyAction.LastNote);
        TestDesk.Settle(20);
        shell.OpenNotice!.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        TestDesk.Settle(20);
        Assert.Equal(UpdateState.Installing, shell.Updates.State);
        Assert.Equal((BoardTab.Settings, true, 0), (shell.OpenBoard!.Tab, shell.OpenBoard.IsActive, t.Platform.ReturnedFocus));
        Assert.Same(shell.OpenBoard, t.Platform.DialogOwner);
    }

    [AvaloniaFact]
    public async Task 自動の確認を切っていれば_見つけた更新をお知らせにしない()
    {
        using var t = new TestDesk();
        using var shell = new Shell(t.Desk);
        t.Desk.Settings.CheckUpdates = false;
        t.Platform.NextCheck = UpdateCheck.Available;
        await shell.Updates.CheckAsync();
        Assert.Null(shell.OpenNotice);
        Assert.Equal(UpdateState.Available, shell.Updates.State);
    }

    [AvaloniaTheory]
    [InlineData("""{"version":999,"notes":[]}""", "新しい版")]
    [InlineData("壊れた", "読み込めません")]
    [InlineData("控えあり", "控えから戻しました")]
    public void 保存ファイルに問題があれば_起動したときに知らせる(string content, string heading)
    {
        using var t = new TestDesk();
        t.Desk.Dispose();
        if (content == "控えあり")
        {
            var good = new NoteFile(t.Directory);
            good.Save(new(), DateTimeOffset.Now.AddDays(-1));
            good.Save(new(), DateTimeOffset.Now);
        }
        File.WriteAllText(Path.Combine(t.Directory, "notes.json"), content);
        t.Desk = new(t.Directory, t.Platform, TimeProvider.System);
        using var shell = new Shell(t.Desk);
        shell.Start(background: true);
        Assert.Contains(heading, shell.OpenNotice!.FindControl<TextBlock>("Heading")!.Text);
        t.Desk.NewNote();
        t.Desk.SaveNow();
    }

    [AvaloniaFact]
    public void 保存できない間は一度だけ知らせ_頼まれた保存がまた失敗したら知らせ直す()
    {
        using var t = new TestDesk();
        using var shell = new Shell(t.Desk);
        var id = t.Desk.Book.Add(DateTimeOffset.Now, "x", "icho", new(0, 0, 260, 210)).Id;
        t.BlockSaving(true);
        Fail("a");
        Assert.NotNull(shell.OpenNotice);
        Click(shell.OpenNotice!, "閉じる");
        Fail("b");
        Assert.Null(shell.OpenNotice);

        t.Desk.RetrySave();
        TestDesk.Settle();
        Assert.NotNull(shell.OpenNotice);
        t.BlockSaving(false);
        Click(shell.OpenNotice!, "もう一度保存");
        Assert.Null(shell.OpenNotice);
        Assert.Equal("b", Assert.Single(new NoteFile(t.Directory).Load().Book.Notes).Text);

        // 一度直った後の失敗は、また知らせる
        t.BlockSaving(true);
        Fail("c");
        Assert.NotNull(shell.OpenNotice);
        t.BlockSaving(false);

        void Fail(string text)
        {
            t.Desk.SetText(id, text);
            t.Desk.SaveNow();
            TestDesk.Settle();
        }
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
