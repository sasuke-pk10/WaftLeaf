using Avalonia;

namespace WaftLeaf.App;

static class Program
{
    /// <summary>付箋と設定の置き場所。WAFTLEAF_DATA は、普段の付箋に触れずに試すためのもの。</summary>
    public static string DataDirectory { get; } = Environment.GetEnvironmentVariable("WAFTLEAF_DATA")
        ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WaftLeaf");

    public static SingleInstance? Instance { get; private set; }

    [STAThread]
    static int Main(string[] args)
    {
        Directory.CreateDirectory(DataDirectory);
        Log.Open(DataDirectory);
        Instance = SingleInstance.TryAcquire(DataDirectory);
        if (Instance is null) return 0;
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Log.Write("予期しない終了", e.ExceptionObject as Exception);
        using (Instance) return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>().UsePlatformDetect();
}
