using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform;
using Avalonia.Threading;
using WaftLeaf.App.Board;
using WaftLeaf.Core;

namespace WaftLeaf.App;

/// <summary>タスクトレイの常駐アイコン。左クリックで新しい付箋、右クリックでメニュー。</summary>
sealed class Tray : IDisposable
{
    readonly Shell _shell;
    readonly TrayIcon _icon;
    readonly NativeMenuItem _toggle = new(), _update = new();
    readonly List<(NativeMenuItem Item, string Name, HotkeyAction Action)> _keyed = [];

    public Tray(Shell shell, Action quit)
    {
        _shell = shell;
        var menu = new NativeMenu();
        Add(menu, "新しい付箋", HotkeyAction.NewNote);
        Add(menu, "一覧", HotkeyAction.Board, () => shell.ShowBoard(BoardTab.Notes));
        Add(menu, "", HotkeyAction.ToggleAll, () => { shell.Desk.ToggleAll(); shell.Desk.Platform.ReturnFocus(); }, _toggle);
        menu.Add(new NativeMenuItemSeparator());
        _update.Click += (_, _) =>
        {
            shell.ShowBoard(BoardTab.Settings);
            if (shell.Updates.State != UpdateState.Available) _ = shell.Updates.CheckAsync();
        };
        menu.Add(_update);
        var settings = new NativeMenuItem("設定");
        settings.Click += (_, _) => shell.ShowBoard(BoardTab.Settings);
        menu.Add(settings);
        menu.Add(new NativeMenuItemSeparator());
        var exit = new NativeMenuItem("終了");
        exit.Click += (_, _) => quit();
        menu.Add(exit);

        _icon = new() { ToolTipText = "WaftLeaf", Menu = menu };
        _icon.Clicked += (_, _) => shell.Desk.NewNote();
        Refresh();
        TrayIcon.SetIcons(Application.Current!, [_icon]);
        shell.Desk.Book.Changed += Refresh;
        shell.HotkeysChanged += Refresh;
        shell.Updates.Changed += Refresh;
    }

    void Add(NativeMenu menu, string name, HotkeyAction action, Action? run = null, NativeMenuItem? item = null)
    {
        item ??= new();
        // メニューが閉じると、Windows は直前のアプリへ入力を戻す。先に付箋を出すと打ち始めの文字がそちらへ入るので、閉じてから動く
        item.Click += (_, _) => Dispatcher.UIThread.Post(() => { if (run is null) _shell.Run(action); else run(); });
        _keyed.Add((item, name, action));
        menu.Add(item);
    }

    public void Refresh()
    {
        var anyVisible = _shell.Desk.Book.Notes.Any(n => !n.IsHidden);
        foreach (var (item, name, action) in _keyed)
        {
            var label = action == HotkeyAction.ToggleAll ? anyVisible ? "全部隠す" : "全部出す" : name;
            var header = $"{label}    {_shell.Desk.Settings.Hotkeys[action]}";
            if (item.Header != header) item.Header = header;
        }
        _toggle.IsEnabled = _shell.Desk.Book.Notes.Count > 0;
        _update.Header = _shell.Updates.State == UpdateState.Available ? "新しい版があります" : "更新を確認";
        var light = _shell.Desk.Platform.TaskbarIsLight;
        if (_light == light) return;
        _light = light;
        _icon.Icon = new(AssetLoader.Open(new($"avares://WaftLeaf/Assets/tray-{(light ? "light" : "dark")}.ico")));
    }

    bool? _light;

    public void Dispose()
    {
        _shell.Desk.Book.Changed -= Refresh;
        _shell.HotkeysChanged -= Refresh;
        _shell.Updates.Changed -= Refresh;
        _icon.Dispose();
    }
}
