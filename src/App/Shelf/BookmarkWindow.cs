using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using WaftLeaf.App.Paper;
using WaftLeaf.Core;

namespace WaftLeaf.App.Shelf;

/// <summary>
/// 画面の端に並ぶしおり。カーソルを乗せるかキーを押すと札に伸び、クリックか Enter で付箋が元の場所へ戻る。
/// 透明な所もクリックを受けてしまうので、閉じている間はしおりの大きさまでウィンドウを縮める。
/// </summary>
public sealed class BookmarkWindow : Window
{
    const int Most = 5;
    const double Thin = 12, Long = 204, Row = 40, Gap = 4, Shade = 9, Above = 4, Foot = 34, Inset = 16;
    static readonly TimeSpan Stretch = TimeSpan.FromMilliseconds(170), Pause = TimeSpan.FromMilliseconds(80), Grace = TimeSpan.FromMilliseconds(420), Landing = TimeSpan.FromMilliseconds(230);

    readonly Desk _desk;
    readonly PixelRect _area;
    readonly double _scale;
    readonly bool _onRight;
    readonly StackPanel _rows = new() { Spacing = Gap };
    readonly Panel _root = new() { Background = Brushes.Transparent, HorizontalAlignment = HorizontalAlignment.Left };
    readonly StackPanel _foot = new() { Orientation = Orientation.Horizontal, Spacing = 6, Margin = new(8, 2) };
    readonly Button _more, _all, _search;
    readonly TextBlock _where = new() { FontSize = 10.5, VerticalAlignment = VerticalAlignment.Center };
    readonly Border _guide;
    readonly DispatcherTimer _timer = new();
    readonly HashSet<Guid> _known = [];
    IReadOnlyList<Note> _notes = [];
    double? _grab;
    PixelPoint _grabbedAt;
    bool _open, _dragging, _shown;
    Guid? _picked;
    int _from;

    public BookmarkWindow(Desk desk, PixelRect area, double scale, bool onRight, Action<BookmarkWindow, int> passed, Action cancelled)
    {
        (_desk, _area, _scale, _onRight) = (desk, area, scale, onRight);
        Title = "WaftLeaf しおり";
        WindowDecorations = WindowDecorations.None;
        CanResize = false;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        Background = Brushes.Transparent;
        TransparencyLevelHint = [WindowTransparencyLevel.Transparent];
        WindowStartupLocation = WindowStartupLocation.Manual;
        RequestedThemeVariant = desk.IsDark ? ThemeVariant.Dark : ThemeVariant.Light;
        desk.Platform.MakeNote(this, takesFocus: false);

        _more = new() { Classes = { "primary" }, Focusable = false, Height = 22, Padding = new(7, 0), FontSize = 10.5, CornerRadius = Rounded(10), HorizontalAlignment = Edge };
        _all = Foottool("すべて戻す", "primary", desk.ShowAll);
        _search = Foottool("一覧で探す", "plain", desk.AskBoard);
        _more.Click += (_, _) => desk.AskBoard();
        _guide = new() { Height = 26, Padding = new(10, 0), CornerRadius = Rounded(10), BorderThickness = new(1), IsVisible = false, Child = _where };
        _guide.Bind(Border.BackgroundProperty, this.GetResourceObservable("Field"));
        _guide.Bind(Border.BorderBrushProperty, this.GetResourceObservable("Frame"));
        _where.Bind(TextBlock.ForegroundProperty, this.GetResourceObservable("Text1"));
        _foot.Children.AddRange([_all, _search, _guide]);
        _rows.HorizontalAlignment = _foot.HorizontalAlignment = Edge;
        _root.Children.Add(_rows);
        _rows.Margin = new(0, Above, 0, 0);
        Content = _root;

        _root.PointerEntered += (_, _) => { if (!_open) After(Pause, Open); else _timer.Stop(); };
        _root.PointerExited += (_, _) => { if (_open) After(Grace, Fold); else _timer.Stop(); };
        _timer.Tick += (_, _) => { _timer.Stop(); _then?.Invoke(); };
        AddHandler(PointerPressedEvent, OnPressed, RoutingStrategies.Tunnel);
        AddHandler(PointerMovedEvent, OnMoved, RoutingStrategies.Tunnel);
        AddHandler(PointerReleasedEvent, OnReleased, RoutingStrategies.Tunnel);
        AddHandler(KeyDownEvent, OnKey, RoutingStrategies.Tunnel);
        Deactivated += (_, _) => StopPicking();
        // 選んでいる間に Alt+F4 を押されても、しおりは消さない
        Closing += (_, e) =>
        {
            if (e.IsProgrammatic || e.CloseReason != WindowCloseReason.WindowClosing) return;
            e.Cancel = true;
            Dispatcher.UIThread.Post(cancelled);
        };
        (_passed, _cancelled) = (passed, cancelled);
    }

