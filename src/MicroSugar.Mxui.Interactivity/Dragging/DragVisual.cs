using MicroSugar.Mxui.DrawControls;
using MicroSugar.Mxui.Media;

namespace MicroSugar.Mxui.Interactivity.Dragging;

/// <summary>The drag preview and the drop mark. Both live in one adorner over the source list, in physical (left-to-right)
/// coordinates, and may extend beyond it to the list under the pointer.</summary>
internal sealed class DragVisual : IDisposable
{
    private const double LineThickness = 2;
    private static readonly Brush DefaultBrush = new SolidColorBrush(Color.FromRgb(0x16, 0x77, 0xff));
    private readonly DrawingElement _source;
    private readonly DrawingCanvas _canvas = new() { FlowDirection = DrawingFlowDirection.LeftToRight, ClipToBounds = false };
    private readonly DrawingBorder _mark = new() { IsVisible = false };
    private readonly DrawingContentControl? _preview;
    private readonly DrawingAdorner _adorner;
    private readonly Point _grip;
    private readonly DrawingAdornerLayer? _layer;
    private bool _disposed;

    public DragVisual(DrawingElement source, object? item, Size itemSize, Point grip)
    {
        _source = source; _grip = grip;
        _canvas.Children.Add(_mark);
        if (ItemDragDrop.GetUseDefaultDragAdorner(source))
        {
            _preview = new DrawingContentControl
            {
                Content = item, ContentTemplate = source is DrawingListBox list ? list.ItemTemplate : ((DrawingItemsControl)source).ItemTemplate, DataContext = item, FlowDirection = source.FlowDirection,
                Width = itemSize.Width, Height = itemSize.Height, Opacity = .7,
            };
            _canvas.Children.Add(_preview);
        }
        _adorner = new DrawingAdorner(source) { Child = _canvas, FlowDirection = DrawingFlowDirection.LeftToRight };
        // The attached property creates the scene's layer on first use. A list that already declares an adorner keeps it;
        // its layer exists then.
        if (DrawingAdornerLayer.GetAdorner(source) is null) DrawingAdornerLayer.SetAdorner(source, _adorner);
        else if ((_layer = DrawingAdornerLayer.GetAdornerLayer(source)) is { } layer) layer.Add(_adorner);
    }

    public void Follow(DrawingScene scene, Point point)
    {
        if (_preview is null || DragGeometry.ToLocal(scene, _source, point) is not { } local) return;
        DrawingCanvas.SetLeft(_preview, local.X - _grip.X);
        DrawingCanvas.SetTop(_preview, local.Y - _grip.Y);
    }

    public void ClearMark() => _mark.IsVisible = false;

    public void Hide()
    {
        ClearMark();
        if (_preview is not null) _preview.IsVisible = false;
    }

    public void Mark(DrawingScene scene, DrawingElement target, DropPosition position, DropTargetAdorner kind)
    {
        IDrawingElement? element = kind switch
        {
            DropTargetAdorner.Insert => position.Anchor ?? (IDrawingElement)target,
            DropTargetAdorner.Highlight => position.Container ?? (IDrawingElement)target,
            _ => null,
        };
        if (element is null || DragGeometry.Bounds(scene, element) is not { } bounds || DragGeometry.Bounds(scene, target) is not { } area)
        {
            ClearMark();
            return;
        }
        var brush = ItemDragDrop.GetDropTargetAdornerBrush(target) ?? DefaultBrush;
        if (kind == DropTargetAdorner.Insert) bounds = Line(bounds, area, position);
        // Items scrolled partly out of the list must not draw the mark outside it.
        var left = Math.Max(bounds.X, area.X); var top = Math.Max(bounds.Y, area.Y);
        var right = Math.Min(bounds.Right, area.Right); var bottom = Math.Min(bounds.Bottom, area.Bottom);
        if (right <= left || bottom <= top || DragGeometry.ToLocal(scene, _source, new Point(left, top)) is not { } a ||
            DragGeometry.ToLocal(scene, _source, new Point(right, bottom)) is not { } b)
        {
            ClearMark();
            return;
        }
        if (kind == DropTargetAdorner.Insert) { _mark.Background = brush; _mark.BorderThickness = default; }
        else { _mark.Background = null; _mark.BorderBrush = brush; _mark.BorderThickness = new Thickness(LineThickness); }
        DrawingCanvas.SetLeft(_mark, Math.Min(a.X, b.X));
        DrawingCanvas.SetTop(_mark, Math.Min(a.Y, b.Y));
        _mark.Width = Math.Abs(b.X - a.X);
        _mark.Height = Math.Abs(b.Y - a.Y);
        _mark.IsVisible = true;
    }

    /// <summary>The insertion line beside the anchor item, kept inside the list at its very edges; an empty list shows it
    /// along its top.</summary>
    private static Rect Line(Rect bounds, Rect area, DropPosition position)
    {
        if (position.Anchor is null) return new Rect(bounds.X, bounds.Y, bounds.Width, LineThickness);
        var farSide = position.After != position.Reversed;
        if (position.Horizontal)
        {
            var x = (farSide ? bounds.Right : bounds.X) - LineThickness / 2;
            return new Rect(Math.Clamp(x, area.X, Math.Max(area.X, area.Right - LineThickness)), bounds.Y, LineThickness, bounds.Height);
        }
        var y = (farSide ? bounds.Bottom : bounds.Y) - LineThickness / 2;
        return new Rect(bounds.X, Math.Clamp(y, area.Y, Math.Max(area.Y, area.Bottom - LineThickness)), bounds.Width, LineThickness);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_layer is not null) _layer.Remove(_adorner);
        else if (!_source.IsDisposed && ReferenceEquals(DrawingAdornerLayer.GetAdorner(_source), _adorner))
            _source.ClearValue(DrawingAdornerLayer.AdornerProperty);
        // The preview only borrows the item; let go of it before disposing the visuals.
        if (_preview is not null) { _preview.Content = null; _preview.ContentTemplate = null; _preview.DataContext = null; }
        // A decorator and a panel do not dispose what they show.
        _adorner.Child = null;
        _canvas.Children.Clear();
        _preview?.Dispose();
        _mark.Dispose();
        _canvas.Dispose();
        _adorner.Dispose();
    }
}
