namespace WaftLeaf.App;

/// <summary>困ったときに手元で見るための記録。付箋の内容は書かない。外部へは送らない。</summary>
static class Log
{
    const long MaxBytes = 512 * 1024;
    static readonly Lock Gate = new();
    static string? _path;

    public static void Open(string directory) => _path = Path.Combine(directory, "log.txt");

    public static void Write(string message, Exception? e = null)
    {
        if (_path is null) return;
        var line = $"{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss.fff} {message}{(e is null ? "" : $" ({e.GetType().Name} 0x{e.HResult:X8}: {e.Message})")}\n";
        lock (Gate)
        {
            try
            {
                if (File.Exists(_path) && new FileInfo(_path).Length > MaxBytes) File.Move(_path, _path + ".old", true);
                File.AppendAllText(_path, line);
            }
            catch (Exception x) when (x is IOException or UnauthorizedAccessException) { }
        }
    }
}
