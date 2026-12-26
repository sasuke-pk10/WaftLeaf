using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using WaftLeaf.App.Notes;
using WaftLeaf.Core;
using Path = Avalonia.Controls.Shapes.Path;

namespace WaftLeaf.App.Guide;

/// <summary>
/// 初めて入れたときだけ出る案内。見本を見せ、本物の付箋で同じ操作ができたら次へ進む。
/// 付箋を隠すと元のアプリが前へ出るので、付箋と同じく常に手前に置き、押されてもフォーカスを奪わない。
/// </summary>
public partial class GuideWindow : Window
{
    const string Sample = "はじめての付箋";
    static readonly TimeSpan Praising = TimeSpan.FromMilliseconds(980);

    readonly Shell _shell;
    readonly Desk _desk;
    readonly Lesson _lesson;
    readonly ScreenArea _screen;
    bool _closed, _moved;
    PixelVector? _grab;
    Guid? _own;
    Window? _before;

    public GuideWindow(Shell shell)
    {
        (_shell, _desk) = (shell, shell.Desk);
        _lesson = new(_desk.Book);
        _screen = _desk.ScreenForNew();
        InitializeComponent();
        _desk.Platform.MakeNote(this, takesFocus: false);
        Sheet.Classes.Set("moves", !_desk.Platform.ReduceMotion);

        Act.Click += (_, _) => { if (_lesson.Step == LessonStep.Done) Finish(); else Do(); };
        // この場面だけを飛ばす。案内ごと終えるボタンは、押し間違えないよう離して置く
        Skip.Click += (_, _) => { _lesson.Next(); ShowStep(); };
        Quit.Click += (_, _) => Finish();
        Again.Click += (_, _) => Demo.Replay();
        Demo.OverChanged += ShowAgain;
        // Windows に動かしてもらうと、押しただけで案内がフォーカスを奪う。しおりと同じく自分で動かす
        Sheet.PointerPressed += (_, e) =>
        {
            if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
            _grab = this.PointToScreen(e.GetPosition(this)) - Position;
            e.Pointer.Capture(Sheet);
        };
        Sheet.PointerMoved += (_, e) =>
        {
            if (_grab is not { } grab) return;
            var to = this.PointToScreen(e.GetPosition(this)) - grab;
            _moved |= to != Position;
            Position = to;
        };
        Sheet.PointerReleased += (_, e) => { _grab = null; e.Pointer.Capture(null); };
        Sheet.PointerCaptureLost += (_, _) => _grab = null;
        LetKeysIn(false);
        Activated += (_, _) =>
        {
            LetKeysIn(true);
            ShowKeys();
            OfferEnter();
        };
        Deactivated += (_, _) => { LetKeysIn(false); ShowKeys(); };
        KeyDown += (_, e) => { if (e.Key == Key.Escape && Step == LessonStep.Done) { e.Handled = true; Finish(); } };
        SizeChanged += (_, _) => Place();
        Opened += (_, _) => { ShowStep(); Place(); };

        _desk.Book.Changed += Watch;
        _desk.WritingChanged += ShowKeys;
        _desk.BrightnessChanged += ShowStep;
        _shell.HotkeysChanged += ShowKeys;
        Closed += (_, _) =>
        {
            _closed = true;
            _desk.Book.Changed -= Watch;
            _desk.WritingChanged -= ShowKeys;
            _desk.BrightnessChanged -= ShowStep;
            _shell.HotkeysChanged -= ShowKeys;
        };
    }

    public LessonStep Step => _lesson.Step;

    /// <summary>ボタンを押さないと先へ進めないか。キーボードだけの人が、案内へ移れるようにする。</summary>
    public bool WantsAnswer => Step == LessonStep.Done || (!Works(Action) && !_lesson.IsDone);

    /// <param name="from">いま使っている WaftLeaf のウィンドウ。答えた後に、ここへ戻る。</param>
    public void TakeKeys(Window? from)
    {
        _before = from;
        _desk.Platform.TakeFocus(this);
    }

    void OfferEnter()
    {
        if (IsActive && WantsAnswer) Act.Focus(NavigationMethod.Tab);
    }

    // 使っていないときにボタンがフォーカスを受けると、書いている付箋から打鍵を奪ってしまう
    void LetKeysIn(bool active)
    {
        foreach (var b in new[] { Act, Skip, Again, Quit }) b.Focusable = active;
    }

