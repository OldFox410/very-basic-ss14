using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Maths;
using Robust.Shared.Timing;

namespace Content.Client.UserInterface.Controls;

/// <summary>
/// A vertically scrolling list that realizes only the rows near its viewport.
/// All rows must fit within the same configured height.
/// </summary>
public sealed class VirtualizedList : ScrollContainer
{
    private readonly RowContainer _rows = new();
    private Func<int, Control>? _createRow;

    private int _overscan = 3;

    /// <summary>Height of one row in UI units, excluding spacing.</summary>
    public float RowHeight
    {
        get => _rows.RowHeight;
        set
        {
            if (!float.IsFinite(value) || value <= 0)
                throw new ArgumentOutOfRangeException(nameof(value));

            if (_rows.RowHeight == value)
                return;

            _rows.RowHeight = value;
            _rows.InvalidateMeasure();
        }
    }

    /// <summary>Space between rows in UI units.</summary>
    public float RowSpacing
    {
        get => _rows.RowSpacing;
        set
        {
            if (!float.IsFinite(value) || value < 0)
                throw new ArgumentOutOfRangeException(nameof(value));

            if (_rows.RowSpacing == value)
                return;

            _rows.RowSpacing = value;
            _rows.InvalidateMeasure();
        }
    }

    /// <summary>Extra rows to realize on each side of the viewport.</summary>
    public int Overscan
    {
        get => _overscan;
        set
        {
            if (value < 0)
                throw new ArgumentOutOfRangeException(nameof(value));

            _overscan = value;
        }
    }

    public int ItemCount => _rows.ItemCount;
    public int RealizedCount => _rows.ChildCount;

    public VirtualizedList()
    {
        HScrollEnabled = false;
        VScrollEnabled = true;
        RectClipContent = true;

        AddChild(_rows);

        // Also handle large scroll jumps as soon as the scroll container
        // has arranged its content, rather than waiting for another frame.
        OnScrolled += UpdateVisibleRows;
    }

    /// <summary>
    /// Replaces the data source. The factory is invoked only for realized rows.
    /// It must return a new, unparented control each time.
    /// </summary>
    public void SetItems<T>(
        IEnumerable<T> items,
        Func<T, Control> createRow,
        bool resetScroll = true)
    {
        SetItems(items, (item, _) => createRow(item), resetScroll);
    }

    /// <summary>
    /// The factory receives the item and its index in the list's snapshot.
    /// Keep selection and other persistent row state outside the generated controls.
    /// </summary>
    public void SetItems<T>(
        IEnumerable<T> items,
        Func<T, int, Control> createRow,
        bool resetScroll = true)
    {
        // Snapshot the data, not the controls. A caller may reuse or mutate
        // their collection while filtering.
        var snapshot = items.ToArray();

        _rows.Reset(snapshot.Length);
        _createRow = index => createRow(snapshot[index], index);

        if (resetScroll)
            SetScrollValue(Vector2.Zero);
    }

    public void ClearItems()
    {
        _createRow = null;
        _rows.Reset(0);
        SetScrollValue(Vector2.Zero);
    }

    /// <summary>
    /// Updates existing rows without rebuilding the source, e.g. when selection
    /// changes. The callback must not modify the list or its children.
    /// </summary>
    public void ForEachRealizedRow(Action<int, Control> updateRow)
    {
        _rows.ForEachRow(updateRow);
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);

        // Handles initial layout, resizing, showing the window again, source
        // replacement and geometry changes even without a scroll event.
        UpdateVisibleRows();
    }

    private void UpdateVisibleRows()
    {
        if (_createRow == null || ItemCount == 0 || Height <= 0 || Width <= 0)
            return;

        var pitch = (double)RowHeight + RowSpacing;
        var extent = _rows.ContentHeight;

        // Clamp against the current extent: a source replacement or resize may
        // have occurred before the scrollbar updated its own limits.
        var offset = Math.Clamp((double)GetScrollValue().Y, 0, Math.Max(0, extent - Height));

        // The range is half-open: [first, end).
        var firstVisible = (int)Math.Min(ItemCount, Math.Floor(offset / pitch));
        var endVisible = (int)Math.Min(ItemCount, Math.Ceiling((offset + Height) / pitch));

        var first = (int)Math.Max(0L, (long)firstVisible - Overscan);
        var end = (int)Math.Min((long)ItemCount, (long)endVisible + Overscan);

        _rows.Realize(first, end, _createRow);
    }

    /// <summary>
    /// Owns row geometry and live controls. The reported content height is
    /// independent of the number of realized controls.
    /// </summary>
    private sealed class RowContainer : Container
    {
        private readonly Dictionary<int, Control> _realized = new();

        private int _first;
        private int _end;

        public int ItemCount { get; private set; }
        public float RowHeight { get; set; } = 36;
        public float RowSpacing { get; set; } = 2;

        public double ContentHeight => ItemCount == 0
            ? 0
            : (double)ItemCount * RowHeight + (double)(ItemCount - 1) * RowSpacing;

        public void Reset(int count)
        {
            RemoveAllChildren();
            _realized.Clear();
            _first = _end = 0;
            ItemCount = count;
            InvalidateMeasure();
        }

        public void Realize(int first, int end, Func<int, Control> createRow)
        {
            if (first == _first && end == _end)
                return;

            // Keep the intersection of the old and new ranges alive, including
            // their input handlers and visual state.
            for (var i = _first; i < _end; i++)
            {
                if (i >= first && i < end)
                    continue;

                if (_realized.Remove(i, out var row))
                    RemoveChild(row);
            }

            for (var i = first; i < end; i++)
            {
                if (_realized.ContainsKey(i))
                    continue;

                var row = createRow(i);
                row.RectClipContent = true;
                AddChild(row);
                row.SetPositionInParent(i - first);
                _realized.Add(i, row);
            }

            _first = first;
            _end = end;
            InvalidateMeasure();
        }

        public void ForEachRow(Action<int, Control> updateRow)
        {
            for (var i = _first; i < _end; i++)
            {
                if (_realized.TryGetValue(i, out var row))
                    updateRow(i, row);
            }
        }

        protected override Vector2 MeasureOverride(Vector2 availableSize)
        {
            var constraint = new Vector2(Math.Max(0, availableSize.X), RowHeight);

            foreach (var row in _realized.Values)
                row.Measure(constraint);

            // The viewport (not the widest realized row) controls list width.
            return new Vector2(0, (float)ContentHeight);
        }

        protected override Vector2 ArrangeOverride(Vector2 finalSize)
        {
            var pitch = (double)RowHeight + RowSpacing;

            foreach (var (index, row) in _realized)
            {
                var y = (float)(index * pitch);
                row.Arrange(UIBox2.FromDimensions(0, y, finalSize.X, RowHeight));
            }

            return finalSize;
        }
    }
}
