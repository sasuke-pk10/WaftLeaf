using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using WaftLeaf.App.Platform;

namespace WaftLeaf.App;

public partial class App : Application
{
    Shell? _shell;
    Tray? _tray;

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            var desk = new Desk(Program.DataDirectory, CreatePlatform(), TimeProvider.System);
            var shell = _shell = new Shell(desk);
            // サインアウトやシャットダウンでも通る。後回しの保存は間に合わないので、ここで書き切る
            desktop.ShutdownRequested += (_, _) => desk.SaveNow();
            desktop.Exit += (_, _) => { _tray?.Dispose(); shell.Dispose(); };
            _tray = new(shell, () => desktop.Shutdown());
            PlatformSettings!.ColorValuesChanged += (_, _) => { desk.ApplyBrightness(); _tray.Refresh(); };
            Program.Instance?.Listen(() => Dispatcher.UIThread.Post(() => shell.ShowBoard()));
            shell.Start(desktop.Args?.Contains("--background") == true || desk.Platform.LaunchedAtLogin);
        }
        base.OnFrameworkInitializationCompleted();
    }

    static IPlatform CreatePlatform() =>
#if WINDOWS
        new Platform.Windows.WindowsPlatform();
#else
        new Platform.Dev.DevPlatform();
#endif
}
