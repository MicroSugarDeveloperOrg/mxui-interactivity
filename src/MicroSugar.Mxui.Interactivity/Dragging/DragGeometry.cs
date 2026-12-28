using MicroSugar.Mxui.DrawControls;

namespace MicroSugar.Mxui.Interactivity.Dragging;

/// <summary>A place in a list: the item under the pointer if any, the insertion index, the item it is next to, and the
/// axis items run along.</summary>
internal readonly record struct DropPosition(DrawingItemContainer? Container, int InsertIndex, DrawingItemContainer? Anchor, bool After,
    bool Horizontal, bool Reversed);

internal static class DragGeometry
{
    public static System.Collections.IEnumerable? Items(DrawingElement list) => list switch
    {
        DrawingDataGrid grid => grid.ItemsSource ?? grid.Items,
        DrawingListBox box => box.ItemsSource ?? box.Items,
        DrawingItemsControl panel => panel.ItemsSource ?? panel.Items,
        _ => null
    };

    public static int Index(DrawingElement list, DrawingItemContainer item)
    {
        if (list is DrawingListBox) return item is DrawingListBoxItem row ? row.ItemIndex : -1;
        var panel = (DrawingItemsControl)list;
        for (var i = 0; i < panel.ItemContainers.Count; i++)
            if (ReferenceEquals(panel.ItemContainers[i], item)) return panel.RealizationIndexes[i];
        return -1;
    }

    public static Point? ToScene(IDrawingElement scene, IDrawingElement element, Point point)
    {
        for (IDrawingElement? current = element; !ReferenceEquals(current, scene); current = current.VisualParent)
            if (current is null || !DrawingPresentation.TryToParent(current, point, out point)) return null;
        return point;
    }

    public static Point? ToLocal(IDrawingElement scene, IDrawingElement element, Point point)
    {
        var chain = new Stack<IDrawingElement>();
        for (IDrawingElement? current = element; !ReferenceEquals(current, scene); current = current.VisualParent)
        {
            if (current is null) return null;
            chain.Push(current);
        }
        while (chain.TryPop(out var current))
        {
            point = new Point(point.X - current.LayoutRect.X, point.Y - current.LayoutRect.Y);
            if (!DrawingPresentation.TryFromTransformed(current, point, out point)) return null;
        }
        return point;
    }

    /// <summary>The axis-aligned scene bounds of an element.</summary>
    public static Rect? Bounds(IDrawingElement scene, IDrawingElement element)
    {
        var width = element.LayoutRect.Width; var height = element.LayoutRect.Height;
        if (ToScene(scene, element, new Point(0, 0)) is not { } a || ToScene(scene, element, new Point(width, 0)) is not { } b ||
            ToScene(scene, element, new Point(0, height)) is not { } c || ToScene(scene, element, new Point(width, height)) is not { } d) return null;
        var left = Math.Min(Math.Min(a.X, b.X), Math.Min(c.X, d.X)); var right = Math.Max(Math.Max(a.X, b.X), Math.Max(c.X, d.X));
        var top = Math.Min(Math.Min(a.Y, b.Y), Math.Min(c.Y, d.Y)); var bottom = Math.Max(Math.Max(a.Y, b.Y), Math.Max(c.Y, d.Y));
        return new Rect(left, top, right - left, bottom - top);
    }

    public static DropPosition Locate(DrawingScene scene, DrawingElement list, Point point)
    {
        var items = new List<(DrawingItemContainer Item, Rect Bounds, int Index)>();
        void Add(DrawingItemContainer item, int index)
        {
            if (index >= 0 && item.IsVisible && Bounds(scene, item) is { } bounds) items.Add((item, bounds, index));
        }
        if (list is DrawingItemsControl panel)
        {
            for (var i = 0; i < panel.ItemContainers.Count; i++)
                Add(panel.ItemContainers[i], panel.RealizationIndexes[i]);
        }
        else Collect(list, row => Add(row, row.ItemIndex));
        if (items.Count == 0) return new DropPosition(null, list is DrawingListBox box ? box.ItemCount : (Items(list) as System.Collections.ICollection)?.Count ?? 0, null, false, false, false);
        items.Sort(static (x, y) => x.Index.CompareTo(y.Index));
        var (horizontal, reversed) = Axis(list, items);

        DrawingItemContainer? container = null;
        var nearest = items[0];
        var best = double.PositiveInfinity;
        foreach (var entry in items)
        {
            var dx = Math.Max(0, Math.Max(entry.Bounds.X - point.X, point.X - entry.Bounds.Right));
            var dy = Math.Max(0, Math.Max(entry.Bounds.Y - point.Y, point.Y - entry.Bounds.Bottom));
            if (dx == 0 && dy == 0) container ??= entry.Item;
            var distance = dx * dx + dy * dy;
            if (distance < best) { best = distance; nearest = entry; }
        }
        var middle = horizontal ? nearest.Bounds.X + nearest.Bounds.Width / 2 : nearest.Bounds.Y + nearest.Bounds.Height / 2;
        var after = (horizontal ? point.X : point.Y) >= middle;
        if (reversed) after = !after;
        return new DropPosition(container, nearest.Index + (after ? 1 : 0), nearest.Item, after, horizontal, reversed);
    }

    /// <summary>Items run along the axis on which neighbouring containers are further apart; a right-to-left row runs
    /// backwards. A single item says nothing about its neighbours, so its items panel decides.</summary>
    private static (bool Horizontal, bool Reversed) Axis(DrawingElement list, List<(DrawingItemContainer Item, Rect Bounds, int Index)> items)
    {
        for (var i = 1; i < items.Count; i++)
        {
            var dx = Center(items[i].Bounds).X - Center(items[i - 1].Bounds).X;
            var dy = Center(items[i].Bounds).Y - Center(items[i - 1].Bounds).Y;
            if (dx == 0 && dy == 0) continue;
            return Math.Abs(dx) > Math.Abs(dy) ? (true, dx < 0) : (false, dy < 0);
        }
        for (var parent = items[0].Item.VisualParent; parent is not null && !ReferenceEquals(parent, list); parent = parent.VisualParent)
            if (parent is DrawingVirtualizingStackPanel { Orientation: Orientation.Horizontal } or DrawingStack { Orientation: Orientation.Horizontal })
                return (true, list.FlowDirection == DrawingFlowDirection.RightToLeft);
        return (false, false);
    }

    private static Point Center(Rect rect) => new(rect.X + rect.Width / 2, rect.Y + rect.Height / 2);

    /// <summary>Realized containers of this list, not of a list nested in an item.</summary>
    private static void Collect(IDrawingElement element, Action<DrawingListBoxItem> found)
    {
        if (element is not IDrawingContainer container) return;
        foreach (var child in container.Children)
        {
            if (child is DrawingListBoxItem item) { if (item.ItemIndex >= 0 && item.IsVisible) found(item); }
            else if (child is not DrawingListBox) Collect(child, found);
        }
    }
}
