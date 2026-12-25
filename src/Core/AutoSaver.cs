namespace WaftLeaf.Core;

/// <summary>入力が止まったら保存する。入力が続いても一定時間ごとに保存し、終了などの節目では <see cref="Flush"/> で待たずに書き切る。</summary>
public sealed class AutoSaver : IDisposable
{
    static readonly TimeSpan Idle = TimeSpan.FromMilliseconds(600), Longest = TimeSpan.FromSeconds(5);

    readonly TimeProvider _time;
    readonly Action _save;
    readonly Action<Exception> _onError;
    readonly ITimer _timer;
    readonly Lock _gate = new();
    long? _pendingSince;

    public AutoSaver(TimeProvider time, Action save, Action<Exception> onError)
    {
        (_time, _save, _onError) = (time, save, onError);
        _timer = time.CreateTimer(_ => Flush(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    public void Request()
    {
        lock (_gate)
        {
            _pendingSince ??= _time.GetTimestamp();
            var left = Longest - _time.GetElapsedTime(_pendingSince.Value);
            _timer.Change(left < TimeSpan.Zero ? TimeSpan.Zero : left < Idle ? left : Idle, Timeout.InfiniteTimeSpan);
        }
    }

    public void Flush()
    {
        lock (_gate)
        {
            if (_pendingSince is null) return;
            _timer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            try
            {
                _save();
                _pendingSince = null;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                _pendingSince = _time.GetTimestamp();
                _timer.Change(Longest, Timeout.InfiniteTimeSpan);
                _onError(e);
            }
        }
    }

    public void Dispose()
    {
        Flush();
        _timer.Dispose();
    }
}
