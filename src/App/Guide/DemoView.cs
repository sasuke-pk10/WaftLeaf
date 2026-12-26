using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Media;
using WaftLeaf.App.Paper;
using WaftLeaf.Core;

namespace WaftLeaf.App.Guide;

/// <summary>
/// 案内の見本。本物の付箋と同じ動きを、小さな紙1枚で見せる。
/// 数回で止まる。案内を開いたまま放っておかれても、描き続けない。
/// </summary>
public sealed class DemoView : Control
{
    const int Times = 3;
    // 本物に近い大きさの紙を縮めて描く。動く幅も影も、一緒に縮む
    double Zoom => _step == LessonStep.Done ? 0.36 : 0.5;
    static readonly Size Sheet = new(168, 128);
    static readonly Point Rest = new(226, 24), PeelFrom = new(186, 22);
    static readonly Rect Tab = new(0, 42, 8, 30), Picked = new(0, 46, 114, 24);
    static readonly TimeSpan Before = TimeSpan.FromMilliseconds(500), After = TimeSpan.FromMilliseconds(900);

    readonly Stopwatch _clock = new();
    PaperSprite? _sprite;
    LessonStep _step;
    bool _dark, _still, _ticking;

    /// <summary>決まった回数を見せ終えて止まったか。</summary>
    public bool IsOver { get; private set; }
    public event Action? OverChanged;

    /// <param name="still">動きを出さず、できあがりの絵だけを見せる。</param>
    public void Show(LessonStep step, bool dark, bool still)
    {
        (_step, _dark, _still) = (step, dark, still);
        _sprite?.Dispose();
        _sprite = Print(Papers.Get("wakaba").Tone(dark), (TopLevel.GetTopLevel(this)?.RenderScaling ?? 1) * Zoom);
        Replay();
    }

    public void Replay()
    {
        Say(_still || _step == LessonStep.Done);
        if (IsOver) _clock.Reset(); else _clock.Restart();
        InvalidateVisual();
        if (IsOver || _ticking || TopLevel.GetTopLevel(this) is not { } top) return;
        _ticking = true;
        top.RequestAnimationFrame(Tick);
    }

    public void Stop()
    {
        _clock.Stop();
        Say(true);
        InvalidateVisual();
    }

    void Say(bool over)
    {
        if (IsOver == over) return;
        IsOver = over;
        OverChanged?.Invoke();
    }

    void Tick(TimeSpan _)
    {
        _ticking = false;
        if (IsOver || TopLevel.GetTopLevel(this) is not { } top) return;
        if (_clock.Elapsed >= Round * Times) { Stop(); return; }
        InvalidateVisual();
        _ticking = true;
        top.RequestAnimationFrame(Tick);
    }

    MotionKind Kind => _step switch
    {
        LessonStep.Hide => MotionKind.Hide,
        LessonStep.Return => MotionKind.Call,
        LessonStep.Peel => MotionKind.Peel,
        _ => MotionKind.Paste,
    };

