using System.Text.Json;

namespace WaftLeaf.Core;

public enum LoadStatus { New, Ok, Recovered, Unreadable, TooNew }

/// <param name="BrokenCopy">壊れていたファイルの退避先。</param>
public sealed record LoadResult(LoadStatus Status, NoteBook Book, string? BrokenCopy = null);

/// <summary>
/// 付箋を1つの JSON に保存する。置換による保存は書き込み途中の破損しか防げないため、
/// 「正しく書けた誤った内容」に備えて、その日の最初の保存の前に前回の内容を日付つきで残す。
/// </summary>
public sealed class NoteFile(string directory)
{
    const int Version = 1, BackupDays = 3;

    readonly string _path = Path.Combine(directory, "notes.json");
    bool _readOnly;

    sealed record Document(int Version, List<Note>? Notes);

    public LoadResult Load()
    {
        var backups = Backups();
        if (!File.Exists(_path) && backups.Count == 0) return new(LoadStatus.New, new());

        if (TryRead(_path, out var doc, out var tooNew)) return new(LoadStatus.Ok, new(doc!.Notes));
        if (tooNew)
        {
            _readOnly = true;
            return new(LoadStatus.TooNew, new());
        }

        string? broken = null;
        if (File.Exists(_path))
        {
            broken = Path.Combine(directory, $"notes.broken-{Guid.NewGuid():N}.json");
            File.Copy(_path, broken);
        }
        foreach (var backup in backups)
            if (TryRead(backup, out var old, out _)) return new(LoadStatus.Recovered, new(old!.Notes), broken);
        return new(LoadStatus.Unreadable, new(), broken);
    }

    public void Save(NoteBook book, DateTimeOffset now)
    {
        if (_readOnly) throw new InvalidOperationException("新しい版の WaftLeaf が書いたファイルのため、上書きしない");
        Directory.CreateDirectory(directory);

        var backup = Path.Combine(directory, $"notes.backup-{now:yyyyMMdd}.json");
        if (!File.Exists(backup) && TryRead(_path, out _, out _))
        {
            AtomicFile.Copy(_path, backup);
            foreach (var old in Backups().Skip(BackupDays)) File.Delete(old);
        }
        AtomicFile.Write(_path, JsonSerializer.SerializeToUtf8Bytes(new Document(Version, [.. book.All]), Json.Options));
    }

    List<string> Backups() => Directory.Exists(directory)
        ? [.. Directory.GetFiles(directory, "notes.backup-*.json").OrderDescending(StringComparer.Ordinal)]
        : [];

    static bool TryRead(string path, out Document? doc, out bool tooNew)
    {
        doc = null;
        tooNew = false;
        if (!File.Exists(path)) return false;
        try { doc = JsonSerializer.Deserialize<Document>(File.ReadAllBytes(path), Json.Options); }
        catch (JsonException) { return false; }
        tooNew = doc?.Version > Version;
        return doc is { Version: Version, Notes: not null };
    }
}
