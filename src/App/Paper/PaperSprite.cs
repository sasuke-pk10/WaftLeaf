using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using SkiaSharp;

namespace WaftLeaf.App.Paper;

/// <summary>
/// 付箋を写し取った1枚の絵。描画スレッドからも使うので、作った後は変えない。
/// 描画の命令は UI より後まで生きるため、使う側が <see cref="Retain"/> で握り、全員が手放したときに画像を捨てる。
/// </summary>
public sealed class PaperSprite(SKImage image, Size size, CornerRadius corners, Color back) : IDisposable
{
    static readonly SKColor Shadow = new(0x1A, 0x24, 0x1E);

    int _holders = 1;

    public Size Size => size;

    public PaperSprite Retain()
    {
        Interlocked.Increment(ref _holders);
        return this;
    }

    public static PaperSprite Capture(Visual visual, double scale, CornerRadius corners, Color back)
    {
        var size = visual.Bounds.Size;
        var pixels = new PixelSize(Math.Max(1, (int)Math.Ceiling(size.Width * scale)), Math.Max(1, (int)Math.Ceiling(size.Height * scale)));
        using var target = new RenderTargetBitmap(pixels, new Vector(96 * scale, 96 * scale));
        target.Render(visual);
        // 色の並びは OS で違う。決めつけると、赤い紙が動いている間だけ紫になる
        var order = target.Format == PixelFormat.Rgba8888 ? SKColorType.Rgba8888 : SKColorType.Bgra8888;
        using var bitmap = new SKBitmap(new SKImageInfo(pixels.Width, pixels.Height, order, SKAlphaType.Premul));
        target.CopyPixels(new PixelRect(pixels), bitmap.GetPixels(), bitmap.ByteCount, bitmap.RowBytes);
        bitmap.SetImmutable();
        return new(SKImage.FromBitmap(bitmap), size, corners, back);
    }

    public void Draw(SKCanvas canvas, Pose pose) =>
        PaperPainter.Draw(canvas, image, new((float)size.Width, (float)size.Height), pose, new SKColor(back.R, back.G, back.B), LeafShape.ToCorners(corners), Shadow);

    public void Dispose()
    {
        if (Interlocked.Decrement(ref _holders) == 0) image.Dispose();
    }
}
