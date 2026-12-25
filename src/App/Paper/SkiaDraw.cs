using Avalonia;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using SkiaSharp;

namespace WaftLeaf.App.Paper;

/// <summary>Skia で直接描く1コマ。draw は描画スレッドで呼ばれるので、変わらない値だけを捕まえること。</summary>
sealed class SkiaDraw(Rect bounds, IEnumerable<PaperSprite> sprites, Action<SKCanvas> draw) : ICustomDrawOperation
{
    List<PaperSprite>? _held = [.. sprites.Select(s => s.Retain())];

    public Rect Bounds => bounds;
    public bool HitTest(Point p) => false;
    public bool Equals(ICustomDrawOperation? other) => ReferenceEquals(this, other);
    public void Dispose()
    {
        foreach (var s in Interlocked.Exchange(ref _held, null) ?? []) s.Dispose();
    }

    public void Render(ImmediateDrawingContext context)
    {
        if (context.TryGetFeature<ISkiaSharpApiLeaseFeature>() is not { } feature) return;
        using var lease = feature.Lease();
        draw(lease.SkCanvas);
    }
}