    void Watch()
    {
        if (!_lesson.Watch(_desk.Book)) { ShowKeys(); return; }
        Demo.Stop();
        Sheet.Classes.Add("did");
        Demo.IsVisible = Act.IsEnabled = Skip.IsEnabled = false;
        ShowMarks();
        ShowKeys();
        ShowAgain();
        DispatcherTimer.RunOnce(() =>
        {
            if (_closed) return;
            _lesson.Next();
            ShowStep();
            Watch();
        }, Praising);
    }

    void Finish()
    {
        var wasActive = IsActive;
        Close();
        if (!wasActive) _desk.KeepWriting();
        else if (_before is { IsVisible: true }) _desk.Platform.TakeFocus(_before);
        else if (Step != LessonStep.Done && _desk.Book.Notes.FirstOrDefault(n => !n.IsHidden) is { } note) _desk.Reveal(note.Id);
        else _desk.Platform.ReturnFocus();
    }

    /// <summary>いまの操作を、代わりにやって見せる。キーが使えなくても、ここから先へ進める。</summary>
    void Do()
    {
        var visible = _desk.Writing ?? _desk.Book.Notes.FirstOrDefault(n => !n.IsHidden)?.Id;
        switch (_lesson.Step)
        {
            case LessonStep.New: Written(); break;
            case LessonStep.Hide: _desk.Hide(visible ?? Written()); break;
            case LessonStep.Return:
                if (_desk.Book.Notes.All(n => !n.IsHidden)) _desk.Hide(visible ?? Written());
                _desk.Reveal(_desk.Book.Notes.First(n => n.IsHidden).Id);
                break;
            // 確認なしで剥がすので、案内が出した付箋だけを相手にする。使う人の書いたものや、キーの控えには触れない
            case LessonStep.Peel:
                var writing = _desk.Writing;
                var peeled = _own is { } own && _desk.Book.Find(own) is { PeeledAt: null, IsHidden: false, Text: Sample } ? own : Written();
                // 剥がす付箋を使ったまま剥がすと、ほかのアプリへ移ってしまう。書いていた付箋へ先に戻す
                if (writing is { } back && back != peeled) _desk.Reveal(back);
                _desk.Peel(peeled);
                break;
        }

        Guid Written()
        {
            var note = _desk.NewNote();
            note.Write(Sample);
            return (_own = note.NoteId).Value;
        }
    }

    HotkeyAction Action => _lesson.Step switch
    {
        LessonStep.New => HotkeyAction.NewNote,
        LessonStep.Hide => HotkeyAction.Hide,
        LessonStep.Return => HotkeyAction.Shelf,
        _ => HotkeyAction.Peel,
    };

    bool Works(HotkeyAction action) => !_shell.FailedHotkeys.Contains(action);

    void ShowStep()
    {
        RequestedThemeVariant = _desk.IsDark ? ThemeVariant.Dark : ThemeVariant.Light;
        var over = _lesson.Step == LessonStep.Done;
        (Heading.Text, Body.Text) = _lesson.Step switch
        {
            LessonStep.New => ("出す", "どのアプリを使っていても、すぐ書き始められます"),
            LessonStep.Hide => ("隠す", "画面の端に、しおりになって残ります"),
            LessonStep.Return => ("戻す", "しおりから選んで、元の場所へ"),
            LessonStep.Peel => ("剥がす", $"{_desk.RetentionText}はゴミ箱から戻せます"),
            _ => ("これで全部です", "右下のアイコンからも使えます。見えないときは ^ の中にあります"),
        };
        Sheet.Classes.Set("did", _lesson.IsDone);
        Demo.IsVisible = Act.IsEnabled = Skip.IsEnabled = !_lesson.IsDone;
        Skip.IsVisible = Quit.IsVisible = !over;
        TrayMark.IsVisible = More.IsVisible = over;
        // 終わりは行が1つ増える。窓の高さを変えず、舞台で受け止める
        Stage.Height = over ? 90 : 118;
        Demo.Show(_lesson.Step, _desk.IsDark, _desk.Platform.ReduceMotion);
        if (_lesson.IsDone) Demo.Stop();
        ShowMarks();
        ShowKeys();
        ShowAgain();
        OfferEnter();
    }

