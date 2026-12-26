using System.Text.RegularExpressions;

namespace WaftLeaf.Core;

[Flags]
public enum Ink { Plain = 0, Faint = 1, Mark = 2, Bold = 4, Done = 8, Code = 16 }

/// <summary>マークダウンの印を見分け、見た目だけを決める。文字は足しも引きもしない。</summary>
public static partial class Markup
{
    [GeneratedRegex(@"^#{1,3} (?=\S)")] private static partial Regex Heading();
    [GeneratedRegex(@"^\s*> ?")] private static partial Regex Quote();
    [GeneratedRegex(@"\*\*(?=\S)(?<in>[^*]+?)(?<=\S)\*\*")] private static partial Regex Strong();
    [GeneratedRegex(@"`(?<in>[^`]+)`")] private static partial Regex Code();

    /// <summary>1文字ごとの見た目。</summary>
    public static Ink[] Read(string text)
    {
        var inks = new Ink[text.Length];
        var start = 0;
        foreach (var raw in text.Split('\n'))
        {
            ReadLine(raw.TrimEnd('\r'), inks.AsSpan(start));
            start += raw.Length + 1;
        }
        return inks;
    }

    static void ReadLine(string line, Span<Ink> inks)
    {
        void Paint(Span<Ink> on, int from, int length, Ink ink) { for (var i = from; i < from + length; i++) on[i] |= ink; }

        if (Heading().Match(line) is { Success: true } h)
        {
            Paint(inks, 0, h.Length, Ink.Faint);
            Paint(inks, h.Length, line.Length - h.Length, Ink.Bold);
        }
        else if (ListLine.Parse(line) is { } l)
        {
            Paint(inks, l.Indent.Length, l.Prefix.Length - l.Indent.Length, Ink.Mark);
            if (l.IsDone) { Paint(inks, l.Prefix.Length, l.Body.Length, Ink.Done); return; }
        }
        else if (Quote().Match(line) is { Success: true } q) Paint(inks, 0, q.Length, Ink.Mark);

        foreach (Match m in Strong().Matches(line)) Wrap(inks, m, 2, Ink.Bold);
        foreach (Match m in Code().Matches(line)) { Wrap(inks, m, 1, Ink.Plain); Paint(inks, m.Index, m.Length, Ink.Code); }

        void Wrap(Span<Ink> on, Match m, int mark, Ink inside)
        {
            Paint(on, m.Index, mark, Ink.Faint);
            Paint(on, m.Index + mark, m.Length - mark * 2, inside);
            Paint(on, m.Index + m.Length - mark, mark, Ink.Faint);
        }
    }

    /// <summary>一覧の見出しなど、書き直せない所に出すときの、行頭の印を除いた文字。</summary>
    public static string WithoutMark(string line) => Heading().Match(line) is { Success: true } h ? line[h.Length..] : ListLine.Parse(line)?.Body is { Length: > 0 } body ? body : line;
}
