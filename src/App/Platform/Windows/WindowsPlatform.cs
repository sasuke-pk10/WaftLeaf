#if WINDOWS
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Windows.ApplicationModel;
using WaftLeaf.Core;

namespace WaftLeaf.App.Platform.Windows;

sealed class WindowsPlatform : IPlatform
{
    const string StartupTaskId = "WaftLeafStartup";

    readonly Native.WndProc _proc;
    readonly nint _messages;
    readonly List<int> _registered = [];
    Action<HotkeyAction>? _pressed;

    public WindowsPlatform()
    {
        _proc = OnMessage;
        // トレイのメニューは Avalonia の内部のウィンドウで、Esc では閉じない
        InputElement.KeyDownEvent.AddClassHandler<Window>((w, e) => { if (e.Key == Key.Escape && w.GetType().Name == "TrayPopupRoot") w.Close(); });
        _messages = Native.CreateMessageWindow("WaftLeaf.Messages", _proc);
        Updates = new StoreUpdates(() => DialogOwner is { } owner && Handle(owner) is not 0 and var handle ? handle : _messages);
    }

    public Window? DialogOwner { get; set; }

    public IUpdateSource Updates { get; }
    public bool ReduceMotion => !Native.AnimationsEnabled;
    public bool IsQuiet => Native.IsPresenting;
    public PixelPoint? WorkingAt => Native.WorkingAt() is var (x, y) ? new(x, y) : null;
    public bool LaunchedAtLogin { get; } = ReadLaunchedAtLogin();

    static bool ReadLaunchedAtLogin()
    {
        try { return AppInstance.GetActivatedEventArgs()?.Kind == global::Windows.ApplicationModel.Activation.ActivationKind.StartupTask; }
        catch (Exception e) when (e is InvalidOperationException or System.Runtime.InteropServices.COMException) { return false; }
    }

    public IReadOnlyList<HotkeyAction> RegisterHotkeys(IReadOnlyDictionary<HotkeyAction, Hotkey> keys, Action<HotkeyAction> pressed)
    {
        _pressed = pressed;
        foreach (var id in _registered) Native.UnregisterHotKey(_messages, id);
        _registered.Clear();

        var failed = new List<HotkeyAction>();
        foreach (var (action, key) in keys)
        {
            if (Native.RegisterHotKey(_messages, (int)action, (uint)key.Mods | Native.MOD_NOREPEAT, (uint)key.Vk)) _registered.Add((int)action);
            else failed.Add(action);
        }
        return failed;
    }

    nint OnMessage(nint hwnd, uint msg, nint wParam, nint lParam)
    {
        if (msg != Native.WM_HOTKEY) return Native.DefWindowProcW(hwnd, msg, wParam, lParam);
        _pressed?.Invoke((HotkeyAction)(int)wParam);
        return 0;
    }

    public void MakeNote(Window window, bool takesFocus)
    {
        Win32Properties.AddWindowStylesCallback(window, (style, ex) => (style, (ex | Native.WS_EX_TOOLWINDOW | (takesFocus ? 0 : Native.WS_EX_NOACTIVATE)) & ~Native.WS_EX_APPWINDOW));
        if (takesFocus) return;
        // Avalonia は押されたウィンドウへ SetFocus する。付箋を書いている途中だと、WS_EX_NOACTIVATE でも使用中になるので、押された間は断る
        Native.WatchFocus();
        Win32Properties.AddWndProcHookCallback(window, (nint hwnd, uint msg, nint _, nint _, ref bool handled) =>
        {
            if (msg is Native.WM_LBUTTONDOWN or Native.WM_RBUTTONDOWN or Native.WM_MBUTTONDOWN or Native.WM_XBUTTONDOWN) Native.Refusing = hwnd;
            else if (Native.Refusing == hwnd) Native.Refusing = 0;
            if (msg != Native.WM_MOUSEACTIVATE) return 0;
            handled = true;
            return Native.MA_NOACTIVATE;
        });
    }

    public void MakeOverlay(Window window)
    {
        const uint extra = Native.WS_EX_TRANSPARENT | Native.WS_EX_LAYERED | Native.WS_EX_NOACTIVATE | Native.WS_EX_TOOLWINDOW;
        Win32Properties.AddWindowStylesCallback(window, (style, ex) => (style, (ex | extra) & ~Native.WS_EX_APPWINDOW));
        // これを呼ばないと、GPU を使えない環境では WS_EX_LAYERED のウィンドウが何も表示しない。
        window.Opened += (_, _) => Native.SetLayeredWindowAttributes(Handle(window), 0, 255, Native.LWA_ALPHA);
    }

    public void ClipTo(Window window, PixelSize size) => Native.ClipTo(Handle(window), size.Width, size.Height);

    public void Raise(Window window) => Native.RaiseTopmost(Handle(window));

    public void TakeFocus(Window window)
    {
        Native.Refusing = 0;
        window.Activate();
        Native.SetForegroundWindow(Handle(window));
    }

    public void ReturnFocus()
    {
        if (!Native.IsOursOrTaskbarInFront()) return;
        if (Native.LastUsedWindowOfOthers() is not 0 and var last) Native.SetForegroundWindow(last);
    }

    public bool TaskbarIsLight =>
        Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "SystemUsesLightTheme", 0) is 1;

    static nint Handle(Window window) => window.TryGetPlatformHandle()?.Handle ?? 0;

    public async Task<LaunchAtLogin> GetLaunchAtLoginAsync()
    {
        try { return State((await StartupTask.GetAsync(StartupTaskId)).State); }
        catch (Exception e) when (e is InvalidOperationException or ArgumentException or System.Runtime.InteropServices.COMException) { return LaunchAtLogin.Unavailable; }
    }

    public async Task<LaunchAtLogin> SetLaunchAtLoginAsync(bool on)
    {
        try
        {
            var task = await StartupTask.GetAsync(StartupTaskId);
            if (on) return State(await task.RequestEnableAsync());
            task.Disable();
            return State(task.State);
        }
        catch (Exception e) when (e is InvalidOperationException or ArgumentException or System.Runtime.InteropServices.COMException) { return LaunchAtLogin.Unavailable; }
    }

    static LaunchAtLogin State(StartupTaskState s) => s switch
    {
        StartupTaskState.Enabled or StartupTaskState.EnabledByPolicy => LaunchAtLogin.On,
        StartupTaskState.Disabled => LaunchAtLogin.Off,
        _ => LaunchAtLogin.BlockedByUser,
    };
}
#endif
