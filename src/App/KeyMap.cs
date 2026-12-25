using Avalonia.Input;
using WaftLeaf.Core;

namespace WaftLeaf.App;

static class KeyMap
{
    public static Hotkey? ToHotkey(KeyEventArgs e)
    {
        var mods = KeyMods.None;
        if (e.KeyModifiers.HasFlag(KeyModifiers.Control)) mods |= KeyMods.Ctrl;
        if (e.KeyModifiers.HasFlag(KeyModifiers.Alt)) mods |= KeyMods.Alt;
        if (e.KeyModifiers.HasFlag(KeyModifiers.Shift)) mods |= KeyMods.Shift;
        return Vk(e.Key) is { } vk && !e.KeyModifiers.HasFlag(KeyModifiers.Meta) ? new(mods, vk) : null;
    }

    static int? Vk(Key key) => key switch
    {
        >= Key.A and <= Key.Z => 'A' + (key - Key.A),
        >= Key.D0 and <= Key.D9 => '0' + (key - Key.D0),
        >= Key.F1 and <= Key.F24 => 0x70 + (key - Key.F1),
        >= Key.Space and <= Key.Down => 0x20 + (key - Key.Space),
        Key.Tab => Hotkey.Tab,
        Key.Insert => 0x2D,
        _ => null,
    };
}
