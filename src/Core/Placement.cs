namespace WaftLeaf.Core;

/// <summary>作業領域（タスクバーを除く）。位置と大きさは物理ピクセル。</summary>
public readonly record struct ScreenArea(int X, int Y, int Width, int Height, double Scale);

public static class Placement
{
    const int Grab = 48;

    /// <summary>保存している位置はウィンドウの左上で、紙はその影の余白だけ内側にある（表示倍率をかける前）。</summary>
    public const double FrameLeft = 12, FrameTop = 8;

    /// <summary>付箋がある画面の番号。紙の中央がある画面、どこにもなければ一番近い画面。</summary>
    public static int ScreenOf(NotePlace p, IReadOnlyList<ScreenArea> screens) => Enumerable.Range(0, screens.Count).MinBy(i =>
    {
        var s = screens[i];
        return Distance(p.X + (FrameLeft + p.Width / 2) * s.Scale, s.X, s.Width) + Distance(p.Y + (FrameTop + p.Height / 2) * s.Scale, s.Y, s.Height);
    });

    /// <summary>付箋の上端がどの画面でもつかめないときだけ、一番近い画面の中へ戻す。</summary>
    public static NotePlace KeepReachable(NotePlace p, IReadOnlyList<ScreenArea> screens)
    {
        if (screens.Count == 0) return p;
        foreach (var s in screens)
        {
            var (x, y) = (p.X + FrameLeft * s.Scale, p.Y + FrameTop * s.Scale);
            var seen = Math.Min(x + p.Width * s.Scale, s.X + s.Width) - Math.Max(x, s.X);
            // 倍率の端数で 1px 手前になることがある
            if (seen >= Grab * s.Scale && y >= s.Y - 1 && y <= s.Y + s.Height - Grab * s.Scale) return p;
        }
        var near = screens[ScreenOf(p, screens)];
        var (left, top) = ((int)Math.Round(FrameLeft * near.Scale), (int)Math.Round(FrameTop * near.Scale));
        return p with
        {
            X = Fit(p.X + left, near.X, near.Width, p.Width * near.Scale) - left,
            Y = Fit(p.Y + top, near.Y, near.Height, p.Height * near.Scale) - top,
        };
    }

    /// <summary>画面の右上から、空いている場所を左下へずらしながら探す。</summary>
    public static NotePlace ForNew(ScreenArea s, double width, double height, IEnumerable<NotePlace> used)
    {
        var taken = used.Select(u => (u.X, u.Y)).ToHashSet();
        int step = (int)(28 * s.Scale), margin = (int)(40 * s.Scale);
        int right = (int)(s.X + s.Width - width * s.Scale), bottom = (int)(s.Y + s.Height - height * s.Scale);
        for (var column = 0; ; column++)
        {
            var x0 = right - margin - column * step * 3;
            if (x0 < s.X) return new(Math.Max(s.X, right - margin), Math.Min(s.Y + margin, Math.Max(s.Y, bottom)), width, height);
            for (var i = 0; ; i++)
            {
                int x = x0 - i * step, y = s.Y + margin + i * step;
                if (x < s.X || y > bottom) break;
                if (!taken.Contains((x, y))) return new(x, y, width, height);
            }
        }
    }

    static double Distance(double v, int start, int length) => v < start ? start - v : v >= start + length ? v - start - length + 1 : 0;

    static int Fit(int v, int start, int length, double size) => (int)Math.Max(start, Math.Min(v, start + length - size));
}
