using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform;
using Avalonia.Threading;
using WaftLeaf.App.Notes;
using WaftLeaf.App.Paper;
using WaftLeaf.App.Platform;
using WaftLeaf.App.Shelf;
using WaftLeaf.App.Stage;
using WaftLeaf.Core;

namespace WaftLeaf.App;

/// <summary>
/// 付箋への操作の入口。どの操作も、まず内容を確定して保存し、その後に動きを見せる（白紙の付箋を出すときだけは、失うものがないので保存を待たない）。
/// 見えている付箋だけがウィンドウを持ち、隠した付箋は何枚あってもデータだけになる。
/// </summary>
public sealed class Desk : IDisposable
{
    const double NewWidth = 260, NewHeight = 210;
    static readonly TimeSpan Stagger = TimeSpan.FromMilliseconds(35);

    readonly NoteFile _file;
    readonly SettingsFile _settingsFile;
    readonly AutoSaver _saver;
    readonly Dictionary<Guid, NoteWindow> _windows = [];
    readonly DispatcherTimer _purge;
    readonly StageWindow _stage;
    readonly Bookmarks _bookmarks;
    volatile bool _saveTrouble;
    (Guid Note, Window Window)? _cameFrom;
    Leafing? _leafing;
    long _screensChangedAt;
    bool _disposed;

    public Desk(string directory, IPlatform platform, TimeProvider time)
    {
        (Platform, Time) = (platform, time);
        _file = new(directory);
        _settingsFile = new(directory);
        Settings = _settingsFile.Load();
        var loaded = _file.Load();
        (Book, LoadStatus) = (loaded.Book, loaded.Status);
        _saver = new(time, () => { _file.Save(Book, Time.GetLocalNow()); _saveTrouble = false; }, e =>
        {
            // 失敗している間は数秒ごとに試し続ける。そのたびに知らせると、閉じても閉じても出てくる
            if (_saveTrouble) return;
            _saveTrouble = true;
            Log.Write("付箋を保存できない", e);
            Dispatcher.UIThread.Post(() => SaveFailed?.Invoke());
        });
        if (LoadStatus != LoadStatus.TooNew) Book.Changed += _saver.Request;
        _stage = new(platform);
        _bookmarks = new(this, _stage.Screens);
        _screensChangedAt = Environment.TickCount64 - 60_000;
        _stage.Screens.Changed += OnScreensChanged;
        _purge = new(TimeSpan.FromMinutes(1), DispatcherPriority.Background, (_, _) => PurgeTrash());
    }

    /// <summary>いまの紙が暗い版か。</summary>
    public bool IsDark => Settings.Brightness switch
    {
        PaperBrightness.Light => false,
        PaperBrightness.Dark => true,
        _ => Application.Current?.PlatformSettings?.GetColorValues().ThemeVariant == PlatformThemeVariant.Dark,
    };

    public void ApplyBrightness()
    {
        foreach (var w in _windows.Values) w.ApplyPaper();
        BrightnessChanged?.Invoke();
    }

    public event Action? BrightnessChanged;
    public IPlatform Platform { get; }
    public TimeProvider Time { get; }
    public NoteBook Book { get; }
    public AppSettings Settings { get; }
    public LoadStatus LoadStatus { get; }
    public IReadOnlyCollection<NoteWindow> OpenNotes => _windows.Values;
    public IReadOnlyCollection<BookmarkWindow> OpenBookmarks => _bookmarks.Windows;
    public event Action? SaveFailed;
    public event Action? SettingsNotSaved;

    /// <summary>しおりから、一覧を開くよう頼まれた。</summary>
    public event Action? BoardAsked;
    public void AskBoard() => BoardAsked?.Invoke();
    public void RefreshBookmarks() => _bookmarks.Refresh();

    /// <summary>しおりを開き、キーボードで1枚選べるようにする。隠した付箋がなければ何もしない。</summary>
    public void PickBookmark(Action cancelled) => _bookmarks.Pick(cancelled);
    public bool IsPickingBookmark => _bookmarks.IsPicking;
    public void CancelPicking() => _bookmarks.Cancel();

    /// <summary>いま書いている付箋。</summary>
    public Guid? Writing => _windows.Values.FirstOrDefault(w => w.IsActive)?.NoteId;
    public event Action? WritingChanged;

