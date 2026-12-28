using System.Windows.Input;
using MicroSugar.Mxui.Data;
using MicroSugar.Mxui.DrawControls;

namespace MicroSugar.Mxui.Interactivity;

/// <summary>
/// Attribute form of "event → command" for markup that cannot hold property elements:
/// <c>i:EventCommands.Loaded="{Binding LoadedCommand}"</c> is the same as an <see cref="EventTrigger"/>
/// for <c>Loaded</c> with an <see cref="InvokeCommandAction"/>. The command binds on the host element,
/// so it resolves against the host's DataContext. <see cref="ParameterProperty"/> and
/// <see cref="PassEventArgsProperty"/> apply to every event command of that element.
/// </summary>
public static class EventCommands
{
    public static readonly BindableProperty<DrawingElement, ICommand?> LoadedProperty = Command("Loaded");
    public static readonly BindableProperty<DrawingElement, ICommand?> UnloadedProperty = Command("Unloaded");
    public static readonly BindableProperty<DrawingElement, ICommand?> GotFocusProperty = Command("GotFocus");
    public static readonly BindableProperty<DrawingElement, ICommand?> LostFocusProperty = Command("LostFocus");
    public static readonly BindableProperty<DrawingElement, ICommand?> TextChangedProperty = Command("TextChanged");
    public static readonly BindableProperty<DrawingElement, ICommand?> ClickProperty = Command("Click");
    public static readonly BindableProperty<DrawingElement, ICommand?> SelectionChangedProperty = Command("SelectionChanged");
    public static readonly BindableProperty<DrawingElement, ICommand?> KeyDownProperty = Command("KeyDown");
    public static readonly BindableProperty<DrawingElement, ICommand?> KeyUpProperty = Command("KeyUp");
    public static readonly BindableProperty<DrawingElement, ICommand?> PointerPressedProperty = Command("PointerPressed");
    public static readonly BindableProperty<DrawingElement, ICommand?> PointerReleasedProperty = Command("PointerReleased");
    public static readonly BindableProperty<DrawingElement, ICommand?> TappedProperty = Command("Tapped");
    public static readonly BindableProperty<DrawingElement, ICommand?> DoubleTappedProperty = Command("DoubleTapped");
    public static readonly BindableProperty<DrawingElement, ICommand?> RightTappedProperty = Command("RightTapped");

    /// <summary>Command parameter for every event command of the element. When unset the parameter is
    /// null, or the event arguments with <see cref="PassEventArgsProperty"/>.</summary>
    public static readonly BindableProperty<DrawingElement, object?> ParameterProperty =
        BindableProperty<DrawingElement, object?>.CreateAttached(typeof(EventCommands), "Parameter", null,
            propertyChanged: static (element, _, _) => Refresh(element));

    /// <summary>Pass the event arguments as the parameter when <see cref="ParameterProperty"/> is unset.</summary>
    public static readonly BindableProperty<DrawingElement, bool> PassEventArgsProperty =
        BindableProperty<DrawingElement, bool>.CreateAttached(typeof(EventCommands), "PassEventArgs", false,
            propertyChanged: static (element, _, _) => Refresh(element));

    private static readonly BindableProperty<DrawingElement, State?> StateProperty =
        BindableProperty<DrawingElement, State?>.CreateAttached(typeof(EventCommands), "State", null);

