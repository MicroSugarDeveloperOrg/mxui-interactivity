using MicroSugar.Mxui.DrawControls;
using MicroSugar.Mxui.Input;

namespace MicroSugar.Mxui.Interactivity.Dragging;

/// <summary>The outcome a drop handler offers. <see cref="None"/> refuses the drop.</summary>
[Flags]
public enum DragDropEffects { None = 0, Copy = 1, Move = 2, Link = 4 }

/// <summary>How the drop position is shown while dragging.</summary>
public enum DropTargetAdorner { None, Insert, Highlight }

/// <summary>Names used by GongSolutions.WPF.DragDrop handlers (<c>dropInfo.DropTargetAdorner = DropTargetAdorners.Insert</c>).</summary>
public static class DropTargetAdorners
{
    /// <summary>A line at the insertion position.</summary>
    public const DropTargetAdorner Insert = DropTargetAdorner.Insert;
    /// <summary>A frame around the item under the pointer.</summary>
    public const DropTargetAdorner Highlight = DropTargetAdorner.Highlight;
}

/// <summary>The dragged item and where it came from.</summary>
public interface IDragInfo
{
    DrawingElement VisualSource { get; }
    System.Collections.IEnumerable? SourceCollection { get; }
    object? SourceItem { get; }
    int SourceIndex { get; }
}

/// <summary>A position over a drop target. Handlers read the position and set <see cref="Effects"/> and
/// <see cref="DropTargetAdorner"/> in <see cref="IDropTarget.DragOver"/>.</summary>
public interface IDropInfo
{
    IDragInfo DragInfo { get; }
    /// <summary>The dragged item.</summary>
    object? Data { get; }
    DrawingElement VisualTarget { get; }
    System.Collections.IEnumerable? TargetCollection { get; }
    /// <summary>The item under the pointer, or null between items and past the last one.</summary>
    object? TargetItem { get; }
    /// <summary>Where the item would be inserted, from 0 to the item count, before the dragged item is removed.</summary>
    int InsertIndex { get; }
    /// <summary>The pointer in <see cref="VisualTarget"/> coordinates.</summary>
    Point DropPosition { get; }
    ModifierKeys KeyStates { get; }
    DragDropEffects Effects { get; set; }
    DropTargetAdorner DropTargetAdorner { get; set; }
}

/// <summary>Decides and performs drops, usually implemented by a view model. <see cref="Drop"/> is called only when
/// <see cref="DragOver"/> left <see cref="IDropInfo.Effects"/> other than <see cref="DragDropEffects.None"/>.</summary>
public interface IDropTarget
{
    void DragOver(IDropInfo dropInfo);
    void Drop(IDropInfo dropInfo);
}

/// <summary>Used when no handler is set: moves the item inside one list, or between two lists, whose collections are
/// resizable <see cref="System.Collections.IList"/>s. Anything else is refused.</summary>
public sealed class DefaultDropHandler : IDropTarget
{
    public static DefaultDropHandler Instance { get; } = new();

    // The built-in move uses collection indices. View positions only have that meaning
    // when the grid has no projection. A custom handler can map by identity instead.
    private static bool HasProjection(DrawingElement host) => host is DrawingDataGrid grid &&
        (grid.Filter is not null || grid.SortDescriptions.Count != 0 ||
         grid.ColumnFilters.Count != 0 || grid.GroupDescriptions.Count != 0);

    public void DragOver(IDropInfo dropInfo)
    {
        ArgumentNullException.ThrowIfNull(dropInfo);
        if (HasProjection(dropInfo.VisualTarget) || HasProjection(dropInfo.DragInfo.VisualSource)) return;
        if (Editable(dropInfo.DragInfo.SourceCollection) is null || Editable(dropInfo.TargetCollection) is null) return;
        dropInfo.Effects = DragDropEffects.Move;
        dropInfo.DropTargetAdorner = DropTargetAdorners.Insert;
    }

    public void Drop(IDropInfo dropInfo)
    {
        ArgumentNullException.ThrowIfNull(dropInfo);
        if (HasProjection(dropInfo.VisualTarget) || HasProjection(dropInfo.DragInfo.VisualSource)) return;
        if (Editable(dropInfo.DragInfo.SourceCollection) is not { } source || Editable(dropInfo.TargetCollection) is not { } target) return;
        var from = dropInfo.DragInfo.SourceIndex;
        // The collection may have changed while dragging.
        if (from < 0 || from >= source.Count || !Equals(source[from], dropInfo.Data)) return;
        var to = Math.Clamp(dropInfo.InsertIndex, 0, target.Count);
        if (ReferenceEquals(source, target))
        {
            if (to > from) to--;
            if (to == from) return;
        }
        source.RemoveAt(from);
        try { target.Insert(to, dropInfo.Data); }
        catch
        {
            // The target refused the item (a collection of another type): put it back where it was.
            source.Insert(from, dropInfo.Data);
            throw;
        }
    }

    private static System.Collections.IList? Editable(System.Collections.IEnumerable? items)
        => items is System.Collections.IList { IsReadOnly: false, IsFixedSize: false } list ? list : null;
}
