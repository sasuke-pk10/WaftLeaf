using System.IO.Pipes;

namespace WaftLeaf.App;

/// <summary>同じ利用者が2つ目を起動したら、先に動いている方へ「一覧を開く」と伝えて終わる。2つが同じファイルへ保存し合うのを防ぐ。</summary>
sealed class SingleInstance : IDisposable
{
    readonly string _name;
    readonly Mutex _mutex;
    readonly CancellationTokenSource _stop = new();

    SingleInstance(string name, Mutex mutex) => (_name, _mutex) = (name, mutex);

    public static SingleInstance? TryAcquire(string dataDirectory)
    {
        var key = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(dataDirectory)))[..16];
        var name = $"WaftLeaf-{key}";
        var mutex = new Mutex(true, name, out var first);
        if (first) return new(name, mutex);
        mutex.Dispose();
        try
        {
            using var pipe = new NamedPipeClientStream(".", name, PipeDirection.Out, PipeOptions.CurrentUserOnly);
            pipe.Connect(2000);
        }
        catch (Exception e) when (e is TimeoutException or IOException or UnauthorizedAccessException) { }
        return null;
    }

    public async void Listen(Action secondLaunch)
    {
        while (!_stop.IsCancellationRequested)
        {
            try
            {
                await using var pipe = new NamedPipeServerStream(_name, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await pipe.WaitForConnectionAsync(_stop.Token);
                secondLaunch();
            }
            catch (OperationCanceledException) { return; }
            catch (IOException e)
            {
                Log.Write("2つ目の起動を受け取れない", e);
                await Task.Delay(1000);
            }
        }
    }

    public void Dispose()
    {
        _stop.Cancel();
        _mutex.Dispose();
    }
}
