using Avalonia.VisualTree;
using Avalonia.Controls;
using Avalonia;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using WaftLeaf.App.Board;
using WaftLeaf.Core;

namespace WaftLeaf.App.Tests;

public class BoardTests
{
    static readonly (string Text, string Paper)[] Samples =
    [
        ("郵便局メモ\n明日の朝、簡易書留を出す。控えをスキャンして月次フォルダへ保存しておく。", "usubeni"),
        ("請求書", "icho"),
        ("夜間メンテナンス手順\n・DB スナップショット完了確認\n・ワーカー停止と滞留ゼロ確認\n・旧タグ番号を手元に控える", "yogiri"),
        ("来週の定例までに確認\n・API のタイムアウト秒数を 15秒から 30秒へ延ばす件\n・ログ出力先の変更", "tsuyukusa"),
        ("リリース前の最終確認リスト\n本番環境の設定差分を洗い出し、バックアップ手順書の更新時刻を最新化しておく。高 DPI 環境での実機確認も忘れずに行う。", "wakaba"),
        ("", "kasumi"),
    ];

    static Shell Open(TestDesk t, BoardTab tab = BoardTab.Notes)
    {
        var shell = new Shell(t.Desk);
        shell.ListenHotkeys();
        foreach (var (text, paper) in Samples) t.Desk.Book.Add(DateTimeOffset.Now, text, paper, new(100, 100, 260, 210));
        t.Desk.Book.SetHidden(t.Desk.Book.Notes[^1].Id, true);
        shell.ShowBoard(tab);
        TestDesk.Settle(30);
        return shell;
    }

    [AvaloniaTheory]
    [InlineData("NewButton")]
    [InlineData("EmptyAction")]
    public void 一覧のボタンで付箋を作ると_そのまま書き始められる(string button)
    {
        using var t = new TestDesk();
        using var shell = Open(t, BoardTab.Notes);
        foreach (var n in t.Desk.Book.Notes.ToList()) { t.Desk.Peel(n.Id); t.Desk.DeleteForever(n.Id); }
        TestDesk.Settle(50);
        Click(shell.OpenBoard!, shell.OpenBoard!.FindControl<Button>(button)!);
        t.Only.KeyTextInput("牛乳");
        Assert.Equal(t.Only.NoteId, t.Desk.Writing);
        Assert.Equal("牛乳", Assert.Single(t.Desk.Book.Notes).Text);
    }

    static void Press(BoardWindow board, PhysicalKey key, RawInputModifiers mods = RawInputModifiers.None)
    {
        board.KeyPressQwerty(key, mods);
        TestDesk.Settle(20);
    }

    [AvaloniaFact]
    public void キーボードだけで_選んで剥がして_ゴミ箱から元に戻せる()
    {
        using var t = new TestDesk();
        using var shell = Open(t);
        var board = shell.OpenBoard!;
        board.Save("board-notes");
        Press(board, PhysicalKey.ArrowRight);
        Press(board, PhysicalKey.ArrowDown);
        var target = board.Cards.Selected!;
        Assert.Equal(t.Desk.Book.Notes[3].Id, target.Id);

        Press(board, PhysicalKey.Delete);
        board.Save("board-ask");
        Assert.Empty(t.Desk.Book.Trash);
        Press(board, PhysicalKey.Enter);
        Assert.Equal(target.Id, Assert.Single(t.Desk.Book.Trash).Id);

        Press(board, PhysicalKey.Tab, RawInputModifiers.Control);
        Assert.Equal(BoardTab.Trash, board.Tab);
        board.Save("board-trash");
        Press(board, PhysicalKey.Enter);
        Assert.Empty(t.Desk.Book.Trash);
        Assert.Contains(t.Desk.OpenNotes, w => w.NoteId == target.Id);
    }

    [AvaloniaFact]
    public void マウスだけで_開く_隠す_出す_剥がす_元に戻すができる()
    {
        using var t = new TestDesk();
        using var shell = Open(t);
        var board = shell.OpenBoard!;
        var id = t.Desk.Book.Notes[0].Id;
        Click(board, Card(board, id).FindControl<TextBlock>("Title")!);
        Assert.Contains(t.Desk.OpenNotes, w => w.NoteId == id);

        ClickTool(board, id, "Toggle");
        Assert.True(t.Desk.Book.Find(id)!.IsHidden);
        ClickTool(board, id, "Toggle");
        Assert.False(t.Desk.Book.Find(id)!.IsHidden);

        ClickTool(board, id, "Peel");
        Assert.Empty(t.Desk.Book.Trash);
        Click(board, Card(board, id).FindControl<Button>("Yes")!);
        Assert.Single(t.Desk.Book.Trash);

        Click(board, board.FindControl<Control>("TrashTab")!);
        Click(board, Card(board, id).FindControl<TextBlock>("Title")!);
        Assert.Single(t.Desk.Book.Trash);
        Click(board, Card(board, id).FindControl<Button>("Restore")!);
        Assert.Empty(t.Desk.Book.Trash);
    }

