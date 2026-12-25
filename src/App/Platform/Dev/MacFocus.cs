using System.Runtime.InteropServices;
using Avalonia.Threading;

namespace WaftLeaf.App.Platform.Dev;

/// <summary>Mac で試すとき、付箋を隠すか剥がすかしたら、直前まで使っていたアプリへ戻る。</summary>
static class MacFocus
{
    const string ObjC = "/usr/lib/libobjc.A.dylib";
    [DllImport(ObjC)] static extern nint objc_getClass(string name);
    [DllImport(ObjC)] static extern nint sel_registerName(string name);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] static extern nint Send(nint target, nint selector);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] static extern int SendInt(nint target, nint selector);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] static extern nint Send(nint target, nint selector, int value);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] static extern void Send(nint target, nint selector, nint value);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] static extern byte SendBool(nint target, nint selector, nuint value);

    static int _last;
    static DispatcherTimer? _watch;

    public static void Watch() => _watch ??= new(TimeSpan.FromMilliseconds(250), DispatcherPriority.Background, (_, _) =>
    {
        var front = Send(Send(objc_getClass("NSWorkspace"), sel_registerName("sharedWorkspace")), sel_registerName("frontmostApplication"));
        if (front != 0 && SendInt(front, sel_registerName("processIdentifier")) is var pid && pid != Environment.ProcessId) _last = pid;
    });

    public static void Return()
    {
        if (_last == 0) return;
        var app = Send(objc_getClass("NSRunningApplication"), sel_registerName("runningApplicationWithProcessIdentifier:"), _last);
        if (app == 0) return;
        // macOS 14 以降は、いま前面にいる側が譲らないと切り替わらない
        Send(Send(objc_getClass("NSApplication"), sel_registerName("sharedApplication")), sel_registerName("yieldActivationToApplication:"), app);
        SendBool(app, sel_registerName("activateWithOptions:"), 0);
    }
}
