using System.Globalization;
using System.Text;
using System.Text.Json;

namespace WaftLeaf.Core;

/// <summary>付箋を一覧や書き出しで見せるときの文字。</summary>
public static class NoteText
{
    static readonly CultureInfo Japanese = CultureInfo.GetCultureInfo("ja-JP");

    /// <summary>空白で区切った語をすべて含むか。大文字と小文字、全角と半角、ひらがなとカタカナは区別しない。</summary>
    public static bool Matches(string text, string query)
    {
        const CompareOptions loose = CompareOptions.IgnoreCase | CompareOptions.IgnoreWidth | CompareOptions.IgnoreKanaType;
        return query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).All(w => Japanese.CompareInfo.IndexOf(text, w, loose) >= 0);
    }

    /// <summary>1行目を見出し、残りを本文とみなす。</summary>
    public static (string Title, string Body) Split(string text)
    {
        var trimmed = text.Trim();
        var end = trimmed.IndexOf('\n');
        return end < 0 ? (Markup.WithoutMark(trimmed), "") : (Markup.WithoutMark(trimmed[..end].TrimEnd()), trimmed[(end + 1)..].Trim());
    }

    /// <summary>1語だけの短い付箋か。離れていても読めるよう大きく見せる。</summary>
    public static bool IsWord(string text) => text.Trim() is { Length: > 0 and <= 8 } t && !t.Contains('\n') && Markup.WithoutMark(t) == t;

    public static string When(DateTimeOffset at, DateTimeOffset now)
    {
        var (a, n) = (at.ToOffset(now.Offset), now);
        return (n - a) switch
        {
            { TotalMinutes: < 1 } => "たった今",
            { TotalMinutes: < 60 } d => $"{(int)d.TotalMinutes}分前",
            _ when a.Date == n.Date => $"{a:HH:mm}",
            _ when a.Date == n.Date.AddDays(-1) => "昨日",
            _ => a.Year == n.Year ? $"{a.Month}/{a.Day}" : $"{a.Year}/{a.Month}/{a.Day}",
        };
    }

    public static string Remaining(TimeSpan left) => left switch
    {
        { TotalDays: >= 1 } => $"{left.Days}日{left.Hours}時間",
        { TotalHours: >= 1 } => $"{left.Hours}時間{left.Minutes}分",
        _ => $"{Math.Max(1, (int)Math.Ceiling(left.TotalMinutes))}分",
    };

    public static string ExportAsText(IEnumerable<Note> notes)
    {
        var s = new StringBuilder();
        foreach (var n in notes)
            s.Append("――― ").Append(n.CreatedAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)).AppendLine(" ―――")
                .AppendLine(n.Text.TrimEnd()).AppendLine();
        return s.ToString();
    }

    public static byte[] ExportAsJson(IEnumerable<Note> notes) =>
        JsonSerializer.SerializeToUtf8Bytes(notes.Select(n => new { n.Text, n.Paper, n.CreatedAt, n.UpdatedAt }), Json.Options);
}
