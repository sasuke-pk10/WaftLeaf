using SkiaSharp;

namespace WaftLeaf.App.Paper;

/// <summary>1枚の紙を、影ごと描く。通常の付箋・剥がす確認・演出で同じ描き方を使い、切り替わりの継ぎ目をなくす。</summary>
public static class PaperPainter
{
    public static void Draw(SKCanvas canvas, SKImage front, SKSize size, Pose pose, SKColor back, Corners corners, SKColor shadow)
    {
        canvas.Save();
        canvas.Translate((float)pose.X, (float)pose.Y);
        canvas.RotateDegrees((float)pose.Degrees, size.Width / 2, size.Height / 2);
        canvas.Scale((float)pose.Scale, (float)pose.Scale, size.Width / 2, size.Height / 2);

        var height = (float)pose.Height;
        // 接地した影と、浮くほど離れてぼける影の2枚。めくれて紙がなくなった所には落とさない。
        using var near = Shadow(shadow, 0.20f, height * 0.18f, 1 + height * 0.35f, 1.5f + height * 0.25f);
        using var far = Shadow(shadow, 0.17f, height * 0.45f, 4 + height * 0.9f, 5 + height * 0.45f);
        using var both = SKImageFilter.CreateMerge([far, near, null!]);
        using var paint = new SKPaint { ImageFilter = both, Color = SKColors.White.WithAlpha((byte)(255 * pose.Opacity)) };
        canvas.SaveLayer(CurlPainter.Bounds(size, pose.Curl), paint);
        CurlPainter.Draw(canvas, front, size, pose.Curl, back, corners);
        canvas.Restore();
        canvas.Restore();
    }

    static SKImageFilter Shadow(SKColor color, float strength, float right, float down, float blur) =>
        SKImageFilter.CreateDropShadowOnly(right, down, blur, blur, color.WithAlpha((byte)(255 * strength)));
}