    void ShowKeys()
    {
        var over = _lesson.Step == LessonStep.Done;
        var works = Works(Action);
        Keys.Children.Clear();
        More.Children.Clear();
        if (over)
        {
            foreach (var (name, action) in new[] { ("一覧", HotkeyAction.Board), ("全部隠す", HotkeyAction.ToggleAll) })
            {
                if (!Works(action)) continue;
                var row = new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 4 };
                row.Children.Add(new TextBlock { Text = name, FontSize = 12, FontWeight = FontWeight.Bold, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center, Margin = new(0, 0, 4, 0) });
                row.Children.AddRange(Caps(_desk.Settings.Hotkeys[action].ToString()));
                More.Children.Add(row);
            }
        }
        else if (works)
        {
            Keys.Children.AddRange(Caps(_desk.Settings.Hotkeys[Action].ToString()));
            if (_lesson.Step == LessonStep.Return) Keys.Children.AddRange([Join("→"), Cap("↑"), Cap("↓")]);
            if (_lesson.Step is LessonStep.Return or LessonStep.Peel) Keys.Children.AddRange([Join("→"), Cap("Enter")]);
        }
        // 付箋の中だけで効くキー。ほかのアプリで押すと、そちらの窓を閉じてしまうことがある
        var none = _desk.Book.Notes.All(n => n.IsHidden);
        First.Text = _lesson.Step switch
        {
            LessonStep.Hide or LessonStep.Peel when _desk.Writing is null => none ? "付箋を出してから" : "付箋をクリックしてから",
            LessonStep.Return when _desk.Book.Notes.All(n => !n.IsHidden) => "付箋を1枚隠してから",
            _ => "",
        };
        First.IsVisible = works && !_lesson.IsDone && First.Text.Length > 0;
        (Keys.IsVisible, Keys.Opacity) = (!over && works, First.IsVisible ? 0.6 : 1);
        (Taken.IsVisible, TakenText.Text) = (!over && !works, $"{_desk.Settings.Hotkeys[Action]} は、ほかのアプリが使っています");
        ReachKey.IsVisible = WantsAnswer && (IsActive || Works(HotkeyAction.LastNote));
        ReachKey.Text = IsActive ? "Enter 決定" : $"{_desk.Settings.Hotkeys[HotkeyAction.LastNote]} で選ぶ";
        Act.Content = over ? "はじめる" : "代わりにやる";
        Act.Classes.Set("primary", over || !works);
        Act.Classes.Set("plain", !over && works);
        AutomationProperties.SetName(Act, over ? "はじめる" : $"代わりにやる: {Heading.Text}");
    }

    static IEnumerable<Control> Caps(string keys)
    {
        foreach (var (i, key) in keys.Split('+', StringSplitOptions.RemoveEmptyEntries).Index())
        {
            if (i > 0) yield return Join("+");
            yield return Cap(key);
        }
    }

    static Border Cap(string key) => new() { Classes = { "key" }, Child = new TextBlock { Text = key } };
    static TextBlock Join(string text) => new() { Classes = { "join" }, Text = text };

    void ShowAgain() => Again.IsVisible = Demo.IsOver && _lesson is { IsDone: false, Step: not LessonStep.Done } && !_desk.Platform.ReduceMotion;

    void ShowMarks()
    {
        Marks.Children.Clear();
        for (var step = LessonStep.New; step < LessonStep.Done; step++)
        {
            var did = step < _lesson.Step || (step == _lesson.Step && _lesson.IsDone);
            Shape mark = did
                ? new Path { Data = Geometry.Parse("M1.5 6 L4.5 9 L10 2.8"), StrokeThickness = 1.7, StrokeLineCap = PenLineCap.Round, Width = 12, Height = 12 }
                : new Rectangle { Width = step == _lesson.Step ? 22 : 9, Height = 6, RadiusX = 3, RadiusY = 3 };
            mark.VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center;
            mark.Bind(did ? Shape.StrokeProperty : Shape.FillProperty, this.GetResourceObservable(did || step == _lesson.Step ? "LeafText" : "Track"));
            Marks.Children.Add(mark);
        }
        AutomationProperties.SetName(Marks, $"4つのうち {Math.Min((int)_lesson.Step + 1, 4)} つ目");
    }

    void Place()
    {
        if (_moved) return;
        var size = PixelSize.FromSize(Bounds.Size, _screen.Scale);
        Position = new(_screen.X + (_screen.Width - size.Width) / 2, _screen.Y + _screen.Height - size.Height);
    }
}
