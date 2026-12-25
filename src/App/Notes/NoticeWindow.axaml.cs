using Avalonia;
using Avalonia.Controls;
using Avalonia.Styling;

namespace WaftLeaf.App.Notes;

public sealed record Notice(string Heading, string Body, string PrimaryText, Action Primary, string SecondaryText = "閉じる", Action? Secondary = null);

/// <summary>画面の右下に出る、付箋の仲間のお知らせ。使っているアプリからフォーカスを奪わない。</summary>
public partial class NoticeWindow : Window
{
    const double Gap = 6;

    public NoticeWindow(Notice notice, bool dark)
    {
        InitializeComponent();
        RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
        (Heading.Text, Body.Text, Primary.Content, Secondary.Content) = (notice.Heading, notice.Body, notice.PrimaryText, notice.SecondaryText);
        Primary.Click += (_, _) => { Close(); notice.Primary(); };
        Secondary.Click += (_, _) => { Close(); notice.Secondary?.Invoke(); };
        SizeChanged += (_, _) => Place();
        Opened += (_, _) => { Place(); Sheet.Classes.Add("arrived"); };
    }

    void Place()
    {
        if ((Screens.Primary ?? Screens.All.FirstOrDefault()) is not { } screen) return;
        var size = PixelSize.FromSize(Bounds.Size, screen.Scaling);
        var gap = (int)(Gap * screen.Scaling);
        Position = new(screen.WorkingArea.Right - size.Width - gap, screen.WorkingArea.Bottom - size.Height - gap);
    }
}
