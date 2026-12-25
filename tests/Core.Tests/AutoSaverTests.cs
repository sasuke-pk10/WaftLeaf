using Microsoft.Extensions.Time.Testing;
using WaftLeaf.Core;

namespace WaftLeaf.Core.Tests;

public class AutoSaverTests
{
    readonly FakeTimeProvider _time = new();
    int _saved;
    AutoSaver Saver() => new(_time, () => _saved++, _ => { });

    [Fact]
    public void 入力が止まってから一度だけ保存する()
    {
        using var s = Saver();
        for (var i = 0; i < 3; i++) { s.Request(); _time.Advance(TimeSpan.FromMilliseconds(300)); }
        Assert.Equal(0, _saved);
        _time.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(1, _saved);
    }

    [Fact]
    public void 入力が続いていても_5秒以内に保存する()
    {
        using var s = Saver();
        for (var i = 0; i < 17; i++) { s.Request(); _time.Advance(TimeSpan.FromMilliseconds(300)); }
        Assert.True(_saved >= 1);
    }

    [Fact]
    public void 書き切りは待たずに保存し_二重には保存しない()
    {
        using var s = Saver();
        s.Request();
        s.Flush();
        Assert.Equal(1, _saved);
        s.Flush();
        _time.Advance(TimeSpan.FromMinutes(1));
        Assert.Equal(1, _saved);
    }

    [Fact]
    public void 保存に失敗したら知らせて_次の機会にもう一度保存する()
    {
        var fail = true; var saved = 0; Exception? reported = null;
        using var s = new AutoSaver(_time, () => { if (fail) throw new IOException("満杯"); saved++; }, e => reported = e);
        s.Request();
        s.Flush();
        Assert.IsType<IOException>(reported);
        fail = false;
        _time.Advance(TimeSpan.FromSeconds(10));
        Assert.Equal(1, saved);
    }

    [Fact]
    public void 打った直後に終了しても_書き切ってから終わる()
    {
        using (var s = Saver()) s.Request();
        Assert.Equal(1, _saved);
    }
}
