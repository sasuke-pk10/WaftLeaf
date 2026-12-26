using WaftLeaf.Core;

namespace WaftLeaf.Core.Tests;

/// <summary>「|」がカーソル。2つあれば、その間を選んでいる。</summary>
public class ListEditTests
{
    static string Do(string marked, Func<string, int, int, TextEdit?> edit)
    {
        var from = marked.IndexOf('|');
        var to = marked.LastIndexOf('|');
        var text = marked.Replace("|", "");
        if (to != from) to--;
        if (edit(text, from, to) is not { } e) return "そのまま";
        var done = e.Apply(text);
        return e.SelectFrom == e.SelectTo ? done.Insert(e.SelectFrom, "|") : done.Insert(e.SelectTo, "|").Insert(e.SelectFrom, "|");
    }

    static string Enter(string s) => Do(s, (t, a, b) => ListEdit.Enter(t, a, b, "\n"));
    static string Tab(string s) => Do(s, (t, a, b) => ListEdit.Shift(t, a, b, false, "\n"));
    static string Back(string s) => Do(s, (t, a, b) => ListEdit.Shift(t, a, b, true, "\n"));
    static string Cycle(string s) => Do(s, (t, a, b) => ListEdit.Cycle(t, a, b, "\n"));
    static string Check(string s) => Do(s, (t, a, b) => ListEdit.Check(t, a, b, "\n"));

    [Theory]
    [InlineData("- 牛乳|", "- 牛乳\n- |")]
    [InlineData("* 牛乳|", "* 牛乳\n* |")]
    [InlineData("・牛乳|", "・牛乳\n・|")]
    [InlineData("1. 牛乳|", "1. 牛乳\n2. |")]
    [InlineData("9) 牛乳|", "9) 牛乳\n10) |")]
    [InlineData("- [x] 牛乳|", "- [x] 牛乳\n- [ ] |")]
    [InlineData("  - 牛乳|", "  - 牛乳\n  - |")]
    [InlineData("- 牛乳|とパン", "- 牛乳\n- |とパン")]
    [InlineData("- 牛乳|とか|パン", "- 牛乳\n- |パン")]
    public void Enterで_次の行にも同じ印が付く(string before, string after) => Assert.Equal(after, Enter(before));

    [Theory]
    [InlineData("- 牛乳\n- |", "- 牛乳\n|")]
    [InlineData("1. 牛乳\n2. |\nあと", "1. 牛乳\n|\nあと")]
    [InlineData("- a\n  - |", "- a\n- |")]
    [InlineData("1. a\n   1. b\n   2. |", "1. a\n   1. b\n2. |")]
    public void 中身のない行でEnterを押すと_1段戻るか_箇条書きが終わる(string before, string after) => Assert.Equal(after, Enter(before));

    [Theory]
    [InlineData("牛乳|")]
    [InlineData("-牛乳|")]
    [InlineData("2026.12.26|")]
    [InlineData("・・・そうか|")]
    [InlineData("1２. 牛乳|")]
    [InlineData("999999999. 牛乳|")]
    [InlineData("|- 牛乳")]
    [InlineData("- 牛|乳\n- パ|ン")]
    public void 箇条書きの続きでなければ_Enterには手を出さない(string s) => Assert.Equal("そのまま", Enter(s));

    [Theory]
    [InlineData("1. a|\n2. b\n3. c", "1. a\n2. |\n3. b\n4. c")]
    [InlineData("3. a|\n4. b", "3. a\n4. |\n5. b")]
    [InlineData("8. a|\n9. b\n   - c", "8. a\n9. |\n10. b\n    - c")]
    [InlineData("1. a|\n   - x\n2. b", "1. a\n2. |\n   - x\n3. b")]
    public void 番号の途中に足すと_続きの番号がずれる(string before, string after) => Assert.Equal(after, Enter(before));

    [Theory]
    [InlineData("10. a|\n20. b", "10. a\n11. |\n20. b")]
    [InlineData("1. a|\n1. b", "1. a\n2. |\n1. b")]
    public void 自分で付けたとびとびの番号は_勝手に直さない(string before, string after) => Assert.Equal(after, Enter(before));

    [Theory]
    [InlineData("- a\n- b|", "- a\n  - b|")]
    [InlineData("1. a\n2. b|\n3. c", "1. a\n   1. b|\n2. c")]
    [InlineData("10. a\n11. b|", "10. a\n    1. b|")]
    [InlineData("- z\n|- a\n- b\n|メモ", "- z\n  |- a\n  - b\n|メモ")]
    [InlineData("- a\n- |b\n- c|", "- a\n  - |b\n  - c|")]
    [InlineData("- a|", "- a|")]
    [InlineData("- a\n  - b|", "- a\n  - b|")]
    [InlineData("- a\n\t- b\n\t- c|", "- a\n\t- b\n      - c|")]
    public void Tabで_上の行の子になる(string before, string after) => Assert.Equal(after, Tab(before));

    [Theory]
    [InlineData("- a\n  - b|", "- a\n- b|")]
    [InlineData("1. a\n   1. b|\n2. c", "1. a\n2. b|\n3. c")]
    [InlineData("- z\n|  - a\n  - b\n|メモ", "- z\n|- a\n- b\n|メモ")]
    [InlineData("- a\n  - b|\n    - c", "- a\n- b|\n  - c")]
    [InlineData("- a|", "- a|")]
    [InlineData("- a\n\t- b\n\t\t- c|", "- a\n\t- b\n    - c|")]
    public void ShiftTabで_1段戻り_子も一緒に動く(string before, string after) => Assert.Equal(after, Back(before));

    [Fact]
    public void 箇条書きでない行では_Tabに手を出さない() => Assert.Equal("そのまま", Tab("牛乳|"));

    [Theory]
    [InlineData("牛乳|", "- 牛乳|")]
    [InlineData("|", "- |")]
    [InlineData("- 牛乳|", "- [ ] 牛乳|")]
    [InlineData("- [x] 牛乳|", "牛乳|")]
    [InlineData("|牛乳\nパン\n|メモ", "- |牛乳\n- パン\n|メモ")]
    [InlineData("|牛乳\n\nパン|", "- |牛乳\n\n- パン|")]
    public void 箇条書き_チェック_ただの行の順に変わる(string before, string after) => Assert.Equal(after, Cycle(before));

    [Theory]
    [InlineData("- [ ] 牛乳|", "- [x] 牛乳|")]
    [InlineData("- [x] 牛乳|", "- [ ] 牛乳|")]
    [InlineData("- [ ] |a\n|- [ ] b", "- [x] |a\n|- [ ] b")]
    [InlineData("- |a\n- [x] b|", "- [ ] |a\n- [x] b|")]
    [InlineData("1. [ ] |a\n2. [x] b|", "1. [x] |a\n2. [x] b|")]
    [InlineData("- 牛乳|", "- [ ] 牛乳|")]
    [InlineData("牛乳|", "そのまま")]
    public void チェックを入れて外せる(string before, string after) => Assert.Equal(after, Check(before));

    [Fact]
    public void 改行の記号が半端に残っていても_落ちない() => Assert.NotNull(ListEdit.Enter("- a\r", 4, 4, "\r\n"));

    [Fact]
    public void Windowsの改行でも_位置がずれない()
    {
        const string text = "メモ\r\n1. a\r\n2. b";
        var e = ListEdit.Enter(text, 8, 8, "\r\n")!;
        Assert.Equal("メモ\r\n1. a\r\n2. \r\n3. b", e.Apply(text));
        Assert.Equal("メモ\r\n1. a\r\n2. ".Length, e.SelectFrom);
    }
}
