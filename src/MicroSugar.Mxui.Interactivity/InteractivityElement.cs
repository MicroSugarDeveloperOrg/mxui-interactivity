using MicroSugar.Mxui.DrawControls;

namespace MicroSugar.Mxui.Interactivity;

/// <summary>
/// Non-visual base of triggers, actions and behaviors. While attached, an instance is a logical-only
/// child of its parent (the host element for triggers and behaviors, the trigger for actions), so
/// <c>{Binding}</c>, <c>ElementName</c> and resources resolve through the host's logical tree and
/// follow its load and unload lifetime. Nothing here uses runtime reflection.
/// </summary>
public abstract class InteractivityElement : DrawingElement
{
    private DrawingElement? _logicalParent;

    /// <summary>The element the trigger, action or behavior acts on, or null while detached.</summary>
    public DrawingElement? AssociatedObject { get; private set; }

    internal void Attach(DrawingElement host, DrawingElement logicalParent)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(logicalParent);
        if (ReferenceEquals(AssociatedObject, host) && ReferenceEquals(_logicalParent, logicalParent)) return;
        if (AssociatedObject is not null) throw new InvalidOperationException($"{GetType().Name} is already attached to another element.");
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        ValidateHost(host);
        logicalParent.LogicalOnlyChildren.Add(this);
        AssociatedObject = host; _logicalParent = logicalParent;
        try { OnAttached(); }
        catch { Release(); throw; }
    }

    internal void Detach()
    {
        if (AssociatedObject is null) return;
        try { OnDetaching(); }
        finally { Release(); }
    }

    private void Release()
    {
        var parent = _logicalParent;
        AssociatedObject = null; _logicalParent = null;
        if (parent is not null && !parent.IsDisposed && !IsDisposed) parent.LogicalOnlyChildren.Remove(this);
    }

    /// <summary>Called after <see cref="AssociatedObject"/> is set. Subscribe to host events here.</summary>
    protected virtual void OnAttached() { }

    /// <summary>Called before <see cref="AssociatedObject"/> is cleared. Undo everything done in <see cref="OnAttached"/>.</summary>
    protected virtual void OnDetaching() { }

    private protected virtual void ValidateHost(DrawingElement host) { }
}