    readonly Action<BookmarkWindow, int> _passed;
    readonly Action _cancelled;

    Action? _then;

    public bool IsOpen => _open;
    public bool IsPicking => _picked is not null;
    public Guid? Picked => _picked;
    public bool Has(Guid id) => _notes.Any(n => n.Id == id);
    public bool IsOn(ScreenArea screen) => (_area.X, _area.Y) == (screen.X, screen.Y);

    /// <summary>キーボードで選び始める。</summary>
    public void Pick(bool fromEnd = false)
    {
        _timer.Stop();
        var started = !IsPicking;
        _picked = (fromEnd ? _notes[^1] : _notes[0]).Id;
        if (!IsVisible) Show();
        Open();
        Mark();
        if (!started) return;
        _desk.Platform.TakeFocus(this);
        FocusPicked();
    }

    public void StopPicking()
    {
        if (!IsPicking) return;
        _picked = null;
        // 残しておくと、やめた後の Enter で付箋が出てしまう
        FocusManager?.Focus(null);
        if (_from > 0) { _from = 0; Build(); }
        ShowFoot();
        Reach();
        Fold();
    }

    void OnKey(object? sender, KeyEventArgs e)
    {
        if (_picked is not { } picked || e.KeyModifiers is not (KeyModifiers.None or KeyModifiers.Shift)) return;
        var at = IndexOf(picked);
        switch (e.Key)
        {
            case Key.Enter: StopPicking(); _desk.Reveal(picked); break;
            case Key.Escape: _cancelled(); break;
            case Key.Up or Key.Down or Key.Tab:
                var to = at + (e.Key == Key.Up || (e.Key == Key.Tab && e.KeyModifiers == KeyModifiers.Shift) ? -1 : 1);
                if (to < 0 || to >= _notes.Count) _passed(this, to - at);
                else { _picked = _notes[to].Id; Mark(); }
                break;
            case Key.Home: _picked = _notes[0].Id; Mark(); break;
            case Key.End: _picked = _notes[^1].Id; Mark(); break;
            default: return;
        }
        e.Handled = true;
    }

    int IndexOf(Guid id) => _notes.TakeWhile(n => n.Id != id).Count();

    /// <summary>選んでいる札だけを前へ出す。並びきらない分は、送って見せる。</summary>
    void Mark()
    {
        var at = IndexOf(_picked!.Value);
        var from = Math.Clamp(_from, Math.Max(0, at - Most + 1), at);
        if (from != _from) { _from = from; Build(); }
        _where.Text = $"{(_notes.Count > Most ? $"{at + 1}/{_notes.Count}   " : "")}↑↓ 選ぶ   Enter 出す";
        ShowFoot();
        Reach();
        FocusPicked();
    }

    void FocusPicked() => _rows.Children.OfType<Button>().FirstOrDefault(b => b.Tag is Guid id && id == _picked)?.Focus();

    void ShowFoot()
    {
        _guide.IsVisible = IsPicking;
        _search.IsVisible = !IsPicking;
        _all.IsVisible = !IsPicking && _notes.Count > 1;
    }

    // 暗い紙どうしは明るさの差が小さいので、選んでいる札は縁の色でも分かるようにする
    void Edging(Button slip, Guid id)
    {
        var picked = id == _picked;
        // 選んでいないときにフォーカスを受けると、書いている付箋から打鍵を奪ってしまう
        slip.Focusable = IsPicking;
        var line = picked ? 2 : 1;
        slip.BorderThickness = _onRight ? new(line, line, 0, line) : new(0, line, line, line);
        slip.BorderBrush = picked && _notes.FirstOrDefault(n => n.Id == id) is { } note ? new SolidColorBrush(Papers.Get(note.Paper).Tone(_desk.IsDark).Rib)
            : SolidColorBrush.Parse(_desk.IsDark ? "#52F4F4F0" : "#571D2C1A");
    }

