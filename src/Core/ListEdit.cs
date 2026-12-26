namespace WaftLeaf.Core;

/// <summary>From から To までを Insert に置き換え、SelectFrom から SelectTo を選ぶ。</summary>
public sealed record TextEdit(int From, int To, string Insert, int SelectFrom, int SelectTo)
{
    public string Apply(string text) => text[..From] + Insert + text[To..];
}

/// <summary>箇条書きを書くときの手助け。書いた文字そのものを変え、見えない書式は持たない。手助けが要らないときは null を返す。</summary>
public static class ListEdit
{
    /// <summary>次の行にも印を付ける。中身のない行なら、入れ子を1段戻すか、箇条書きを終える。</summary>
    public static TextEdit? Enter(string text, int from, int to, string newLine)
    {
        var page = new Page(text, newLine);
        var at = page.LineAt(from);
        if (page.LineAt(to) != at || ListLine.Parse(page.Lines[at]) is not { } line) return null;
        var column = from - page.Start(at);
        if (column < line.Prefix.Length || line.Number >= ListLine.LastNumber) return null;
        if (line.Body.Trim().Length == 0) return line.Indent.Length > 0 ? Shift(text, from, to, true, newLine) : page.ReplaceTo(at, at, [""], at, 0);

        var tidy = page.IsTidy(at);
        var rest = page.Lines[at][(to - page.Start(at))..];
        var next = line with { Check = line.Check.Length > 0 ? "[ ] " : "", Body = rest };
        if (line.Number is { } n) next = next.Numbered(n + 1);
        var (first, last) = page.Block(at);
        var lines = page.Lines[first..(last + 1)];
        lines[at - first] = page.Lines[at][..column];
        lines.Insert(at - first + 1, next.ToString());
        if (tidy) Tidy(lines);
        return page.ReplaceTo(first, last, lines, at + 1, ListLine.Parse(lines[at - first + 1])!.Prefix.Length);
    }

    /// <summary>選んだ行の入れ子を1段深くするか戻す。箇条書きでなければ null。</summary>
    public static TextEdit? Shift(string text, int from, int to, bool outward, string newLine)
    {
        var page = new Page(text, newLine);
        var (a, b) = (page.LineAt(from), page.LineAt(to));
        if (ListLine.Parse(page.Lines[a]) is not { } head) return null;
        var (first, last) = page.Block(a);
        b = Math.Min(b, last);

        // 前にある行へそろえる。深くするなら同じ深さの行の子に、戻すなら1つ浅い行と同じ深さに
        var target = head.Depth;
        for (var i = a - 1; i >= first; i--)
        {
            if (ListLine.Parse(page.Lines[i]) is not { } above) continue;
            if (above.Depth > head.Depth) continue;
            if (above.Depth < head.Depth) { if (outward) target = above.Depth; break; }
            if (!outward) { target += above.ChildIndent; break; }
        }
        if (outward && target == head.Depth) target = 0;
        var by = target - head.Depth;
        if (by == 0) return new(from, from, "", from, to);

        var tidy = page.IsTidy(a);
        var lines = page.Lines[first..(last + 1)];
        // 子も一緒に動かす。残すと、親が変わってしまう
        while (b < last && ListLine.Parse(page.Lines[b + 1]) is { } child && child.Depth > head.Depth) b++;
        for (var i = a; i <= b; i++)
        {
            if (ListLine.Parse(page.Lines[i]) is not { } l) continue;
            lines[i - first] = (l with { Indent = new(' ', Math.Max(0, l.Depth + by)) }).ToString();
        }
        if (tidy) Tidy(lines);
        return page.Replace(first, last, lines, from, to);
    }

    /// <summary>選んだ行を、箇条書き → チェック → ただの行、の順に変える。</summary>
    public static TextEdit Cycle(string text, int from, int to, string newLine)
    {
        var page = new Page(text, newLine);
        var (a, b) = (page.LineAt(from), page.LineAt(to));
        var lines = page.Lines[a..(b + 1)];
        var head = ListLine.Parse(lines.Find(l => l.Trim().Length > 0) ?? "");
        for (var i = 0; i < lines.Count; i++)
        {
            if (lines[i].Trim().Length == 0 && lines.Count > 1) continue;
            var l = ListLine.Parse(lines[i]);
            var indent = l?.Indent ?? lines[i][..^lines[i].TrimStart(' ', '\t').Length];
            var body = l?.Body ?? lines[i][indent.Length..];
            lines[i] = indent + (head is null || head.Number is not null ? "- " : head.Check.Length == 0 ? "- [ ] " : "") + body;
        }
        return page.Replace(a, b, lines, from, to);
    }

