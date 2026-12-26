using Avalonia.Controls;
using Avalonia.Threading;
using WaftLeaf.App.Board;
using WaftLeaf.App.Guide;
using WaftLeaf.App.Notes;
using WaftLeaf.Core;

namespace WaftLeaf.App;

/// <summary>机のまわり。どこでも効くキー、一覧、更新、お知らせをつなぐ。</summary>
public sealed class Shell : IDisposable
{
    readonly DispatcherTimer _clock;
    BoardWindow? _board;
    NoticeWindow? _notice;
    GuideWindow? _guide;
    Window? _beforeNotice;

    public Shell(Desk desk)
    {
        Desk = desk;
        Updates = new(desk.Platform.Updates, desk.Time, desk.SaveNow);
        Updates.Changed += TellUpdate;
        desk.SaveFailed += () => Tell(new("付箋を保存できませんでした", "ディスクの空き容量を確かめてください。書いた内容は、開いている間は残っています。", "もう一度保存", desk.RetrySave));
        desk.SettingsNotSaved += () => Tell(new("設定を保存できませんでした", "ディスクの空き容量を確かめてください。いまの設定は、WaftLeaf を閉じるまで使えます。", "もう一度保存", desk.SaveSettings));
        _clock = new(TimeSpan.FromMinutes(1), DispatcherPriority.Background, (_, _) => Tick());
    }

    public Desk Desk { get; }
    public UpdateFlow Updates { get; }

    /// <summary>ほかのアプリが使っていて、いま効かない操作。</summary>
    public IReadOnlyList<HotkeyAction> FailedHotkeys { get; private set; } = [];
    public event Action? HotkeysChanged;
    public BoardWindow? OpenBoard => _board;
    public NoticeWindow? OpenNotice => _notice;
    public GuideWindow? OpenGuide => _guide;

    public void Start(bool background)
    {
        Desk.BoardAsked += () => ShowBoard(BoardTab.Notes);
        ListenHotkeys();
        Desk.Start();
        _clock.Start();
        if (Desk.LoadStatus == LoadStatus.New)
        {
            var keys = Desk.Settings.Hotkeys;
            // 案内を途中でやめても、キーの控えは残す。先に出しておけば、終わり方を気にしなくてよい
            Desk.NewNote().Write($"ようこそ。書けば自動で残ります。\n{keys[HotkeyAction.NewNote]}  新しい付箋\n{keys[HotkeyAction.Board]}  一覧\n\nいつも使うなら、一覧の「設定」で自動起動を入れてください。");
            if (!background) ShowGuide();
        }
        else if (!background && Desk.OpenNotes.Count == 0) ShowBoard();
        TellStartTroubles();
    }

    void ShowGuide()
    {
        _guide = new(this);
        _guide.Closed += (_, _) => _guide = null;
        _guide.Show();
        Desk.Platform.TakeFocus(_guide);
    }

    void TellStartTroubles()
    {
        if (Desk.LoadStatus == LoadStatus.TooNew)
            Tell(new("この付箋は新しい版で書かれています", "内容を壊さないよう、いまの版では保存しません。WaftLeaf を更新してください。", "一覧を開く", () => ShowBoard()));
        else if (Desk.LoadStatus == LoadStatus.Recovered)
            Tell(new("付箋を控えから戻しました", "保存ファイルが壊れていたため、自動の控えを使いました。直前の書き込みが抜けているかもしれません。", "一覧を開く", () => ShowBoard()));
        else if (Desk.LoadStatus == LoadStatus.Unreadable)
            Tell(new("付箋を読み込めませんでした", "壊れたファイルは消さずに、同じ場所へ残してあります。", "一覧を開く", () => ShowBoard()));
        else if (FailedHotkeys.Count > 0)
            Tell(new("使えないショートカットがあります", $"{string.Join("、", FailedHotkeys.Select(a => Desk.Settings.Hotkeys[a]))} は、ほかのアプリが先に使っています。", "設定を開く", () => ShowBoard(BoardTab.Settings)));
    }

    public void Run(HotkeyAction action)
    {
        switch (action)
        {
            case HotkeyAction.NewNote: Desk.NewNote(); break;
            case HotkeyAction.Board: ToggleBoard(); break;
            case HotkeyAction.ToggleAll:
                // しおりは出し入れで作り直される。フォーカスを持ったまま消えないよう、先に元の場所へ返す
                Desk.CancelPicking();
                Desk.ToggleAll();
                break;
            case HotkeyAction.Shelf: PickBookmark(); break;
            // お知らせはフォーカスを奪わずに出るので、キーボードだけで答える道をここに用意する
            case HotkeyAction.LastNote when _notice is { IsActive: false } notice:
                _beforeNotice = Using;
                Desk.Platform.TakeFocus(notice);
                break;
            case HotkeyAction.LastNote when _guide is { IsActive: false, WantsAnswer: true } guide: Desk.Platform.TakeFocus(guide); break;
            case HotkeyAction.LastNote: Desk.FocusLast(); break;
        }
    }

