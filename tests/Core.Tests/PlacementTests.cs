using WaftLeaf.Core;

namespace WaftLeaf.Core.Tests;

public class PlacementTests
{
    static readonly ScreenArea Left = new(0, 0, 1920, 1040, 1.0), Right4K = new(1920, 0, 3840, 2080, 2.0);

    [Fact]
    public void 画面内の付箋は動かさない()
    {
        var p = new NotePlace(2000, 100, 240, 200);
        Assert.Equal(p, Placement.KeepReachable(p, [Left, Right4K]));
    }

    [Fact]
    public void 外したモニターにあった付箋は_残った画面の中へ戻る()
    {
        var p = Placement.KeepReachable(new NotePlace(5000, 1800, 240, 200), [Left]);
        Assert.InRange(p.X, 0, 1920 - 240);
        Assert.InRange(p.Y, 0, 1040 - 200);
    }

    [Fact]
    public void 倍率の高い画面では_実際に占める大きさで収める()
    {
        var p = Placement.KeepReachable(new NotePlace(1920 + 3840 + 500, 5000, 240, 200), [Right4K]);
        Assert.Equal((1920 + 3840 - 480, 2080 - 400), (p.X, p.Y));
    }

    [Fact]
    public void 続けて出した付箋は_ぴったり重ならない()
    {
        var used = new List<NotePlace>();
        for (var i = 0; i < 30; i++) used.Add(Placement.ForNew(Left, 240, 200, used));
        Assert.Equal(30, used.Select(p => (p.X, p.Y)).Distinct().Count());
        Assert.All(used, p => Assert.Equal(p, Placement.KeepReachable(p, [Left])));
    }
}
