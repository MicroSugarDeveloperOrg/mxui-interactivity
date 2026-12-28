using System.Collections.ObjectModel;
using MicroSugar.Mxui.DrawControls;

namespace MicroSugar.Mxui.Interactivity;

/// <summary>
/// Ordered items attached together to one host. Adding to an attached collection attaches the item
/// immediately; removing, replacing or clearing detaches it. An item belongs to one collection at a time.
/// </summary>
/// <remarks>The explicit <see cref="IList{IDrawingElement}"/> view lets mxui markup compile child elements
/// straight into the collection (it is an element collection to the XAML compiler).</remarks>
public abstract class InteractivityCollection<T> : Collection<T>, IList<IDrawingElement> where T : InteractivityElement
{
    private static T Item(IDrawingElement element) => element as T
        ?? throw new ArgumentException($"{element?.GetType().Name ?? "null"} is not a {typeof(T).Name}.", nameof(element));

    IDrawingElement IList<IDrawingElement>.this[int index] { get => this[index]; set => this[index] = Item(value); }
    int IList<IDrawingElement>.IndexOf(IDrawingElement item) => item is T value ? IndexOf(value) : -1;
    void IList<IDrawingElement>.Insert(int index, IDrawingElement item) => Insert(index, Item(item));
    void ICollection<IDrawingElement>.Add(IDrawingElement item) => Add(Item(item));
    bool ICollection<IDrawingElement>.Contains(IDrawingElement item) => item is T value && Contains(value);
    void ICollection<IDrawingElement>.CopyTo(IDrawingElement[] array, int arrayIndex)
    {
        ArgumentNullException.ThrowIfNull(array);
        for (var i = 0; i < Count; i++) array[arrayIndex + i] = this[i];
    }
    bool ICollection<IDrawingElement>.Remove(IDrawingElement item) => item is T value && Remove(value);
    bool ICollection<IDrawingElement>.IsReadOnly => false;
    IEnumerator<IDrawingElement> IEnumerable<IDrawingElement>.GetEnumerator() { foreach (var item in this) yield return item; }

    private DrawingElement? _host, _logicalParent;

    /// <summary>The host element while the collection is attached.</summary>
    public DrawingElement? AssociatedObject => _host;

    internal void Attach(DrawingElement host, DrawingElement logicalParent)
    {
        if (ReferenceEquals(_host, host) && ReferenceEquals(_logicalParent, logicalParent)) return;
        if (_host is not null) throw new InvalidOperationException($"{GetType().Name} is already attached to another element.");
        _host = host; _logicalParent = logicalParent;
        var attached = new List<T>(Count);
        try
        {
            foreach (var item in this) { item.Attach(host, logicalParent); attached.Add(item); }
        }
        catch
        {
            for (var i = attached.Count - 1; i >= 0; i--) attached[i].Detach();
            _host = null; _logicalParent = null;
            throw;
        }
    }

    internal void Detach()
    {
        if (_host is null) return;
        List<Exception>? errors = null;
        for (var i = Count - 1; i >= 0; i--)
            try { this[i].Detach(); } catch (Exception error) { (errors ??= new()).Add(error); }
        _host = null; _logicalParent = null;
        if (errors is not null) throw errors.Count == 1 ? errors[0] : new AggregateException(errors);
    }

    protected override void InsertItem(int index, T item)
    {
        Validate(item);
        if (_host is not null) item.Attach(_host, _logicalParent!);
        try { base.InsertItem(index, item); }
        catch { item.Detach(); throw; }
    }

    protected override void SetItem(int index, T item)
    {
        Validate(item);
        var previous = this[index];
        if (ReferenceEquals(previous, item)) return;
        previous.Detach();
        if (_host is not null) item.Attach(_host, _logicalParent!);
        base.SetItem(index, item);
    }

    protected override void RemoveItem(int index)
    {
        var item = this[index];
        base.RemoveItem(index);
        item.Detach();
    }

    protected override void ClearItems()
    {
        var items = Enumerable.ToArray<T>(this);
        base.ClearItems();
        for (var i = items.Length - 1; i >= 0; i--) items[i].Detach();
    }

    private void Validate(T item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (Contains(item)) throw new InvalidOperationException("The item is already in this collection.");
        if (item.AssociatedObject is not null) throw new InvalidOperationException($"{item.GetType().Name} is already attached to another element.");
    }
}

/// <summary>The triggers of one element; see <see cref="Interaction.GetTriggers"/>.</summary>
public sealed class TriggerCollection : InteractivityCollection<TriggerBase> { }

/// <summary>The behaviors of one element; see <see cref="Interaction.GetBehaviors"/>.</summary>
public sealed class BehaviorCollection : InteractivityCollection<Behavior> { }

/// <summary>The actions a trigger invokes, in order.</summary>
public sealed class TriggerActionCollection : InteractivityCollection<TriggerAction> { }
