using Avalonia;
using Avalonia.Controls.Presenters;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Avalonia.Utilities;
using WaftLeaf.Core;

namespace WaftLeaf.App.Notes;

/// <summary>書いた文字はそのままに、マークダウンの印だけ見た目を変えて描く。</summary>
public sealed class NotePresenter : TextPresenter
{
    public static readonly StyledProperty<IBrush?> FaintBrushProperty = AvaloniaProperty.Register<NotePresenter, IBrush?>(nameof(FaintBrush));
    public static readonly StyledProperty<IBrush?> MarkBrushProperty = AvaloniaProperty.Register<NotePresenter, IBrush?>(nameof(MarkBrush));

    /// <summary>丸い書体では ` が隣の字に重なるので、コードだけ等幅にする。</summary>
    public static readonly StyledProperty<FontFamily> CodeFontProperty = AvaloniaProperty.Register<NotePresenter, FontFamily>(nameof(CodeFont), FontFamily.Default);

    // 書体の線は細すぎて、この文字の大きさでは見えない
    static readonly TextDecorationCollection Struck = [new() { Location = TextDecorationLocation.Strikethrough, StrokeThicknessUnit = TextDecorationUnit.Pixel, StrokeThickness = 1 }];

    readonly TextRunCache _runs = new();
    Size _room = Size.Infinity;

    public IBrush? FaintBrush { get => GetValue(FaintBrushProperty); set => SetValue(FaintBrushProperty, value); }
    public IBrush? MarkBrush { get => GetValue(MarkBrushProperty); set => SetValue(MarkBrushProperty, value); }

    public FontFamily CodeFont { get => GetValue(CodeFontProperty); set => SetValue(CodeFontProperty, value); }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == FaintBrushProperty || change.Property == MarkBrushProperty) InvalidateTextLayout();
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        _room = availableSize;
        return base.MeasureOverride(availableSize);
    }

    // 文字や書体が変わったときだけ呼ばれる。カーソルの移動では、整えた文字を使い回す
    protected override void InvalidateTextLayout()
    {
        _runs?.Invalidate();
        base.InvalidateTextLayout();
    }

    protected override TextLayout CreateTextLayout()
    {
        var text = Text ?? "";
        var preedit = PreeditText ?? "";
        var at = Math.Clamp(CaretIndex, 0, text.Length);
        text = text.Insert(at, preedit);

        var inks = Markup.Read(text);

        var spans = new List<ValueSpan<TextRunProperties>>();
        for (int i = 0, from = 0; i < text.Length; i++)
        {
            if (i + 1 < text.Length && inks[i + 1] == inks[from] && Writing(i + 1) == Writing(from)) continue;
            if (inks[from] != Ink.Plain || Writing(from)) spans.Add(new(from, i + 1 - from, Style(inks[from], Writing(from))));
            from = i + 1;
        }
        return new(text, new Typeface(FontFamily, FontStyle, FontWeight, FontStretch), FontSize, Foreground, TextAlignment, TextWrapping,
            maxWidth: _room.Width > 0 ? _room.Width : double.PositiveInfinity, maxHeight: double.PositiveInfinity,
            lineHeight: LineHeight, letterSpacing: LetterSpacing, fontFeatures: FontFeatures, textStyleOverrides: spans, textRunCache: _runs);

        bool Writing(int i) => i >= at && i < at + preedit.Length;
    }

    GenericTextRunProperties Style(Ink ink, bool isWriting) => new(
        new Typeface(ink.HasFlag(Ink.Code) ? CodeFont : FontFamily, FontStyle, ink.HasFlag(Ink.Bold) ? FontWeight.Bold : FontWeight, FontStretch), FontSize,
        isWriting ? TextDecorations.Underline : ink.HasFlag(Ink.Done) ? Struck : null,
        ink.HasFlag(Ink.Mark) ? MarkBrush : (ink & (Ink.Faint | Ink.Done)) != 0 ? FaintBrush : Foreground);
}
