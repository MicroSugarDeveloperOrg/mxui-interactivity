using MicroSugar.Mxui.Data;
using MicroSugar.Mxui.DrawControls;
using MicroSugar.Mxui.Markup;

namespace MicroSugar.Mxui.Interactivity;

/// <summary>Invokes its <see cref="Actions"/> in order when its condition occurs.</summary>
[ContentProperty(nameof(Actions))]
public abstract class TriggerBase : InteractivityElement
{
    /// <summary>The actions to invoke, in order. Disabled actions are skipped.</summary>
    public TriggerActionCollection Actions { get; } = new();

    protected override void OnAttached() => Actions.Attach(AssociatedObject!, this);

    protected override void OnDetaching() => Actions.Detach();

    /// <summary>Invokes every enabled action with the given parameter (for event triggers, the event arguments).</summary>
    protected void InvokeActions(object? parameter)
    {
        if (AssociatedObject is null) return;
        foreach (var action in Enumerable.ToArray<TriggerAction>(Actions))
            if (ReferenceEquals(action.AssociatedObject, AssociatedObject) && action.IsEnabled) action.CallInvoke(parameter);
    }
}

/// <summary>A trigger restricted to hosts of type <typeparamref name="T"/>.</summary>
public abstract class TriggerBase<T> : TriggerBase where T : DrawingElement
{
    public new T? AssociatedObject => (T?)base.AssociatedObject;

    private protected override void ValidateHost(DrawingElement host)
    {
        if (host is not T) throw new InvalidOperationException($"{GetType().Name} can only be attached to {typeof(T).Name}, not {host.GetType().Name}.");
    }
}

/// <summary>
/// Invokes its actions when the host raises the named event (Microsoft.Xaml.Behaviors: <c>EventTrigger</c>).
/// Event names resolve through <see cref="InteractivityEvents"/>, a typed registry, never by reflection.
/// Built in: the element lifetime and focus events and the input routed events; others are registered
/// with <see cref="InteractivityEvents.Register{TElement}"/>.
/// </summary>
public sealed class EventTrigger : TriggerBase
{
    public static readonly BindableProperty<EventTrigger, string> EventNameProperty =
        BindableProperty<EventTrigger, string>.Create(nameof(EventName), "Loaded",
            validateValue: static (_, value) => !string.IsNullOrWhiteSpace(value),
            propertyChanged: static (trigger, _, _) => trigger.Resubscribe());

    private IDisposable? _subscription;

    public EventTrigger() { }

    public EventTrigger(string eventName) => EventName = eventName;

    /// <summary>The event to listen to on the host. Defaults to <c>Loaded</c>.</summary>
    public string EventName { get => GetValue(EventNameProperty); set => SetValue(EventNameProperty, value); }

    protected override void OnAttached()
    {
        base.OnAttached();
        try { Subscribe(); }
        catch { base.OnDetaching(); throw; }
    }

    protected override void OnDetaching()
    {
        Unsubscribe();
        base.OnDetaching();
    }

    private void Resubscribe()
    {
        if (AssociatedObject is null) return;
        Unsubscribe();
        Subscribe();
    }

    private void Subscribe() => _subscription = InteractivityEvents.Subscribe(AssociatedObject!, EventName, InvokeActions);

    private void Unsubscribe()
    {
        var subscription = _subscription; _subscription = null;
        subscription?.Dispose();
    }
}
