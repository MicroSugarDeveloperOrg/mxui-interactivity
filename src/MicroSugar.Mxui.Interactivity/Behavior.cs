using MicroSugar.Mxui.DrawControls;

namespace MicroSugar.Mxui.Interactivity;

/// <summary>
/// Reusable element logic attached through <see cref="Interaction.GetBehaviors"/>
/// (Microsoft.Xaml.Behaviors: <c>Behavior</c>). Override <c>OnAttached</c> and <c>OnDetaching</c>.
/// </summary>
public abstract class Behavior : InteractivityElement { }

/// <summary>A behavior restricted to hosts of type <typeparamref name="T"/>.</summary>
public abstract class Behavior<T> : Behavior where T : DrawingElement
{
    public new T? AssociatedObject => (T?)base.AssociatedObject;

    private protected override void ValidateHost(DrawingElement host)
    {
        if (host is not T) throw new InvalidOperationException($"{GetType().Name} can only be attached to {typeof(T).Name}, not {host.GetType().Name}.");
    }
}
