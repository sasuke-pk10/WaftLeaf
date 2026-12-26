using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using WaftLeaf.App.Paper;
using WaftLeaf.Core;
using Path = Avalonia.Controls.Shapes.Path;

namespace WaftLeaf.App.Board;

public enum BoardTab { Notes, Trash, Settings }

public partial class BoardWindow : Window
{
    enum Order { Used, Created, Color }

    readonly Shell _shell;
    readonly Desk _desk;
    readonly CardList _notes = new(2), _trash = new(1);
    readonly SettingsPage _settings;
    readonly DispatcherTimer _clock;
    BoardTab _tab;
    Order _order;
    bool _refreshQueued, _askingEmpty;
    Action? _emptyAction, _emptyLink;

    /// <summary>その画面の中央に、小さい画面や拡大表示でも上下が切れない大きさで開く。</summary>
    public void FitTo(ScreenArea screen)
    {
        var room = screen.Height / screen.Scale;
        MinHeight = Math.Min(MinHeight, room);
        Height = Math.Min(Height, room);
        Position = new(screen.X + (int)((screen.Width - Width * screen.Scale) / 2), screen.Y + (int)((screen.Height - Height * screen.Scale) / 2));
    }

    public BoardWindow(Shell shell)
    {
        (_shell, _desk) = (shell, shell.Desk);
        InitializeComponent();
        _settings = new(shell);
        NotesHost.Children.Add(_notes);
        TrashHost.Children.Add(_trash);
        SettingsHost.Children.Add(_settings);
        ApplyBrightness();
        Refresh();
        ShowTab();

        NotesTab.IsCheckedChanged += (_, _) => { if (NotesTab.IsChecked == true) Tab = BoardTab.Notes; };
        TrashTab.IsCheckedChanged += (_, _) => { if (TrashTab.IsChecked == true) Tab = BoardTab.Trash; };
        SettingsTab.IsCheckedChanged += (_, _) => { if (SettingsTab.IsChecked == true) Tab = BoardTab.Settings; };
        TitleBar.PointerPressed += (_, e) => { if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) BeginMoveDrag(e); };
        MinimizeButton.Click += (_, _) => WindowState = WindowState.Minimized;
        CloseButton.Click += (_, _) => { Close(); _desk.Platform.ReturnFocus(); };
        Search.TextChanged += (_, _) => { Refresh(); _notes.SelectFirst(); };
        Search.GotFocus += (_, _) => SearchField.Bind(Border.BorderBrushProperty, this.GetResourceObservable("LeafText"));
        Search.LostFocus += (_, _) => SearchField.BorderBrush = Brushes.Transparent;
        ClearSearch.Click += (_, _) => ClearAndFocus();
        NewButton.Click += (_, _) => _desk.NewNote();
        SortButton.Click += (_, _) => { _order = (Order)(((int)_order + 1) % 3); Refresh(); };
        EmptyTrashButton.Click += (_, _) => AskEmpty(true);
        EmptyTrashConfirm.Click += (_, _) => { _desk.EmptyTrash(); AskEmpty(false); };
        EmptyTrashCancel.Click += (_, _) => AskEmpty(false);
        EmptyAction.Click += (_, _) => _emptyAction?.Invoke();
        EmptyLink.Click += (_, _) => _emptyLink?.Invoke();

        _notes.Opened += n => _desk.Reveal(n.Id, this);
        _notes.Toggled += n => { if (n.IsHidden) _desk.Show(n.Id); else _desk.Hide(n.Id); };
        _notes.Removed += (n, view) => { Fling(view, MotionKind.Peel); _desk.Peel(n.Id); };
        _trash.Opened += n => _desk.Restore(n.Id);
        _trash.Removed += (n, view) => { Fling(view, MotionKind.Hide); _desk.DeleteForever(n.Id); };

        AddHandler(KeyDownEvent, OnKey, RoutingStrategies.Tunnel);
        Edge.PointerMoved += (_, e) => Edge.Cursor = EdgeAt(e) is { } edge ? new Cursor(CursorFor(edge)) : null;
        Edge.PointerPressed += (_, e) => { if (EdgeAt(e) is { } edge) BeginResizeDrag(edge, e); };

