using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using WaftLeaf.App.Paper;
using WaftLeaf.Core;

namespace WaftLeaf.App.Notes;

public partial class NoteWindow : Window
{
    public const double MinPaperWidth = 180, MinPaperHeight = 120;
    static readonly TimeSpan LiftTime = TimeSpan.FromMilliseconds(230);

    readonly Desk _desk;
    readonly Guid _id;
    PaperKind _kind;
    PaperTone _tone;
    PaperSprite? _lifted;
    readonly NotePlace _given;
    bool _confirming, _ready, _held, _settling;

    public NoteWindow(Desk desk, Note note)
    {
        (_desk, _id, _given) = (desk, note.Id, note.Place);
        _kind = Papers.Get(note.Paper);
        _tone = _kind.Tone(desk.IsDark);
        InitializeComponent();
        Root.Margin = new(Placement.FrameLeft, Placement.FrameTop, Placement.FrameLeft, 16);
        desk.Platform.MakeNote(this);

        var frame = ShadeSize;
        (MinWidth, MinHeight) = (MinPaperWidth + frame.Width, MinPaperHeight + frame.Height);
        (Width, Height) = (note.Place.Width + frame.Width, note.Place.Height + frame.Height);
        Position = new(note.Place.X, note.Place.Y);
        Editor.Text = note.Text;
        BuildSwatches();
        ApplyPaper();
        ApplyHotkeys();

        // TextChanged は一拍遅れて届く。その間に閉じても文字を失わないよう、変わった瞬間に受け取る
        Editor.PropertyChanged += (_, e) =>
        {
            if (e.Property != TextBox.TextProperty) return;
            ApplyWord();
            if (_ready) _desk.SetText(_id, Editor.Text ?? "");
        };
        ApplyWord();
        HideButton.Click += (_, _) => _desk.Hide(_id);
        PeelButton.Click += (_, _) => AskPeel();
        ConfirmYes.Click += (_, _) => _desk.Peel(_id);
        ConfirmNo.Click += (_, _) => CancelPeel();
        AddHandler(PointerPressedEvent, OnPressed, RoutingStrategies.Tunnel);
        AddHandler(PointerMovedEvent, OnMoved, RoutingStrategies.Tunnel);
        Grip.PointerPressed += (_, e) => { if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) { _held = true; BeginResizeDrag(WindowEdge.SouthEast, e); } };
        AddHandler(KeyDownEvent, OnKey, RoutingStrategies.Tunnel);
        PositionChanged += (_, _) => SavePlace();
        Paper.SizeChanged += (_, _) =>
        {
            ApplyShape();
            Hint.IsVisible = Paper.Bounds.Width >= 230;
            SavePlace();
        };
        Activated += (_, _) => { FocusText(); Classes.Add("writing"); _desk.Touch(_id); _desk.OnWritingChanged(); };
        Deactivated += (_, _) => { LetGo(); Classes.Remove("writing"); _desk.OnLeft(_id); _desk.SaveNow(); _desk.OnWritingChanged(); };
        // Alt+F4 などで閉じられたら、消えたように見えないよう、しおりにする
        Closing += (_, e) =>
        {
            if (e.IsProgrammatic || e.CloseReason != WindowCloseReason.WindowClosing) return;
            e.Cancel = true;
            // 閉じる処理の途中でもう一度閉じないよう、終わってから隠す
            Dispatcher.UIThread.Post(() => _desk.Hide(_id));
        };
        Closed += (_, _) => _ready = false;
        Opened += (_, _) => { _ready = true; Editor.CaretIndex = Editor.Text?.Length ?? 0; };
    }

    public Guid NoteId => _id;
    public bool IsConfirming => _confirming;

    Size ShadeSize => new(Root.Margin.Left + Root.Margin.Right, Root.Margin.Top + Root.Margin.Bottom);

    /// <summary>紙の左上（画面の座標）。影の余白は含まない。</summary>
    public PixelPoint PaperOrigin => Position + new PixelVector((int)Math.Round(Root.Margin.Left * DesktopScaling), (int)Math.Round(Root.Margin.Top * DesktopScaling));

    public Size PaperSize => Paper.Bounds.Size;

    /// <summary>演出の間だけ本物を見えなくする。入力は受け続ける。</summary>
    public bool ShowsPaper { set => Root.Opacity = value ? 1 : 0; }

    /// <summary>本物を見せ、実際に画面へ出たところで知らせる。</summary>
    public void ShowPaper(Action shown)
    {
        ShowsPaper = true;
        // 1回目で描き始め、2回目の時点で画面に出ている
        RequestAnimationFrame(_ => RequestAnimationFrame(_ => shown()));
    }

    /// <summary>いまの見た目を写し取る。確認中なら、葉先が持ち上がった状態から続けられる絵を渡す。</summary>
    public PaperSprite TakeSprite()
    {
        if (_lifted is { } lifted)
        {
            _lifted = null;
            return lifted;
        }
        return Capture();
    }

    PaperSprite Capture()
    {
        // 操作の部品は紙に印刷されていないので、写し取る間だけ外す
        Control[] fittings = [Tools, Rib, Hint];
        foreach (var c in fittings) c.IsVisible = false;
        try { return PaperSprite.Capture(Paper, RenderScaling, Sheet.CornerRadius, _tone.Back); }
        finally { foreach (var c in fittings) c.IsVisible = true; }
    }

    public void FocusText()
    {
        if (!_confirming) Editor.Focus();
    }

    public void Write(string text)
    {
        Editor.Text = text;
        Editor.CaretIndex = text.Length;
    }

    public void SetPaper(string key)
    {
        _kind = Papers.Get(key);
        ApplyPaper();
    }

    public void AskPeel()
    {
        if (_confirming || IsComposing) return;
        _confirming = true;
        ConfirmNote.IsVisible = Paper.Bounds.Height >= 150;
        ConfirmNote.Text = $"{_desk.RetentionText}はゴミ箱に残り、元に戻せます";
        // 戻る動きの途中でもう一度開かれたときは、紙がまだ見えていないので、持っている絵を使う
        _lifted ??= Capture();
        Paper.Opacity = 0;
        Shade.IsVisible = false;
        Lift.IsVisible = true;
        Confirm.IsVisible = true;
        ConfirmYes.Focus();
        AnimateLift(0, Motion.Lifted.Lifted);
    }

    public void CancelPeel()
    {
        if (!_confirming) return;
        _confirming = false;
        Confirm.IsVisible = false;
        AnimateLift(Motion.Lifted.Lifted, 0, () =>
        {
            Paper.Opacity = 1;
            Shade.IsVisible = true;
            Lift.IsVisible = false;
            Lift.Set(null, default);
            _lifted?.Dispose();
            _lifted = null;
        });
        Editor.Focus();
    }

    void AnimateLift(float from, float to, Action? done = null)
    {
        var sprite = _lifted;
        var clock = Stopwatch.StartNew();
        void Step(TimeSpan _)
        {
            if (sprite is null || !ReferenceEquals(sprite, _lifted) || _confirming != to > 0) return;
            var t = _desk.Platform.ReduceMotion ? 1 : Math.Min(1, clock.Elapsed / LiftTime);
            // 行き過ぎてから戻る、葉先のしなり
            var e = to > from ? 1 + 2.1 * Math.Pow(t - 1, 3) + 1.1 * Math.Pow(t - 1, 2) : 1 - Math.Pow(1 - t, 3);
            Lift.Set(sprite, Motion.Lifted with { Lifted = (float)(from + (to - from) * e) });
            if (t < 1) RequestAnimationFrame(Step);
            else done?.Invoke();
        }
        Step(default);
    }

    // 変換を確定する Enter を「剥がす」と取り違えないよう、変換中は確認を開かない。
    bool IsComposing => Editor.GetVisualDescendants().OfType<TextPresenter>().Any(p => !string.IsNullOrEmpty(p.PreeditText));

    void OnKey(object? sender, KeyEventArgs e)
    {
        if (_confirming)
        {
            if (e.Key == Key.Enter && !ConfirmNo.IsFocused) _desk.Peel(_id);
            else if (e.Key is Key.Enter or Key.Escape) CancelPeel();
            else if (e.Key is Key.Tab or Key.Left or Key.Right or Key.Space) return;
            e.Handled = true;
            return;
        }
        e.Handled = RunHotkey(e) || (Editor.IsFocused && !IsComposing && HelpWriting(e));
    }

    bool RunHotkey(KeyEventArgs e)
    {
        if (KeyMap.ToHotkey(e) is not { } pressed) return false;
        var keys = _desk.Settings.Hotkeys;
        var next = keys[HotkeyAction.NextNote];
        if (pressed == keys[HotkeyAction.Hide]) _desk.Hide(_id);
        else if (pressed == keys[HotkeyAction.Peel]) AskPeel();
        else if (pressed == keys[HotkeyAction.NextPaper]) _desk.SetPaper(_id, Papers.After(_kind.Key).Key);
        else if (pressed == next) _desk.FocusNext(_id, false);
        else if (pressed == next with { Mods = next.Mods ^ KeyMods.Shift }) _desk.FocusNext(_id, true);
        else return false;
        return true;
    }

    /// <summary>箇条書きの続きや入れ子を、文字のまま整える。</summary>
    bool HelpWriting(KeyEventArgs e)
    {
        var text = Editor.Text ?? "";
        var (from, to) = (Math.Min(Editor.SelectionStart, Editor.SelectionEnd), Math.Max(Editor.SelectionStart, Editor.SelectionEnd));
        if (from == to && Application.Current?.PlatformSettings?.HotkeyConfiguration.Copy.Any(g => g.Matches(e)) == true) return CopyAll(text);
        var edit = (e.Key, e.KeyModifiers) switch
        {
            (Key.Enter, KeyModifiers.None) => ListEdit.Enter(text, from, to, Editor.NewLine),
            (Key.Enter, KeyModifiers.Control) => ListEdit.Check(text, from, to, Editor.NewLine),
            (Key.Tab, KeyModifiers.None) => ListEdit.Shift(text, from, to, false, Editor.NewLine),
            (Key.Tab, KeyModifiers.Shift) => ListEdit.Shift(text, from, to, true, Editor.NewLine),
            (Key.L, KeyModifiers.Control) => ListEdit.Cycle(text, from, to, Editor.NewLine),
            _ => null,
        };
        if (edit is null) return false;
        if (edit.Apply(text) != text)
        {
            // まとめて置き換えると、Ctrl+Z の1回で元に戻せる
            (Editor.SelectionStart, Editor.SelectionEnd) = (edit.From, edit.To);
            Editor.SelectedText = edit.Insert;
        }
        (Editor.SelectionStart, Editor.SelectionEnd) = (edit.SelectFrom, edit.SelectTo);
        return true;
    }

    // 選ばずにコピーしたら、付箋を丸ごと写す
    bool CopyAll(string text)
    {
        if (text.Length == 0 || Clipboard is not { } clipboard) return false;
        _ = Copy();
        return true;

        async Task Copy()
        {
            try
            {
                await clipboard.SetTextAsync(text);
                Say("全文をコピーしました");
            }
            catch (Exception e)
            {
                // ほかのアプリがクリップボードを使っている間は、書き込めないことがある
                Log.Write("コピーできない", e);
                Say("コピーできませんでした");
            }
        }
    }

    /// <summary>右下の案内を、少しの間だけ別の言葉にする。</summary>
    void Say(string words)
    {
        (Hint.Text, Hint.IsVisible) = (words, true);
        DispatcherTimer.RunOnce(() =>
        {
            if (Hint.Text != words) return;
            ApplyHotkeys();
            Hint.IsVisible = Paper.Bounds.Width >= 230;
        }, TimeSpan.FromSeconds(1.6));
    }

    PointerPressedEventArgs? _grab;

    void OnPressed(object? sender, PointerPressedEventArgs e) =>
        _grab = e.GetCurrentPoint(this).Properties.IsLeftButtonPressed && !_confirming && Handle.Bounds.Contains(e.GetPosition(Handle)) ? e : null;

    // 上の帯は狭く、色やボタンで埋まっている。その上から引いても動かせるよう、動いた時点で「つかんだ」とみなす
    void OnMoved(object? sender, PointerEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) { (_grab, _held) = (null, false); return; }
        if (_grab is not { } grab) return;
        var moved = e.GetPosition(this) - grab.GetPosition(this);
        if (Math.Abs(moved.X) + Math.Abs(moved.Y) < 4) return;
        _grab = null;
        e.Pointer.Capture(null);
        // 動いたと分かるまでにカーソルが進んだ分を詰める。詰めないと、つかんだ所より後ろを付いてくる
        _held = true;
        Position += PixelPoint.FromPoint(new(moved.X, moved.Y), DesktopScaling);
        BeginMoveDrag(grab);
    }

    /// <summary>つかんでいないことにする。タッチでは、指を離したことが届かない場合がある。</summary>
    public void LetGo() => _held = false;

    // 使う人がつかんで動かしている間は、その場で保存する。それ以外の変化は、落ち着いてから確かめる
    void SavePlace()
    {
        if (!_ready) return;
        if (_held) { _desk.SetPlace(_id, Place); return; }
        if (_settling) return;
        _settling = true;
        DispatcherTimer.RunOnce(() =>
        {
            _settling = false;
            if (_ready && Moved(Place)) _desk.SettlePlace(_id, Place);
        }, TimeSpan.FromMilliseconds(500));
    }

    public NotePlace Place => new(Position.X, Position.Y, Paper.Bounds.Width, Paper.Bounds.Height);

    // 開いたときに寄せた場所のままなら、動かしていない
    bool Moved(NotePlace now) => now.X != _given.X || now.Y != _given.Y || Math.Abs(now.Width - _given.Width) > 1 || Math.Abs(now.Height - _given.Height) > 1;

    void BuildSwatches()
    {
        foreach (var kind in Papers.All)
        {
            var dot = new Button { Classes = { "swatch" }, Focusable = false, Tag = kind };
            ToolTip.SetTip(dot, kind.Name);
            Avalonia.Automation.AutomationProperties.SetName(dot, $"紙の色: {kind.Name}");
            dot.Click += (_, _) => _desk.SetPaper(_id, kind.Key);
            Swatches.Children.Add(dot);
        }
    }

    public void ApplyHotkeys()
    {
        var keys = _desk.Settings.Hotkeys;
        ToolTip.SetTip(HideButton, $"隠す ({keys[HotkeyAction.Hide]})");
        ToolTip.SetTip(PeelButton, $"剥がす ({keys[HotkeyAction.Peel]})");
        Hint.Text = $"{keys[HotkeyAction.Hide]} 隠す · {keys[HotkeyAction.Peel]} 剥がす";
    }

    public void ApplyPaper()
    {
        _tone = _kind.Tone(_desk.IsDark);
        RequestedThemeVariant = _desk.IsDark ? ThemeVariant.Dark : ThemeVariant.Light;
        Sheet.Background = new SolidColorBrush(_tone.Front);
        Sheet.BorderBrush = new SolidColorBrush(_tone.Edge);
        Resources["Ink"] = new SolidColorBrush(_tone.Ink);
        Resources["Faint"] = new SolidColorBrush(_tone.Faint);
        Resources["Rib"] = new SolidColorBrush(_tone.Rib);
        // 印と同じ色で塗りつぶすと、選んだときに印が見えなくなる
        Resources["Selection"] = new SolidColorBrush(_tone.Rib, 0.28);
        foreach (var dot in Swatches.Children.OfType<Button>())
        {
            var kind = (PaperKind)dot.Tag!;
            dot.Background = new SolidColorBrush(kind.Tone(_desk.IsDark).Front);
            dot.BorderBrush = new SolidColorBrush(kind.Tone(_desk.IsDark).Edge);
            dot.Classes.Set("chosen", kind == _kind);
        }
        ApplyShape();
    }

    // 1語だけの付箋は、離れていても読めるよう大きく見せる。書いている間に大きさが変わると邪魔なので、離れてから変える
    void ApplyWord() => Editor.Classes.Set("word", NoteText.IsWord(Editor.Text ?? ""));

    void ApplyShape()
    {
        var corners = LeafShape.For(Paper.Bounds.Width, Paper.Bounds.Height);
        Sheet.CornerRadius = Shade.CornerRadius = corners;
        Shade.BoxShadow = BoxShadows.Parse(_desk.IsDark ? "0 1 3 0 #66000000, 0 4 10 0 #59000000" : "0 1 3 0 #331A241E, 0 4 10 0 #2B1A241E");
    }
}
