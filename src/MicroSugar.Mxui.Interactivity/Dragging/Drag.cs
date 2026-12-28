using MicroSugar.Mxui.DrawControls;
using MicroSugar.Mxui.Input;

namespace MicroSugar.Mxui.Interactivity.Dragging;

internal sealed class DragInfo(DrawingElement source, object? item, int index) : IDragInfo
{
    public DrawingElement VisualSource { get; } = source;
    public System.Collections.IEnumerable? SourceCollection { get; } = DragGeometry.Items(source);
    public object? SourceItem { get; } = item;
    public int SourceIndex { get; } = index;
}

internal sealed class DropInfo(IDragInfo drag, DrawingElement target, DropPosition position, Point point, ModifierKeys keys) : IDropInfo
{
    public IDragInfo DragInfo { get; } = drag;
    public object? Data => DragInfo.SourceItem;
    public DrawingElement VisualTarget { get; } = target;
    public System.Collections.IEnumerable? TargetCollection { get; } = DragGeometry.Items(target);
    public object? TargetItem { get; } = position.Container?.Item;
    public int InsertIndex { get; } = position.InsertIndex;
    public Point DropPosition { get; } = point;
    public ModifierKeys KeyStates { get; } = keys;
    public DragDropEffects Effects { get; set; }
    public DropTargetAdorner DropTargetAdorner { get; set; }
}

/// <summary>One running drag: finds the list under the pointer, asks its handler, and shows the result.</summary>
internal sealed class Drag : IDisposable
{
    private const double ScrollEdge = 24, ScrollStep = 12;
    private static readonly TimeSpan ScrollInterval = TimeSpan.FromMilliseconds(40);
    private readonly DragInfo _info;
    private readonly DragVisual _visual;
    private readonly IDisposable _keys;
    private readonly Action _end;
    private readonly IWindow? _window;
    private Point _point;
    private ModifierKeys _modifiers;
    private bool _disposed, _scrolling;

    public Drag(DrawingElement source, DrawingScene scene, int pointerId, object? item, int index, Size itemSize, Point grip, Action end)
    {
        Scene = scene; PointerId = pointerId; _end = end;
        _info = new DragInfo(source, item, index);
        _visual = new DragVisual(source, item, itemSize, grip);
        _keys = DrawingTree.AddHandler(scene, DrawingInputRoutedEvents.KeyDown, KeyDown, handledEventsToo: true);
        _window = scene.Window;
        if (_window is not null) _window.Deactivated += WindowDeactivated;
    }

    public DrawingScene Scene { get; }
    public int PointerId { get; }

    private void WindowDeactivated(object? sender, EventArgs args) => Cancel();

    private void Cancel()
    {
        try
        {
            if (ReferenceEquals(Scene.GetCapturedElement(PointerId), _info.VisualSource))
                Scene.OnPointerCancelled(new PointerEventArgs(PointerPhase.Cancelled, PointerDeviceType.Unknown) { PointerId = PointerId });
        }
        finally { if (!_disposed) _end(); }
    }

    private void KeyDown(object? sender, DrawingRoutedKeyEventArgs args)
    {
        if (args.Key.Key != Key.Escape) return;
        args.Handled = true;
        Cancel();
    }

    public void Move(Point point, ModifierKeys modifiers)
    {
        _point = point; _modifiers = modifiers;
        Update();
        if (!_disposed && TargetAt(point) is { } target && Scroll(target, apply: false)) StartScrolling();
    }

    public void Drop(Point point, ModifierKeys modifiers)
    {
        _point = point; _modifiers = modifiers;
        // Ask again at the release position: the answer must match what is dropped.
        if (Ask() is not { } drop || drop.Info.Effects == DragDropEffects.None || _disposed) return;
        _visual.Hide();
        Handler(drop.Info.VisualTarget).Drop(drop.Info);
    }