    [AvaloniaFact]
    public void ゴミ箱の最後の1枚を戻した後も_キー操作を続けられる()
    {
        using var t = new TestDesk();
        using var shell = Open(t);
        t.Desk.Peel(t.Desk.Book.Notes[0].Id);
        var board = shell.OpenBoard!;
        Press(board, PhysicalKey.Digit2, RawInputModifiers.Control);
        Press(board, PhysicalKey.Enter);
        Assert.Empty(t.Desk.Book.Trash);
        Press(board, PhysicalKey.Digit3, RawInputModifiers.Control);
        Assert.Equal(BoardTab.Settings, board.Tab);
    }

    static CardView Card(BoardWindow board, Guid id) =>
        board.GetVisualDescendants().OfType<CardView>().First(c => c.Model?.Note.Id == id && c.IsEffectivelyVisible);

    // 道具は、紙にマウスを乗せると出る
    static void ClickTool(BoardWindow board, Guid id, string name)
    {
        board.MouseMove(Center(board, Card(board, id)));
        TestDesk.Settle(250);
        if (name == "Toggle") board.Save("board-hover");
        Click(board, Card(board, id).FindControl<Button>(name)!);
    }

    static Point Center(Window window, Control c) => c.TranslatePoint(new(c.Bounds.Width / 2, c.Bounds.Height / 2), window)!.Value;

    static void Click(BoardWindow board, Control target)
    {
        TestDesk.Settle(20);
        var at = Center(board, target);
        board.MouseMove(at);
        board.MouseDown(at, MouseButton.Left);
        board.MouseUp(at, MouseButton.Left);
        TestDesk.Settle(20);
    }

    [AvaloniaFact]
    public void 剥がすのをEscでやめても_一覧は閉じない()
    {
        using var t = new TestDesk();
        using var shell = Open(t);
        Press(shell.OpenBoard!, PhysicalKey.Delete);
        Press(shell.OpenBoard!, PhysicalKey.Escape);
        Assert.NotNull(shell.OpenBoard);
        Assert.Empty(t.Desk.Book.Trash);
        Assert.Equal(0, t.Platform.ReturnedFocus);
        Press(shell.OpenBoard!, PhysicalKey.Escape);
        Assert.Null(shell.OpenBoard);
        Assert.Equal(1, t.Platform.ReturnedFocus);
    }

    [AvaloniaFact]
    public void 続けて剥がすと_次に来た紙が選ばれている()
    {
        using var t = new TestDesk();
        using var shell = Open(t);
        for (var i = 0; i < Samples.Length; i++)
        {
            Press(shell.OpenBoard!, PhysicalKey.Delete);
            Press(shell.OpenBoard!, PhysicalKey.Enter);
        }
        Assert.Empty(t.Desk.Book.Notes);
        shell.OpenBoard!.Save("board-empty");
    }

    [AvaloniaFact]
    public void Spaceで_隠すと出すを切り替える()
    {
        using var t = new TestDesk();
        using var shell = Open(t);
        var id = shell.OpenBoard!.Cards.Selected!.Id;
        Press(shell.OpenBoard!, PhysicalKey.Space);
        Assert.True(t.Desk.Book.Find(id)!.IsHidden);
        Press(shell.OpenBoard!, PhysicalKey.Space);
        Assert.False(t.Desk.Book.Find(id)!.IsHidden);
    }

    [AvaloniaFact]
    public void 検索して_Enterでそのまま開ける()
    {
        using var t = new TestDesk();
        using var shell = Open(t);
        Press(shell.OpenBoard!, PhysicalKey.F, RawInputModifiers.Control);
        shell.OpenBoard!.KeyTextInput("請求");
        TestDesk.Settle(20);
        Assert.Equal(1, shell.OpenBoard!.Cards.Count);
        Press(shell.OpenBoard!, PhysicalKey.Enter);
        Assert.Equal("請求書", t.Desk.Book.Find(t.Only.NoteId)!.Text);
    }

