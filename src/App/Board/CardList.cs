using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.VisualTree;
using WaftLeaf.Core;

namespace WaftLeaf.App.Board;

/// <summary>矢印キーで選べる紙の並び。何枚あっても、作るのは見えている分だけ。</summary>
public sealed class CardList : UserControl
{
    sealed record Row(CardModel First, CardModel? Second);

    sealed class RowView : UniformGrid
    {
        readonly List<CardView> _cards = [];

        public RowView(CardList list)
        {
            Columns = list._columns;
            for (var i = 0; i < Columns; i++) { var c = new CardView(list); _cards.Add(c); Children.Add(c); }
        }

        protected override void OnDataContextChanged(EventArgs e)
        {
            base.OnDataContextChanged(e);
            var row = DataContext as Row;
            _cards[0].Bind(row?.First);
            if (Columns > 1) _cards[1].Bind(row?.Second);
        }
    }

    readonly int _columns;
    readonly ItemsControl _items;
    readonly ObservableCollection<Row> _rows = [];
    readonly Dictionary<Guid, CardModel> _models = [];
    List<CardModel> _order = [];
    CardModel? _selected;
    bool _asking;

    public CardList(int columns)
    {
        _columns = columns;
        _items = new ItemsControl
        {
            ItemsSource = _rows,
            ItemsPanel = new FuncTemplate<Panel?>(() => new VirtualizingStackPanel()),
            ItemTemplate = new FuncDataTemplate<Row>((_, _) => new RowView(this), supportsRecycling: true),
        };
        KeyboardNavigation.SetTabNavigation(_items, KeyboardNavigationMode.Once);
        Content = new ScrollViewer { Content = _items, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Padding = new(13, 2, 13, 14) };
    }

    /// <summary>開く、または元に戻す。</summary>
    public event Action<Note>? Opened;
    public event Action<Note, CardView?>? Removed;
    public event Action<Note>? Toggled;

    public Note? Selected => _selected?.Note;
    public bool IsAsking => _asking;
    public int Count => _order.Count;

    public void Show(IReadOnlyList<Note> notes, Action<CardModel, Note> update)
    {
        var at = _selected is null ? 0 : _order.IndexOf(_selected);
        var hadFocus = IsKeyboardFocusWithin;
        _order = [.. notes.Select(n =>
        {
            if (!_models.TryGetValue(n.Id, out var m)) _models[n.Id] = m = new(n);
            update(m, n);
            return m;
        })];
        var alive = _order.ToHashSet();
        foreach (var gone in _models.Where(m => !alive.Contains(m.Value)).Select(m => m.Key).ToList()) _models.Remove(gone);

        for (var i = 0; i * _columns < _order.Count; i++)
        {
            var row = new Row(_order[i * _columns], _columns > 1 ? _order.ElementAtOrDefault(i * _columns + 1) : null);
            if (i == _rows.Count) _rows.Add(row);
            else if (_rows[i] != row) _rows[i] = row;
        }
        while (_rows.Count * _columns >= _order.Count + _columns) _rows.RemoveAt(_rows.Count - 1);

        if (_selected is not null && alive.Contains(_selected)) return;
        // 消えた紙のところに来た紙を選び直し、キーボードだけで続けられるようにする
        Mark(_order.Count == 0 ? null : _order[Math.Clamp(at, 0, _order.Count - 1)], false);
        if (hadFocus) FocusSelected();
    }

    public void Select(CardModel model, bool focus)
    {
        if (_selected != model) Mark(model, false);
        if (focus) FocusSelected();
    }

    public void SelectFirst()
    {
        if (_order.Count > 0) Mark(_order[0], false);
    }

    void Mark(CardModel? model, bool asking)
    {
        if (_selected != model) _selected?.Mark(false, false);
        _asking = asking && model is not null;
        _selected = model;
        model?.Mark(true, _asking);
    }

    public bool FocusSelected()
    {
        if (_selected is null) return false;
        if (View(_selected) is null)
        {
            _items.ScrollIntoView(_order.IndexOf(_selected) / _columns);
            UpdateLayout();
        }
        if (View(_selected) is not { } view) return false;
        view.BringIntoView();
        return view.Focus(NavigationMethod.Directional);
    }

    CardView? View(CardModel model) => _items.GetVisualDescendants().OfType<CardView>().FirstOrDefault(v => v.Model == model && v.IsEffectivelyVisible);

    public void Open(CardModel m) => Opened?.Invoke(m.Note);

    public void Toggle(CardModel m) => Toggled?.Invoke(m.Note);

    public void AskRemove(CardModel m)
    {
        Mark(m, true);
        FocusSelected();
    }

    public void CancelAsk()
    {
        Mark(_selected, false);
        FocusSelected();
    }

    public void Remove(CardModel m)
    {
        var view = View(m);
        Mark(_selected, false);
        Removed?.Invoke(m.Note, view);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || _selected is not { } m || e.KeyModifiers != KeyModifiers.None) return;
        if (_asking)
        {
            if (e.Key == Key.Enter) Remove(m);
            else if (e.Key == Key.Escape) CancelAsk();
            e.Handled = e.Key != Key.Tab;
            return;
        }
        switch (e.Key)
        {
            case Key.Enter: Open(m); break;
            case Key.Space: Toggle(m); break;
            case Key.Delete or Key.Back: AskRemove(m); break;
            case Key.Left: Move(-1); break;
            case Key.Right: Move(1); break;
            case Key.Up: Move(-_columns); break;
            case Key.Down: Move(_columns); break;
            case Key.Home: Move(-_order.Count); break;
            case Key.End: Move(_order.Count); break;
            case Key.PageUp: Move(-_columns * 3); break;
            case Key.PageDown: Move(_columns * 3); break;
            default: return;
        }
        e.Handled = true;
    }

    void Move(int by)
    {
        var from = _order.IndexOf(_selected!);
        var to = Math.Clamp(from + by, 0, _order.Count - 1);
        // 上下の端では、列を変えずにその場に留まる
        if (_columns > 1 && Math.Abs(by) == _columns && Math.Abs(to - from) < _columns && to / _columns == from / _columns) return;
        Mark(_order[to], false);
        FocusSelected();
    }
}
