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
            if (!_windows.TryGetValue(end, out var window)) _windows[end] = window = new(_desk, screen.WorkingArea, screen.Scaling, end.OnRight);
            window.Show(notes);
            foreach (var n in notes) _spots[n.Id] = window.SpotOf(n.Id);
        }
        _watch.IsEnabled = _windows.Count > 0;
    }

    (int Monitor, bool OnRight) EndFor(NotePlace p, IReadOnlyList<Screen> screens, Display[] monitors)
    {
        var at = new PixelPoint(p.X, p.Y);
        var here = Enumerable.Range(0, screens.Count).MinBy(i => Away(screens[i].Bounds, at));
        return ShelfPlace.For(monitors, here, p.X + p.Width * screens[here].Scaling / 2, _desk.Settings.BookmarkSide);
    }

    static long Away(PixelRect s, PixelPoint at)
    {
        long x = Math.Max(0, Math.Max(s.X - at.X, at.X - s.Right + 1)), y = Math.Max(0, Math.Max(s.Y - at.Y, at.Y - s.Bottom + 1));
        return x * x + y * y;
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
