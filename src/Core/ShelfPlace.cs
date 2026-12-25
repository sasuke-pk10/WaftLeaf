namespace WaftLeaf.Core;

public enum ShelfSide { Auto, Left, Right }

/// <summary>モニター1台。位置と大きさは物理ピクセル。</summary>
/// <param name="WorkLeft">タスクバーなどを除いた、使える範囲の左端。</param>
/// <param name="WorkRight">同じく右端。</param>
public readonly record struct Display(int Left, int Top, int Right, int Bottom, int WorkLeft, int WorkRight);

/// <summary>
/// 隠した付箋のしおりを、どの画面のどちらの端に出すか。
/// 隣に画面があるとカーソルが端で止まらず、細いしおりを狙いにくいので、行き止まりの端を選ぶ。
/// </summary>
public static class ShelfPlace
{
    /// <param name="here">付箋があった画面の番号。</param>
    /// <param name="center">付箋の中央の横位置。両側とも画面が続くときに、近い側を選ぶために使う。</param>
    public static (int Monitor, bool OnRight) For(IReadOnlyList<Display> all, int here, double center, ShelfSide side)
    {
        if (side != ShelfSide.Auto) return (here, side == ShelfSide.Right);
        var (left, right) = (Outermost(all, here, false), Outermost(all, here, true));
        if (left.Steps != right.Steps) return left.Steps < right.Steps ? (left.Index, false) : (right.Index, true);
        // 縦に置いたタスクバーの上では、やはりカーソルが行き過ぎる
        var (leftFree, rightFree) = (all[left.Index].WorkLeft == all[left.Index].Left, all[right.Index].WorkRight == all[right.Index].Right);
        if (leftFree != rightFree) return leftFree ? (left.Index, false) : (right.Index, true);
        var onRight = left.Steps > 0 && center > (all[here].Left + all[here].Right) / 2.0;
        return onRight ? (right.Index, true) : (left.Index, false);
    }

    static (int Index, int Steps) Outermost(IReadOnlyList<Display> all, int at, bool toRight)
    {
        for (var steps = 0; ; steps++)
        {
            var m = all[at];
            var next = Enumerable.Range(0, all.Count)
                .Where(i => (toRight ? all[i].Left == m.Right : all[i].Right == m.Left) && Shared(all[i], m) > 0)
                .OrderByDescending(i => Shared(all[i], m)).Cast<int?>().FirstOrDefault();
            if (next is null) return (at, steps);
            at = next.Value;
        }
    }

    static int Shared(Display a, Display b) => Math.Min(a.Bottom, b.Bottom) - Math.Max(a.Top, b.Top);
}
