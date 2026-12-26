using System.Text.RegularExpressions;

namespace WaftLeaf.Core;

/// <summary>箇条書きの1行。「- 」「1. 」「・」と、その後の「[ ] 」を見分ける。</summary>
public sealed partial record ListLine(string Indent, string Mark, string Gap, string Check, string Body)
{
    [GeneratedRegex(@"^(?<indent>[ \t]*)(?:(?<mark>[-*+•]|[0-9]{1,9}[.)])(?<gap> )|(?<mark>・(?!・))(?<gap>[ 　]?))(?<check>\[[ xX]\] )?(?<body>.*)$")]
    private static partial Regex Shape();

    public static ListLine? Parse(string line)
    {
        var m = Shape().Match(line);
        return m.Success ? new(m.Groups["indent"].Value, m.Groups["mark"].Value, m.Groups["gap"].Value, m.Groups["check"].Value, m.Groups["body"].Value) : null;
    }

    public const int LastNumber = 999_999_999;

    public int? Number => char.IsAsciiDigit(Mark[0]) ? int.Parse(Mark[..^1]) : null;
    public bool IsDone => Check.Length > 0 && Check[1] != ' ';
    /// <summary>字下げの深さ。タブは4桁ごとに進む。</summary>
    public int Depth => Indent.Aggregate(0, (at, c) => c == '\t' ? at / 4 * 4 + 4 : at + 1);
    public string Prefix => Indent + Mark + Gap + Check;

    /// <summary>入れ子にするときの字下げの幅。親の文字の始まりにそろえると、どのマークダウンでも入れ子として読まれる。</summary>
    public int ChildIndent => Mark == "・" ? 2 : Mark.Length + Gap.Length;

    public ListLine Numbered(int n) => this with { Mark = $"{n}{Mark[^1]}" };
    public override string ToString() => Prefix + Body;
}
