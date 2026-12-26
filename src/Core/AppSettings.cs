using System.Text.Json;
using System.Text.Json.Nodes;

namespace WaftLeaf.Core;

public enum HotkeyAction { NewNote, Board, ToggleAll, LastNote, NextNote, Hide, Peel, NextPaper, Shelf }

public static class HotkeyActionExtensions
{
    /// <summary>どのアプリを使っていても効くか。そうでないものは、付箋に書いている間だけ効く。</summary>
    public static bool IsGlobal(this HotkeyAction a) => a is HotkeyAction.NewNote or HotkeyAction.Board or HotkeyAction.ToggleAll or HotkeyAction.LastNote or HotkeyAction.Shelf;
}

public enum TrashRetention { OneHour, TwelveHours, OneDay, SevenDays }

public enum PaperBrightness { FollowSystem, Light, Dark }

public static class TrashRetentionExtensions
{
    public static TimeSpan ToTimeSpan(this TrashRetention r) => r switch
    {
        TrashRetention.OneHour => TimeSpan.FromHours(1),
        TrashRetention.OneDay => TimeSpan.FromDays(1),
        TrashRetention.SevenDays => TimeSpan.FromDays(7),
        _ => TimeSpan.FromHours(12),
    };
}

public sealed class AppSettings
{
    public static readonly IReadOnlyDictionary<HotkeyAction, Hotkey> DefaultHotkeys = new Dictionary<HotkeyAction, Hotkey>
    {
        [HotkeyAction.NewNote] = new(KeyMods.Alt | KeyMods.Shift, 'S'),
        [HotkeyAction.Board] = new(KeyMods.Alt | KeyMods.Shift, 'W'),
        [HotkeyAction.ToggleAll] = new(KeyMods.Alt | KeyMods.Shift, 'Q'),
        [HotkeyAction.LastNote] = new(KeyMods.Alt | KeyMods.Shift, 'Z'),
        [HotkeyAction.NextNote] = new(KeyMods.Ctrl, Hotkey.Tab),
        [HotkeyAction.Hide] = new(KeyMods.Ctrl, 'W'),
        [HotkeyAction.Peel] = new(KeyMods.Ctrl, 'D'),
        [HotkeyAction.NextPaper] = new(KeyMods.Ctrl, 'E'),
        [HotkeyAction.Shelf] = new(KeyMods.Alt | KeyMods.Shift, 'A'),
    };

    public Dictionary<HotkeyAction, Hotkey> Hotkeys { get; } = new(DefaultHotkeys);
    public TrashRetention TrashRetention { get; set; } = TrashRetention.TwelveHours;
    public bool CheckUpdates { get; set; } = true;
    public PaperBrightness Brightness { get; set; } = PaperBrightness.FollowSystem;
    public string? LastPaper { get; set; }

    /// <summary>隠した付箋のしおりを置く高さ。画面の上端が 0、下端が 1。</summary>
    public double BookmarkHeight { get; set; } = 0.3;

    /// <summary>しおりを出す端。</summary>
    public ShelfSide BookmarkSide { get; set; } = ShelfSide.Auto;
}

public sealed class SettingsFile(string directory)
{
    readonly string _path = Path.Combine(directory, "settings.json");

    /// <summary>項目ごとに読む。1つが読めなくても、ほかの設定は生かす。</summary>
    public AppSettings Load()
    {
        var s = new AppSettings();
        if (!File.Exists(_path)) return s;
        JsonObject? root;
        try { root = JsonNode.Parse(File.ReadAllBytes(_path)) as JsonObject; }
        catch (JsonException) { return s; }

        if (Enum.TryParse<TrashRetention>(Text(root, "trashRetention"), out var r) && Enum.IsDefined(r)) s.TrashRetention = r;
        if (bool.TryParse(Text(root, "checkUpdates"), out var c)) s.CheckUpdates = c;
        if (Enum.TryParse<PaperBrightness>(Text(root, "brightness"), out var b) && Enum.IsDefined(b)) s.Brightness = b;
        if (Enum.TryParse<ShelfSide>(Text(root, "bookmarkSide"), out var side) && Enum.IsDefined(side)) s.BookmarkSide = side;
        s.LastPaper = Text(root, "lastPaper");
        if (double.TryParse(Text(root, "bookmarkHeight"), System.Globalization.CultureInfo.InvariantCulture, out var h) && h is >= 0 and <= 1) s.BookmarkHeight = h;
        var unsaved = new List<HotkeyAction>();
        foreach (var action in Enum.GetValues<HotkeyAction>())
            if (Hotkey.Parse(Text(root?["hotkeys"] as JsonObject, action.ToString())) is { } key && key.Fits(action)) s.Hotkeys[action] = key;
            else unsaved.Add(action);
        foreach (var action in unsaved) GiveWay(s.Hotkeys, action);
        return s;
    }

    // 後の版で増えた操作の既定値が、使う人が前に決めたキーと重なることがある。決めたほうを残し、空いているキーへ移る
    static void GiveWay(Dictionary<HotkeyAction, Hotkey> keys, HotkeyAction action)
    {
        bool Free(Hotkey k) => !keys.Any(p => p.Key != action && p.Value == k);
        var mine = keys[action];
        if (Free(mine)) return;
        keys[action] = "AXDEFGHJKNRTUVBCMOPIYLQSWZ".Select(c => mine with { Vk = c }).First(k => k.Fits(action) && !k.IsLiltSpaceDefault && Free(k));
    }

    public void Save(AppSettings s)
    {
        Directory.CreateDirectory(directory);
        AtomicFile.Write(_path, JsonSerializer.SerializeToUtf8Bytes(new
        {
            TrashRetention = s.TrashRetention.ToString(),
            s.CheckUpdates,
            Brightness = s.Brightness.ToString(),
            s.LastPaper,
            s.BookmarkHeight,
            BookmarkSide = s.BookmarkSide.ToString(),
            Hotkeys = s.Hotkeys.ToDictionary(p => p.Key.ToString(), p => p.Value.ToString()),
        }, Json.Options));
    }

    static string? Text(JsonObject? o, string key) => (o?[key] as JsonValue)?.ToString();
}