    /// <summary>フォーカスを取らない窓でも、押したり閉じたりすると、書いている付箋の中のフォーカスが外れる。元の行へ戻す。</summary>
    public void KeepWriting() => _windows.Values.FirstOrDefault(w => w.IsActive)?.FocusText();
    public void OnWritingChanged()
    {
        // 別のアプリへ移った後は、一覧ではなく、そのアプリへ戻る
        if (_cameFrom is { } from && Writing != from.Note) _cameFrom = null;
        WritingChanged?.Invoke();
    }

    public void ApplyHotkeys()
    {
        foreach (var w in _windows.Values) w.ApplyHotkeys();
    }

    public string RetentionText => Settings.TrashRetention switch
    {
        TrashRetention.OneHour => "1時間",
        TrashRetention.OneDay => "24時間",
        TrashRetention.SevenDays => "7日間",
        _ => "12時間",
    };

    public void Start()
    {
        PurgeTrash();
        _purge.Start();
        _bookmarks.Refresh();
        Call(Book.Notes.Where(n => !n.IsHidden));
    }

    public NoteWindow NewNote()
    {
        var screen = ScreenForNew();
        var place = Placement.ForNew(screen, NewWidth, NewHeight, Book.Notes.Where(n => !n.IsHidden).Select(n => n.Place));
        var note = Book.Add(Time.GetLocalNow(), "", NextPaper(), place);
        // 直後の打鍵を取りこぼさないよう、動きを待たずに本物を出して入力を受け始める
        var window = Open(note);
        Platform.TakeFocus(window);
        Fly([(window, MotionKind.Paste)]);
        return window;
    }

    // 色で見分けられるよう、出すたびに次の色にする
    string NextPaper()
    {
        var next = Papers.After(Settings.LastPaper).Key;
        Settings.LastPaper = next;
        SaveSettings();
        return next;
    }

    public void Hide(Guid id)
    {
        StopLeafing(id);
        Book.SetHidden(id, true);
        SaveNow();
        _bookmarks.Refresh();
        Leave(id, MotionKind.Hide);
    }

    public void Peel(Guid id)
    {
        StopLeafing(id);
        Book.Peel(id, Time.GetLocalNow());
        SaveNow();
        Leave(id, MotionKind.Peel);
    }

    public void Restore(Guid id)
    {
        var note = Book.Restore(id, Time.GetLocalNow());
        SaveNow();
        if (note is not null) Call([note]);
    }

    /// <summary>隠れていれば出し、見えていれば手前に出して、入力できるようにする。</summary>
    /// <param name="from">一覧から開いたときの一覧。続けて隠すか剥がすと、ここへ戻る。</param>
    public void Reveal(Guid id, Window? from = null)
    {
        BringUp(id);
        _cameFrom = from is null ? null : (id, from);
    }

    void BringUp(Guid id)
    {
        if (_windows.TryGetValue(id, out var open))
        {
            Platform.TakeFocus(open);
            return;
        }
        Book.SetHidden(id, false);
        SaveNow();
        if (Book.Find(id) is not { PeeledAt: null } note) return;
        Call([note]);
        Platform.TakeFocus(_windows[id]);
    }

    /// <summary>フォーカスを移さずに出す。</summary>
    public void Show(Guid id)
    {
        Book.SetHidden(id, false);
        SaveNow();
        if (Book.Find(id) is { PeeledAt: null } note) Call([note]);
    }

    /// <summary>隠した付箋を順にめくっている途中。<see cref="Shown"/> は、読むだけのつもりでいま出している1枚。</summary>
    sealed record Leafing(IReadOnlyList<Guid> Order, Guid Shown);

    /// <summary>最後に使った付箋へ移る。すでにそこにいるなら、隠した付箋を新しい順に1枚ずつ出す。</summary>
    public void FocusLast()
    {
        if (Book.LastUsed() is not { } last) { NewNote(); return; }
        var writing = Writing;
        if (_leafing is { } now && writing == now.Shown) LeafOn(now.Order, now.Shown);
        else if (writing != last.Id && last.IsHidden) LeafTo(last.Id, HiddenOnes(), null);
        else if (writing != last.Id) Reveal(last.Id);
        else LeafOn(HiddenOnes(), null);
    }

    IReadOnlyList<Guid> HiddenOnes() => [.. Book.Notes.Where(n => n.IsHidden).Select(n => n.Id)];

    void LeafOn(IReadOnlyList<Guid> order, Guid? shown)
    {
        var at = shown is { } s ? order.ToList().IndexOf(s) : -1;
        var next = Enumerable.Range(1, order.Count).Select(i => order[(at + i) % order.Count])
            .FirstOrDefault(id => Book.Find(id) is { PeeledAt: null, IsHidden: true });
        if (next != default) LeafTo(next, order, shown);
    }

