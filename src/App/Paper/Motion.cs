using Avalonia;

namespace WaftLeaf.App.Paper;

/// <summary>演出の1コマ。位置は付箋の左上からのずれ（表示倍率をかける前）。</summary>
/// <param name="Height">紙が面から浮いている高さ。影の離れ方とぼけに効く。</param>
public readonly record struct Pose(double X, double Y, double Degrees, double Scale, double Opacity, double Height, Curl Curl);

public enum MotionKind { Paste, Peel, Hide, Call }

/// <summary>貼る・剥がす・隠す・呼び出すの動き。t は 0 から 1。</summary>
public static class Motion
{
    /// <summary>確認中に持ち上がっている葉先。剥がす動きはここから続ける。</summary>
    public static readonly Curl Lifted = new(-45, 46, 15);

    static readonly Curl Flat = new(-45, 0, 15);

    public static TimeSpan Duration(MotionKind kind) => TimeSpan.FromMilliseconds(kind switch
    {
        MotionKind.Paste => 340,
        MotionKind.Peel => 680,
        MotionKind.Hide => 300,
        _ => 280,
    });

    /// <param name="travel">しおりまでの道のり。</param>
    public static Pose At(MotionKind kind, double t, double width, double height, Vector travel = default) => kind switch
    {
        MotionKind.Paste => Paste(t),
        MotionKind.Peel => Peel(t, width, height),
        MotionKind.Hide when travel != default => Along(travel, InOutSine(t), t < 0.8 ? 1 : (1 - t) / 0.2),
        MotionKind.Call when travel != default => Along(travel, 1 - OutCubic(t), Math.Min(1, t * 5)),
        MotionKind.Hide => Hide(t),
        _ => Call(t),
    };

    /// <summary>動いている間に、紙と影が占める範囲。付箋の左上を原点とする（表示倍率をかける前）。</summary>
    public static Rect Extent(MotionKind kind, Size size, Vector travel = default)
    {
        const int steps = 24;
        var area = new Rect(size);
        for (var i = 0; i <= steps; i++)
        {
            var pose = At(kind, (double)i / steps, size.Width, size.Height, travel);
            var paper = CurlPainter.Bounds(new((float)size.Width, (float)size.Height), pose.Curl);
            var center = new Vector(size.Width / 2, size.Height / 2);
            var turn = Matrix.CreateTranslation(-center) * Matrix.CreateScale(pose.Scale, pose.Scale) * Matrix.CreateRotation(pose.Degrees * Math.PI / 180)
                * Matrix.CreateTranslation(center + new Vector(pose.X, pose.Y));
            // 影は高く浮くほど遠くへ広がる。コマの間に動く分も足す
            area = area.Union(new Rect(paper.Left, paper.Top, paper.Width, paper.Height).TransformToAABB(turn).Inflate(40 + 2.3 * pose.Height));
        }
        return area;
    }

    static Pose Paste(double t)
    {
        var e = OutCubic(t);
        var left = 1 - e;
        // 弧を描いて舞い降り、最後に葉先がぴたりと寝る
        var curl = Math.Max(0, 1 - t * 1.05);
        return new(-26 * left, -44 * left + 6 * Math.Sin(Math.PI * t) * left, -5 * left, 1 + 0.05 * left,
            Math.Min(1, t * 5), 22 * left, new(-45, (float)(58 * curl * curl), 18));
    }

    static Pose Peel(double t, double width, double height)
    {
        // 前半で葉先からめくれ上がり、後半は離れた紙が左右に揺れながら右下へ舞い落ちる
        var rise = InOutSine(Math.Min(1, t / 0.62));
        var drift = Math.Max(0, (t - 0.30) / 0.70);
        var reach = (width + height) * 0.72;
        var lifted = Lifted.Lifted + (reach - Lifted.Lifted) * rise;
        var radius = Lifted.Radius + 30 * rise;
        var angle = -45 - 14 * rise;
        // 折り返された紙は葉先と反対側へ出るので、その分を戻しながら流す
        // 糊が残っている間は、その場に留まる
        var free = Math.Clamp((rise - 0.45) / 0.55, 0, 1);
        var back = (reach - Lifted.Lifted) * free * free * (3 - 2 * free) * 0.62;
        var fall = drift * drift;
        return new(back * 0.8 + 40 * drift * drift + 16 * Math.Sin(drift * Math.PI * 2) * drift, -back * 0.85 + 190 * fall,
            10 * Math.Sin(drift * Math.PI * 1.3) + 8 * drift, 1 - 0.10 * drift,
            1 - InQuad(Math.Max(0, (t - 0.68) / 0.32)), 34 * Math.Min(1, drift * 1.6), new((float)angle, (float)lifted, (float)radius));
    }

    // 剥がす動きと見分けられるよう、紙は平らなまま小さくなって、しおりへ向かう
    static Pose Along(Vector travel, double way, double opacity)
    {
        var arc = Math.Sin(Math.PI * way);
        return new(travel.X * way, travel.Y * way - 26 * arc, -4 * arc, 1 - 0.86 * way, opacity, 12 * arc, Flat);
    }

    static Pose Hide(double t)
    {
        var e = InQuad(t);
        return new(0, -20 * e, -3 * e, 1 - 0.05 * e, 1 - e, 10 * e, Flat);
    }

    static Pose Call(double t)
    {
        var left = 1 - OutCubic(t);
        return new(-8 * left, -22 * left, 3 * left, 1 - 0.04 * left, Math.Min(1, t * 3), 12 * left, Flat);
    }

    static double OutCubic(double t) => 1 - Math.Pow(1 - t, 3);
    static double InQuad(double t) => t * t;
    static double InOutSine(double t) => 0.5 - Math.Cos(Math.PI * t) / 2;
}
