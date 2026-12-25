using Microsoft.Extensions.Time.Testing;
using WaftLeaf.Core;

namespace WaftLeaf.Core.Tests;

public class UpdateFlowTests
{
    sealed class FakeStore : IUpdateSource
    {
        public bool FromStore { get; set; } = true;
        public UpdateCheck Check = UpdateCheck.Available;
        public UpdateInstall Install = UpdateInstall.Completed;
        public List<string> Log = [];
        public Task<UpdateCheck> CheckAsync() => Task.FromResult(Check);
        public Task<UpdateInstall> InstallAsync() { Log.Add("install"); return Task.FromResult(Install); }
    }

    readonly FakeTimeProvider _time = new();
    readonly FakeStore _store = new();
    UpdateFlow Flow() => new(_store, _time, () => _store.Log.Add("save"));

    [Fact]
    public async Task 自動の確認は_起動の3分後と_その24時間ごとに行う()
    {
        var f = Flow();
        Assert.False(f.IsCheckDue(true));
        _time.Advance(TimeSpan.FromMinutes(3));
        Assert.True(f.IsCheckDue(true));
        Assert.False(f.IsCheckDue(false));
        await f.CheckAsync();
        Assert.False(f.IsCheckDue(true));
        _time.Advance(TimeSpan.FromHours(24));
        Assert.True(f.IsCheckDue(true));
    }

    [Fact]
    public void Store以外から入れた版は_自動では確認しない()
    {
        _store.FromStore = false;
        var f = Flow();
        _time.Advance(TimeSpan.FromDays(2));
        Assert.False(f.IsCheckDue(true));
    }

    [Fact]
    public async Task あとでを選ぶと_1日はお知らせを出さないが_更新はいつでも適用できる()
    {
        var f = Flow();
        await f.CheckAsync();
        Assert.True(f.ShouldNotify);
        f.Later();
        Assert.False(f.ShouldNotify);
        Assert.Equal(UpdateState.Available, f.State);
        _time.Advance(TimeSpan.FromHours(24));
        Assert.True(f.ShouldNotify);
    }

    [Fact]
    public async Task 起動直後に更新を押しても_再起動できる時間まで待ち_付箋を書き切ってから適用する()
    {
        var f = Flow();
        await f.CheckAsync();
        var install = f.InstallAsync();
        Assert.Empty(_store.Log);
        Assert.Equal(UpdateState.Installing, f.State);
        _time.Advance(TimeSpan.FromSeconds(65));
        await install;
        Assert.Equal(["save", "install"], _store.Log);
    }

    [Theory]
    [InlineData(UpdateInstall.Canceled, UpdateState.Available)]
    [InlineData(UpdateInstall.Failed, UpdateState.InstallFailed)]
    public async Task 取り消しや失敗のあとも_もう一度適用できる(UpdateInstall result, UpdateState expected)
    {
        _store.Install = result;
        var f = Flow();
        _time.Advance(TimeSpan.FromMinutes(5));
        await f.CheckAsync();
        await f.InstallAsync();
        Assert.Equal(expected, f.State);
        await f.InstallAsync();
        Assert.Equal(2, _store.Log.Count(x => x == "install"));
    }
}
