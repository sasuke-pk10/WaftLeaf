using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Avalonia.Styling;
using WaftLeaf.App.Platform;
using WaftLeaf.Core;

namespace WaftLeaf.App.Board;

public partial class SettingsPage : UserControl
{
    readonly Shell _shell;
    readonly Desk _desk;
    readonly List<HotkeyBox> _keys = [];
    TrashRetention? _shorten;
    bool _filling;

    public static string Version { get; } = typeof(SettingsPage).Assembly.GetName().Version!.ToString(3);

    public SettingsPage(Shell shell)
    {
        (_shell, _desk) = (shell, shell.Desk);
        InitializeComponent();
        foreach (var action in Enum.GetValues<HotkeyAction>())
        {
            var box = new HotkeyBox(shell, action);
            _keys.Add(box);
            (action.IsGlobal() ? GlobalKeys : NoteKeys).Children.Add(box);
        }
        ResetKeys.Click += (_, _) => _shell.SetHotkeys(AppSettings.DefaultHotkeys);

        Choices(Brightness, "brightness", [("Windows に合わせる", PaperBrightness.FollowSystem), ("明るい", PaperBrightness.Light), ("暗い", PaperBrightness.Dark)], b =>
        {
            _desk.Settings.Brightness = b;
            _desk.SaveSettings();
            _desk.ApplyBrightness();
        });
        Choices(Side, "side", [("自動", ShelfSide.Auto), ("左", ShelfSide.Left), ("右", ShelfSide.Right)], side =>
        {
            _desk.Settings.BookmarkSide = side;
            _desk.SaveSettings();
            _desk.RefreshBookmarks();
        });
        Choices(Retention, "retention", [("1時間", TrashRetention.OneHour), ("12時間", TrashRetention.TwelveHours), ("24時間", TrashRetention.OneDay), ("7日", TrashRetention.SevenDays)], ChooseRetention);
        ShortenYes.Click += (_, _) => { if (_shorten is { } r) SetRetention(r); };
        ShortenNo.Click += (_, _) => { _shorten = null; Refresh(); };

        LaunchSwitch.IsCheckedChanged += async (_, _) => { if (!_filling) ShowLaunch(await _desk.Platform.SetLaunchAtLoginAsync(LaunchSwitch.IsChecked == true)); };
        AutoCheckSwitch.IsCheckedChanged += (_, _) =>
        {
            if (_filling) return;
            _desk.Settings.CheckUpdates = AutoCheckSwitch.IsChecked == true;
            _desk.SaveSettings();
        };
        UpdateButton.Click += (_, _) =>
        {
            if (_shell.Updates.State is UpdateState.Available or UpdateState.InstallFailed) _shell.Install();
            else _ = _shell.Updates.CheckAsync();
        };
        ExportButton.Click += async (_, _) => await ExportAsync();
        ExportNote.Text = "すべての付箋を、テキストか JSON で保存します。ゴミ箱は含みません。WaftLeaf に読み込むことはできません";
        AttachedToVisualTree += async (_, _) => ShowLaunch(await _desk.Platform.GetLaunchAtLoginAsync());
        Refresh();
        RefreshUpdate();
    }

    public bool IsListening => _keys.Any(k => k.IsListening);
    public HotkeyBox KeyOf(HotkeyAction action) => _keys[(int)action];

    void Choices<T>(Panel host, string group, (string Name, T Value)[] items, Action<T> chosen) where T : struct
    {
        foreach (var (name, value) in items)
        {
            var b = new RadioButton { Content = name, GroupName = group, Tag = value, Theme = (ControlTheme)Application.Current!.FindResource("SegmentTheme")! };
            b.IsCheckedChanged += (_, _) => { if (!_filling && b.IsChecked == true) chosen(value); };
            host.Children.Add(b);
        }
    }

    void ChooseRetention(TrashRetention r)
    {
        var lost = _desk.Book.CountExpired(_desk.Time.GetLocalNow(), r.ToTimeSpan());
        if (lost == 0) { SetRetention(r); return; }
        _shorten = r;
        ShortenText.Text = $"ゴミ箱の {lost}枚がすぐに消えます";
        ShortenRow.IsVisible = true;
        ShortenNo.Focus();
    }