    public static ICommand? GetLoaded(DrawingElement element) => element.GetValue(LoadedProperty);
    public static void SetLoaded(DrawingElement element, ICommand? value) => element.SetValue(LoadedProperty, value);
    public static ICommand? GetUnloaded(DrawingElement element) => element.GetValue(UnloadedProperty);
    public static void SetUnloaded(DrawingElement element, ICommand? value) => element.SetValue(UnloadedProperty, value);
    public static ICommand? GetGotFocus(DrawingElement element) => element.GetValue(GotFocusProperty);
    public static void SetGotFocus(DrawingElement element, ICommand? value) => element.SetValue(GotFocusProperty, value);
    public static ICommand? GetLostFocus(DrawingElement element) => element.GetValue(LostFocusProperty);
    public static void SetLostFocus(DrawingElement element, ICommand? value) => element.SetValue(LostFocusProperty, value);
    public static ICommand? GetTextChanged(DrawingElement element) => element.GetValue(TextChangedProperty);
    public static void SetTextChanged(DrawingElement element, ICommand? value) => element.SetValue(TextChangedProperty, value);
    public static ICommand? GetClick(DrawingElement element) => element.GetValue(ClickProperty);
    public static void SetClick(DrawingElement element, ICommand? value) => element.SetValue(ClickProperty, value);
    public static ICommand? GetSelectionChanged(DrawingElement element) => element.GetValue(SelectionChangedProperty);
    public static void SetSelectionChanged(DrawingElement element, ICommand? value) => element.SetValue(SelectionChangedProperty, value);
    public static ICommand? GetKeyDown(DrawingElement element) => element.GetValue(KeyDownProperty);
    public static void SetKeyDown(DrawingElement element, ICommand? value) => element.SetValue(KeyDownProperty, value);
    public static ICommand? GetKeyUp(DrawingElement element) => element.GetValue(KeyUpProperty);
    public static void SetKeyUp(DrawingElement element, ICommand? value) => element.SetValue(KeyUpProperty, value);
    public static ICommand? GetPointerPressed(DrawingElement element) => element.GetValue(PointerPressedProperty);
    public static void SetPointerPressed(DrawingElement element, ICommand? value) => element.SetValue(PointerPressedProperty, value);
    public static ICommand? GetPointerReleased(DrawingElement element) => element.GetValue(PointerReleasedProperty);
    public static void SetPointerReleased(DrawingElement element, ICommand? value) => element.SetValue(PointerReleasedProperty, value);
    public static ICommand? GetTapped(DrawingElement element) => element.GetValue(TappedProperty);
    public static void SetTapped(DrawingElement element, ICommand? value) => element.SetValue(TappedProperty, value);
    public static ICommand? GetDoubleTapped(DrawingElement element) => element.GetValue(DoubleTappedProperty);
    public static void SetDoubleTapped(DrawingElement element, ICommand? value) => element.SetValue(DoubleTappedProperty, value);
    public static ICommand? GetRightTapped(DrawingElement element) => element.GetValue(RightTappedProperty);
    public static void SetRightTapped(DrawingElement element, ICommand? value) => element.SetValue(RightTappedProperty, value);
    public static object? GetParameter(DrawingElement element) => element.GetValue(ParameterProperty);
    public static void SetParameter(DrawingElement element, object? value) => element.SetValue(ParameterProperty, value);
    public static bool GetPassEventArgs(DrawingElement element) => element.GetValue(PassEventArgsProperty);
    public static void SetPassEventArgs(DrawingElement element, bool value) => element.SetValue(PassEventArgsProperty, value);

    private static BindableProperty<DrawingElement, ICommand?> Command(string eventName)
        => BindableProperty<DrawingElement, ICommand?>.CreateAttached(typeof(EventCommands), eventName, null,
            propertyChanged: (element, _, command) => Update(element, eventName, command));

    private static void Update(DrawingElement element, string eventName, ICommand? command)
    {
        var state = element.GetValue(StateProperty);
        if (command is null)
        {
            if (state is null || !state.Triggers.Remove(eventName, out var removed)) return;
            Interaction.GetTriggers(element).Remove(removed.Trigger);
            return;
        }
        if (state is null) element.SetValue(StateProperty, state = new State());
        if (!state.Triggers.TryGetValue(eventName, out var entry))
        {
            var action = new InvokeCommandAction();
            var trigger = new EventTrigger(eventName) { Actions = { action } };
            Interaction.GetTriggers(element).Add(trigger);
            state.Triggers[eventName] = entry = (trigger, action);
        }
        entry.Action.Command = command;
        Apply(element, entry.Action);
    }

    private static void Refresh(DrawingElement element)
    {
        if (element.GetValue(StateProperty) is { } state)
            foreach (var entry in state.Triggers.Values) Apply(element, entry.Action);
    }

    private static void Apply(DrawingElement element, InvokeCommandAction action)
    {
        if (element.GetValueSource(ParameterProperty) == ValueSource.Default) action.ClearValue(InvokeCommandAction.CommandParameterProperty);
        else action.CommandParameter = element.GetValue(ParameterProperty);
        action.PassEventArgsToCommand = element.GetValue(PassEventArgsProperty);
    }

    private sealed class State
    {
        public Dictionary<string, (EventTrigger Trigger, InvokeCommandAction Action)> Triggers { get; } = new(StringComparer.Ordinal);
    }
}
