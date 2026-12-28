using System.Globalization;
using System.Windows.Input;
using MicroSugar.Mxui.Data;
using MicroSugar.Mxui.DrawControls;

namespace MicroSugar.Mxui.Interactivity;

/// <summary>Something a trigger does. Set <c>IsEnabled</c> to false to skip it.</summary>
public abstract class TriggerAction : InteractivityElement
{
    public static readonly BindableProperty<TriggerAction, bool> IsEnabledProperty =
        BindableProperty<TriggerAction, bool>.Create(nameof(IsEnabled), true);

    /// <summary>When false the trigger skips this action. Bindable.</summary>
    public bool IsEnabled { get => GetValue(IsEnabledProperty); set => SetValue(IsEnabledProperty, value); }

    internal void CallInvoke(object? parameter) => Invoke(parameter);

    /// <summary>Performs the action. <paramref name="parameter"/> is the trigger's parameter, such as the event arguments.</summary>
    protected abstract void Invoke(object? parameter);
}

/// <summary>A trigger action restricted to hosts of type <typeparamref name="T"/>.</summary>
public abstract class TriggerAction<T> : TriggerAction where T : DrawingElement
{
    public new T? AssociatedObject => (T?)base.AssociatedObject;

    private protected override void ValidateHost(DrawingElement host)
    {
        if (host is not T) throw new InvalidOperationException($"{GetType().Name} can only be attached to {typeof(T).Name}, not {host.GetType().Name}.");
    }
}

/// <summary>
/// Executes a command (Microsoft.Xaml.Behaviors: <c>InvokeCommandAction</c>). The parameter is
/// <see cref="CommandParameter"/> when set; otherwise, with <see cref="PassEventArgsToCommand"/>, the
/// trigger parameter converted by <see cref="EventArgsConverter"/>. <c>CanExecute</c> is checked first.
/// </summary>
public sealed class InvokeCommandAction : TriggerAction
{
    public static readonly BindableProperty<InvokeCommandAction, ICommand?> CommandProperty =
        BindableProperty<InvokeCommandAction, ICommand?>.Create(nameof(Command), null);
    public static readonly BindableProperty<InvokeCommandAction, object?> CommandParameterProperty =
        BindableProperty<InvokeCommandAction, object?>.Create(nameof(CommandParameter), null);
    public static readonly BindableProperty<InvokeCommandAction, bool> PassEventArgsToCommandProperty =
        BindableProperty<InvokeCommandAction, bool>.Create(nameof(PassEventArgsToCommand), false);
    public static readonly BindableProperty<InvokeCommandAction, IValueConverter?> EventArgsConverterProperty =
        BindableProperty<InvokeCommandAction, IValueConverter?>.Create(nameof(EventArgsConverter), null);
    public static readonly BindableProperty<InvokeCommandAction, object?> EventArgsConverterParameterProperty =
        BindableProperty<InvokeCommandAction, object?>.Create(nameof(EventArgsConverterParameter), null);

    public InvokeCommandAction() { }

    public InvokeCommandAction(ICommand? command) => Command = command;

    public ICommand? Command { get => GetValue(CommandProperty); set => SetValue(CommandProperty, value); }
    public object? CommandParameter { get => GetValue(CommandParameterProperty); set => SetValue(CommandParameterProperty, value); }
    public bool PassEventArgsToCommand { get => GetValue(PassEventArgsToCommandProperty); set => SetValue(PassEventArgsToCommandProperty, value); }
    public IValueConverter? EventArgsConverter { get => GetValue(EventArgsConverterProperty); set => SetValue(EventArgsConverterProperty, value); }
    public object? EventArgsConverterParameter { get => GetValue(EventArgsConverterParameterProperty); set => SetValue(EventArgsConverterParameterProperty, value); }

    protected override void Invoke(object? parameter)
    {
        if (Command is not { } command) return;
        object? argument = null;
        if (GetValueSource(CommandParameterProperty) != ValueSource.Default) argument = CommandParameter;
        else if (PassEventArgsToCommand)
            argument = EventArgsConverter is { } converter
                ? converter.Convert(parameter, typeof(object), EventArgsConverterParameter, CultureInfo.CurrentCulture)
                : parameter;
        if (command.CanExecute(argument)) command.Execute(argument);
    }
}

/// <summary>
/// Sets a bindable property (Microsoft.Xaml.Behaviors: <c>ChangePropertyAction</c>). The property is named by
/// its <see cref="BindableProperty"/> object, not by a string, so no reflection is involved.
/// </summary>
public sealed class ChangePropertyAction : TriggerAction
{
    public static readonly BindableProperty<ChangePropertyAction, BindableObject?> TargetObjectProperty =
        BindableProperty<ChangePropertyAction, BindableObject?>.Create(nameof(TargetObject), null);
    public static readonly BindableProperty<ChangePropertyAction, BindableProperty?> PropertyProperty =
        BindableProperty<ChangePropertyAction, BindableProperty?>.Create(nameof(Property), null);
    public static readonly BindableProperty<ChangePropertyAction, object?> ValueProperty =
        BindableProperty<ChangePropertyAction, object?>.Create(nameof(Value), null);

    /// <summary>The object to change. Defaults to the trigger's host element.</summary>
    public BindableObject? TargetObject { get => GetValue(TargetObjectProperty); set => SetValue(TargetObjectProperty, value); }
    public BindableProperty? Property { get => GetValue(PropertyProperty); set => SetValue(PropertyProperty, value); }
    public object? Value { get => GetValue(ValueProperty); set => SetValue(ValueProperty, value); }

    protected override void Invoke(object? parameter)
    {
        if (Property is not { } property) return;
        var target = TargetObject ?? AssociatedObject;
        target?.SetValue(property, Value);
    }
}
