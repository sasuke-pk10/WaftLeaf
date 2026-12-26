using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using WaftLeaf.Core;

namespace WaftLeaf.App.Board;

/// <summary>押して、新しい組み合わせをそのまま打つと変わるショートカットの欄。</summary>
public sealed class HotkeyBox : UserControl
{
    readonly Shell _shell;
    readonly HotkeyAction _action;
    readonly Button _button = new() { Classes = { "plain", "hotkey" }, Width = 170, HorizontalContentAlignment = Avalonia.Layout.HorizontalAlignment.Left, FontWeight = Avalonia.Media.FontWeight.Medium };
    readonly TextBlock _note = new() { Classes = { "trouble" }, Margin = new(0, 3, 0, 0) };
    bool _listening;
    string? _why;

    public HotkeyBox(Shell shell, HotkeyAction action)
    {
        (_shell, _action) = (shell, action);
        _button[!FontFamilyProperty] = new Avalonia.Markup.Xaml.MarkupExtensions.DynamicResourceExtension("Mono");
        AutomationProperties.SetName(_button, $"{NameOf(action)}のショートカット");
        var name = new TextBlock { Classes = { "item" }, Text = NameOf(action) };
        DockPanel.SetDock(_button, Dock.Right);
        Content = new StackPanel { Children = { new DockPanel { Children = { _button, name } }, _note } };
        _button.Click += (_, _) => Listen();
        _button.AddHandler(KeyDownEvent, OnKey, RoutingStrategies.Tunnel);
        _button.LostFocus += (_, _) => { if (_listening) Stop(null); };
        Refresh();
    }

    public static string NameOf(HotkeyAction a) => a switch
    {
        HotkeyAction.NewNote => "新しい付箋",
        HotkeyAction.Board => "一覧を開く",
        HotkeyAction.ToggleAll => "全部隠す・出す",
        HotkeyAction.LastNote => "最後の付箋へ",
        HotkeyAction.Shelf => "しおりから選ぶ",
        HotkeyAction.NextNote => "次の付箋へ",
        HotkeyAction.Hide => "この付箋を隠す",
        HotkeyAction.NextPaper => "紙を次の色に",
        _ => "この付箋を剥がす",
    };

    public bool IsListening => _listening;
    public string Shown => _button.Content as string ?? "";
    public string Note => _note.Text ?? "";

    void Listen()
    {
        _listening = true;
        _why = null;
        _shell.PauseHotkeys();
        _button.Content = "新しいキーを押す…";
        (_note.Text, _note.IsVisible) = ("", false);
    }

    void OnKey(object? sender, KeyEventArgs e)
    {
        if (!_listening) return;
        e.Handled = true;
        if (e.Key == Key.Escape) { Stop(null); return; }
        // 修飾キーだけを押している途中
        if (KeyMap.ToHotkey(e) is not { } key) return;
        if (_shell.WhyNot(_action, key) is { } why) { Stop(why); return; }
        _listening = false;
        _shell.SetHotkeys([new(_action, key)]);
    }

    void Stop(string? why)
    {
        _listening = false;
        _why = why;
        _shell.ListenHotkeys();
        Refresh();
    }

    public void Refresh()
    {
        if (_listening) return;
        var key = _shell.Desk.Settings.Hotkeys[_action];
        var failed = _shell.FailedHotkeys.Contains(_action);
        _button.Content = key.ToString();
        _button.Classes.Set("failed", failed);
        _note.Text = _why ?? (failed ? "ほかのアプリが使っているため、いまは効きません。押して別のキーに変えてください"
            : _action.IsGlobal() && key.IsLiltSpaceDefault ? "LiltSpace の初期のキーと同じです" : "");
        _note.IsVisible = _note.Text.Length > 0;
    }
}
