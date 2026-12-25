namespace WaftLeaf.Core;

/// <summary>X・Y は画面上の物理ピクセル、Width・Height は表示倍率をかける前の大きさ。</summary>
public readonly record struct NotePlace(int X, int Y, double Width, double Height);

public sealed record Note(
    Guid Id,
    string Text,
    string Paper,
    NotePlace Place,
    bool IsHidden,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? PeeledAt = null);