    /// <summary>いま使っている、WaftLeaf のウィンドウ。</summary>
    Window? Using => _board is { IsActive: true } ? _board : Desk.OpenNotes.FirstOrDefault(w => w.IsActive);

    void PickBookmark()
    {
        if (Desk.IsPickingBookmark) { Desk.CancelPicking(); return; }
        var before = Using;
        Desk.PickBookmark(() =>
        {
            if (before is { IsVisible: true }) Desk.Platform.TakeFocus(before);
            else Desk.Platform.ReturnFocus();
        });
    }

    public void ToggleBoard()
    {
        if (_board is { IsActive: true }) { _board.Close(); Desk.Platform.ReturnFocus(); }
        else ShowBoard();
    }

    public void ShowBoard(BoardTab? tab = null)
    {
        if (_board is null)
        {
            _board = new(this);
            _board.Closed += (_, _) => { _board = null; Desk.Platform.DialogOwner = null; ListenHotkeys(); };
            _board.FitTo(Desk.ScreenForNew());
            _board.Show();
        }
        if (_board.WindowState == WindowState.Minimized) _board.WindowState = WindowState.Normal;
        if (tab is { } t) _board.Tab = t;
        Desk.Platform.TakeFocus(_board);
    }

    public void ListenHotkeys()
    {
        FailedHotkeys = Desk.Platform.RegisterHotkeys(Desk.Settings.Hotkeys.Where(k => k.Key.IsGlobal()).ToDictionary(), Run);
        HotkeysChanged?.Invoke();
    }

    /// <summary>設定で新しいキーを押してもらう間、いまのキーが先に反応しないようにする。</summary>
    public void PauseHotkeys() => Desk.Platform.RegisterHotkeys(new Dictionary<HotkeyAction, Hotkey>(), Run);

    /// <summary>割り当てられない理由。割り当ててよいなら null。</summary>
    public string? WhyNot(HotkeyAction action, Hotkey key)
    {
        if (!key.Fits(action)) return key.IsUsable ? $"{key} は文字の編集や切り替えに使うキーです" : "Ctrl か Alt を含む組み合わせにしてください";
        var other = Desk.Settings.Hotkeys.Where(k => k.Value == key && k.Key != action).Select(k => (HotkeyAction?)k.Key).FirstOrDefault();
        return other is { } o ? $"「{HotkeyBox.NameOf(o)}」と同じです" : null;
    }

    public void SetHotkeys(IEnumerable<KeyValuePair<HotkeyAction, Hotkey>> keys)
    {
        foreach (var (action, key) in keys) Desk.Settings.Hotkeys[action] = key;
        Desk.SaveSettings();
        Desk.ApplyHotkeys();
        ListenHotkeys();
    }

    void Tick()
    {
        if (Updates.IsCheckDue(Desk.Settings.CheckUpdates)) _ = Updates.CheckAsync();
        else TellUpdate();
    }

    void TellUpdate()
    {
        if (!Desk.Settings.CheckUpdates || !Updates.ShouldNotify || Desk.Platform.IsQuiet || _notice is not null || _board is { IsActive: true, Tab: BoardTab.Settings }) return;
        Tell(new("新しい WaftLeaf が届きました", "書き留めた付箋はそのまま残ります。更新すると、いったん閉じてすぐに開き直します。", "更新して再起動", Install, "あとで", Updates.Later));
    }

    public void Install()
    {
        // 進み具合と失敗を見せる場所であり、Store の確認画面の持ち主にもなる
        ShowBoard(BoardTab.Settings);
        Desk.Platform.DialogOwner = _board;
        _ = Updates.InstallAsync();
    }

    void Tell(Notice notice)
    {
        _notice?.Close();
        string? key = FailedHotkeys.Contains(HotkeyAction.LastNote) ? null : Desk.Settings.Hotkeys[HotkeyAction.LastNote].ToString();
        var window = _notice = new(notice, Desk.IsDark, key, GoBack);
        window.Closed += (_, _) => { if (_notice == window) _notice = null; };
        Desk.Platform.MakeNote(window, takesFocus: false);
        window.Show();

        // 答えた結果として一覧を開いたなら、そのまま一覧を使う。開いた一覧が手前に来るのを待ってから決める
        void GoBack() => Dispatcher.UIThread.Post(() =>
        {
            var before = _beforeNotice;
            _beforeNotice = null;
            if (_board is { IsActive: true }) return;
            if (before is { IsVisible: true }) Desk.Platform.TakeFocus(before);
            else Desk.Platform.ReturnFocus();
        }, DispatcherPriority.Background);
    }

    public void Dispose()
    {
        _clock.Stop();
        _guide?.Close();
        _notice?.Close();
        _board?.Close();
        Desk.Dispose();
    }
}