    void SetRetention(TrashRetention r)
    {
        _shorten = null;
        _desk.Settings.TrashRetention = r;
        _desk.SaveSettings();
        _desk.PurgeTrash();
        Refresh();
    }

    public void Refresh()
    {
        _filling = true;
        foreach (var k in _keys) k.Refresh();
        foreach (var b in Brightness.Children.OfType<RadioButton>()) b.IsChecked = Equals(b.Tag, _desk.Settings.Brightness);
        foreach (var b in Side.Children.OfType<RadioButton>()) b.IsChecked = Equals(b.Tag, _desk.Settings.BookmarkSide);
        foreach (var b in Retention.Children.OfType<RadioButton>()) b.IsChecked = Equals(b.Tag, _shorten ?? _desk.Settings.TrashRetention);
        AutoCheckSwitch.IsChecked = _desk.Settings.CheckUpdates;
        ShortenRow.IsVisible = _shorten is not null;
        _filling = false;
    }

    void ShowLaunch(LaunchAtLogin state)
    {
        _filling = true;
        LaunchSwitch.IsChecked = state == LaunchAtLogin.On;
        LaunchSwitch.IsEnabled = state is LaunchAtLogin.On or LaunchAtLogin.Off;
        LaunchNote.Text = state switch
        {
            LaunchAtLogin.BlockedByUser => "Windows の設定の「スタートアップ」で切られています。そちらで入れてください",
            LaunchAtLogin.Unavailable => "Microsoft Store から入れた版で使えます",
            _ => "Windows にサインインしたら、付箋を元の場所に出します",
        };
        _filling = false;
    }

    public void RefreshUpdate()
    {
        var state = _shell.Updates.State;
        (UpdateNote.Text, UpdateButton.Content) = state switch
        {
            UpdateState.Checking => ("新しい版を確認しています…", "確認中…"),
            UpdateState.UpToDate => ($"最新の版です（{_shell.Updates.LastCheck?.ToLocalTime():HH:mm} に確認）", "更新を確認"),
            UpdateState.Available => ("新しい版があります。付箋はそのまま残ります", "更新して再起動"),
            UpdateState.Installing => ("更新を準備しています。終わると自動で開き直します", "更新中…"),
            UpdateState.NotFromStore => ("Microsoft Store から入れた版ではないため、確認できません", "更新を確認"),
            UpdateState.CheckFailed => ("確認できませんでした。通信の状態を確かめてください", "もう一度"),
            UpdateState.InstallFailed => ("更新できませんでした。付箋はそのまま残っています", "もう一度"),
            _ => ("まだ確認していません", "更新を確認"),
        };
        UpdateButton.IsEnabled = state is not (UpdateState.Checking or UpdateState.Installing);
        UpdateButton.Classes.Set("primary", state == UpdateState.Available);
        UpdateButton.Classes.Set("plain", state != UpdateState.Available);
    }

    async Task ExportAsync()
    {
        var text = new FilePickerFileType("テキスト") { Patterns = ["*.txt"], AppleUniformTypeIdentifiers = ["public.plain-text"] };
        var json = new FilePickerFileType("JSON") { Patterns = ["*.json"], AppleUniformTypeIdentifiers = ["public.json"] };
        if (TopLevel.GetTopLevel(this) is not { } top) return;
        using var file = await top.StorageProvider.SaveFilePickerAsync(new()
        {
            Title = "付箋を書き出す",
            SuggestedFileName = $"WaftLeaf {_desk.Time.GetLocalNow():yyyy-MM-dd}",
            DefaultExtension = "txt",
            FileTypeChoices = [text, json],
        });
        if (file is null) return;
        var notes = _desk.Book.Notes;
        try
        {
            await using var stream = await file.OpenWriteAsync();
            stream.SetLength(0);
            await stream.WriteAsync(file.Name.EndsWith(".json", StringComparison.OrdinalIgnoreCase)
                ? NoteText.ExportAsJson(notes)
                : [.. System.Text.Encoding.UTF8.Preamble, .. System.Text.Encoding.UTF8.GetBytes(NoteText.ExportAsText(notes))]);
            ExportNote.Text = $"{notes.Count}枚を {file.Name} に書き出しました";
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log.Write("書き出せない", e);
            ExportNote.Text = "書き出せませんでした。別の場所を選んでください";
        }
    }
}
