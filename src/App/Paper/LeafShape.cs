using Avalonia;
using Avalonia.Media;

namespace WaftLeaf.App.Paper;

/// <summary>左上と右下が丸く、右上と左下が尖った、葉の輪郭。</summary>
public static class LeafShape
{
    /// <summary>付箋の輪郭。小さい付箋では、丸みが本文に食い込まないよう短い辺に合わせて縮める。</summary>
    public static CornerRadius For(double width, double height)
    {
        var round = Math.Clamp(Math.Round(Math.Min(width, height) * 0.14), 10, 22);
        var tip = Math.Clamp(Math.Round(round * 0.18), 2, 4);
        return new(round, tip, round, tip);
    }

    public static Corners ToCorners(CornerRadius r) => new((float)r.TopLeft, (float)r.TopRight, (float)r.BottomRight, (float)r.BottomLeft);
}
