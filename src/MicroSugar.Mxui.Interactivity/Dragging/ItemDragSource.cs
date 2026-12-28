using MicroSugar.Mxui.DrawControls;
using MicroSugar.Mxui.Input;

namespace MicroSugar.Mxui.Interactivity.Dragging;

/// <summary>Pointer state of one drag source list: a pending press, then at most one drag.</summary>
internal sealed class ItemDragSource : IDisposable
{
    private const double MouseSlop = 4, TouchSlop = 8;
    private readonly DrawingElement _list;
    private readonly IDisposable[] _handlers;
    private Press? _press;
    private Drag? _drag;
    private bool _takingOver;

    private sealed record Press(DrawingScene Scene, IDrawingElement Origin, int PointerId, PointerDeviceType Device, Point Start,
        object? Item, int Index, Size ItemSize, Point Grip);

    public ItemDragSource(DrawingElement list)
    {
        _list = list;
        _handlers = new[]
        {
#if MXUI_PREVIEW3
            DrawingTree.AddHandler(list, DrawingInputRoutedEvents.PreviewPointerPressed, Pressed),
#else
            DrawingTree.AddHandler(list, DrawingInputRoutedEvents.PointerPressed, Pressed, DrawingRoutingStrategy.Tunnel),
#endif
            DrawingTree.AddHandler(list, DrawingInputRoutedEvents.PointerMoved, Moved, handledEventsToo: true),
            DrawingTree.AddHandler(list, DrawingInputRoutedEvents.PointerReleased, Released, handledEventsToo: true),
            DrawingTree.AddHandler(list, DrawingInputRoutedEvents.PointerCancelled, Cancelled, handledEventsToo: true),
            DrawingTree.AddHandler(list, DrawingInputRoutedEvents.Holding, Holding),
        };
        list.Unloaded += Gone;
        list.Disposed += Gone;
    }

    public void Dispose()
    {
        foreach (var handler in _handlers) handler.Dispose();
        _list.Unloaded -= Gone;
        _list.Disposed -= Gone;
        End();
    }

    private void Gone(object? sender, EventArgs e) => End();

    private void End()
    {
        _press = null;
        var drag = _drag; _drag = null;
        drag?.Dispose();
    }

    private void Pressed(object? sender, DrawingRoutedPointerEventArgs args)
    {
        if (_drag is not null) return; // a second contact never disturbs a running drag
        _press = null;
        var pointer = args.Pointer;
        if (args.Handled || !_list.IsInputEnabled || pointer.Device == PointerDeviceType.Mouse && pointer.Button != MouseButton.Left) return;
        if (args.OriginalSource is not IDrawingElement origin || DrawingTree.GetVisualRoot(_list) is not DrawingScene scene) return;
        if (FindItem(origin) is not { IsInputEnabled: true } container) return;
        var index = DragGeometry.Index(_list, container);
        if (index < 0) return;
        if (args.GetPosition(scene) is not { } point || args.GetPosition(container) is not { } grip) return;
        if (InIgnoredPart(scene, container, point)) return;
        _press = new Press(scene, origin, pointer.PointerId ?? 0, pointer.Device, point, container.Item, index,
            new Size(container.LayoutRect.Width, container.LayoutRect.Height), grip);
    }

    /// <summary>The item pressed, unless the press belongs to a control that uses dragging itself.</summary>
    private DrawingItemContainer? FindItem(IDrawingElement origin)
    {
        for (IDrawingElement? element = origin; element is not null && !ReferenceEquals(element, _list); element = element.VisualParent)
        {
            if (element is DrawingElement candidate && ItemDragDrop.GetDragSourceIgnore(candidate)) return null;
            if (element is DrawingItemContainer item) return item;
            if (element is DrawingTextBox or DrawingListBox) return null;
            // Sliders, thumbs and the like. Text blocks and scroll viewers only drag when they select text or pan by touch.
            if (element is IDrawingDragCaptureElement and not DrawingScrollViewer and not DrawingTextBlock { IsSelectable: false }) return null;
        }
        return null;
    }

