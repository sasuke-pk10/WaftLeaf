using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.Threading;

namespace WaftLeaf.App.Notes;

public sealed record Notice(string Heading, string Body, string PrimaryText, Action Primary, string SecondaryText = "閉じる", Action? Secondary = null);

/// <summary>画面の右下に出る、付箋の仲間のお知らせ。使っているアプリからフォーカスを奪わない。</summary>
public partial class NoticeWindow : Window
{
    const double Gap = 6;

    /// <param name="key">お知らせへ移るキー。使えないときは null。</param>
    /// <param name="goBack">キーボードで答えた後に、使っていたアプリへ戻る。</param>
    public NoticeWindow(Notice notice, bool dark, string? key, Action goBack)
    {
        InitializeComponent();
        RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
        (Heading.Text, Body.Text, Primary.Content, Secondary.Content) = (notice.Heading, notice.Body, notice.PrimaryText, notice.SecondaryText);
        ShowKey();
        Primary.Click += (_, _) => Answer(notice.Primary);
        Secondary.Click += (_, _) => Answer(notice.Secondary);
        Activated += (_, _) => { (Key.Text, Key.IsVisible) = ("Enter 決定   Esc " + notice.SecondaryText, true); Primary.Focus(NavigationMethod.Tab); };
        Deactivated += (_, _) => ShowKey();
        KeyDown += (_, e) =>
        {
            if (e.Key != Avalonia.Input.Key.Escape) return;
            e.Handled = true;
            Answer(notice.Secondary);
        };
        // Alt+F4 で閉じられたら、Esc と同じ答えにする
        Closing += (_, e) =>
        {
            if (e.IsProgrammatic || e.CloseReason != WindowCloseReason.WindowClosing) return;
            e.Cancel = true;
            Dispatcher.UIThread.Post(() => Answer(notice.Secondary));
        };
        SizeChanged += (_, _) => Place();
        Opened += (_, _) => { Place(); Sheet.Classes.Add("arrived"); };

        void ShowKey() => (Key.Text, Key.IsVisible) = ($"{key} で選ぶ", key is not null);

        void Answer(Action? run)
        {
            var active = IsActive;
            Close();
            run?.Invoke();
            if (active) goBack();
        }
    }

    void Place()
    {
        if ((Screens.Primary ?? Screens.All.FirstOrDefault()) is not { } screen) return;
        var size = PixelSize.FromSize(Bounds.Size, screen.Scaling);
        var gap = (int)(Gap * screen.Scaling);
        Position = new(screen.WorkingArea.Right - size.Width - gap, screen.WorkingArea.Bottom - size.Height - gap);
    }
}
