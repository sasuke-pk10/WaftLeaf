using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform;
using Avalonia.Threading;
using WaftLeaf.Core;

namespace WaftLeaf.App.Shelf;

/// <summary>
/// 隠した付箋のしおり。画面の端に、紙の色を少しだけ覗かせる。どの端に出すかは <see cref="ShelfPlace"/> が決める。
/// </summary>
public sealed class Bookmarks : IDisposable
{
    readonly Desk _desk;
    readonly Screens _screens;
    readonly Dictionary<(PixelRect Screen, bool OnRight), BookmarkWindow> _windows = [];
    readonly Dictionary<Guid, PixelPoint> _spots = [];
    readonly DispatcherTimer _watch;
    Action? _cancelled;
    bool _queued;

    public Bookmarks(Desk desk, Screens screens)
    {
        (_desk, _screens) = (desk, screens);
        desk.Book.Changed += Queue;
        desk.BrightnessChanged += Rebuild;
        screens.Changed += OnScreensChanged;
        // 動画や発表で画面いっぱいに使っている間は、しおりを引っ込める
        _watch = new(TimeSpan.FromSeconds(1), DispatcherPriority.Background, (_, _) => { foreach (var w in _windows.Values) w.Withdraw(desk.Platform.IsQuiet); });
        _watch.Stop();
    }

    public IReadOnlyCollection<BookmarkWindow> Windows => _windows.Values;

    /// <summary>しおりの中心（画面の座標）。隠していない付箋なら null。</summary>
    public PixelPoint? SpotOf(Guid id) => _spots.TryGetValue(id, out var at) ? at : null;

    public bool IsPicking => _windows.Values.Any(w => w.IsPicking);

    /// <summary>キーボードで選び始める。作業している画面のしおりを先にする。</summary>
    public bool Pick(Action cancelled)
    {
        if (_queued) Refresh();
        if (_windows.Count == 0) return false;
        _cancelled = cancelled;
        var here = _desk.ScreenForNew();
        var latest = _desk.Book.Notes.First(n => n.IsHidden).Id;
        _windows.Values.OrderByDescending(w => w.IsOn(here)).ThenByDescending(w => w.Has(latest)).First().Pick();
        return true;
    }

    public void Cancel()
    {
        if (_windows.Values.FirstOrDefault(w => w.IsPicking) is not { } window) return;
        window.StopPicking();
        _cancelled?.Invoke();
    }

    // 端まで来たら、別の画面のしおりへ続ける。ほかになければ反対の端へ回る
    void Pass(BookmarkWindow from, int by)
    {
        var all = _windows.Values.OrderBy(w => w.Position.X).ThenBy(w => w.Position.Y).ToList();
        var next = all[(all.IndexOf(from) + by + all.Count) % all.Count];
        if (next != from) from.StopPicking();
        next.Pick(fromEnd: by < 0);
    }

    void Queue()
    {
        if (_queued) return;
        _queued = true;
        Dispatcher.UIThread.Post(() => { if (_queued) Refresh(); }, DispatcherPriority.Background);
    }

    void OnScreensChanged(object? sender, EventArgs e) => Rebuild();

    void Rebuild()
    {
        foreach (var w in _windows.Values) w.Close();
        _windows.Clear();
        Refresh();
    }

    public void Refresh()
    {
        _queued = false;
        _spots.Clear();
        var screens = _screens.All;
        if (screens.Count == 0) return;
        Display[] monitors = [.. screens.Select(o => new Display(o.Bounds.X, o.Bounds.Y, o.Bounds.Right, o.Bounds.Bottom, o.WorkingArea.X, o.WorkingArea.Right))];
        var groups = _desk.Book.Notes.Where(n => n.IsHidden).GroupBy(n => EndFor(n.Place, screens, monitors))
            .ToDictionary(g => (screens[g.Key.Monitor].Bounds, g.Key.OnRight), g => (Screen: screens[g.Key.Monitor], Notes: g.ToList()));
        foreach (var gone in _windows.Keys.Except(groups.Keys).ToList())
        {
            _windows[gone].Close();
            _windows.Remove(gone);
        }
        foreach (var (end, (screen, notes)) in groups)
        {
            if (!_windows.TryGetValue(end, out var window)) _windows[end] = window = new(_desk, screen.WorkingArea, screen.Scaling, end.OnRight, Pass, Cancel);
            window.Show(notes);
            foreach (var n in notes) _spots[n.Id] = window.SpotOf(n.Id);
        }
        _watch.IsEnabled = _windows.Count > 0;
    }

    (int Monitor, bool OnRight) EndFor(NotePlace p, IReadOnlyList<Screen> screens, Display[] monitors)
    {
        var here = Placement.ScreenOf(p, [.. screens.Select(s => new ScreenArea(s.Bounds.X, s.Bounds.Y, s.Bounds.Width, s.Bounds.Height, s.Scaling))]);
        return ShelfPlace.For(monitors, here, p.X + (Placement.FrameLeft + p.Width / 2) * screens[here].Scaling, _desk.Settings.BookmarkSide);
    }

    public void Dispose()
    {
        _watch.Stop();
        _desk.Book.Changed -= Queue;
        _desk.BrightnessChanged -= Rebuild;
        _screens.Changed -= OnScreensChanged;
        foreach (var w in _windows.Values) w.Close();
        _windows.Clear();
    }
}
