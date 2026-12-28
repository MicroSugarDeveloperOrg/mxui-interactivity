using MicroSugar.Mxui.Data;
using MicroSugar.Mxui.DrawControls;

namespace MicroSugar.Mxui.Interactivity.Dragging;

/// <summary>
/// Dragging list items to reorder them or move them to another list (GongSolutions.WPF.DragDrop: <c>DragDrop</c>; the name avoids the framework's native DragDrop).
/// Mouse and pen drags start after a short movement; touch drags start with a press-and-hold, so swiping still scrolls.
/// Supports lists, ordinary item panels and opt-in grid rows.
/// </summary>
public static class ItemDragDrop
{
    public static readonly BindableProperty<DrawingElement, bool> IsDragSourceProperty =
        BindableProperty<DrawingElement, bool>.CreateAttached(typeof(ItemDragDrop), "IsDragSource", false,
            propertyChanged: static (list, _, value) =>
            {
                if (value) Validate(list);
                ChangeSource(list, value);
            });

    private static void ChangeSource(DrawingElement list, bool enabled)
    {
        list.GetValue(SourceProperty)?.Dispose();
        list.ClearValue(SourceProperty);
        if (enabled) list.SetValue(SourceProperty, new ItemDragSource(list));
    }

    public static readonly BindableProperty<DrawingElement, bool> IsDropTargetProperty =
        BindableProperty<DrawingElement, bool>.CreateAttached(typeof(ItemDragDrop), "IsDropTarget", false,
            propertyChanged: static (list, _, value) => { if (value) Validate(list); });

    /// <summary>Show a translucent copy of the item (built from the list's ItemTemplate) that follows the pointer.</summary>
    public static readonly BindableProperty<DrawingElement, bool> UseDefaultDragAdornerProperty =
        BindableProperty<DrawingElement, bool>.CreateAttached(typeof(ItemDragDrop), "UseDefaultDragAdorner", false);

    /// <summary>Decides and performs drops on this list; <see cref="DefaultDropHandler"/> when null.</summary>
    public static readonly BindableProperty<DrawingElement, IDropTarget?> DropHandlerProperty =
        BindableProperty<DrawingElement, IDropTarget?>.CreateAttached(typeof(ItemDragDrop), "DropHandler", null);

    /// <summary>Color of the insertion line and of the highlight frame.</summary>
    public static readonly BindableProperty<DrawingElement, Media.Brush?> DropTargetAdornerBrushProperty =
        BindableProperty<DrawingElement, Media.Brush?>.CreateAttached(typeof(ItemDragDrop), "DropTargetAdornerBrush", null);

    /// <summary>Presses on this element (inside an item) never start a drag.</summary>
    public static readonly BindableProperty<DrawingElement, bool> DragSourceIgnoreProperty =
        BindableProperty<DrawingElement, bool>.CreateAttached(typeof(ItemDragDrop), "DragSourceIgnore", false);

    private static readonly BindableProperty<DrawingElement, ItemDragSource?> SourceProperty =
        BindableProperty<DrawingElement, ItemDragSource?>.CreateAttached(typeof(ItemDragDrop), "Source", null);

    public static bool GetIsDragSource(DrawingElement list) => list.GetValue(IsDragSourceProperty);
    public static void SetIsDragSource(DrawingElement list, bool value) => list.SetValue(IsDragSourceProperty, value);
    public static bool GetIsDropTarget(DrawingElement list) => list.GetValue(IsDropTargetProperty);
    public static void SetIsDropTarget(DrawingElement list, bool value) => list.SetValue(IsDropTargetProperty, value);
    public static bool GetUseDefaultDragAdorner(DrawingElement list) => list.GetValue(UseDefaultDragAdornerProperty);
    public static void SetUseDefaultDragAdorner(DrawingElement list, bool value) => list.SetValue(UseDefaultDragAdornerProperty, value);
    public static IDropTarget? GetDropHandler(DrawingElement list) => list.GetValue(DropHandlerProperty);
    public static void SetDropHandler(DrawingElement list, IDropTarget? value) => list.SetValue(DropHandlerProperty, value);
    public static Media.Brush? GetDropTargetAdornerBrush(DrawingElement list) => list.GetValue(DropTargetAdornerBrushProperty);
    public static void SetDropTargetAdornerBrush(DrawingElement list, Media.Brush? value) => list.SetValue(DropTargetAdornerBrushProperty, value);
    public static bool GetDragSourceIgnore(DrawingElement element) => element.GetValue(DragSourceIgnoreProperty);
    public static void SetDragSourceIgnore(DrawingElement element, bool value) => element.SetValue(DragSourceIgnoreProperty, value);

    /// <summary>Enable a grid's realized rows as drag sources. Headers are excluded.</summary>
    public static readonly BindableProperty<DrawingDataGrid, bool> IsRowDragSourceProperty =
        BindableProperty<DrawingDataGrid, bool>.CreateAttached(typeof(ItemDragDrop), "IsRowDragSource", false,
            propertyChanged: static (grid, _, enabled) => ChangeSource(grid, enabled));
    public static bool GetIsRowDragSource(DrawingDataGrid grid) => grid.GetValue(IsRowDragSourceProperty);
    public static void SetIsRowDragSource(DrawingDataGrid grid, bool value) => grid.SetValue(IsRowDragSourceProperty, value);

    /// <summary>Enable dropping on realized rows. Use a handler for sorted or filtered views.</summary>
    public static readonly BindableProperty<DrawingDataGrid, bool> IsRowDropTargetProperty =
        BindableProperty<DrawingDataGrid, bool>.CreateAttached(typeof(ItemDragDrop), "IsRowDropTarget", false);
    public static bool GetIsRowDropTarget(DrawingDataGrid grid) => grid.GetValue(IsRowDropTargetProperty);
    public static void SetIsRowDropTarget(DrawingDataGrid grid, bool value) => grid.SetValue(IsRowDropTargetProperty, value);

    internal static bool IsTarget(DrawingElement element) =>
        element is DrawingDataGrid grid ? GetIsRowDropTarget(grid) : GetIsDropTarget(element);

    private static void Validate(DrawingElement list)
    {
        if (list is not (DrawingListBox or DrawingItemsControl) or DrawingComboBox or DrawingTabControl or DrawingDataGrid)
            throw new NotSupportedException($"Use item dragging on lists or item panels and row dragging on grids. Unsupported host: {list.GetType().Name}.");
    }
}
