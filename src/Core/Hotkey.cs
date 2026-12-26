namespace WaftLeaf.Core;

/// <summary>値は Win32 の MOD_* と同じ。</summary>
[Flags]
public enum KeyMods { None = 0, Alt = 1, Ctrl = 2, Shift = 4 }

/// <param name="Vk">Windows の仮想キーコード。</param>
public readonly record struct Hotkey(KeyMods Mods, int Vk)
{
    public const int Tab = 0x09;

    static readonly Dictionary<string, int> Named = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Tab"] = Tab, ["Space"] = 0x20, ["PageUp"] = 0x21, ["PageDown"] = 0x22, ["End"] = 0x23, ["Home"] = 0x24,
        ["Left"] = 0x25, ["Up"] = 0x26, ["Right"] = 0x27, ["Down"] = 0x28, ["Insert"] = 0x2D,
    };

    // LiltSpace は同じ作者の姉妹アプリ。先に登録した側だけがキーを受け取るので、既定値どうしを重ねない。
    static readonly HashSet<Hotkey> LiltSpace =
    [
        new(KeyMods.Ctrl | KeyMods.Alt, 0x25), new(KeyMods.Ctrl | KeyMods.Alt, 0x27), new(KeyMods.Ctrl | KeyMods.Alt, 0x26),
        new(KeyMods.Ctrl | KeyMods.Alt, 'N'), new(KeyMods.Ctrl | KeyMods.Alt, 'W'),
        new(KeyMods.Ctrl | KeyMods.Alt | KeyMods.Shift, 0x25), new(KeyMods.Ctrl | KeyMods.Alt | KeyMods.Shift, 0x27),
    ];

    public bool IsLiltSpaceDefault => LiltSpace.Contains(this);

    /// <summary>この操作に割り当ててよいか。</summary>
    public bool Fits(HotkeyAction action) => IsUsable && !IsTextEditing && !(action.IsGlobal() && Vk == Tab);

    // 文字を書くときに使う、コピーや取り消し、箇条書き、単語ごとの移動など。どこでも効くキーにすると、ほかのアプリでも使えなくなる
    bool IsTextEditing => Mods.HasFlag(KeyMods.Ctrl) && !Mods.HasFlag(KeyMods.Alt) && Vk is 'A' or 'C' or 'L' or 'V' or 'X' or 'Y' or 'Z' or (>= 0x21 and <= 0x28) or 0x2D;

    /// <summary>ショートカットとして使える組み合わせか。Ctrl か Alt を含まないと、普段の文字入力を奪ってしまう。</summary>
    public bool IsUsable => (Mods & (KeyMods.Ctrl | KeyMods.Alt)) != 0 && KeyName(Vk) is not null && !(Mods == KeyMods.Alt && Vk is 0x73 or 0x20 or Tab);

    public static Hotkey? Parse(string? text)
    {
        var mods = KeyMods.None;
        int? vk = null;
        foreach (var part in (text ?? "").Split('+', StringSplitOptions.TrimEntries))
        {
            if (part.ToLowerInvariant() is "ctrl" or "alt" or "shift") mods |= Enum.Parse<KeyMods>(part, ignoreCase: true);
            else if (vk is null && KeyCode(part) is { } code) vk = code;
            else return null;
        }
        return vk is { } v && new Hotkey(mods, v) is { IsUsable: true } key ? key : null;
    }

    public override string ToString() => string.Join('+', Parts());

    IEnumerable<string> Parts()
    {
        if (Mods.HasFlag(KeyMods.Ctrl)) yield return "Ctrl";
        if (Mods.HasFlag(KeyMods.Alt)) yield return "Alt";
        if (Mods.HasFlag(KeyMods.Shift)) yield return "Shift";
        yield return KeyName(Vk) ?? "?";
    }

    static int? KeyCode(string name)
    {
        if (Named.TryGetValue(name, out var vk)) return vk;
        if (name.Length == 1 && char.IsAsciiLetterOrDigit(name[0])) return char.ToUpperInvariant(name[0]);
        return name.Length is 2 or 3 && name[0] is 'F' or 'f' && int.TryParse(name.AsSpan(1), out var n) && n is >= 1 and <= 24 ? 0x6F + n : null;
    }

    static string? KeyName(int vk) => vk switch
    {
        >= 'A' and <= 'Z' or >= '0' and <= '9' => ((char)vk).ToString(),
        >= 0x70 and <= 0x87 => $"F{vk - 0x6F}",
        _ => Named.FirstOrDefault(p => p.Value == vk).Key,
    };
}
