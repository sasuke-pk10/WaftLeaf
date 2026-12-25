using WaftLeaf.App.Paper;
using WaftLeaf.Core;

namespace WaftLeaf.App.Board;

/// <summary>一覧に並ぶ1枚。同じ付箋には同じインスタンスを使い続け、変わったところだけ描き直す。</summary>
public sealed class CardModel(Note note)
{
    public Note Note { get; private set; } = note;
    public PaperTone Tone { get; private set; } = Papers.Get(note.Paper).Light;
    public string Time { get; private set; } = "";
    public bool Writing { get; private set; }
    public double Left { get; private set; }
    public bool Urgent { get; private set; }
    public bool Selected { get; private set; }
    public bool Asking { get; private set; }

    public event Action? Changed;

    /// <param name="left">ゴミ箱に残る時間の割合。</param>
    /// <param name="urgent">もうすぐゴミ箱から消えるか。</param>
    public void Update(Note note, PaperTone tone, string time, bool writing, double left, bool urgent)
    {
        if ((Note, Tone, Time, Writing, Left, Urgent) == (note, tone, time, writing, left, urgent)) return;
        (Note, Tone, Time, Writing, Left, Urgent) = (note, tone, time, writing, left, urgent);
        Changed?.Invoke();
    }

    public void Mark(bool selected, bool asking)
    {
        if ((Selected, Asking) == (selected, asking)) return;
        (Selected, Asking) = (selected, asking);
        Changed?.Invoke();
    }
}
