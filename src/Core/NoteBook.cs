using System.Collections.Immutable;

namespace WaftLeaf.Core;

/// <summary>すべての付箋とゴミ箱。並びは「最後に使った順」（先頭が最新）。</summary>
public sealed class NoteBook
{
    // 自動保存が別のスレッドから読む。変えるたびに丸ごと差し替え、途中の状態を見せない
    volatile ImmutableList<Note> _all;

    public NoteBook(IEnumerable<Note>? notes = null) => _all = [.. notes ?? []];

    public event Action? Changed;

    public IReadOnlyList<Note> All => _all;
    public IReadOnlyList<Note> Notes => [.. _all.Where(n => n.PeeledAt is null)];
    public IReadOnlyList<Note> Trash => [.. _all.Where(n => n.PeeledAt is not null).OrderByDescending(n => n.PeeledAt)];

    public Note? Find(Guid id) => _all.Find(n => n.Id == id);

    public Note Add(DateTimeOffset now, string text, string paper, NotePlace place)
    {
        var note = new Note(Guid.NewGuid(), text, paper, place, false, now, now);
        _all = _all.Insert(0, note);
        Changed?.Invoke();
        return note;
    }

    public void SetText(Guid id, string text, DateTimeOffset now) => Update(id, n => n.Text == text ? n : n with { Text = text, UpdatedAt = now });
    public void SetPaper(Guid id, string paper) => Update(id, n => n with { Paper = paper });
    public void SetPlace(Guid id, NotePlace place) => Update(id, n => n with { Place = place });
    public void SetHidden(Guid id, bool hidden) => Update(id, n => n with { IsHidden = hidden });
    public void Peel(Guid id, DateTimeOffset now) => Update(id, n => n.PeeledAt is null ? n with { PeeledAt = now } : n);

    public Note? Restore(Guid id, DateTimeOffset now)
    {
        Update(id, n => n with { PeeledAt = null, IsHidden = false, UpdatedAt = now });
        Touch(id);
        return Find(id);
    }

    public void Touch(Guid id)
    {
        var i = _all.FindIndex(n => n.Id == id);
        if (i <= 0) return;
        var note = _all[i];
        _all = _all.RemoveAt(i).Insert(0, note);
        Changed?.Invoke();
    }

    /// <summary>1枚でも見えていれば全部隠し、すべて隠れていれば全部出す。戻り値は「隠したか」。</summary>
    public bool ToggleAll()
    {
        var hide = _all.Exists(n => n is { PeeledAt: null, IsHidden: false });
        _all = [.. _all.Select(n => n.PeeledAt is null ? n with { IsHidden = hide } : n)];
        Changed?.Invoke();
        return hide;
    }

    public Note? LastUsed() => _all.Find(n => n.PeeledAt is null);

    /// <summary>作った順で次の見えている付箋。使った順でたどると2枚の間を往復してしまうため。</summary>
    public Note? NextVisible(Guid from, bool backwards = false)
    {
        var current = Find(from);
        var others = _all.Where(n => n is { PeeledAt: null, IsHidden: false } && n.Id != from).ToList();
        if (current is null || others.Count == 0) return others.FirstOrDefault();
        var order = others.Append(current)
            .OrderByDescending(n => n.CreatedAt).ThenBy(n => n.Id).ToList();
        var i = order.IndexOf(current) + (backwards ? -1 : 1);
        return order[(i + order.Count) % order.Count];
    }

    public int CountExpired(DateTimeOffset now, TimeSpan retention) => _all.Count(n => IsExpired(n, now, retention));

    public int PurgeExpired(DateTimeOffset now, TimeSpan retention)
    {
        var before = _all.Count;
        Remove(n => IsExpired(n, now, retention));
        return before - _all.Count;
    }

    public void DeleteForever(Guid id) => Remove(n => n.Id == id && n.PeeledAt is not null);
    public void EmptyTrash() => Remove(n => n.PeeledAt is not null);

    void Remove(Predicate<Note> match)
    {
        var left = _all.RemoveAll(match);
        if (left == _all) return;
        _all = left;
        Changed?.Invoke();
    }

    static bool IsExpired(Note n, DateTimeOffset now, TimeSpan retention) => n.PeeledAt is { } at && now - at >= retention;

    void Update(Guid id, Func<Note, Note> change)
    {
        var i = _all.FindIndex(n => n.Id == id);
        if (i < 0) return;
        var next = change(_all[i]);
        if (next == _all[i]) return;
        _all = _all.SetItem(i, next);
        Changed?.Invoke();
    }
}