    private void Update()
    {
        _visual.Follow(Scene, _point);
        var drop = Ask();
        if (_disposed) return;
        if (drop is not { } result || result.Info.Effects == DragDropEffects.None) { _visual.ClearMark(); return; }
        _visual.Mark(Scene, result.Info.VisualTarget, result.Position, result.Info.DropTargetAdorner);
    }

    private (DropInfo Info, DropPosition Position)? Ask()
    {
        if (TargetAt(_point) is not { } target || DragGeometry.ToLocal(Scene, target, _point) is not { } local) return null;
        var position = DragGeometry.Locate(Scene, target, _point);
        if (target is DrawingDataGrid && position.Container is not DrawingDataGridRow) return null;
        var info = new DropInfo(_info, target, position, local, _modifiers);
        Handler(target).DragOver(info);
        return (info, position);
    }

    private static IDropTarget Handler(DrawingElement list) => ItemDragDrop.GetDropHandler(list) ?? DefaultDropHandler.Instance;

    private DrawingElement? TargetAt(Point point)
    {
        for (var element = Scene.HitTest(point); element is not null; element = element.VisualParent)
            if (element is DrawingElement list && ItemDragDrop.IsTarget(list)) return list.IsInputEnabled ? list : null;
        // Empty space of a list without a background is not hit; the source list still owns its own area.
        var source = _info.VisualSource;
        return ItemDragDrop.IsTarget(source) && source.IsInputEnabled && DragGeometry.ToLocal(Scene, source, point) is { } local &&
            local.X >= 0 && local.Y >= 0 && local.X < source.LayoutRect.Width && local.Y < source.LayoutRect.Height ? source : null;
    }

    /// <summary>Scrolls the list when the pointer is near an edge it can scroll past.</summary>
    private bool Scroll(DrawingElement list, bool apply)
    {
        if (list is not DrawingListBox host || host.Scroll is not { IsDisposed: false } viewer || DragGeometry.ToLocal(Scene, viewer, _point) is not { } point) return false;
        var dy = Step(point.Y, viewer.ViewportHeight, viewer.VerticalOffset, viewer.ScrollableExtent);
        var content = viewer as IDrawingContentScrollViewer;
        var dx = content is null ? 0 : Step(point.X, content.ViewportWidth, content.HorizontalOffset, content.ScrollableWidth);
        if (dx == 0 && dy == 0) return false;
        if (!apply) return true;
        if (content is not null) content.ScrollTo(content.HorizontalOffset + dx, content.VerticalOffset + dy);
        else viewer.ScrollTo(viewer.VerticalOffset + dy);
        return true;
    }

    private static double Step(double position, double viewport, double offset, double scrollable)
    {
        // Keep a neutral middle even in a short viewport.
        var edge = Math.Min(ScrollEdge, viewport / 4);
        if (position < edge && offset > 0) return -Math.Min(ScrollStep, offset);
        if (position > viewport - edge && offset < scrollable) return Math.Min(ScrollStep, scrollable - offset);
        return 0;
    }

    // Without an application dispatcher (headless scenes) the list scrolls with pointer movement only.
    private void StartScrolling()
    {
        if (!MxuiApplication.IsInitialized) { ScrollOnce(); return; }
        if (_scrolling) return;
        _scrolling = true;
        _ = ScrollLoop(MxuiApplication.SharedApplication.Dispatcher);
    }

    private async Task ScrollLoop(IMxuiDispatcher dispatcher)
    {
        var active = true;
        while (active)
        {
            await Task.Delay(ScrollInterval).ConfigureAwait(false);
            await dispatcher.InvokeAsync(() =>
            {
                active = false;
                try { active = ScrollOnce(); }
                finally
                {
                    if (!active) _scrolling = false;
                }
            }).ConfigureAwait(false);
        }
    }

    private bool ScrollOnce()
    {
        if (_disposed || TargetAt(_point) is not { } target || !Scroll(target, apply: true)) return false;
        try { Update(); }
        catch { _end(); throw; }
        return !_disposed;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_window is not null) _window.Deactivated -= WindowDeactivated;
        _keys.Dispose();
        _visual.Dispose();
    }
}
