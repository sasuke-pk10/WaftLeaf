using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using WaftLeaf.App.Paper;
using WaftLeaf.Core;

namespace WaftLeaf.App.Board;

/// <summary>一覧の中の、付箋を小さくした1枚。</summary>
public partial class CardView : UserControl
{
    const int Preview = 300;
    readonly CardList _list;

    public CardView(CardList list)
    {
        _list = list;
        InitializeComponent();
        PointerPressed += (_, e) => { if (Model is { } m && e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) _list.Select(m, focus: true); };
        // ゴミ箱の紙は「元に戻す」を押したときだけ戻す。眺めるつもりのクリックで画面に出てこないようにする
        Tapped += (_, e) => { if (Model is { Asking: false, Note.PeeledAt: null } m && (e.Source as Visual)?.FindAncestorOfType<Button>(true) is null) _list.Open(m); };
        Toggle.Click += (_, _) => { if (Model is { } m) _list.Toggle(m); };
        Peel.Click += (_, _) => { if (Model is { } m) _list.AskRemove(m); };
        GotFocus += (_, _) => { if (Model is { } m) _list.Select(m, focus: false); };
        Restore.Click += (_, _) => { if (Model is { } m) _list.Open(m); };
        Discard.Click += (_, _) => { if (Model is { } m) _list.AskRemove(m); };
        Yes.Click += (_, _) => { if (Model is { } m) _list.Remove(m); };
        No.Click += (_, _) => _list.CancelAsk();
    }

    public CardModel? Model { get; private set; }

    public void Bind(CardModel? model)
    {
        if (Model is not null) Model.Changed -= Refresh;
        Model = model;
        IsVisible = model is not null;
        if (model is null) return;
        model.Changed += Refresh;
        Refresh();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        if (Model is not null) Model.Changed -= Refresh;
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Bind(Model);
    }

    void Refresh()
    {
        if (Model is not { } m) return;
        var (note, tone, trash) = (m.Note, m.Tone, m.Note.PeeledAt is not null);
        var text = note.Text.Length > Preview ? note.Text[..Preview] : note.Text;
        var (title, body) = NoteText.Split(text);
        var word = NoteText.IsWord(text) && !trash;

        Height = trash ? double.NaN : 154;
        Resources["Ink"] = new SolidColorBrush(tone.Ink);
        Resources["Faint"] = new SolidColorBrush(tone.Faint);
        Resources["Rib"] = new SolidColorBrush(tone.Rib);
        Card.Background = new SolidColorBrush(tone.Front);
        if (m.Selected && this.TryFindResource("LeafText", ActualThemeVariant, out var leaf)) Card.BorderBrush = (IBrush?)leaf;
        else Card.BorderBrush = new SolidColorBrush(tone.Edge);
        Card.BorderThickness = new(m.Selected ? 2 : 1);
        // 枠が太くなった分、中身がずれないようにする
        Card.Padding = new(m.Selected ? 0 : 1);
        Card.Classes.Set("selected", m.Selected);
        Card.Classes.Set("away", note.IsHidden && !trash);

        (Word.IsVisible, Word.Text) = (word, title);
        Words.IsVisible = !word;
        Title.Text = title.Length > 0 ? title : "（白紙の付箋）";
        Title.Opacity = title.Length > 0 ? 1 : 0.55;
        (Body.IsVisible, Body.Text, Body.MaxLines) = (body.Length > 0, body, trash ? 2 : 3);

        Rib.IsVisible = m.Writing;
        StateRow.IsVisible = !trash;
        HiddenMark.IsVisible = note.IsHidden;
        State.Text = m.Writing ? "入力中" : note.IsHidden ? "非表示" : m.Time;
        Meta.IsVisible = !trash;
        Meta.Text = m.Selected ? "開く ↵" : note.IsHidden ? m.Time : "";
        Tools.IsVisible = !trash && !m.Asking;
        Toggle.Content = note.IsHidden ? "出す" : "隠す";

        TrashRow.IsVisible = trash;
        if (trash)
        {
            Left.Text = $"残り {m.Time}";
            var urgent = m.Time.EndsWith('分') && !m.Time.Contains("時間");
            Left.Classes.Set("urgent", urgent);
            Bar.Width = 84 * Math.Clamp(m.Left, 0.03, 1);
            Bar.Background = urgent && this.TryFindResource("RustText", ActualThemeVariant, out var rust) ? (IBrush?)rust : new SolidColorBrush(tone.Rib);
        }

        Ask.IsVisible = m.Asking;
        Question.Text = trash ? "完全に消しますか？ 元に戻せません" : "剥がしますか？";
        Yes.Content = trash ? "消す  Enter" : "剥がす  Enter";
        AutomationProperties.SetName(this, m.Asking ? $"{Question.Text} Enterで{(trash ? "消す" : "剥がす")}、Escでやめる"
            : $"{Title.Text} {body}、{Papers.Get(note.Paper).Name}、{(trash ? Left.Text : State.Text)}");
    }

    /// <summary>この紙を写し取る。画面での位置と倍率も返す。</summary>
    public (PaperSprite Sprite, PixelPoint Origin, double Scale) TakeSprite()
    {
        Ask.IsVisible = false;
        var window = (Window)TopLevel.GetTopLevel(this)!;
        return (PaperSprite.Capture(Card, window.RenderScaling, Card.CornerRadius, Model!.Tone.Back), Card.PointToScreen(default), window.DesktopScaling);
    }
}
