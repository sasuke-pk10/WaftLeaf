#if WINDOWS
using System.Runtime.InteropServices;

namespace WaftLeaf.App.Platform.Windows;

static partial class Native
{
    public const uint WS_EX_TRANSPARENT = 0x20, WS_EX_TOOLWINDOW = 0x80, WS_EX_APPWINDOW = 0x40000, WS_EX_LAYERED = 0x80000, WS_EX_NOACTIVATE = 0x08000000;
    public const uint WM_HOTKEY = 0x0312, WM_MOUSEACTIVATE = 0x21, WM_LBUTTONDOWN = 0x201, WM_RBUTTONDOWN = 0x204, WM_MBUTTONDOWN = 0x207, WM_XBUTTONDOWN = 0x20B, MOD_NOREPEAT = 0x4000, LWA_ALPHA = 2;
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
    [DllImport("user32.dll")] static extern nint GetForegroundWindow();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassNameW(nint hwnd, char[] name, int size);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(nint hwnd);
    [DllImport("user32.dll")] static extern bool IsIconic(nint hwnd);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint hwnd, out uint pid);
    [DllImport("user32.dll")] static extern int GetWindowLongW(nint hwnd, int index);
    [DllImport("user32.dll")] static extern nint MonitorFromWindow(nint hwnd, uint flags);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc proc, nint param);
    [DllImport("user32.dll")] static extern bool SetWindowPos(nint hwnd, nint after, int x, int y, int w, int h, uint flags);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(nint hwnd, int attribute, out int value, int size);
    delegate bool EnumProc(nint hwnd, nint param);
    [DllImport("user32.dll")] static extern bool SystemParametersInfoW(uint action, uint param, out int value, uint flags);
    [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int state);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern nint GetModuleHandleW(string? name);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern int RegisterApplicationRestart(string? commandLine, uint flags);

    public const int MA_NOACTIVATE = 3;
    const int WH_CBT = 5, HCBT_ACTIVATE = 5, HCBT_SETFOCUS = 9;

    delegate nint HookProc(int code, nint wParam, nint lParam);
    [DllImport("user32.dll")] static extern nint SetWindowsHookExW(int kind, HookProc proc, nint module, uint thread);
    [DllImport("user32.dll")] static extern nint CallNextHookEx(nint hook, int code, nint wParam, nint lParam);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();

    static readonly HookProc _refuse = (code, wParam, lParam) =>
        code is HCBT_ACTIVATE or HCBT_SETFOCUS && wParam != 0 && wParam == Refusing ? 1 : CallNextHookEx(0, code, wParam, lParam);
    static nint _refuseHook;

    /// <summary>いまフォーカスを受け取らせないウィンドウ。このスレッドの中だけで効く。</summary>
    public static nint Refusing { get; set; }

    public static void WatchFocus()
    {
        if (_refuseHook == 0) _refuseHook = SetWindowsHookExW(WH_CBT, _refuse, 0, GetCurrentThreadId());
    }

    public static bool AnimationsEnabled => !SystemParametersInfoW(SPI_GETCLIENTAREAANIMATION, 0, out var on, 0) || on != 0;

    // 2: 全画面のアプリ、3: 全画面の Direct3D、4: プレゼンテーション
    public static bool IsPresenting => SHQueryUserNotificationState(out var state) == 0 && state is 2 or 3 or 4;

    public static void RaiseTopmost(nint hwnd)
    {
        const uint noSize = 1, noMove = 2, noActivate = 0x10;
        SetWindowPos(hwnd, -1, 0, 0, 0, 0, noSize | noMove | noActivate);
    }

    [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }
    [DllImport("user32.dll")] static extern bool GetWindowRect(nint hwnd, out RECT rect);
    [DllImport("user32.dll")] static extern bool GetCursorPos(out POINT at);

    static string ClassOf(nint hwnd)
    {
        var name = new char[64];
        return new(name, 0, GetClassNameW(hwnd, name, name.Length));
    }

    static bool IsTaskbar(string name) => name is "Shell_TrayWnd" or "Shell_SecondaryTrayWnd" or "TopLevelWindowForOverflowXamlIsland" or "NotifyIconOverflowWindow";

    /// <summary>使っているウィンドウの中央。デスクトップはすべての画面にまたがり、タスクバーは作業の場所ではないので、そのときはカーソルの位置。</summary>
    public static (int X, int Y)? WorkingAt()
    {
        var front = GetForegroundWindow();
        if (front != 0 && !IsIconic(front) && ClassOf(front) is var name && !IsTaskbar(name) && name is not ("Progman" or "WorkerW") && GetWindowRect(front, out var r))
            return ((r.Left + r.Right) / 2, (r.Top + r.Bottom) / 2);
        return GetCursorPos(out var at) ? (at.X, at.Y) : null;
    }

    [DllImport("gdi32.dll")] static extern nint CreateRectRgn(int left, int top, int right, int bottom);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(nint handle);
    [DllImport("user32.dll")] static extern int SetWindowRgn(nint hwnd, nint region, bool redraw);

    public static void ClipTo(nint hwnd, int width, int height)
    {
        var region = CreateRectRgn(0, 0, width, height);
        // 渡せた後は Windows が持ち主になる
        if (SetWindowRgn(hwnd, region, true) == 0) DeleteObject(region);
    }

    /// <summary>付箋かタスクバー（トレイから操作したとき）が前面にあり、使う人の手元に入力先がない状態か。</summary>
    public static bool IsOursOrTaskbarInFront()
    {
        var front = GetForegroundWindow();
        if (front == 0) return true;
        GetWindowThreadProcessId(front, out var pid);
        if (pid == (uint)Environment.ProcessId) return true;
        return IsTaskbar(ClassOf(front));
    }

    /// <summary>
    /// ほかのアプリのうち、最後に使っていたウィンドウ。使ったウィンドウほど手前にあることを利用する。付箋を直接クリックして
    /// 書き始めたときも正しく戻れるよう、こちらで覚えておくことはしない。LiltSpace が画面の外へ退避したウィンドウは選ばない
    /// （選ぶと、別のスペースへ切り替わってしまう）。
    /// </summary>
    public static nint LastUsedWindowOfOthers()
    {
        const uint topmost = 8;
        const int exStyle = -20, cloaked = 14;
        nint found = 0;
        EnumWindows((h, _) =>
        {
            GetWindowThreadProcessId(h, out var pid);
            if (pid == (uint)Environment.ProcessId || !IsWindowVisible(h) || IsIconic(h) || MonitorFromWindow(h, 0) == 0) return true;
            if (((uint)GetWindowLongW(h, exStyle) & (topmost | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE)) != 0) return true;
            if (DwmGetWindowAttribute(h, cloaked, out var hidden, sizeof(int)) == 0 && hidden != 0) return true;
            found = h;
            return false;
        }, 0);
        return found;
    }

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
