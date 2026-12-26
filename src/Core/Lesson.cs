namespace WaftLeaf.Core;

public enum LessonStep { New, Hide, Return, Peel, Done }

/// <summary>
/// 初めての案内で、いまどの操作を試しているか。どの付箋で試してもよく、場面に入ったときから何が変わったかだけを見る。
/// 特定の1枚を追うと、別の付箋で試した人が先へ進めなくなる。
/// </summary>
public sealed class Lesson
{
    IReadOnlyList<Note> _before;

    public Lesson(NoteBook book) => _before = book.All;

    public LessonStep Step { get; private set; }

    /// <summary>いまの操作ができたか。<see cref="Next"/> で次の場面へ進む。それまでに済ませた次の操作は、進んだ後の <see cref="Watch"/> で拾う。</summary>
    public bool IsDone { get; private set; }

    /// <summary>できた瞬間だけ true。</summary>
    public bool Watch(NoteBook book)
    {
        if (IsDone || Step == LessonStep.Done) return false;
        var before = _before.ToDictionary(n => n.Id);
        _before = book.All;
        return IsDone = book.All.Any(n => Did(before.GetValueOrDefault(n.Id), n));
    }

    public void Next()
    {
        if (Step != LessonStep.Done) (Step, IsDone) = (Step + 1, false);
    }

    bool Did(Note? was, Note now) => Step switch
    {
        // 文字を打つまで待つと、キーは効いているのに進まないように見える
        LessonStep.New => was is null && now.PeeledAt is null,
        LessonStep.Hide => now is { IsHidden: true, PeeledAt: null } && was is not { IsHidden: true },
        LessonStep.Return => now is { IsHidden: false, PeeledAt: null } && was is { IsHidden: true },
        LessonStep.Peel => now.PeeledAt is not null && was is not { PeeledAt: not null },
        _ => false,
    };
}