    /// <summary>Passive elements (borders, text) are not hit: a press on one arrives at the item, so ignored parts are
    /// found by position.</summary>
    private static bool InIgnoredPart(DrawingScene scene, IDrawingElement element, Point point)
    {
        if (element is not IDrawingContainer container) return false;
        foreach (var child in container.Children)
        {
            if (!child.IsVisible) continue;
            if (child is DrawingElement part && ItemDragDrop.GetDragSourceIgnore(part) && DragGeometry.ToLocal(scene, part, point) is { } local &&
                local.X >= 0 && local.Y >= 0 && local.X < part.LayoutRect.Width && local.Y < part.LayoutRect.Height) return true;
            if (InIgnoredPart(scene, child, point)) return true;
        }
        return false;
    }

    private void Moved(object? sender, DrawingRoutedPointerEventArgs args)
    {
        var id = args.Pointer.PointerId ?? 0;
        if (_drag is { } drag)
        {
            if (drag.PointerId != id) return;
            args.Handled = true;
            if (args.GetPosition(drag.Scene) is { } position) Guard(() => drag.Move(position, args.Pointer.Modifiers));
            return;
        }
        if (_press is not { } press || press.PointerId != id || args.GetPosition(press.Scene) is not { } point) return;
        var touch = press.Device == PointerDeviceType.Touch;
        var slop = touch ? TouchSlop : MouseSlop;
        if (Math.Abs(point.X - press.Start.X) <= slop && Math.Abs(point.Y - press.Start.Y) <= slop) return;
        if (touch) { _press = null; return; } // a swipe scrolls; only press-and-hold lifts an item
        if (!Begin(press)) return;
        args.Handled = true;
        Guard(() => _drag?.Move(point, args.Pointer.Modifiers));
    }

    private void Holding(object? sender, DrawingHoldingEventArgs args)
    {
        if (args.HoldingState != HoldingState.Started || args.PointerType != PointerDeviceType.Touch || _drag is not null) return;
        if (_press is not { } press || press.PointerId != (args.Pointer.PointerId ?? 0)) return;
        // Handling the hold also keeps the long-press menu closed.
        if (!Begin(press)) return;
        args.Handled = true;
        Guard(() => _drag?.Move(press.Start, args.Pointer.Modifiers));
    }

    /// <summary>Takes the press over from the item: whatever was pressed is cancelled the way the scene cancels a
    /// press (buttons do not click, scrolling stops, :pressed clears), and the list becomes the capture owner, so
    /// recycling the item's container while the list scrolls does not end the drag.</summary>
    private bool Begin(Press press)
    {
        _press = null;
        if (!ReferenceEquals(press.Scene.GetCapturedElement(press.PointerId), press.Origin)) return false;
        _takingOver = true;
        try
        {
            DrawingInputRoutedEvents.RaisePointer(press.Origin, DrawingInputRoutedEvents.PointerCancelled,
                new PointerEventArgs(PointerPhase.Cancelled, press.Device) { PointerId = press.PointerId });
            if (!press.Scene.TryTransferPointerCapture(press.PointerId, press.Origin, _list)) return false;
        }
        finally { _takingOver = false; }
        if (_list.IsDisposed || !(_list is DrawingDataGrid grid ? ItemDragDrop.GetIsRowDragSource(grid) : ItemDragDrop.GetIsDragSource(_list))) return false;
        _drag = new Drag(_list, press.Scene, press.PointerId, press.Item, press.Index, press.ItemSize, press.Grip, End);
        return true;
    }

    private void Released(object? sender, DrawingRoutedPointerEventArgs args) => Finish(args);

    private void Cancelled(object? sender, DrawingRoutedPointerEventArgs args)
    {
        if (_takingOver) return;
        // The scene reports a release away from the capture owner as a cancellation that keeps the Released phase;
        // a lost capture carries the Cancelled phase.
        if (args.Pointer.Phase == PointerPhase.Released) { Finish(args); return; }
        var id = args.Pointer.PointerId;
        if (_drag is { } drag && (id is null || drag.PointerId == id) || _press is { } press && (id is null || press.PointerId == id)) End();
    }

    private void Finish(DrawingRoutedPointerEventArgs args)
    {
        var id = args.Pointer.PointerId ?? 0;
        if (_press?.PointerId == id) _press = null;
        if (_drag is not { } drag || drag.PointerId != id) return;
        args.Handled = true;
        var point = args.GetPosition(drag.Scene);
        try { if (point is { } position) drag.Drop(position, args.Pointer.Modifiers); }
        finally { End(); }
    }

    private void Guard(Action action)
    {
        try { action(); }
        catch { End(); throw; }
    }
}