    void LeafTo(Guid next, IReadOnlyList<Guid> order, Guid? passed)
    {
        // 先に次を手前へ出す。通り過ぎた1枚を先にしまうと、フォーカスが一度ほかのアプリへ移る
        _leafing = new(order, next);
        Reveal(next);
        if (passed is not { } id) return;
        Book.SetHidden(id, true);
        SaveNow();
        _bookmarks.Refresh();
        Leave(id, MotionKind.Hide, returnsFocus: false);
    }

    /// <summary>めくるのをやめ、いま出している1枚を「使った」ことにする。</summary>
    void StopLeafing(Guid id)
    {
        if (_leafing?.Shown != id) return;
        _leafing = null;
        Book.Touch(id);
    }

    public void FocusNext(Guid from, bool backwards)
    {
        if (Book.NextVisible(from, backwards) is { } note) Reveal(note.Id);
    }

    public void ToggleAll()
    {
        if (Book.Notes.Count == 0) return;
        var hidden = Book.ToggleAll();
        SaveNow();
        if (!hidden) { Call(Book.Notes); return; }
        _bookmarks.Refresh();
        var wasWriting = Writing is not null;
        Fly([.. _windows.Values.Select(w => (w, MotionKind.Hide))]);
        _windows.Clear();
        _cameFrom = null;
        if (wasWriting) Platform.ReturnFocus();
    }

    public void ShowAll()
    {
        var hidden = Book.Notes.Where(n => n.IsHidden).ToList();
        foreach (var n in hidden) Book.SetHidden(n.Id, false);
        SaveNow();
        Call(hidden);
    }

    public void DeleteForever(Guid id)
    {
        Book.DeleteForever(id);
        SaveNow();
    }

    public void EmptyTrash()
    {
        Book.EmptyTrash();
        SaveNow();
    }

    /// <summary>付箋のウィンドウではないもの（一覧の中の紙など）を、同じ動きで飛ばす。</summary>
    public void Fling(PaperSprite sprite, MotionKind kind, PixelPoint origin, double scale)
    {
        if (Platform.ReduceMotion) sprite.Dispose();
        else _stage.Play([new(sprite, kind, origin, scale, TimeSpan.Zero, default, null, null)]);
    }

    public void SetText(Guid id, string text)
    {
        StopLeafing(id);
        Book.SetText(id, text, Time.GetLocalNow());
    }
    public void SetPlace(Guid id, NotePlace place)
    {
        StopLeafing(id);
        Book.SetPlace(id, place);
    }

    /// <summary>
    /// 使う人が動かしたのではない、位置の変化。モニターを外すと Windows が付箋を別の画面へ寄せるので、
    /// その場所を覚えないよう、画面の構成が変わった直後と、覚えている場所の画面がない間は受け付けない。
    /// </summary>
    public void SettlePlace(Guid id, NotePlace place)
    {
        if (_disposed || Environment.TickCount64 - _screensChangedAt < 3000) return;
        if (Book.Find(id) is { } note && Placement.KeepReachable(note.Place, Screens()) == note.Place) Book.SetPlace(id, place);
    }

    void OnScreensChanged(object? sender, EventArgs e)
    {
        _screensChangedAt = Environment.TickCount64;
        foreach (var w in _windows.Values) w.LetGo();
        // Windows が付箋を寄せ終えてから、覚えている場所へ並べ直す
        DispatcherTimer.RunOnce(() =>
        {
            if (_disposed) return;
            var screens = Screens();
            foreach (var w in _windows.Values)
            {
                if (Book.Find(w.NoteId) is not { } note) continue;
                // 覚えている場所が見えないなら、いまの場所を基準にする。残った画面の付箋まで端へ寄せないため
                var from = Placement.KeepReachable(note.Place, screens) == note.Place ? note.Place : w.Place;
                var to = Placement.KeepReachable(from, screens);
                w.Position = new(to.X, to.Y);
            }
        }, TimeSpan.FromSeconds(1));
    }

    // めくって通り過ぎるだけの付箋まで「使った」ことにすると、次にめくる順番が入れ替わってしまう
    public void Touch(Guid id)
    {
        if (_leafing?.Shown != id) Book.Touch(id);
    }

    public void OnLeft(Guid id) => StopLeafing(id);

