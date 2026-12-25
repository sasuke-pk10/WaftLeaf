namespace WaftLeaf.Core;

public enum UpdateCheck { UpToDate, Available, NotFromStore, Failed }
public enum UpdateInstall { Completed, Canceled, Failed }

public interface IUpdateSource
{
    /// <summary>Store から入れた版か。違うなら裏での確認はしない。</summary>
    bool FromStore { get; }
    Task<UpdateCheck> CheckAsync();
    /// <summary>成功するとインストール中に Windows がこのアプリを終了させるため、通常は戻ってこない。</summary>
    Task<UpdateInstall> InstallAsync();
}

public enum UpdateState { Idle, Checking, UpToDate, Available, Installing, NotFromStore, CheckFailed, InstallFailed }

/// <summary>更新の確認から適用までの流れ。呼び出しはすべて UI スレッドから行う。</summary>
public sealed class UpdateFlow(IUpdateSource source, TimeProvider time, Action saveEverything)
{
    public static readonly TimeSpan FirstCheckDelay = TimeSpan.FromMinutes(3), Interval = TimeSpan.FromHours(24);

    // Windows が更新後にアプリを起動し直すのは、60秒以上動いていたプロセスだけ。
    static readonly TimeSpan RestartableAfter = TimeSpan.FromSeconds(65);

    readonly DateTimeOffset _startedAt = time.GetUtcNow();
    DateTimeOffset? _lastCheck, _snoozedUntil;

    public UpdateState State { get; private set; }
    public DateTimeOffset? LastCheck => _lastCheck;
    public event Action? Changed;

    /// <summary>更新があることを、付箋のお知らせで知らせてよいか。「あとで」を選んだ後は次の確認の時刻まで出さない。</summary>
    public bool ShouldNotify => State == UpdateState.Available && !(time.GetUtcNow() < _snoozedUntil);

    public bool IsCheckDue(bool enabled)
    {
        var now = time.GetUtcNow();
        return enabled && source.FromStore && State is not (UpdateState.Checking or UpdateState.Installing)
            && now - _startedAt >= FirstCheckDelay
            && (_lastCheck is not { } last || now - last >= Interval || now < last);
    }

    public async Task CheckAsync()
    {
        if (State is UpdateState.Checking or UpdateState.Installing) return;
        Set(UpdateState.Checking);
        _lastCheck = time.GetUtcNow();
        Set(await source.CheckAsync() switch
        {
            UpdateCheck.Available => UpdateState.Available,
            UpdateCheck.UpToDate => UpdateState.UpToDate,
            UpdateCheck.NotFromStore => UpdateState.NotFromStore,
            _ => UpdateState.CheckFailed,
        });
    }

    public void Later()
    {
        _snoozedUntil = time.GetUtcNow() + Interval;
        Changed?.Invoke();
    }

    public async Task InstallAsync()
    {
        if (State is not (UpdateState.Available or UpdateState.InstallFailed)) return;
        Set(UpdateState.Installing);
        var wait = RestartableAfter - (time.GetUtcNow() - _startedAt);
        if (wait > TimeSpan.Zero) await Task.Delay(wait, time);
        saveEverything();
        Set(await source.InstallAsync() switch
        {
            UpdateInstall.Completed => UpdateState.UpToDate,
            UpdateInstall.Canceled => UpdateState.Available,
            _ => UpdateState.InstallFailed,
        });
    }

    void Set(UpdateState state)
    {
        State = state;
        Changed?.Invoke();
    }
}