    double WidthOf(Guid id) => !_open ? Thin : IsPicking && id != _picked ? Long - Inset : Long;

    HorizontalAlignment Edge => _onRight ? HorizontalAlignment.Right : HorizontalAlignment.Left;
    // 画面の端に付いている側は角を丸めない
    CornerRadius Rounded(double leaf) => _onRight ? new(4, 0, 0, leaf) : new(0, 4, leaf, 0);

    void After(TimeSpan wait, Action then)
    {
        _timer.Stop();
        (_timer.Interval, _then) = (wait, then);
        _timer.Start();
    }

    static Button Foottool(string text, string kind, Action run)
    {
        var b = new Button { Classes = { kind }, Content = text, Focusable = false, Height = 26, FontSize = 11, Padding = new(9, 0) };
        b.Click += (_, _) => run();
        return b;
    }

    public void Show(IReadOnlyList<Note> notes)
    {
        if (!notes.Select(Look).SequenceEqual(_notes.Select(Look))) { _notes = notes; Build(); }
        Fit();
        if (_shown) return;
        _shown = true;
        // 全画面のゲームが画面の設定を変えて作り直されたときに、手前へ割り込まない
        if (!_desk.Platform.IsQuiet) Show();
    }

    static (Guid, string, string) Look(Note n) => (n.Id, n.Paper, n.Text);

    /// <summary>全画面のアプリを使っている間だけ引っ込める。</summary>
    public void Withdraw(bool quiet)
    {
        if (quiet == !IsVisible || (quiet && IsPicking)) return;
        if (quiet) Hide();
        else Show();
    }

    public PixelPoint SpotOf(Guid id)
    {
        var i = Math.Max(0, IndexOf(id) - _from);
        return new(_onRight ? _area.Right - (int)(Thin / 2 * _scale) : _area.X + (int)(Thin / 2 * _scale), Top + (int)((Above + Math.Min(i, Most) * (Row + Gap) + Row / 2) * _scale));
    }

    void Build()
    {
        if (_picked is { } picked && !Has(picked)) _picked = _notes[0].Id;
        _rows.Children.Clear();
        foreach (var note in _notes.Skip(_from).Take(Most)) _rows.Children.Add(Slip(note));
        var rest = _notes.Count - Most;
        _more.Content = $"+{rest}";
        AutomationProperties.SetName(_more, $"ほか{rest}枚を一覧で探す");
        ShowFoot();
        if (_open) _rows.Children.Add(_foot);
        else if (rest > 0) _rows.Children.Add(_more);
        _known.Clear();
        _known.UnionWith(_notes.Select(n => n.Id));
    }

    Button Slip(Note note)
    {
        var tone = Papers.Get(note.Paper).Tone(_desk.IsDark);
        var (title, body) = NoteText.Split(note.Text.Length > 200 ? note.Text[..200] : note.Text);
        if (title.Length == 0) title = "（白紙の付箋）";
        var text = new StackPanel
        {
            Width = Long - 26,
            // 札が短いときも、文字の始まりは欠けさせない
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            Opacity = _open ? 1 : 0,
            Children =
            {
                new TextBlock { Text = title, FontSize = 12, FontWeight = FontWeight.Bold, Foreground = new SolidColorBrush(tone.Ink), TextTrimming = TextTrimming.CharacterEllipsis },
                new TextBlock { Text = body.Length > 0 ? body.Split('\n')[0] : "元の場所へ戻す", FontSize = 10.5, FontWeight = FontWeight.Normal, Foreground = new SolidColorBrush(tone.Faint), TextTrimming = TextTrimming.CharacterEllipsis },
            },
        };
        var slip = new Button
        {
            Height = Row,
            Width = _known.Contains(note.Id) || _desk.Platform.ReduceMotion ? WidthOf(note.Id) : 0,
            Padding = new(14, 0, 0, 0),
            FocusAdorner = null,
            HorizontalAlignment = Edge,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            CornerRadius = Rounded(13),
            Background = new SolidColorBrush(tone.Front),
            Content = new Border { ClipToBounds = true, Child = text },
        };
        AutomationProperties.SetName(slip, $"隠した付箋を戻す: {title}");
        slip.Tag = note.Id;
        Edging(slip, note.Id);
        slip.Click += (_, _) => _desk.Reveal(note.Id);
        if (!_desk.Platform.ReduceMotion)
        {
            slip.Transitions = [new DoubleTransition { Property = WidthProperty, Duration = Stretch, Easing = new CubicEaseOut() }];
            text.Transitions = [new DoubleTransition { Property = OpacityProperty, Duration = Stretch }];
            // 飛んできた紙が着くのに合わせて、端から顔を出す
            if (!_known.Contains(note.Id)) DispatcherTimer.RunOnce(() => slip.Width = WidthOf(note.Id), Landing);
        }
        return slip;
    }

