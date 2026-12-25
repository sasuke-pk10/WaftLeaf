namespace WaftLeaf.Core;

/// <summary>作業領域（タスクバーを除く）。位置と大きさは物理ピクセル。</summary>
public readonly record struct ScreenArea(int X, int Y, int Width, int Height, double Scale);

public static class Placement
{
    const int Grab = 48;

    /// <summary>付箋の上端がどの画面でもつかめないときだけ、一番近い画面の中へ戻す。</summary>
    public static NotePlace KeepReachable(NotePlace p, IReadOnlyList<ScreenArea> screens)
    {
        if (screens.Count == 0) return p;
        foreach (var s in screens)
        {
            var w = p.Width * s.Scale;
            var seen = Math.Min(p.X + w, s.X + s.Width) - Math.Max(p.X, s.X);
            if (seen >= Grab * s.Scale && p.Y >= s.Y && p.Y <= s.Y + s.Height - Grab * s.Scale) return p;
        }
        var near = screens.MinBy(s => Distance(p.X, s.X, s.Width) + Distance(p.Y, s.Y, s.Height));
        return p with
        {
            X = Fit(p.X, near.X, near.Width, p.Width * near.Scale),
            Y = Fit(p.Y, near.Y, near.Height, p.Height * near.Scale),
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

    static double Distance(int v, int start, int length) => v < start ? start - v : v > start + length ? v - start - length : 0;

    static int Fit(int v, int start, int length, double size) => (int)Math.Max(start, Math.Min(v, start + length - size));
}
