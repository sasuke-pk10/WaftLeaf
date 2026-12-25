using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform;
using Avalonia.Threading;
using WaftLeaf.Core;

namespace WaftLeaf.App.Shelf;

/// <summary>
/// 隠した付箋のしおり。隠した付箋があった画面の左端に、紙の色を少しだけ覗かせる。
/// 右端はスクロールバー、上端は閉じるボタン、下端はタスクバーと重なるため、左端だけを使う。
/// </summary>
public sealed class Bookmarks : IDisposable
{
    readonly Desk _desk;
    readonly Screens _screens;
    readonly Dictionary<PixelRect, BookmarkWindow> _windows = [];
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
        var groups = _desk.Book.Notes.Where(n => n.IsHidden).GroupBy(n => ScreenOf(n.Place)).Where(g => g.Key is not null).ToDictionary(g => g.Key!, g => g.ToList());
        foreach (var gone in _windows.Keys.Where(k => groups.Keys.All(s => s.Bounds != k)).ToList())
        {
            _windows[gone].Close();
            _windows.Remove(gone);
        }
        foreach (var (screen, notes) in groups)
        {
            if (!_windows.TryGetValue(screen.Bounds, out var window)) _windows[screen.Bounds] = window = new(_desk, screen.WorkingArea, screen.Scaling, HasNeighbor(screen));
            window.Show(notes);
            foreach (var n in notes) _spots[n.Id] = window.SpotOf(n.Id);
        }
        _watch.IsEnabled = _windows.Count > 0;
    }

    Screen? ScreenOf(NotePlace p)
    {
        var at = new PixelPoint(p.X, p.Y);
        return _screens.ScreenFromPoint(at) ?? _screens.All.MinBy(s => Math.Abs(s.Bounds.Center.X - at.X) + Math.Abs(s.Bounds.Center.Y - at.Y));
    }

    // 左隣に画面があると、カーソルが端で止まらない
    bool HasNeighbor(Screen screen) =>
        _screens.All.Any(o => o.Bounds.Right == screen.Bounds.X && o.Bounds.Y < screen.Bounds.Bottom && o.Bounds.Bottom > screen.Bounds.Y);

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
