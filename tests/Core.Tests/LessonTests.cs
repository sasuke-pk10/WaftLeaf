using WaftLeaf.Core;

namespace WaftLeaf.Core.Tests;

public class LessonTests
{
    static readonly DateTimeOffset Now = new(2026, 12, 27, 9, 0, 0, TimeSpan.Zero);
    readonly NoteBook _book = new();
    readonly Lesson _lesson;
    readonly Guid _welcome;

    public LessonTests()
    {
        _welcome = Add("ようこそ");
        _lesson = new(_book);
    }

    Guid Add(string text) => _book.Add(Now, text, "wakaba", new(0, 0, 200, 200)).Id;

    void Reach(LessonStep step) { while (_lesson.Step != step) _lesson.Next(); }

    [Fact]
    public void 新しい付箋が出れば_何も書かなくてもできたことになる()
    {
        _book.SetText(_welcome, "ようこそ。", Now);
        Assert.False(_lesson.Watch(_book));
        Add("");
        Assert.True(_lesson.Watch(_book));
        Assert.True(_lesson.IsDone);
        Assert.Equal(LessonStep.New, _lesson.Step);
    }

    [Fact]
    public void 隠す_戻す_剥がすは_どの付箋で試しても進む()
    {
        var other = Add("別の付箋");
        Reach(LessonStep.Hide);
        Assert.False(_lesson.Watch(_book));
        _book.SetHidden(other, true);
        Assert.True(_lesson.Watch(_book));

        _lesson.Next();
        Assert.False(_lesson.Watch(_book));
        _book.SetHidden(other, false);
        Assert.True(_lesson.Watch(_book));

        _lesson.Next();
        _book.Peel(_welcome, Now);
        Assert.True(_lesson.Watch(_book));
        _lesson.Next();
        Assert.Equal(LessonStep.Done, _lesson.Step);
    }

    [Fact]
    public void まとめて隠して_まとめて出しても進む()
    {
        Reach(LessonStep.Hide);
        _book.ToggleAll();
        Assert.True(_lesson.Watch(_book));
        _lesson.Next();
        _book.ToggleAll();
        Assert.True(_lesson.Watch(_book));
    }

    [Fact]
    public void 戻す場面に入ってから隠した付箋でも_戻せばできたことになる()
    {
        Reach(LessonStep.Return);
        _book.SetHidden(_welcome, true);
        Assert.False(_lesson.Watch(_book));
        _book.SetHidden(_welcome, false);
        Assert.True(_lesson.Watch(_book));
    }

    [Fact]
    public void 印が出ている間に次の操作を済ませても_見落とさない()
    {
        Add("");
        Assert.True(_lesson.Watch(_book));
        _book.SetHidden(_welcome, true);
        Assert.False(_lesson.Watch(_book));
        _lesson.Next();
        Assert.True(_lesson.Watch(_book));
    }

    [Fact]
    public void できたと言うのは一度だけで_違う操作や消えた付箋では進まない()
    {
        Reach(LessonStep.Hide);
        _book.Peel(_welcome, Now);
        Assert.False(_lesson.Watch(_book));
        _book.DeleteForever(_welcome);
        Assert.False(_lesson.Watch(_book));
        _book.SetHidden(Add("a"), true);
        Assert.True(_lesson.Watch(_book));
        _book.SetHidden(Add("b"), true);
        Assert.False(_lesson.Watch(_book));
    }
}