    TimeSpan Round => Before + Motion.Duration(Kind) + After;

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _clock.Stop();
        IsOver = true;
        _sprite?.Dispose();
        _sprite = null;
    }

    // 動きの進み具合。始まる前は負、終わった後は1より大きい
    double Progress()
    {
        // 剥がし終えると紙がなくなるので、止めた絵はめくれかけにする
        if (IsOver) return _step == LessonStep.Peel ? 0.22 : 2;
        var at = TimeSpan.FromTicks(_clock.Elapsed.Ticks % Round.Ticks);
        return (at - Before) / Motion.Duration(Kind);
    }

    public override void Render(DrawingContext context)
    {
        if (_sprite is null) return;
        var t = Progress();
        Scenery(context, t);
        if ((_step == LessonStep.New && t < 0) || (_step == LessonStep.Hide && t > 1) || (_step == LessonStep.Return && t < 0) || (_step == LessonStep.Peel && t > 1)) return;

        var from = _step switch { LessonStep.Peel => PeelFrom, LessonStep.Done => new(192, 11), _ => Rest };
        var paper = new Rect(from, Sheet * Zoom);
        Vector travel = _step switch
        {
            LessonStep.Hide => (Tab.Center - paper.Center) / Zoom,
            LessonStep.Return => (new Point(Picked.Right - 20, Picked.Center.Y) - paper.Center) / Zoom,
            _ => default,
        };
        var pose = Motion.At(Kind, Math.Clamp(t, 0, 1), Sheet.Width, Sheet.Height, travel);
        var (sprite, zoom) = (_sprite, (float)Zoom);
        context.Custom(new SkiaDraw(new Rect(Bounds.Size), [sprite], canvas =>
        {
            canvas.Save();
            canvas.Translate((float)from.X, (float)from.Y);
            canvas.Scale(zoom);
            sprite.Draw(canvas, pose);
            canvas.Restore();
        }));
    }

    void Scenery(DrawingContext context, double t)
    {
        IBrush veil = new SolidColorBrush(_dark ? Color.Parse("#12F4F4F0") : Color.Parse("#73FFFFFF")), line = new SolidColorBrush(_dark ? Color.Parse("#1CF4F4F0") : Color.Parse("#14222521"));
        switch (_step)
        {
            case LessonStep.New:
                context.DrawRectangle(veil, null, new RoundedRect(new Rect(116, 14, 212, 120), 3));
                foreach (var (y, width) in new[] { (29, 116), (42, 158), (52, 158), (62, 74) }) context.DrawRectangle(line, null, new RoundedRect(new Rect(134, y, width, 3.5), 1.5));
                break;
            case LessonStep.Hide:
                context.DrawRectangle(line, null, new RoundedRect(new Rect(Rest, Sheet * Zoom), new CornerRadius(10, 2, 10, 2)));
                if (t >= 1) Slip(context, "wakaba", Tab, false);
                break;
            case LessonStep.Return:
                Slip(context, "tsuyukusa", new(0, 18, 104, 24), false);
                if (t < 0) Slip(context, "wakaba", Picked, true);
                Slip(context, "icho", new(0, 74, 104, 24), false);
                break;
            case LessonStep.Done:
                context.DrawRectangle(new SolidColorBrush(_dark ? Color.Parse("#171719") : Color.Parse("#EFECE5")), null, new Rect(0, 66, 444, 40));
                context.DrawRectangle(line, null, new Rect(0, 66, 444, 1));
                break;
        }
    }

    void Slip(DrawingContext context, string paper, Rect area, bool picked)
    {
        var tone = Papers.Get(paper).Tone(_dark);
        using var _ = context.PushOpacity(picked || area == Tab ? 1 : 0.82);
        context.DrawRectangle(new SolidColorBrush(tone.Front), new Pen(new SolidColorBrush(picked ? tone.Rib : tone.Edge), picked ? 1.8 : 1), new RoundedRect(area, new CornerRadius(0, 3, 8, 0)));
        if (area == Tab) return;
        context.DrawRectangle(new SolidColorBrush(tone.Ink, 0.7), null, new RoundedRect(new Rect(12, area.Y + 8, 58, 2.6), 1.3));
        context.DrawRectangle(new SolidColorBrush(tone.Faint, 0.45), null, new RoundedRect(new Rect(12, area.Y + 14.5, 36, 2.2), 1.1));
    }

    static PaperSprite Print(PaperTone tone, double scale)
    {
        var corners = new CornerRadius(20, 4, 20, 4);
        Rectangle Stroke(double y, double width, Color color) => new()
        {
            Width = width, Height = 6, RadiusX = 3, RadiusY = 3, Fill = new SolidColorBrush(color, 0.75), [Canvas.LeftProperty] = 26d, [Canvas.TopProperty] = y,
        };
        var paper = new Border
        {
            Width = Sheet.Width, Height = Sheet.Height, CornerRadius = corners, BorderThickness = new(2),
            Background = new SolidColorBrush(tone.Front), BorderBrush = new SolidColorBrush(tone.Edge),
            Child = new Canvas { Children = { Stroke(36, 76, tone.Ink), Stroke(56, 54, tone.Faint), Stroke(74, 38, tone.Faint) } },
        };
        paper.Measure(Sheet);
        paper.Arrange(new Rect(Sheet));
        return PaperSprite.Capture(paper, Math.Max(1, scale * 2), corners, tone.Back);
    }
}
