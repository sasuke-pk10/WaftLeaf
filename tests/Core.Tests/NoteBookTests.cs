using WaftLeaf.Core;

namespace WaftLeaf.Core.Tests;

public class NoteBookTests
{
    static readonly DateTimeOffset T0 = new(2026, 12, 25, 9, 0, 0, TimeSpan.FromHours(9));
    static readonly TimeSpan Half = TimeSpan.FromHours(12);

    [Fact]
    public void 剥がした付箋はゴミ箱に移り_元に戻すと同じ内容と位置で表示される()
    {
        var book = new NoteBook();
        var note = book.Add(T0, "牛乳", "sun", new NotePlace(10, 20, 240, 200));

        book.Peel(note.Id, T0);
        Assert.Empty(book.Notes);
        Assert.Equal("牛乳", Assert.Single(book.Trash).Text);

        var restored = book.Restore(note.Id, T0.AddHours(1));
        Assert.Empty(book.Trash);
        Assert.Equal(("牛乳", new NotePlace(10, 20, 240, 200), false), (restored!.Text, restored.Place, restored.IsHidden));
    }

    [Fact]
    public void 隠していた付箋も_元に戻すと見える状態になる()
    {
        var book = new NoteBook();
        var note = book.Add(T0, "x", "sun", default);
        book.SetHidden(note.Id, true);
        book.Peel(note.Id, T0);
        Assert.False(book.Restore(note.Id, T0)!.IsHidden);
    }

    [Theory]
    [InlineData(-1, 1)]
    [InlineData(0, 0)]
    public void ゴミ箱の付箋は保持時間ちょうどで消える(int secondsFromLimit, int remaining)
    {
        var book = new NoteBook();
        book.Peel(book.Add(T0, "x", "sun", default).Id, T0);
        book.PurgeExpired(T0 + Half + TimeSpan.FromSeconds(secondsFromLimit), Half);
        Assert.Equal(remaining, book.Trash.Count);
    }

    [Fact]
    public void 保持時間を短くすると消える枚数を_消す前に数えられる()
    {
        var book = new NoteBook();
        book.Peel(book.Add(T0, "古い", "sun", default).Id, T0);
        book.Peel(book.Add(T0, "新しい", "sun", default).Id, T0.AddHours(5));
        Assert.Equal(1, book.CountExpired(T0.AddHours(5.5), TimeSpan.FromHours(1)));
        Assert.Equal(2, book.Trash.Count);
    }

    [Fact]
    public void PCの時計が戻っていても_剥がした直後の付箋は消えない()
    {
        var book = new NoteBook();
        book.Peel(book.Add(T0, "x", "sun", default).Id, T0);
        book.PurgeExpired(T0.AddDays(-3), Half);
        Assert.Single(book.Trash);
    }

    [Fact]
    public void 一枚でも見えていれば全部隠し_すべて隠れていれば全部出す()
    {
        var book = new NoteBook();
        var a = book.Add(T0, "a", "sun", default);
        book.Add(T0, "b", "sun", default);
        book.SetHidden(a.Id, true);

        book.ToggleAll();
        Assert.All(book.Notes, n => Assert.True(n.IsHidden));
        book.ToggleAll();
        Assert.All(book.Notes, n => Assert.False(n.IsHidden));
    }

    [Fact]
    public void 最後に使った付箋は_使った順にたどれて_剥がした付箋は含まれない()
    {
        var book = new NoteBook();
        var a = book.Add(T0, "a", "sun", default);
        var b = book.Add(T0, "b", "sun", default);
        var c = book.Add(T0, "c", "sun", default);
        book.Touch(a.Id);
        Assert.Equal(a.Id, book.LastUsed()!.Id);
        book.Peel(a.Id, T0);
        Assert.Equal(c.Id, book.LastUsed()!.Id);
        Assert.Equal(b.Id, book.NextVisible(c.Id)!.Id);
    }
}
