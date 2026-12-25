using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using WaftLeaf.App.Paper;

namespace WaftLeaf.App.Notes;

/// <summary>剥がす確認の間、葉先が持ち上がった付箋を本物の代わりに見せる。</summary>
public sealed class LiftView : Control
{
    PaperSprite? _sprite;
    Curl _curl;

    public void Set(PaperSprite? sprite, Curl curl)
    {
        (_sprite, _curl) = (sprite, curl);
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        if (_sprite is not { } sprite) return;
        var pose = new Pose(0, 0, 0, 1, 1, 0, _curl);
        context.Custom(new SkiaDraw(new Rect(Bounds.Size).Inflate(40), [sprite], canvas => sprite.Draw(canvas, pose)));
    }
}