    [AvaloniaFact]
    public void 見つからないときは_Escで検索を消せる()
    {
        using var t = new TestDesk();
        using var shell = Open(t);
        Press(shell.OpenBoard!, PhysicalKey.F, RawInputModifiers.Control);
        shell.OpenBoard!.KeyTextInput("確定申告");
        shell.OpenBoard!.Save("board-notfound");
        Press(shell.OpenBoard!, PhysicalKey.Escape);
        Assert.Equal(Samples.Length, shell.OpenBoard!.Cards.Count);
    }

    [AvaloniaFact]
    public void 千枚あっても_作るウィンドウの部品は見えている分だけ()
    {
        using var t = new TestDesk();
        for (var i = 0; i < 1000; i++) t.Desk.Book.Add(DateTimeOffset.Now, $"付箋 {i}", "icho", new(0, 0, 260, 210));
        using var shell = Open(t);
        Press(shell.OpenBoard!, PhysicalKey.End);
        Assert.Equal("付箋 0", shell.OpenBoard!.Cards.Selected!.Text);
        var built = Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(shell.OpenBoard!).OfType<CardView>().Count();
        Assert.InRange(built, 4, 40);
    }

    [AvaloniaFact]
    public void 新しいキーを押すだけで_ショートカットが変わり_次の起動にも残る()
    {
        using var t = new TestDesk();
        using var shell = Open(t, BoardTab.Settings);
        var box = shell.OpenBoard!.Settings.KeyOf(HotkeyAction.NewNote);
        Listen(shell, box);
        Assert.Empty(t.Platform.Registered);
        Press(shell.OpenBoard!, PhysicalKey.K, RawInputModifiers.Alt | RawInputModifiers.Shift);
        Assert.Equal("Alt+Shift+K", box.Shown);
        Assert.Equal("Alt+Shift+K", t.Platform.Registered[HotkeyAction.NewNote].ToString());
        Assert.Equal("Alt+Shift+K", new SettingsFile(t.Directory).Load().Hotkeys[HotkeyAction.NewNote].ToString());
    }

    [AvaloniaFact]
    public void 使えないキーは変えずに理由を出し_もとのキーを登録し直す()
    {
        using var t = new TestDesk();
        t.Platform.Taken.Add(Hotkey.Parse("Alt+Shift+Q")!.Value);
        using var shell = Open(t, BoardTab.Settings);
        var settings = shell.OpenBoard!.Settings;
        Assert.Contains("ほかのアプリ", settings.KeyOf(HotkeyAction.ToggleAll).Note);
        shell.OpenBoard!.Save("settings");

        var box = settings.KeyOf(HotkeyAction.NewNote);
        Listen(shell, box);
        Press(shell.OpenBoard!, PhysicalKey.W, RawInputModifiers.Alt | RawInputModifiers.Shift);
        Assert.Equal(("Alt+Shift+S", "「一覧を開く」と同じです"), (box.Shown, box.Note));
        Assert.Equal(5, t.Platform.Registered.Count);

        Listen(shell, box);
        Press(shell.OpenBoard!, PhysicalKey.N, RawInputModifiers.Alt | RawInputModifiers.Control);
        Assert.Contains("LiltSpace", box.Note);
    }

    [AvaloniaFact]
    public void 暗い紙を選ぶと_机の付箋も一覧も暗くなる()
    {
        using var t = new TestDesk();
        using var shell = Open(t);
        t.Desk.NewNote();
        t.Desk.Settings.Brightness = PaperBrightness.Dark;
        t.Desk.ApplyBrightness();
        shell.OpenBoard!.Save("board-notes-dark");
        shell.ShowBoard(BoardTab.Settings);
        shell.OpenBoard!.Save("settings-dark");
        Assert.Equal(Avalonia.Styling.ThemeVariant.Dark, shell.OpenBoard!.ActualThemeVariant);
        Assert.Equal(Avalonia.Styling.ThemeVariant.Dark, t.Only.ActualThemeVariant);
    }

    [AvaloniaFact]
    public void キーを割り当てている間は_一覧で使うキーも割り当てられる()
    {
        using var t = new TestDesk();
        using var shell = Open(t, BoardTab.Settings);
        var box = shell.OpenBoard!.Settings.KeyOf(HotkeyAction.Hide);
        Listen(shell, box);
        Press(shell.OpenBoard!, PhysicalKey.F, RawInputModifiers.Control);
        Assert.Equal((BoardTab.Settings, "Ctrl+F"), (shell.OpenBoard!.Tab, box.Shown));
    }

