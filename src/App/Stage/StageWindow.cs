using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using WaftLeaf.App.Paper;
using WaftLeaf.App.Platform;

namespace WaftLeaf.App.Stage;

/// <summary>飛んでいる1枚。</summary>
/// <param name="Origin">付箋の左上（画面の座標）。</param>
/// <param name="Scale">画面の座標での拡大率。</param>
/// <param name="Travel">しおりまでの道のり（表示倍率をかける前）。隠すときと戻すときに使う。</param>
/// <param name="Started">舞台側の最初のコマが出たとき。ここで本物の付箋を隠すと、消えて見える瞬間がない。</param>
/// <param name="Finished">動き終わったとき。ここで本物を見せ、画面に出たら渡された処理を呼ぶ。それまで舞台の紙を残し、途切れて見えないようにする。</param>
public sealed record Flight(PaperSprite Sprite, MotionKind Kind, PixelPoint Origin, double Scale, TimeSpan Delay, Vector Travel, Action? Started, Action<Action>? Finished);

/// <summary>
/// 付箋の動きだけを見せる、クリックを通す透明なウィンドウ。操作の結果は先に確定していて、ここが途中で止まっても付箋の状態は変わらない。
/// 作るのに時間がかかるので、使い終わっても閉じずに隠しておく。
/// </summary>
public sealed class StageWindow : Window
{
    // めくれた紙と影がはみ出す余地
    const double Spill = 230;

    // 本物が出たという知らせが来なくても（直後に閉じられたときなど）、紙を残し続けない
    static readonly TimeSpan HandOverLimit = TimeSpan.FromMilliseconds(250);

    readonly IPlatform _platform;
    readonly View _view;
    readonly List<Running> _running = [];
    readonly Stopwatch _clock = new();
    bool _ticking;

    sealed class Running(Flight flight, TimeSpan from)
    {
        public readonly Flight Flight = flight;
        public readonly TimeSpan From = from;
        public int Frames;
        public bool Finished, HandedOver;
    }

    public StageWindow(IPlatform platform)
    {
        _platform = platform;
        Title = "";
        WindowDecorations = WindowDecorations.None;
        CanResize = false;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        Focusable = false;
        IsHitTestVisible = false;
        Background = Brushes.Transparent;
        TransparencyLevelHint = [WindowTransparencyLevel.Transparent];
        WindowStartupLocation = WindowStartupLocation.Manual;
        Content = _view = new View(this);
        platform.MakeOverlay(this);
    }

    public void Play(IReadOnlyList<Flight> flights)
    {
        if (flights.Count == 0) return;
        if (!_clock.IsRunning) _clock.Restart();
        var now = _clock.Elapsed;
        _running.AddRange(flights.Select(f => new Running(f, now + f.Delay)));
        Cover();
        if (!IsVisible) Show();
        _platform.Raise(this);
        if (!_ticking) { _ticking = true; RequestAnimationFrame(Tick); }
        _view.InvalidateVisual();
    }

    /// <summary>飛んでいる紙がすべて入る大きさにする。画面全体は覆わない。</summary>
    void Cover()
    {
        PixelRect? area = null;
        foreach (var f in _running.Select(r => r.Flight))
        {
            var m = (int)(Spill * f.Scale);
            var size = PixelSize.FromSize(f.Sprite.Size, f.Scale);
            var one = new PixelRect(f.Origin.X - m, f.Origin.Y - m, size.Width + m * 2, size.Height + m * 2);
            if (f.Travel != default) one = one.Union(one.Translate(new((int)(f.Travel.X * f.Scale), (int)(f.Travel.Y * f.Scale))));
            area = area?.Union(one) ?? one;
        }
        if (area is not { } a) return;
        Position = a.Position;
        Width = a.Width / DesktopScaling;
        Height = a.Height / DesktopScaling;
    }

    void Tick(TimeSpan _)
    {
        var now = _clock.Elapsed;
        foreach (var r in _running.ToList())
        {
            // 2コマ目の時点で、1コマ目は画面に出ている
            if (++r.Frames == 2) r.Flight.Started?.Invoke();
            var over = now - r.From - Motion.Duration(r.Flight.Kind);
            if (over < TimeSpan.Zero) continue;
            if (!r.Finished)
            {
                r.Finished = true;
                if (r.Flight.Finished is { } finished) finished(() => r.HandedOver = true);
                else r.HandedOver = true;
            }
            if (!r.HandedOver && over < HandOverLimit) continue;
            _running.Remove(r);
            r.Flight.Sprite.Dispose();
        }
        _view.InvalidateVisual();
        if (_running.Count > 0) { RequestAnimationFrame(Tick); return; }
        _ticking = false;
        _clock.Reset();
        DispatcherTimer.RunOnce(() => { if (_running.Count == 0) Hide(); }, TimeSpan.FromMilliseconds(60));
    }

    IEnumerable<(PaperSprite Sprite, Pose Pose, Point At, double Zoom)> Scene()
    {
        foreach (var r in _running)
        {
            var t = Math.Clamp((_clock.Elapsed - r.From) / Motion.Duration(r.Flight.Kind), 0, 1);
            var f = r.Flight;
            var at = new Point((f.Origin.X - Position.X) / DesktopScaling, (f.Origin.Y - Position.Y) / DesktopScaling);
            yield return (f.Sprite, Motion.At(f.Kind, t, f.Sprite.Size.Width, f.Sprite.Size.Height, f.Travel), at, f.Scale / DesktopScaling);
        }
    }

    sealed class View(StageWindow stage) : Control
    {
        public override void Render(DrawingContext context)
        {
            var scene = stage.Scene().ToList();
            if (scene.Count == 0) return;
            context.Custom(new SkiaDraw(new Rect(Bounds.Size), scene.Select(s => s.Sprite), canvas =>
            {
                foreach (var (sprite, pose, at, zoom) in scene)
                {
                    canvas.Save();
                    canvas.Translate((float)at.X, (float)at.Y);
                    canvas.Scale((float)zoom);
                    sprite.Draw(canvas, pose);
                    canvas.Restore();
                }
            }));
        }
    }
}
