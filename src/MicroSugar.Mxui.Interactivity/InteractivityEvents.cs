using MicroSugar.Mxui.DrawControls;

namespace MicroSugar.Mxui.Interactivity;

/// <summary>
/// Typed registry that maps an element type and an event name to a subscription, so
/// <see cref="EventTrigger.EventName"/> works without reflection or trimming annotations.
/// Lookups walk the host's base types, so an event registered for <see cref="DrawingElement"/>
/// applies to every element. Registration is thread-safe and may happen at any time before use.
/// </summary>
public static class InteractivityEvents
{
    private static readonly object Gate = new();
    private static readonly Dictionary<(Type Type, string Name), Func<DrawingElement, Action<object?>, IDisposable>> Events = new();

    static InteractivityEvents()
    {
        // Element lifetime and focus (CLR events on every element).
        Register<DrawingElement>("Loaded", static (element, raise) => Clr(element, raise, static (e, h) => e.Loaded += h, static (e, h) => e.Loaded -= h));
        Register<DrawingElement>("Unloaded", static (element, raise) => Clr(element, raise, static (e, h) => e.Unloaded += h, static (e, h) => e.Unloaded -= h));
        Register<DrawingElement>("GotFocus", static (element, raise) => Clr(element, raise, static (e, h) => e.GotFocus += h, static (e, h) => e.GotFocus -= h));
        Register<DrawingElement>("LostFocus", static (element, raise) => Clr(element, raise, static (e, h) => e.LostFocus += h, static (e, h) => e.LostFocus -= h));

        // Input routed events. The trigger parameter is the routed event arguments.
        RegisterRouted("KeyDown", DrawingInputRoutedEvents.KeyDown);
        RegisterRouted("KeyUp", DrawingInputRoutedEvents.KeyUp);
        RegisterRouted("PointerPressed", DrawingInputRoutedEvents.PointerPressed);
        RegisterRouted("PointerReleased", DrawingInputRoutedEvents.PointerReleased);
        RegisterRouted("PointerMoved", DrawingInputRoutedEvents.PointerMoved);
        RegisterRouted("PointerEntered", DrawingInputRoutedEvents.PointerEntered);
        RegisterRouted("PointerExited", DrawingInputRoutedEvents.PointerExited);
        RegisterRouted("PointerWheelChanged", DrawingInputRoutedEvents.PointerWheelChanged);
        RegisterRouted("Tapped", DrawingInputRoutedEvents.Tapped);
        RegisterRouted("DoubleTapped", DrawingInputRoutedEvents.DoubleTapped);
        RegisterRouted("RightTapped", DrawingInputRoutedEvents.RightTapped);
        RegisterRouted("Holding", DrawingInputRoutedEvents.Holding);
        RegisterRouted("TextInput", DrawingInputRoutedEvents.TextInput);

        // Frequently bound control events.
        // DrawingTextBox raises TextChanged inside the Text property callback, before bindings observing Text
        // are notified; run the actions once that notification has passed, so {Binding Text, ElementName=...}
        // parameters are current (matching WPF event ordering).
        Register<DrawingTextBox>("TextChanged", static (box, raise) => ClrAfterPropertyChanged(box, raise, nameof(DrawingTextBox.Text),
            static (e, h) => e.TextChanged += h, static (e, h) => e.TextChanged -= h));
        Register<DrawingButton>("Click", static (button, raise) => Clr<DrawingButton, ClickEventArgs>(button, raise, static (e, h) => e.Click += h, static (e, h) => e.Click -= h));
        Register<DrawingListBox>("SelectionChanged", static (list, raise) => Clr<DrawingListBox, SelectionChangedEventArgs>(list, raise, static (e, h) => e.SelectionChanged += h, static (e, h) => e.SelectionChanged -= h));
    }

    /// <summary>
    /// Registers <paramref name="eventName"/> for <typeparamref name="TElement"/> and its subclasses.
    /// <paramref name="subscribe"/> attaches a handler that forwards the event arguments to the given
    /// callback and returns a disposable that detaches it. A later registration replaces an earlier one.
    /// </summary>
    public static void Register<TElement>(string eventName, Func<TElement, Action<object?>, IDisposable> subscribe) where TElement : DrawingElement
    {
        if (string.IsNullOrWhiteSpace(eventName)) throw new ArgumentException("An event name is required.", nameof(eventName));
        ArgumentNullException.ThrowIfNull(subscribe);
        lock (Gate) Events[(typeof(TElement), eventName)] = (element, raise) => subscribe((TElement)element, raise);
    }