    [AvaloniaFact]
    public void ゴミ箱を空にする確認は_同じ所の2度押しでも_Enterの連打でも通らない()
    {
        using var t = new TestDesk();
        using var shell = Open(t);
        foreach (var n in t.Desk.Book.Notes.Take(3)) t.Desk.Peel(n.Id);
        var board = shell.OpenBoard!;
        board.Tab = BoardTab.Trash;
        TestDesk.Settle(20);
        var empty = board.FindControl<Button>("EmptyTrashButton")!;
        var at = Center(board, empty);
        // ボタンの端から端まで、どこを続けて押しても消えない
        for (var x = at.X - empty.Bounds.Width / 2 + 2; x < at.X + empty.Bounds.Width / 2; x += 12)
        {
            for (var i = 0; i < 2; i++)
            {
                board.MouseDown(new(x, at.Y), MouseButton.Left);
                board.MouseUp(new(x, at.Y), MouseButton.Left);
                TestDesk.Settle(20);
            }
            Assert.Equal(3, t.Desk.Book.Trash.Count);
        }
        empty.Focus();
        Press(board, PhysicalKey.Enter);
        board.Save("board-empty-trash");
        Press(board, PhysicalKey.Enter);
        Assert.Equal(3, t.Desk.Book.Trash.Count);

        Click(board, empty);
        Click(board, board.FindControl<Button>("EmptyTrashConfirm")!);
        Assert.Empty(t.Desk.Book.Trash);
        Assert.Equal(3, t.Desk.Book.Notes.Count);
    }

    [AvaloniaFact]
    public void 一覧から開いた付箋を隠すと一覧へ戻り_ほかから開いた付箋なら元のアプリへ戻る()
    {
        using var t = new TestDesk();
        using var shell = Open(t);
        var board = shell.OpenBoard!;
        Press(board, PhysicalKey.Enter);
        t.Only.KeyPressQwerty(PhysicalKey.W, RawInputModifiers.Control);
        TestDesk.Settle(20);
        Assert.Equal((true, 0), (board.IsActive, t.Platform.ReturnedFocus));

        t.Desk.FocusLast();
        TestDesk.Settle(20);
        t.Only.KeyPressQwerty(PhysicalKey.W, RawInputModifiers.Control);
        Assert.Equal(1, t.Platform.ReturnedFocus);
    }

    [AvaloniaFact]
    public void 一覧から開いた付箋を剥がしても_一覧へ戻る()
    {
        using var t = new TestDesk();
        using var shell = Open(t);
        var board = shell.OpenBoard!;
        Press(board, PhysicalKey.Enter);
        t.Only.KeyPressQwerty(PhysicalKey.D, RawInputModifiers.Control);
        TestDesk.Settle(20);
        t.Only.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        TestDesk.Settle(20);
        Assert.Single(t.Desk.Book.Trash);
        Assert.Equal((true, 0), (board.IsActive, t.Platform.ReturnedFocus));
    }

    [AvaloniaFact]
    public void 一覧から開いて隠した後も_矢印とDelで続けて片付けられる()
    {
        using var t = new TestDesk();
        using var shell = Open(t);
        var board = shell.OpenBoard!;
        Press(board, PhysicalKey.ArrowDown);
        Press(board, PhysicalKey.ArrowDown);
        Press(board, PhysicalKey.Enter);
        t.Only.KeyPressQwerty(PhysicalKey.W, RawInputModifiers.Control);
        TestDesk.Settle(40);
        var before = board.Cards.Selected!.Id;
        Press(board, PhysicalKey.ArrowDown);
        Assert.NotEqual(before, board.Cards.Selected!.Id);
        Press(board, PhysicalKey.Delete);
        Press(board, PhysicalKey.Enter);
        Assert.Single(t.Desk.Book.Trash);
    }

    [AvaloniaFact]
    public void 閉じるボタンでも_元のアプリへ戻る()
    {
        using var t = new TestDesk();
        using var shell = Open(t);
        Click(shell.OpenBoard!, shell.OpenBoard!.FindControl<Button>("CloseButton")!);
        Assert.Null(shell.OpenBoard);
        Assert.Equal(1, t.Platform.ReturnedFocus);
    }

    static void Listen(Shell shell, HotkeyBox box)
    {
        Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(box).OfType<Avalonia.Controls.Button>().First().Focus();
        Press(shell.OpenBoard!, PhysicalKey.Enter);
        Assert.True(box.IsListening);
    }
}