    public void SetPaper(Guid id, string key)
    {
        StopLeafing(id);
        Book.SetPaper(id, key);
        SaveNow();
        if (_windows.TryGetValue(id, out var window)) window.SetPaper(key);
    }

    public void SaveNow() => _saver.Flush();

    /// <summary>頼まれてもう一度保存する。また失敗したら、必ずもう一度知らせる。</summary>
    public void RetrySave()
    {
        _saveTrouble = false;
        SaveNow();
        SaveSettings();
    }

    public void SaveSettings()
    {
        try { _settingsFile.Save(Settings); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log.Write("設定を保存できない", e);
            // 付箋を失うおそれのほうが重い。そのお知らせを、設定のお知らせで隠さない
            if (!_saveTrouble) SettingsNotSaved?.Invoke();
        }
    }

    public void PurgeTrash() => Book.PurgeExpired(Time.GetLocalNow(), Settings.TrashRetention.ToTimeSpan());

    void Call(IEnumerable<Note> notes)
    {
        var opened = notes.Where(n => !_windows.ContainsKey(n.Id)).ToList().Select(Open).ToList();
        Fly([.. opened.Select(w => (w, MotionKind.Call))]);
    }

    NoteWindow Open(Note note)
    {
        var reachable = Placement.KeepReachable(note.Place, Screens());
        // 寄せた場所は保存しない。外したモニターをつなぎ直したら、元の画面へ戻れるようにする
        var window = new NoteWindow(this, note with { Place = reachable });
        _windows[note.Id] = window;
        window.Closed += (_, _) => { if (_windows.GetValueOrDefault(window.NoteId) == window) _windows.Remove(window.NoteId); };
        window.ShowsPaper = false;
        window.Show();
        return window;
    }

    void Leave(Guid id, MotionKind kind, bool returnsFocus = true)
    {
        if (!_windows.Remove(id, out var window)) return;
        var wasActive = window.IsActive;
        var back = _cameFrom is { } from && from.Note == id && from.Window.IsVisible ? from.Window : null;
        if (returnsFocus) _cameFrom = null;
        Fly([(window, kind)]);
        if (!wasActive || !returnsFocus) return;
        if (back is not null) Platform.TakeFocus(back);
        else Platform.ReturnFocus();
    }

    void Fly(IReadOnlyList<(NoteWindow Window, MotionKind Kind)> items)
    {
        var flights = new List<Flight>();
        foreach (var (window, kind) in items)
        {
            var arriving = kind is MotionKind.Paste or MotionKind.Call;
            if (Platform.ReduceMotion)
            {
                if (arriving) window.ShowsPaper = true;
                else window.Close();
                continue;
            }
            window.UpdateLayout();
            flights.Add(new(window.TakeSprite(), kind, window.PaperOrigin, window.DesktopScaling, Stagger * flights.Count, Travel(window, kind),
                arriving ? null : window.Close, arriving ? window.ShowPaper : null));
        }
        _stage.Play(flights);
    }

    // 隠すときと戻すときは、しおりとの間を行き来する
    Vector Travel(NoteWindow window, MotionKind kind)
    {
        if (kind is not (MotionKind.Hide or MotionKind.Call) || _bookmarks.SpotOf(window.NoteId) is not { } spot) return default;
        var (from, scale, size) = (window.PaperOrigin, window.DesktopScaling, window.PaperSize);
        return new((spot.X - from.X) / scale - size.Width / 2, (spot.Y - from.Y) / scale - size.Height / 2);
    }

    IReadOnlyList<ScreenArea> Screens() => [.. _stage.Screens.All.Select(ToArea)];

    /// <summary>新しい付箋や一覧を出す画面。いま作業している画面にする。</summary>
    public ScreenArea ScreenForNew()
    {
        var all = _stage.Screens;
        var active = _windows.Values.FirstOrDefault(w => w.IsActive);
        var screen = (active is null ? null : all.ScreenFromWindow(active)) ?? (Platform.WorkingAt is { } at ? all.ScreenFromPoint(at) : null) ?? all.Primary ?? all.All.FirstOrDefault();
        return screen is null ? new(0, 0, 1280, 720, 1) : ToArea(screen);
    }

    static ScreenArea ToArea(Screen s) => new(s.WorkingArea.X, s.WorkingArea.Y, s.WorkingArea.Width, s.WorkingArea.Height, s.Scaling);

    public void Dispose()
    {
        _disposed = true;
        _stage.Screens.Changed -= OnScreensChanged;
        _purge.Stop();
        _bookmarks.Dispose();
        _saver.Dispose();
    }
}