    /// <summary>Registers a routed event under <paramref name="eventName"/> for every element.</summary>
    public static void RegisterRouted<TArgs>(string eventName, DrawingRoutedEvent<TArgs> routedEvent, bool handledEventsToo = false) where TArgs : DrawingRoutedEventArgs
    {
        ArgumentNullException.ThrowIfNull(routedEvent);
        Register<DrawingElement>(eventName, (element, raise) => DrawingTree.AddHandler(element, routedEvent, (_, args) => raise(args), handledEventsToo));
    }

    /// <summary>Whether <paramref name="eventName"/> resolves for <paramref name="elementType"/> or one of its base types.</summary>
    public static bool IsRegistered(Type elementType, string eventName)
    {
        ArgumentNullException.ThrowIfNull(elementType);
        return Find(elementType, eventName) is not null;
    }

    internal static IDisposable Subscribe(DrawingElement element, string eventName, Action<object?> raise)
    {
        var subscribe = Find(element.GetType(), eventName)
            ?? throw new InvalidOperationException($"Event '{eventName}' is not registered for {element.GetType().Name}. " +
                $"Register it once with {nameof(InteractivityEvents)}.{nameof(Register)}<{element.GetType().Name}>(\"{eventName}\", ...).");
        return subscribe(element, raise);
    }

    private static Func<DrawingElement, Action<object?>, IDisposable>? Find(Type type, string eventName)
    {
        lock (Gate)
            for (Type? current = type; current is not null; current = current.BaseType)
                if (Events.TryGetValue((current, eventName), out var subscribe)) return subscribe;
        return null;
    }

    /// <summary>Helper for <see cref="EventHandler"/> events.</summary>
    public static IDisposable Clr<TElement>(TElement element, Action<object?> raise, Action<TElement, EventHandler> add, Action<TElement, EventHandler> remove)
    {
        ArgumentNullException.ThrowIfNull(add); ArgumentNullException.ThrowIfNull(remove);
        EventHandler handler = (_, args) => raise(args);
        add(element, handler);
        return new Subscription(() => remove(element, handler));
    }

    /// <summary>Helper for <see cref="EventHandler{TEventArgs}"/> events.</summary>
    public static IDisposable Clr<TElement, TArgs>(TElement element, Action<object?> raise, Action<TElement, EventHandler<TArgs>> add, Action<TElement, EventHandler<TArgs>> remove)
    {
        ArgumentNullException.ThrowIfNull(add); ArgumentNullException.ThrowIfNull(remove);
        EventHandler<TArgs> handler = (_, args) => raise(args);
        add(element, handler);
        return new Subscription(() => remove(element, handler));
    }

    /// <summary>
    /// Helper for an <see cref="EventHandler"/> event that the element raises from inside the change callback
    /// of <paramref name="propertyName"/>: the callback is deferred until that property's
    /// <see cref="System.ComponentModel.INotifyPropertyChanged.PropertyChanged"/> notification has reached every
    /// handler already subscribed (bindings observing the property), so values bound to it are current.
    /// If the notification does not come, the deferred call runs at the next event; unsubscribing drops it.
    /// </summary>
    public static IDisposable ClrAfterPropertyChanged<TElement>(TElement element, Action<object?> raise, string propertyName,
        Action<TElement, EventHandler> add, Action<TElement, EventHandler> remove) where TElement : BindableObject
    {
        ArgumentNullException.ThrowIfNull(element); ArgumentNullException.ThrowIfNull(raise);
        ArgumentException.ThrowIfNullOrEmpty(propertyName);
        ArgumentNullException.ThrowIfNull(add); ArgumentNullException.ThrowIfNull(remove);
        EventArgs? pendingArgs = null;
        System.ComponentModel.PropertyChangedEventHandler? notified = null;
        void Flush(bool invoke = true)
        {
            if (notified is null) return;
            element.PropertyChanged -= notified;
            notified = null;
            var args = pendingArgs; pendingArgs = null;
            if (invoke) raise(args);
        }
        EventHandler handler = (_, args) =>
        {
            Flush();
            pendingArgs = args;
            // Added during the property callback, so it is appended after the existing listeners of the
            // notification that follows (an event's invocation list is read when the event is raised).
            notified = (_, change) =>
            {
                if (string.IsNullOrEmpty(change.PropertyName) || change.PropertyName == propertyName) Flush();
            };
            element.PropertyChanged += notified;
        };
        add(element, handler);
        return new Subscription(() => { remove(element, handler); Flush(invoke: false); });
    }

    private sealed class Subscription(Action dispose) : IDisposable
    {
        private Action? _dispose = dispose;
        public void Dispose() => Interlocked.Exchange(ref _dispose, null)?.Invoke();
    }
}
