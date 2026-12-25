using System.Runtime.InteropServices;
using WaftLeaf.Core;

namespace WaftLeaf.App.Platform.Dev;

/// <summary>Mac で試すときも、どこでも効くキーで付箋を呼び出せるようにする。Alt は Option にあたる。</summary>
static class MacHotkeys
{
    const string Carbon = "/System/Library/Frameworks/Carbon.framework/Carbon";
    const uint KeyboardClass = 0x6B657962, HotKeyPressed = 5, DirectObject = 0x2D2D2D2D, HotKeyIdType = 0x686B6964, Signature = 0x5746544C;

    [StructLayout(LayoutKind.Sequential)] struct EventType { public uint Class, Kind; }
    [StructLayout(LayoutKind.Sequential)] struct KeyId { public uint Signature, Id; }
    delegate int Handler(nint next, nint e, nint data);

    [DllImport(Carbon)] static extern nint GetApplicationEventTarget();
    [DllImport(Carbon)] static extern int InstallEventHandler(nint target, Handler handler, nuint count, in EventType type, nint data, nint handlerRef);
    [DllImport(Carbon)] static extern int RegisterEventHotKey(uint code, uint mods, KeyId id, nint target, uint options, out nint key);
    [DllImport(Carbon)] static extern int UnregisterEventHotKey(nint key);
    [DllImport(Carbon)] static extern int GetEventParameter(nint e, uint name, uint type, nint actualType, nuint size, nint actualSize, out KeyId id);

    // Mac のキー番号は文字の順に並んでいない
    static readonly Dictionary<char, uint> Codes = "ASDFHGZXCV\0BQWERYT123465\0"
        .Select((c, i) => (c, i)).Where(k => k.c != '\0').Concat([('9', 25), ('7', 26), ('8', 28), ('0', 29), ('O', 31), ('U', 32), ('I', 34), ('P', 35), ('L', 37), ('J', 38), ('K', 40), ('N', 45), ('M', 46)])
        .ToDictionary(k => k.Item1, k => (uint)k.Item2);

    static readonly List<nint> Registered = [];
    static readonly Handler Received = OnPressed;
    static Action<HotkeyAction>? _pressed;

    public static IReadOnlyList<HotkeyAction> Register(IReadOnlyDictionary<HotkeyAction, Hotkey> keys, Action<HotkeyAction> pressed)
    {
        if (_pressed is null) InstallEventHandler(GetApplicationEventTarget(), Received, 1, new EventType { Class = KeyboardClass, Kind = HotKeyPressed }, 0, 0);
        _pressed = pressed;
        foreach (var key in Registered) UnregisterEventHotKey(key);
        Registered.Clear();

        var failed = new List<HotkeyAction>();
        foreach (var (action, key) in keys)
        {
            var id = new KeyId { Signature = Signature, Id = (uint)action };
            if (Codes.TryGetValue((char)key.Vk, out var code) && RegisterEventHotKey(code, Mods(key.Mods), id, GetApplicationEventTarget(), 0, out var registered) == 0) Registered.Add(registered);
            else failed.Add(action);
        }
        return failed;
    }

    static uint Mods(KeyMods mods) =>
        (mods.HasFlag(KeyMods.Shift) ? 0x200u : 0) | (mods.HasFlag(KeyMods.Alt) ? 0x800u : 0) | (mods.HasFlag(KeyMods.Ctrl) ? 0x1000u : 0);

    static int OnPressed(nint next, nint e, nint data)
    {
        if (GetEventParameter(e, DirectObject, HotKeyIdType, 0, (nuint)Marshal.SizeOf<KeyId>(), 0, out var id) == 0) _pressed?.Invoke((HotkeyAction)id.Id);
        return 0;
    }
}
