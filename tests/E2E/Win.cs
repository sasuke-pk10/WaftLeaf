using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;

static class Win
{
    [DllImport("user32.dll")] public static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool RegisterHotKey(nint h, int id, uint mods, uint vk);
    [DllImport("user32.dll")] public static extern bool UnregisterHotKey(nint h, int id);
    [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] static extern void mouse_event(uint f, int x, int y, int d, nint e);
    [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint f, nint e);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc p, nint l);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(nint h);
    [DllImport("user32.dll")] static extern bool GetWindowRect(nint h, out RECT r);
    [DllImport("user32.dll")] static extern int GetWindowLongW(nint h, int i);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint h, out uint pid);
    [DllImport("user32.dll")] public static extern nint GetKeyboardLayout(uint thread);
    [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(nint v);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowTextW(nint h, StringBuilder s, int n);

    [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")] static extern bool GetSetting(uint action, uint param, out int value, uint flags);
    [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")] static extern bool SetSetting(uint action, uint param, nint value, uint flags);

    public static bool Animations
    {
        get => GetSetting(0x1042, 0, out var on, 0) && on != 0;
        set => SetSetting(0x1043, 0, value ? 1 : 0, 2);
    }

    delegate bool EnumProc(nint h, nint l);
    struct RECT { public int L, T, R, B; }

    public sealed record Found(nint Handle, string Title, Rectangle Bounds, uint ExStyle);

    /// <summary>WaftLeaf の見えているウィンドウ。</summary>
    public static List<Found> Windows(string title)
    {
        var pids = Process.GetProcessesByName("WaftLeaf").Select(p => (uint)p.Id).ToHashSet();
        var list = new List<Found>();
        EnumWindows((h, _) =>
        {
            GetWindowThreadProcessId(h, out var pid);
            if (!pids.Contains(pid) || !IsWindowVisible(h)) return true;
            var s = new StringBuilder(200);
            GetWindowTextW(h, s, 200);
            GetWindowRect(h, out var r);
            if (s.ToString() == title) list.Add(new(h, title, Rectangle.FromLTRB(r.L, r.T, r.R, r.B), (uint)GetWindowLongW(h, -20)));
            return true;
        }, 0);
        return list;
    }

    /// <summary>その点を押したときに受け取るウィンドウ。</summary>
    public static nint At(int x, int y) => GetAncestor(WindowFromPoint(new() { X = x, Y = y }), 2);

    [DllImport("user32.dll")] static extern nint WindowFromPoint(POINT at);
    [DllImport("user32.dll")] static extern nint GetAncestor(nint h, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplaySettingsW(string? device, int mode, ref DEVMODE d);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int ChangeDisplaySettingsW(ref DEVMODE d, uint flags);
    struct POINT { public int X, Y; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct DEVMODE
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Device;
        public ushort SpecVersion, DriverVersion, Size, DriverExtra;
        public uint Fields;
        public int X, Y;
        public uint Orientation, FixedOutput;
        public short Color, Duplex, YResolution, TTOption, Collate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Form;
        public ushort LogPixels;
        public uint BitsPerPel, Width, Height, Flags, Frequency, ICMMethod, ICMIntent, MediaType, DitherType, Reserved1, Reserved2, PanningWidth, PanningHeight;
    }

    public static bool Resize(int width, int height)
    {
        var mode = new DEVMODE { Size = (ushort)Marshal.SizeOf<DEVMODE>() };
        if (!EnumDisplaySettingsW(null, -1, ref mode)) return false;
        (mode.Width, mode.Height, mode.Fields) = ((uint)width, (uint)height, 0x80000 | 0x100000);
        return ChangeDisplaySettingsW(ref mode, 0) == 0;
    }

    public static nint LayoutOfForeground() => GetKeyboardLayout(GetWindowThreadProcessId(GetForegroundWindow(), out _));

    public static void Move(int x, int y) => SetCursorPos(x, y);

    /// <summary>入力を受ける窓の移り変わりを、時刻つきで控える。打った文字がどこへ入ったかを後から追うため。</summary>
    public sealed class FrontTrace : IDisposable
    {
        readonly System.Text.StringBuilder _log = new();
        readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();
        readonly Thread _thread;
        volatile bool _done;

        public FrontTrace()
        {
            _thread = new(() =>
            {
                nint last = -1;
                while (!_done)
                {
                    var now = GetForegroundWindow();
                    if (now != last)
                    {
                        var name = new System.Text.StringBuilder(128);
                        GetClassNameW(now, name, name.Capacity);
                        lock (_log) _log.Append($"{_clock.ElapsedMilliseconds}ms {now:X} {name} / ");
                        last = now;
                    }
                    Thread.Sleep(2);
                }
            }) { IsBackground = true };
            _thread.Start();
        }

        public string Read() { lock (_log) return _log.ToString(); }
        public void Dispose() { _done = true; _thread.Join(); }
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassNameW(nint h, System.Text.StringBuilder name, int size);

    public static void Click(int x, int y, bool right = false)
    {
        SetCursorPos(x, y);
        Thread.Sleep(40);
        mouse_event(right ? 8u : 2u, 0, 0, 0, 0);
        Thread.Sleep(30);
        mouse_event(right ? 16u : 4u, 0, 0, 0, 0);
    }

    public static void Drag(Point from, Point to)
    {
        SetCursorPos(from.X, from.Y);
        Thread.Sleep(60);
        mouse_event(2, 0, 0, 0, 0);
        for (var i = 1; i <= 20; i++) { SetCursorPos(from.X + (to.X - from.X) * i / 20, from.Y + (to.Y - from.Y) * i / 20); Thread.Sleep(12); }
        mouse_event(4, 0, 0, 0, 0);
    }

    public const byte Ctrl = 0x11, Shift = 0x10, Alt = 0x12, Enter = 0x0D, Esc = 0x1B, Tab = 0x09, Down = 0x28, F4 = 0x73;

    public static void Keys(params byte[] keys)
    {
        foreach (var k in keys) { keybd_event(k, 0, 0, 0); Thread.Sleep(20); }
        foreach (var k in keys.Reverse()) { keybd_event(k, 0, 2, 0); Thread.Sleep(20); }
    }

    /// <summary>キーボードの配列に関わらず、文字をそのまま1つずつ打つ。</summary>
    public static void Write(string text, int pause)
    {
        foreach (var c in text)
        {
            INPUT[] pair = [new() { Type = 1, Scan = c, Flags = 4 }, new() { Type = 1, Scan = c, Flags = 4 | 2 }];
            SendInput(2, pair, Marshal.SizeOf<INPUT>());
            Thread.Sleep(pause);
        }
    }

    [DllImport("user32.dll")] static extern uint SendInput(uint count, INPUT[] inputs, int size);

    /// <summary>キーボード用。大きさは、いちばん大きいマウス用に合わせる（64ビット）。</summary>
    [StructLayout(LayoutKind.Explicit, Size = 40)]
    struct INPUT
    {
        [FieldOffset(0)] public uint Type;
        [FieldOffset(10)] public ushort Scan;
        [FieldOffset(12)] public uint Flags;
    }

    public static void Type(string letters)
    {
        foreach (var c in letters) Keys((byte)char.ToUpperInvariant(c));
    }

    public static Bitmap Grab(Rectangle area)
    {
        var b = new Bitmap(area.Width, area.Height);
        using var g = Graphics.FromImage(b);
        g.CopyFromScreen(area.Location, default, area.Size);
        return b;
    }

    /// <summary>見た目が違う点の割合。</summary>
    public static double Difference(Bitmap a, Bitmap b)
    {
        int differ = 0, all = 0;
        for (var y = 0; y < a.Height; y += 4)
            for (var x = 0; x < a.Width; x += 4, all++)
            {
                var (p, q) = (a.GetPixel(x, y), b.GetPixel(x, y));
                if (Math.Abs(p.R - q.R) + Math.Abs(p.G - q.G) + Math.Abs(p.B - q.B) > 12) differ++;
            }
        return (double)differ / all;
    }

    public static void Shot(string path)
    {
        using var b = Grab(System.Windows.Forms.Screen.PrimaryScreen!.Bounds);
        b.Save(path, ImageFormat.Png);
    }
}
