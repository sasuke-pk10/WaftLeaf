using WaftLeaf.Core;

namespace WaftLeaf.Core.Tests;

public class MarkupTests
{
    static string Show(string text)
    {
        var inks = Markup.Read(text);
        var starts = Enumerable.Range(0, text.Length).Where(i => i == 0 || inks[i] != inks[i - 1]).Append(text.Length).ToList();
        return string.Join(" ", starts.Zip(starts.Skip(1)).Where(s => inks[s.First] != Ink.Plain).Select(s => $"{text[s.First..s.Second]}={inks[s.First]}"));
    }

    [Theory]
    [InlineData("# 買い物", "# =Faint 買い物=Bold")]
    [InlineData("- 牛乳", "- =Mark")]
    [InlineData("メモ\r\n12. 牛乳\r\n", "12. =Mark")]
    [InlineData("- [x] 牛乳", "- [x] =Mark 牛乳=Done")]
    [InlineData("明日は**必ず**", "**=Faint 必ず=Bold **=Faint")]
    [InlineData("- **a**", "- =Mark **=Faint a=Bold **=Faint")]
    [InlineData("`a`", "`=Faint, Code a=Code `=Faint, Code")]
    [InlineData("#タグ -5度 2 ** 3 ** 4", "")]
    [InlineData("", "")]
    public void 印のある所だけ見た目が変わる(string text, string shown) => Assert.Equal(shown, Show(text));

    [Theory]
    [InlineData("# 買い物", "買い物")]
    [InlineData("- [ ] 牛乳", "牛乳")]
    [InlineData("・・・そうか", "・・・そうか")]
    [InlineData("- ", "- ")]
    [InlineData("牛乳", "牛乳")]
    public void 見出しに出すときは_行頭の印を除く(string line, string shown) => Assert.Equal(shown, Markup.WithoutMark(line));
}
