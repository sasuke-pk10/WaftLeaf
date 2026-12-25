#if WINDOWS
using System.Runtime.InteropServices;

namespace WaftLeaf.App.Platform.Windows;

static partial class Native
{
    public const uint WS_EX_TRANSPARENT = 0x20, WS_EX_TOOLWINDOW = 0x80, WS_EX_APPWINDOW = 0x40000, WS_EX_LAYERED = 0x80000, WS_EX_NOACTIVATE = 0x08000000;
    public const uint WM_HOTKEY = 0x0312, MOD_NOREPEAT = 0x4000, LWA_ALPHA = 2;
    const uint SPI_GETCLIENTAREAANIMATION = 0x1042;

    public delegate nint WndProc(nint hwnd, uint msg, nint wParam, nint lParam);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct WNDCLASS
    {
        public uint Style;
        public WndProc Proc;
        public int ClassExtra, WindowExtra;
        public nint Instance, Icon, Cursor, Background;
        public string? Menu;
        public string Name;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern ushort RegisterClassW(ref WNDCLASS c);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern nint CreateWindowExW(uint ex, string cls, string? name, uint style, int x, int y, int w, int h, nint parent, nint menu, nint instance, nint param);
    [DllImport("user32.dll")] public static extern nint DefWindowProcW(nint hwnd, uint msg, nint wParam, nint lParam);
    [DllImport("user32.dll", SetLastError = true)] public static extern bool RegisterHotKey(nint hwnd, int id, uint mods, uint vk);
    [DllImport("user32.dll")] public static extern bool UnregisterHotKey(nint hwnd, int id);
    [DllImport("user32.dll")] public static extern bool SetLayeredWindowAttributes(nint hwnd, uint key, byte alpha, uint flags);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(nint hwnd);
    [DllImport("user32.dll")] public static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(nint hwnd);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(nint hwnd, out uint pid);
    [DllImport("user32.dll")] static extern bool SystemParametersInfoW(uint action, uint param, out int value, uint flags);
    [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int state);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern nint GetModuleHandleW(string? name);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern int RegisterApplicationRestart(string? commandLine, uint flags);

    public static bool AnimationsEnabled => !SystemParametersInfoW(SPI_GETCLIENTAREAANIMATION, 0, out var on, 0) || on != 0;

    // 2: 全画面のアプリ、3: 全画面の Direct3D、4: プレゼンテーション
    public static bool IsPresenting => SHQueryUserNotificationState(out var state) == 0 && state is 2 or 3 or 4;

    /// <summary>画面に出ない、メッセージを受けるだけのウィンドウ。proc は呼び出し側が参照を保ち続けること。</summary>
    public static nint CreateMessageWindow(string className, WndProc proc)
    {
        var instance = GetModuleHandleW(null);
        var c = new WNDCLASS { Proc = proc, Instance = instance, Name = className };
        RegisterClassW(ref c);
        var hwnd = CreateWindowExW(0, className, null, 0, 0, 0, 0, 0, HWND_MESSAGE, 0, instance, 0);
        return hwnd != 0 ? hwnd : throw new System.ComponentModel.Win32Exception();
    }

    static readonly nint HWND_MESSAGE = -3;
}
#endif