    /// <summary>選んだ箇条書きのチェックを入れるか外す。まだなければ付ける。箇条書きでなければ null。</summary>
    public static TextEdit? Check(string text, int from, int to, string newLine)
    {
        var page = new Page(text, newLine);
        var (a, b) = (page.LineAt(from), page.LineAt(to));
        var lines = page.Lines[a..(b + 1)];
        if (lines.Select(ListLine.Parse).FirstOrDefault(l => l is not null) is not { } head) return null;
        var check = head.Check.Length > 0 && !head.IsDone ? "[x] " : "[ ] ";
        for (var i = 0; i < lines.Count; i++)
            if (ListLine.Parse(lines[i]) is { } l) lines[i] = (l with { Check = check }).ToString();
        return page.Replace(a, b, lines, from, to);
    }

    /// <summary>番号を振り直す。各段の最初の番号は、外側ではそのまま、入れ子では1にする。</summary>
    static void Tidy(List<string> lines)
    {
        var levels = new Stack<(int Depth, int? Number)>();
        for (var i = 0; i < lines.Count; i++)
        {
            if (ListLine.Parse(lines[i]) is not { } l) continue;
            while (levels.Count > 0 && levels.Peek().Depth > l.Depth) levels.Pop();
            var before = levels.Count > 0 && levels.Peek().Depth == l.Depth ? levels.Pop().Number : null;
            if (l.Number is { } n)
            {
                var right = before + 1 ?? (levels.Count > 0 ? 1 : n);
                if (right != n) lines[i] = (l = l.Numbered(right)).ToString();
            }
            levels.Push((l.Depth, l.Number));
        }
    }

    sealed class Page
    {
        readonly string _text, _newLine;
        readonly List<int> _starts = [0];

        public Page(string text, string newLine)
        {
            (_text, _newLine) = (text, text.Contains("\r\n") ? "\r\n" : text.Contains('\n') ? "\n" : newLine);
            for (var i = 0; i < text.Length; i++) if (text[i] == '\n') _starts.Add(i + 1);
            var lines = text.Split('\n');
            Lines = [.. lines.Select((l, i) => i < lines.Length - 1 && l.EndsWith('\r') ? l[..^1] : l)];
        }

        public List<string> Lines { get; }
        public int Start(int line) => _starts[line];
        public int LineAt(int index) => _starts.FindLastIndex(s => s <= index);

        /// <summary>空の行で区切られた、ひとまとまり。</summary>
        public (int First, int Last) Block(int at)
        {
            var (first, last) = (at, at);
            while (first > 0 && Belongs(first - 1)) first--;
            while (last < Lines.Count - 1 && Belongs(last + 1)) last++;
            return (first, last);
        }

        bool Belongs(int i) => ListLine.Parse(Lines[i]) is not null || (Lines[i].Trim().Length > 0 && Lines[i][0] is (' ' or '\t'));

        /// <summary>番号がきれいに並んでいるか。使う人がわざと付けた番号を、勝手に直さないために見る。</summary>
        public bool IsTidy(int at)
        {
            var (first, last) = Block(at);
            var now = Lines[first..(last + 1)];
            var tidied = now.ToList();
            Tidy(tidied);
            return now.SequenceEqual(tidied);
        }

        /// <summary>行を置き換える。選ぶ範囲は、変える前の位置を、行末からの距離を保って移す。</summary>
        public TextEdit Replace(int first, int last, List<string> lines, int from, int to)
        {
            var (a, b) = (LineAt(from), LineAt(to));
            return Make(first, last, lines, Move(a, from), Move(b, to));

            int Move(int line, int index)
            {
                var start = Start(first);
                if (line > last) return index;
                for (var i = first; i < line; i++) start += lines[i - first].Length + _newLine.Length;
                return start + Math.Max(0, lines[line - first].Length - (Lines[line].Length - (index - Start(line))));
            }
        }

        /// <summary>行を置き換え、指定した行の桁へカーソルを移す。</summary>
        public TextEdit ReplaceTo(int first, int last, List<string> lines, int line, int column)
        {
            var at = Start(first) + column;
            for (var i = first; i < line; i++) at += lines[i - first].Length + _newLine.Length;
            return Make(first, last, lines, at, at);
        }

        TextEdit Make(int first, int last, List<string> lines, int selectFrom, int selectTo)
        {
            var end = Start(last) + Lines[last].Length;
            return new(Start(first), end, string.Join(_newLine, lines), selectFrom, selectTo);
        }
    }
}
