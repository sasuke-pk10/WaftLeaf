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
/// 画面の端に並ぶしおり。カーソルを乗せると札に伸び、クリックで付箋が元の場所へ戻る。
/// 透明な所もクリックを受けてしまうので、閉じている間はしおりの大きさまでウィンドウを縮める。
/// </summary>
public sealed class BookmarkWindow : Window
{
    const int Most = 5;
    const double Thin = 12, Long = 204, Row = 40, Gap = 4, Shade = 9, Above = 4, Foot = 34;
    static readonly TimeSpan Stretch = TimeSpan.FromMilliseconds(170), Pause = TimeSpan.FromMilliseconds(80), Grace = TimeSpan.FromMilliseconds(420), Landing = TimeSpan.FromMilliseconds(230);

    readonly Desk _desk;
    readonly PixelRect _area;
    readonly double _scale;
    readonly bool _onRight;
    readonly StackPanel _rows = new() { Spacing = Gap };
    readonly Panel _root = new() { Background = Brushes.Transparent, HorizontalAlignment = HorizontalAlignment.Left };
    readonly StackPanel _foot = new() { Orientation = Orientation.Horizontal, Spacing = 6, Margin = new(8, 2) };
    readonly Button _more, _all, _search;
    readonly DispatcherTimer _timer = new();
    readonly HashSet<Guid> _known = [];
    IReadOnlyList<Note> _notes = [];
    double? _grab;
    PixelPoint _grabbedAt;
    bool _open, _dragging, _shown;

    public BookmarkWindow(Desk desk, PixelRect area, double scale, bool onRight)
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
        _foot.Children.AddRange([_all, _search]);
        _rows.HorizontalAlignment = _foot.HorizontalAlignment = Edge;
        _root.Children.Add(_rows);
        _rows.Margin = new(0, Above, 0, 0);
        Content = _root;

        _root.PointerEntered += (_, _) => { if (!_open) After(Pause, Open); else _timer.Stop(); };
        _root.PointerExited += (_, _) => { if (_open) After(Grace, Fold); else _timer.Stop(); };
        _timer.Tick += (_, _) => { _timer.Stop(); _then?.Invoke(); };
        // Windows は、出した瞬間の窓を指定より広く作ることがある。余った透明な所がクリックを奪うので、縮め直す
        Opened += (_, _) => Dispatcher.UIThread.Post(() =>
        {
            if (Math.Abs(ClientSize.Width - Width) < 1) return;
            var width = Width;
            Width = width + 1;
            Width = width;
        }, DispatcherPriority.Background);
        AddHandler(PointerPressedEvent, OnPressed, RoutingStrategies.Tunnel);
        AddHandler(PointerMovedEvent, OnMoved, RoutingStrategies.Tunnel);
        AddHandler(PointerReleasedEvent, OnReleased, RoutingStrategies.Tunnel);
    }

    Action? _then;

    public bool IsOpen => _open;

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
        if (quiet == !IsVisible) return;
        if (quiet) Hide();
        else Show();
    }

    public PixelPoint SpotOf(Guid id)
    {
        var i = _notes.TakeWhile(n => n.Id != id).Count();
        return new(_onRight ? _area.Right - (int)(Thin / 2 * _scale) : _area.X + (int)(Thin / 2 * _scale), Top + (int)((Above + Math.Min(i, Most) * (Row + Gap) + Row / 2) * _scale));
    }

    void Build()
    {
        _rows.Children.Clear();
        foreach (var note in _notes.Take(Most)) _rows.Children.Add(Slip(note));
        var rest = _notes.Count - Most;
        _more.Content = $"+{rest}";
        AutomationProperties.SetName(_more, $"ほか{rest}枚を一覧で探す");
        _all.IsVisible = _notes.Count > 1;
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
            VerticalAlignment = VerticalAlignment.Center,
            Opacity = _open ? 1 : 0,
            Children =
            {
                new TextBlock { Text = title, FontSize = 12, FontWeight = FontWeight.Bold, Foreground = new SolidColorBrush(tone.Ink), TextTrimming = TextTrimming.CharacterEllipsis },
                new TextBlock { Text = body.Length > 0 ? body.Split('\n')[0] : "クリックで戻す", FontSize = 10.5, FontWeight = FontWeight.Normal, Foreground = new SolidColorBrush(tone.Faint), TextTrimming = TextTrimming.CharacterEllipsis },
            },
        };
        var slip = new Button
        {
            Height = Row,
            Width = _known.Contains(note.Id) || _desk.Platform.ReduceMotion ? _open ? Long : Thin : 0,
            Padding = new(14, 0, 0, 0),
            Focusable = false,
            HorizontalAlignment = Edge,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            CornerRadius = Rounded(13),
            Background = new SolidColorBrush(tone.Front),
            BorderThickness = _onRight ? new(1, 1, 0, 1) : new(0, 1, 1, 1),
            BorderBrush = SolidColorBrush.Parse(_desk.IsDark ? "#52F4F4F0" : "#571D2C1A"),
            Content = new Border { ClipToBounds = true, Child = text },
        };
        AutomationProperties.SetName(slip, $"隠した付箋を戻す: {title}");
        slip.Tag = note.Id;
        slip.Click += (_, _) => _desk.Reveal(note.Id);
        if (!_desk.Platform.ReduceMotion)
        {
            slip.Transitions = [new DoubleTransition { Property = WidthProperty, Duration = Stretch, Easing = new CubicEaseOut() }];
            text.Transitions = [new DoubleTransition { Property = OpacityProperty, Duration = Stretch }];
            // 飛んできた紙が着くのに合わせて、端から顔を出す
            if (!_known.Contains(note.Id)) DispatcherTimer.RunOnce(() => slip.Width = _open ? Long : Thin, Landing);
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
        if (!_open || IsPointerOver) return;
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
            slip.Width = _open ? Long : Thin;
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