    void Open()
    {
        if (_open || _dragging) return;
        _open = true;
        Fit();
        _rows.Children.Remove(_more);
        _rows.Children.Add(_foot);
        Reach();
    }

    void Fold()
    {
        if (!_open || IsPicking || IsPointerOver) return;
        _open = false;
        _rows.Children.Remove(_foot);
        if (_notes.Count > Most) _rows.Children.Add(_more);
        Reach();
        // 縮み終わるまで、札が途中で切れないようにする
        if (_desk.Platform.ReduceMotion) Fit();
        else DispatcherTimer.RunOnce(Fit, Stretch);
    }

    void Reach()
    {
        foreach (var slip in _rows.Children.OfType<Button>().Where(b => b.Tag is Guid))
        {
            var id = (Guid)slip.Tag!;
            slip.Width = WidthOf(id);
            slip.Opacity = IsPicking && id != _picked ? 0.82 : 1;
            Edging(slip, id);
            ((Border)slip.Content!).Child!.Opacity = _open ? 1 : 0;
        }
    }

    double Tall
    {
        get
        {
            var rows = Math.Min(_notes.Count, Most);
            return Above + rows * (Row + Gap) + (_open ? Foot : _notes.Count > Most ? 22 : 0) + Shade;
        }
    }

    int Top
    {
        get
        {
            // 伸びたときの高さで決め、開いても閉じても場所が変わらないようにする
            var full = (Above + Math.Min(_notes.Count, Most) * (Row + Gap) + Foot + Shade) * _scale;
            var room = Math.Max(0, _area.Height - full);
            return _area.Y + (int)Math.Min(room, _area.Height * _desk.Settings.BookmarkHeight);
        }
    }

    void Fit()
    {
        var width = (_open ? Long : _notes.Count > Most ? 40 : Thin) + Shade;
        Position = new(_onRight ? _area.Right - (int)Math.Round(width * _scale) : _area.X, Top);
        // 中身の場所は、窓の実際の幅に頼らず決める
        _root.Width = width;
        Width = width;
        Height = Tall;
        // Windows は窓の幅を 32 より小さくさせない。余った透明な所がクリックを奪わないようにする
        _desk.Platform.ClipTo(this, PixelSize.FromSize(new(width, Tall), _scale));
    }

    void OnPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        _grab = e.GetPosition(this).Y;
        _grabbedAt = this.PointToScreen(e.GetPosition(this));
    }

    void OnMoved(object? sender, PointerEventArgs e)
    {
        if (_grab is not { } grab) return;
        var at = this.PointToScreen(e.GetPosition(this));
        if (!_dragging)
        {
            if (Math.Abs(at.Y - _grabbedAt.Y) < 6 * _scale) return;
            _dragging = true;
            // 札のボタンから指を離したことにして、放したときに「戻す」が働かないようにする
            e.Pointer.Capture(_root);
        }
        _desk.Settings.BookmarkHeight = Math.Clamp((at.Y - grab * _scale - _area.Y) / _area.Height, 0, 1);
        Position = new(Position.X, Top);
    }

    void OnReleased(object? sender, PointerReleasedEventArgs e)
    {
        _grab = null;
        if (!_dragging) return;
        _dragging = false;
        e.Pointer.Capture(null);
        e.Handled = true;
        _desk.SaveSettings();
        _desk.RefreshBookmarks();
    }
}
