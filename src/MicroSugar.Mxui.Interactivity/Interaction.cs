using MicroSugar.Mxui.Data;
using MicroSugar.Mxui.DrawControls;

namespace MicroSugar.Mxui.Interactivity;

/// <summary>
/// Attached <c>Triggers</c> and <c>Behaviors</c> (Microsoft.Xaml.Behaviors: <c>Interaction</c>).
/// Setting a collection attaches its items to the element; replacing or clearing it detaches them.
/// </summary>
public static class Interaction
{
    public static readonly BindableProperty<DrawingElement, TriggerCollection?> TriggersProperty =
        BindableProperty<DrawingElement, TriggerCollection?>.CreateAttached(typeof(Interaction), "Triggers", null,
            propertyChanged: static (element, previous, value) => Replace(element, previous, value));

    public static readonly BindableProperty<DrawingElement, BehaviorCollection?> BehaviorsProperty =
        BindableProperty<DrawingElement, BehaviorCollection?>.CreateAttached(typeof(Interaction), "Behaviors", null,
            propertyChanged: static (element, previous, value) => Replace(element, previous, value));

    /// <summary>The element's triggers, created on first use.</summary>
    public static TriggerCollection GetTriggers(DrawingElement element)
    {
        ArgumentNullException.ThrowIfNull(element);
        if (element.GetValue(TriggersProperty) is { } triggers) return triggers;
        triggers = new TriggerCollection();
        element.SetValue(TriggersProperty, triggers);
        return triggers;
    }

    public static void SetTriggers(DrawingElement element, TriggerCollection? value)
    {
        ArgumentNullException.ThrowIfNull(element);
        element.SetValue(TriggersProperty, value);
    }

    /// <summary>The element's behaviors, created on first use.</summary>
    public static BehaviorCollection GetBehaviors(DrawingElement element)
    {
        ArgumentNullException.ThrowIfNull(element);
        if (element.GetValue(BehaviorsProperty) is { } behaviors) return behaviors;
        behaviors = new BehaviorCollection();
        element.SetValue(BehaviorsProperty, behaviors);
        return behaviors;
    }

    public static void SetBehaviors(DrawingElement element, BehaviorCollection? value)
    {
        ArgumentNullException.ThrowIfNull(element);
        element.SetValue(BehaviorsProperty, value);
    }

    private static void Replace<T>(DrawingElement element, InteractivityCollection<T>? previous, InteractivityCollection<T>? value) where T : InteractivityElement
    {
        previous?.Detach();
        value?.Attach(element, element);
    }
}
