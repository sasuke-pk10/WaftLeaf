using WaftLeaf.Core;

namespace WaftLeaf.Core.Tests;

public class NoteTextTests
{
    static readonly DateTimeOffset Now = new(2026, 12, 25, 9, 30, 0, TimeSpan.FromHours(9));

    [Theory]
    [InlineData("牛乳とたまご", "たまご", true)]
    [InlineData("Release メモ", "ｒｅｌｅａｓｅ めも", true)]
    [InlineData("牛乳とたまご", "牛乳 パン", false)]
    [InlineData("なんでも", "  ", true)]
    public void 検索は表記の揺れを気にせず_すべての語を含むものを探す(string text, string query, bool hit) =>
        Assert.Equal(hit, NoteText.Matches(text, query));

    [Theory]
    [InlineData("\n買い物\n・牛乳\n・パン\n", "買い物", "・牛乳\n・パン")]
    [InlineData("一行だけ", "一行だけ", "")]
    [InlineData("", "", "")]
    public void 一行目を見出しにする(string text, string title, string body) => Assert.Equal((title, body), NoteText.Split(text));

    [Theory]
    [InlineData(0, "たった今")]
    [InlineData(59, "59分前")]
    [InlineData(9 * 60, "00:30")]
    [InlineData(10 * 60, "昨日")]
    [InlineData(24 * 60 * 5, "12/20")]
    [InlineData(24 * 60 * 400, "2025/11/20")]
    public void いつ書いたかを短く表す(int minutesAgo, string expected) => Assert.Equal(expected, NoteText.When(Now.AddMinutes(-minutesAgo), Now));

    [Theory]
    [InlineData(0.2, "1分")]
    [InlineData(28, "28分")]
    [InlineData(702, "11時間42分")]
    [InlineData(60 * 24 * 6 + 180, "6日3時間")]
    public void ゴミ箱の残り時間(double minutes, string expected) => Assert.Equal(expected, NoteText.Remaining(TimeSpan.FromMinutes(minutes)));

    [Fact]
    public void 書き出しには_すべての付箋の本文が入る()
    {
        var book = new NoteBook();
        book.Add(Now, "一枚目\n二行目", "icho", default);
        book.Add(Now, "\"引用\"", "icho", default);
        var text = NoteText.ExportAsText(book.Notes);
        Assert.Contains("一枚目\n二行目", text.ReplaceLineEndings("\n"));
        using var json = System.Text.Json.JsonDocument.Parse(NoteText.ExportAsJson(book.Notes));
        Assert.Equal(["\"引用\"", "一枚目\n二行目"], json.RootElement.EnumerateArray().Select(n => n.GetProperty("text").GetString()));
    }
}