        _clock = new(TimeSpan.FromSeconds(20), DispatcherPriority.Background, (_, _) => Refresh());
        _clock.Start();
        _desk.Book.Changed += QueueRefresh;
        _desk.WritingChanged += QueueRefresh;
        _desk.BrightnessChanged += ApplyBrightness;
        _shell.HotkeysChanged += QueueRefresh;
        _shell.Updates.Changed += _settings.RefreshUpdate;
        Closed += (_, _) =>
        {
            _clock.Stop();
            _desk.Book.Changed -= QueueRefresh;
            _desk.WritingChanged -= QueueRefresh;
            _desk.BrightnessChanged -= ApplyBrightness;
            _shell.HotkeysChanged -= QueueRefresh;
            _shell.Updates.Changed -= _settings.RefreshUpdate;
        };
        // 使っていない間に並びが変わると、選んでいた紙がフォーカスを失う。戻ってすぐキーで続けられるようにする
        Activated += (_, _) => Dispatcher.UIThread.Post(() =>
        {
            if (FocusManager?.GetFocusedElement() is not Visual focused || !this.IsVisualAncestorOf(focused)) FocusPage();
        }, DispatcherPriority.Background);
        Opened += (_, _) =>
        {
            Frame.Classes.Add("arrived");
            FocusPage();
        };
    }

    public CardList Cards => _tab == BoardTab.Trash ? _trash : _notes;
    public SettingsPage Settings => _settings;

    public BoardTab Tab
    {
        get => _tab;
        set
        {
            if (_tab == value) return;
            _tab = value;
            ShowTab();
            FocusPage();
        }
    }

    void ShowTab()
    {
        _askingEmpty = false;
        (NotesTab.IsChecked, TrashTab.IsChecked, SettingsTab.IsChecked) = (_tab == BoardTab.Notes, _tab == BoardTab.Trash, _tab == BoardTab.Settings);
        (NotesPage.IsVisible, TrashPage.IsVisible, SettingsHost.IsVisible) = (_tab == BoardTab.Notes, _tab == BoardTab.Trash, _tab == BoardTab.Settings);
        Refresh();
    }

    void FocusPage()
    {
        if (_tab == BoardTab.Settings) SettingsTab.Focus();
        else if (Cards.Count > 0) Dispatcher.UIThread.Post(() => Cards.FocusSelected());
        else if (EmptyAction.IsVisible) EmptyAction.Focus();
        else TrashTab.Focus();
    }

    // 1文字打つたびに知らせが来るので、まとめて1回にする
    void QueueRefresh()
    {
        if (_refreshQueued) return;
        _refreshQueued = true;
        Dispatcher.UIThread.Post(() => { _refreshQueued = false; Refresh(); }, DispatcherPriority.Background);
    }

    void Refresh()
    {
        var hadFocus = Cards.IsKeyboardFocusWithin;
        var now = _desk.Time.GetLocalNow();
        var keep = _desk.Settings.TrashRetention.ToTimeSpan();
        var (all, trash) = (_desk.Book.Notes, _desk.Book.Trash);
        var query = Search.Text ?? "";
        IEnumerable<Note> found = all.Where(n => NoteText.Matches(n.Text, query));
        found = _order switch
        {
            Order.Created => found.OrderByDescending(n => n.CreatedAt),
            Order.Color => found.OrderBy(n => Papers.All.TakeWhile(p => p != Papers.Get(n.Paper)).Count()),
            _ => found,
        };
        _notes.Show([.. found], (m, n) => m.Update(n, Papers.Get(n.Paper).Tone(_desk.IsDark), NoteText.When(n.UpdatedAt, now), _desk.Writing == n.Id, 1, false));
        _trash.Show(trash, (m, n) =>
        {
            var left = keep - (now - n.PeeledAt!.Value);
            m.Update(n, Papers.Get(n.Paper).Tone(_desk.IsDark), NoteText.Remaining(left), false, left / keep, left < TimeSpan.FromHours(1));
        });

        NotesTab.Content = TabLabel("付箋", all.Count);
        TrashTab.Content = TabLabel("ゴミ箱", trash.Count);
        BoardKey.Text = _desk.Settings.Hotkeys[HotkeyAction.Board].ToString();
        SortButton.Content = _order switch { Order.Created => "作った順", Order.Color => "色ごと", _ => "使った順" };
        ClearSearch.IsVisible = query.Length > 0;
        SearchKey.IsVisible = query.Length == 0;
        SummaryRow.IsVisible = all.Count > 0;
        var hidden = all.Count(n => n.IsHidden);
        Summary.Text = query.Length > 0 ? $"{all.Count}枚のうち {_notes.Count}枚が見つかりました" : $"{all.Count}枚 · 表示中 {all.Count - hidden} · 非表示 {hidden}";
        TrashSummary.Text = _askingEmpty ? $"{trash.Count}枚を完全に消します。元に戻せません" : $"剥がした付箋は{_desk.RetentionText}ここに残ります";
        EmptyTrashButton.IsVisible = trash.Count > 0 && !_askingEmpty;
        EmptyTrashConfirm.IsVisible = EmptyTrashCancel.IsVisible = _askingEmpty;
        _settings.Refresh();
        // 選んでいた紙が最後の1枚だったときに、キーを受ける相手がいなくならないようにする
        if (hadFocus && _tab != BoardTab.Settings && Cards.Count == 0) Dispatcher.UIThread.Post(FocusPage);
        ShowEmpty(all.Count, trash.Count, query);
        ShowKeys();
    }

    static StackPanel TabLabel(string name, int count) => new()
    {
        Orientation = Avalonia.Layout.Orientation.Horizontal,
        Spacing = 6,
        Children = { new TextBlock { Text = name, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center }, new TextBlock { Classes = { "mono" }, Text = $"{count}", FontSize = 11, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center } },
    };

    void ShowEmpty(int notes, int trash, string query)
    {
        Empty.IsVisible = _tab != BoardTab.Settings && Cards.Count == 0;
        if (!Empty.IsVisible) return;
        if (_tab == BoardTab.Trash)
            Say("ゴミ箱は空です", $"剥がした付箋はここへ移り、{_desk.RetentionText}のうちは元の場所へ戻せます。", null, null, "保持時間を変える", () => Tab = BoardTab.Settings,
                "M18 30 C30 24 44 24 56 29 C64 32 72 31 76 26 M24 40 C36 36 48 36 60 40 M20 56 H72 C72 62 67 66 60 66 H32 C25 66 20 62 20 56 Z");
        else if (notes == 0)
            Say("まだ付箋がありません", $"思いついたことを、画面の隅へ留めておけます。どの画面からでも {_desk.Settings.Hotkeys[HotkeyAction.NewNote]} で出せます。", "最初の付箋を作る", () => _desk.NewNote(), null, null,
                "M36 14 L74 14 A3 3 0 0 1 77 17 L77 48 A18 18 0 0 1 59 66 L21 66 A3 3 0 0 1 18 63 L18 32 A18 18 0 0 1 36 14 Z M32 36 H56 M32 46 H48");
        else
        {
            var inTrash = _desk.Book.Trash.Count(n => NoteText.Matches(n.Text, query));
            Say("見つかりませんでした", $"「{query.Trim()}」を含む付箋はありません。", "検索をクリア  Esc", ClearAndFocus, inTrash > 0 ? $"ゴミ箱に {inTrash}枚あります" : null, () => Tab = BoardTab.Trash,
                "M39 43 A14 14 0 1 0 67 43 A14 14 0 1 0 39 43 M63.5 53.5 L73 63 M48 43 H58");
        }
    }

    void Say(string title, string body, string? action, Action? run, string? link, Action? follow, string art)
    {
        (EmptyTitle.Text, EmptyBody.Text, _emptyAction, _emptyLink) = (title, body, run, follow);
        (EmptyAction.IsVisible, EmptyAction.Content) = (action is not null, action);
        EmptyAction.Classes.Set("primary", _notes.Count == 0 && _desk.Book.Notes.Count == 0);
        EmptyAction.Classes.Set("plain", _desk.Book.Notes.Count > 0);
        (EmptyLink.IsVisible, EmptyLink.Content) = (link is not null, link);
        var path = new Path { Data = Geometry.Parse(art), StrokeThickness = 1.4, StrokeLineCap = PenLineCap.Round, StrokeJoin = PenLineJoin.Round, Opacity = 0.7 };
        path.Bind(Shape.StrokeProperty, this.GetResourceObservable("Text2"));
        EmptyArt.Children.Clear();
        EmptyArt.Children.Add(path);
    }

    void ShowKeys()
    {
        Keys.Inlines = [];
        if (_tab == BoardTab.Settings) { Keys.Inlines.Add(new Run($"WaftLeaf {SettingsPage.Version}   © 2026 paosuke-pk10")); return; }
        (string, string)[] keys = Cards.Count == 0 ? [("Esc", "閉じる")]
            : _tab == BoardTab.Notes ? [("↑↓←→", "選ぶ"), ("Enter", "開く"), ("Space", "隠す・出す"), ("Del", "剥がす")]
            : [("↑↓", "選ぶ"), ("Enter", "元に戻す"), ("Del", "完全に消す")];
        foreach (var (key, what) in keys)
        {
            Keys.Inlines.Add(new Run(key) { FontWeight = FontWeight.Bold });
            Keys.Inlines.Add(new Run($" {what}     "));
        }
    }

    void AskEmpty(bool asking)
    {
        _askingEmpty = asking;
        Refresh();
        if (asking) EmptyTrashCancel.Focus();
        else FocusPage();
    }

    void ClearAndFocus()
    {
        Search.Text = "";
        Search.Focus();
    }

    void Fling(CardView? view, MotionKind kind)
    {
        if (view is null) return;
        var (sprite, origin, scale) = view.TakeSprite();
        _desk.Fling(sprite, kind, origin, scale);
    }

    void OnKey(object? sender, KeyEventArgs e)
    {
        // 新しいショートカットを押してもらっている間は、どのキーも横取りしない
        if (_settings.IsListening) return;
        var ctrl = e.KeyModifiers == KeyModifiers.Control;
        if (e.Key == Key.F && ctrl) { Tab = BoardTab.Notes; Search.Focus(); Search.SelectAll(); }
        else if (e.Key == Key.Tab && e.KeyModifiers.HasFlag(KeyModifiers.Control)) Tab = (BoardTab)(((int)_tab + (e.KeyModifiers.HasFlag(KeyModifiers.Shift) ? 2 : 1)) % 3);
        else if (e.Key is Key.D1 or Key.D2 or Key.D3 && ctrl) Tab = (BoardTab)(e.Key - Key.D1);
        else if (Search.IsFocused && e.Key is Key.Down && _notes.Count > 0) _notes.FocusSelected();
        else if (Search.IsFocused && e.Key is Key.Enter && _notes.Selected is { } n && Search.Text?.Length > 0) _desk.Reveal(n.Id, this);
        else if (e.Key == Key.Escape && !Cards.IsAsking)
        {
            if (_askingEmpty) AskEmpty(false);
            else if (_tab == BoardTab.Notes && Search.Text?.Length > 0) ClearAndFocus();
            else { Close(); _desk.Platform.ReturnFocus(); }
        }
        else return;
        e.Handled = true;
    }

    void ApplyBrightness()
    {
        RequestedThemeVariant = _desk.IsDark ? ThemeVariant.Dark : ThemeVariant.Light;
        QueueRefresh();
    }

    WindowEdge? EdgeAt(PointerEventArgs e)
    {
        var p = e.GetPosition(Frame);
        var (w, h) = (Frame.Bounds.Width, Frame.Bounds.Height);
        const double corner = 16;
        if (p is { X: >= 0, Y: >= 0 } && p.X <= w && p.Y <= h) return null;
        var (left, right, top, bottom) = (p.X < corner, p.X > w - corner, p.Y < corner, p.Y > h - corner);
        return (left, right, top, bottom) switch
        {
            (true, _, true, _) => WindowEdge.NorthWest,
            (_, true, true, _) => WindowEdge.NorthEast,
            (true, _, _, true) => WindowEdge.SouthWest,
            (_, true, _, true) => WindowEdge.SouthEast,
            _ when p.X < 0 => WindowEdge.West,
            _ when p.X > w => WindowEdge.East,
            _ => p.Y < 0 ? WindowEdge.North : WindowEdge.South,
        };
    }

    static StandardCursorType CursorFor(WindowEdge edge) => edge switch
    {
        WindowEdge.NorthWest => StandardCursorType.TopLeftCorner,
        WindowEdge.NorthEast => StandardCursorType.TopRightCorner,
        WindowEdge.SouthWest => StandardCursorType.BottomLeftCorner,
        WindowEdge.SouthEast => StandardCursorType.BottomRightCorner,
        WindowEdge.West or WindowEdge.East => StandardCursorType.SizeWestEast,
        _ => StandardCursorType.SizeNorthSouth,
    };
}
