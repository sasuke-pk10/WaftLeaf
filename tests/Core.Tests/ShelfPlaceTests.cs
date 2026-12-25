using WaftLeaf.Core;

namespace WaftLeaf.Core.Tests;

public class ShelfPlaceTests
{
    static Display At(int left, int top = 0, int width = 1920, int height = 1080, int barLeft = 0, int barRight = 0) =>
        new(left, top, left + width, top + height, left + barLeft, left + width - barRight);

    static (int, bool) Auto(int here, double center, params Display[] all) => ShelfPlace.For(all, here, center, ShelfSide.Auto);

    [Fact]
    public void 画面が1台なら左端() => Assert.Equal((0, false), Auto(0, 1800, At(0)));

    [Fact]
    public void 横に2台なら_それぞれの外側の端()
    {
        Assert.Equal((0, false), Auto(0, 1800, At(0), At(1920)));
        Assert.Equal((1, true), Auto(1, 2000, At(0), At(1920)));
    }

    [Fact]
    public void 横に3台の真ん中は_付箋に近い側の一番外の端()
    {
        Display[] all = [At(0), At(-1920), At(1920)];
        Assert.Equal((1, false), Auto(0, 300, all));
        Assert.Equal((2, true), Auto(0, 1700, all));
        Assert.Equal((1, false), Auto(1, -100, all));
        Assert.Equal((2, true), Auto(2, 2000, all));
    }

    [Fact]
    public void 縦に並んだ画面は_隣とみなさない() => Assert.Equal((1, false), Auto(1, 900, At(0), At(0, top: 1080)));

    [Fact]
    public void 縦置きのタスクバーがある端は避ける() => Assert.Equal((0, true), Auto(0, 300, At(0, barLeft: 72)));

    [Fact]
    public void 端を決めてあれば_付箋があった画面のその端()
    {
        Display[] all = [At(0), At(-1920), At(1920)];
        Assert.Equal((0, false), ShelfPlace.For(all, 0, 1700, ShelfSide.Left));
        Assert.Equal((0, true), ShelfPlace.For(all, 0, 300, ShelfSide.Right));
    }
}
