using WaftLeaf.Core;

namespace WaftLeaf.Core.Tests;

public sealed class NoteFileTests : IDisposable
{
    static readonly DateTimeOffset T0 = new(2026, 12, 25, 9, 0, 0, TimeSpan.FromHours(9));
    readonly string _dir = Directory.CreateTempSubdirectory("waftleaf").FullName;
    string Main => Path.Combine(_dir, "notes.json");
    NoteFile File_ => new(_dir);

    public void Dispose() => Directory.Delete(_dir, true);

    static NoteBook Book(params string[] texts)
    {
        var book = new NoteBook();
        foreach (var t in texts) book.Add(T0, t, "sun", new NotePlace(1, 2, 240, 200));
        return book;
    }

    static string[] Texts(LoadResult r) => [.. r.Book.Notes.Select(n => n.Text)];

    [Fact]
    public void 保存した付箋とゴミ箱が_読み直しても同じになる()
    {
        var book = Book("一行目\n二行目 🍃", "b");
        book.Peel(book.Notes.Single(n => n.Text == "b").Id, T0);
        File_.Save(book, T0);

        var loaded = File_.Load();
        Assert.Equal(LoadStatus.Ok, loaded.Status);
        Assert.Equal(["一行目\n二行目 🍃"], Texts(loaded));
        Assert.Equal(T0, Assert.Single(loaded.Book.Trash).PeeledAt);
    }

    [Fact]
    public void 初回起動は空で始まる() => Assert.Equal(LoadStatus.New, File_.Load().Status);

    [Theory]
    [InlineData("")]
    [InlineData("{ 壊れた")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("""{"version":1,"notes":[null]}""")]
    public void 壊れたファイルは退避され_前日のバックアップから復元される(string broken)
    {
        File_.Save(Book("昨日"), T0);
        File_.Save(Book("昨日", "今日"), T0.AddDays(1));
        File.WriteAllText(Main, broken);

        var loaded = File_.Load();
        Assert.Equal(LoadStatus.Recovered, loaded.Status);
        Assert.Equal(["昨日"], Texts(loaded));
        Assert.Contains(Directory.GetFiles(_dir), f => Path.GetFileName(f).StartsWith("notes.broken-") && File.ReadAllText(f) == broken);
    }

    [Fact]
    public void 本体が消えてもバックアップがあれば復元される()
    {
        File_.Save(Book("昨日"), T0);
        File_.Save(Book("今日"), T0.AddDays(1));
        File.Delete(Main);
        Assert.Equal(LoadStatus.Recovered, File_.Load().Status);
    }

    [Fact]
    public void 同じ日に何度保存しても_その日の最初の内容がバックアップに残る()
    {
        File_.Save(Book("昨日"), T0);
        for (var i = 0; i < 5; i++) File_.Save(Book($"誤って上書き{i}"), T0.AddDays(1).AddMinutes(i));
        File.WriteAllText(Main, "x");
        Assert.Equal(["昨日"], Texts(File_.Load()));
    }

    [Fact]
    public void 控えは新しい3日分だけが残り_壊れたときは一番新しい控えから戻る()
    {
        for (var d = 0; d < 6; d++) File_.Save(Book($"{d}"), T0.AddDays(d));
        Assert.Equal(["notes.backup-20261228.json", "notes.backup-20261229.json", "notes.backup-20261230.json"],
            Directory.GetFiles(_dir, "notes.backup-*.json").Select(Path.GetFileName).Order());
        File.WriteAllText(Main, "x");
        Assert.Equal(["4"], Texts(File_.Load()));
    }

    [Fact]
    public void 新しい版のアプリが書いたファイルは_読み込まず上書きもしない()
    {
        const string future = """{"version":999,"notes":[]}""";
        File.WriteAllText(Main, future);
        var file = File_;
        Assert.Equal(LoadStatus.TooNew, file.Load().Status);
        Assert.Throws<InvalidOperationException>(() => file.Save(Book("x"), T0));
        Assert.Equal(future, File.ReadAllText(Main));
    }
}
