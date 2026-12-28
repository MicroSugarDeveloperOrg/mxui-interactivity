using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using MicroSugar.Mxui;
using MicroSugar.Mxui.Data;
using MicroSugar.Mxui.DrawControls;
using MicroSugar.Mxui.Input;

[assembly: DoNotParallelize]

namespace MicroSugar.Mxui.Interactivity.Tests;

public sealed class PageViewModel : INotifyPropertyChanged
{
    private ICommand? _load;
    public PageViewModel() => _load = Loads = new RecordingCommand();
    public RecordingCommand Loads { get; }
    public ICommand? Load { get => _load; set { _load = value; PropertyChanged?.Invoke(this, new(nameof(Load))); } }
    public event PropertyChangedEventHandler? PropertyChanged;
}

public sealed class RecordingCommand : ICommand
{
    private bool _enabled = true;
    public List<object?> Parameters { get; } = new();
    public bool Enabled { get => _enabled; set { _enabled = value; CanExecuteChanged?.Invoke(this, EventArgs.Empty); } }
    public event EventHandler? CanExecuteChanged;
    public bool CanExecute(object? parameter) => _enabled;
    public void Execute(object? parameter) => Parameters.Add(parameter);
}

/// <summary>A scene without a native window.</summary>
public sealed class HeadlessScene
{
    public HeadlessScene()
    {
        Root = new DrawingCanvas { Width = 800, Height = 600 };
        Scene = new DrawingScene(null) { Content = Root, AnimationsEnabled = false };
        Scene.OnLoaded();
        Scene.OnGotFocus(EventArgs.Empty);
        Layout();
    }

    public DrawingScene Scene { get; }
    public DrawingCanvas Root { get; }

    public void Layout()
    {
        Scene.Measure(800, 600);
        Scene.Arrange(new(0, 0, 800, 600));
        Scene.UpdateLayout();
    }
}

[TestClass]
public sealed class InteractivityTests
{
    private static InvokeCommandAction BoundAction()
    {
        var action = new InvokeCommandAction();
        action.SetDataContextBinding(InvokeCommandAction.CommandProperty, typeof(PageViewModel), static model => ((PageViewModel)model).Load, nameof(PageViewModel.Load));
        return action;
    }

    [TestMethod]
    public void LoadedTriggerInvokesTheDataContextCommandOnEveryLoad()
    {
        var shell = new HeadlessScene();
        var model = new PageViewModel();
        var host = new DrawingBorder { DataContext = model };
        var action = BoundAction();
        var trigger = new EventTrigger { Actions = { action } };
        Interaction.GetTriggers(host).Add(trigger);
        Assert.AreSame(host, trigger.AssociatedObject);
        Assert.AreSame(host, action.AssociatedObject);
        Assert.IsTrue(host.LogicalOnlyChildren.Contains(trigger), "Triggers are logical children of their host.");
        Assert.IsTrue(trigger.LogicalOnlyChildren.Contains(action), "Actions are logical children of their trigger.");
        Assert.HasCount(0, model.Loads.Parameters);

        shell.Root.Children.Add(host); shell.Layout();
        Assert.AreSame(model.Loads, action.Command, "The action binds through the host's inherited DataContext.");
        Assert.HasCount(1, model.Loads.Parameters);
        Assert.IsInstanceOfType<EventArgs>(model.Loads.Parameters[0] ?? EventArgs.Empty);
        Assert.IsNull(model.Loads.Parameters[0], "Without CommandParameter or PassEventArgsToCommand the parameter is null.");

        shell.Root.Children.Remove(host); shell.Layout();
        shell.Root.Children.Add(host); shell.Layout();
        Assert.HasCount(2, model.Loads.Parameters, "Every Loaded raises the trigger, as in WPF.");

        model.Loads.Enabled = false;
        shell.Root.Children.Remove(host); shell.Root.Children.Add(host); shell.Layout();
        Assert.HasCount(2, model.Loads.Parameters, "CanExecute false skips the command.");

        var replacement = new RecordingCommand();
        model.Load = replacement;
        shell.Root.Children.Remove(host); shell.Root.Children.Add(host); shell.Layout();
        Assert.HasCount(1, replacement.Parameters, "A changed command property is picked up through the binding.");

        action.IsEnabled = false;
        shell.Root.Children.Remove(host); shell.Root.Children.Add(host); shell.Layout();
        Assert.HasCount(1, replacement.Parameters, "Disabled actions are skipped.");
    }

    [TestMethod]
    public void CommandParameterWinsAndEventArgsPassThroughTheConverter()
    {
        var shell = new HeadlessScene();
        var command = new RecordingCommand();
        var box = new DrawingTextBox();
        shell.Root.Children.Add(box); shell.Layout();
        var withParameter = new InvokeCommandAction(command) { CommandParameter = "fixed", PassEventArgsToCommand = true };
        var withArgs = new InvokeCommandAction(command) { PassEventArgsToCommand = true, EventArgsConverter = new TypeNameConverter(), EventArgsConverterParameter = "!" };
        Interaction.GetTriggers(box).Add(new EventTrigger("TextChanged") { Actions = { withParameter, withArgs } });

        box.Text = "M400";
        CollectionAssert.AreEqual(new object?[] { "fixed", nameof(EventArgs) + "!" }, command.Parameters, string.Join(", ", command.Parameters));
    }

    [TestMethod]
    public void RoutedPointerEventsReachTheTrigger()
    {
        var shell = new HeadlessScene();
        var command = new RecordingCommand();
        var inner = new DrawingBorder();
        var host = new DrawingBorder { Child = inner };
        var sibling = new DrawingBorder();
        shell.Root.Children.Add(host); shell.Root.Children.Add(sibling); shell.Layout();
        Interaction.GetTriggers(host).Add(new EventTrigger("PointerPressed") { Actions = { new InvokeCommandAction(command) { PassEventArgsToCommand = true } } });

        Press(inner);
        Assert.HasCount(1, command.Parameters, "A press on a descendant bubbles to the host's trigger.");
        Assert.IsInstanceOfType<DrawingRoutedPointerEventArgs>(command.Parameters[0]);
        Press(sibling);
        Assert.HasCount(1, command.Parameters, "Presses outside the host do not reach its trigger.");
    }

    private static void Press(IDrawingElement target)
        => DrawingInputRoutedEvents.RaisePointer(target, DrawingInputRoutedEvents.PointerPressed,
            new PointerEventArgs(PointerPhase.Pressed, PointerDeviceType.Mouse) { PointerId = 1, Button = MouseButton.Left });

    [TestMethod]
    public void RemovingOrReplacingDetachesAndStopsInvocation()
    {
        var shell = new HeadlessScene();
        var command = new RecordingCommand();
        var box = new DrawingTextBox();
        shell.Root.Children.Add(box); shell.Layout();
        var trigger = new EventTrigger("TextChanged") { Actions = { new InvokeCommandAction(command) } };
        var triggers = Interaction.GetTriggers(box);
        triggers.Add(trigger);
        box.Text = "a";
        Assert.HasCount(1, command.Parameters);

        triggers.Remove(trigger);
        Assert.IsNull(trigger.AssociatedObject);
        Assert.IsNull(trigger.Actions[0].AssociatedObject);
        Assert.IsFalse(box.LogicalOnlyChildren.Contains(trigger));
        box.Text = "b";
        Assert.HasCount(1, command.Parameters, "A removed trigger no longer listens.");

        triggers.Add(trigger);
        trigger.EventName = "GotFocus";
        box.Text = "c";
        Assert.HasCount(1, command.Parameters, "Changing EventName moves the subscription.");

        Interaction.SetTriggers(box, new TriggerCollection());
        Assert.IsNull(trigger.AssociatedObject, "Replacing the collection detaches the previous one.");
        Assert.ThrowsExactly<InvalidOperationException>(() => Interaction.GetTriggers(new DrawingBorder()).Add(Interaction.GetTriggers(box).Count == 0 ? AttachedElsewhere() : trigger));
    }

    private static EventTrigger AttachedElsewhere()
    {
        var trigger = new EventTrigger();
        Interaction.GetTriggers(new DrawingBorder()).Add(trigger);
        return trigger;
    }

    [TestMethod]
    public void UnknownEventsFailWithARegistrationHintAndCustomEventsCanBeRegistered()
    {
        var host = new Gauge();
        var error = Assert.ThrowsExactly<InvalidOperationException>(() => Interaction.GetTriggers(host).Add(new EventTrigger("Overloaded")));
        StringAssert.Contains(error.Message, "InteractivityEvents.Register<Gauge>(\"Overloaded\"");
        Assert.HasCount(0, Interaction.GetTriggers(host), "A failed attach leaves the collection unchanged.");

        InteractivityEvents.Register<Gauge>("Overloaded", static (gauge, raise) =>
            InteractivityEvents.Clr(gauge, raise, static (g, h) => g.Overloaded += h, static (g, h) => g.Overloaded -= h));
        Assert.IsTrue(InteractivityEvents.IsRegistered(typeof(Gauge), "Overloaded"));
        Assert.IsTrue(InteractivityEvents.IsRegistered(typeof(Gauge), "Loaded"), "Base element events apply to subclasses.");
        var command = new RecordingCommand();
        Interaction.GetTriggers(host).Add(new EventTrigger("Overloaded") { Actions = { new InvokeCommandAction(command) { PassEventArgsToCommand = true } } });
        host.Raise();
        Assert.HasCount(1, command.Parameters);
    }

    public sealed class Gauge : DrawingBorder
    {
        public event EventHandler? Overloaded;
        public void Raise() => Overloaded?.Invoke(this, EventArgs.Empty);
    }

    [TestMethod]
    public void BehaviorsAttachDetachAndCheckTheirHostType()
    {
        var box = new DrawingTextBox();
        var behavior = new SelectAllOnFocus();
        Interaction.GetBehaviors(box).Add(behavior);
        Assert.AreSame(box, behavior.AssociatedObject);
        Assert.AreEqual(1, behavior.Attached);

        Interaction.GetBehaviors(box).Clear();
        Assert.AreEqual(1, behavior.Detached);
        Assert.IsNull(behavior.AssociatedObject);

        Assert.ThrowsExactly<InvalidOperationException>(() => Interaction.GetBehaviors(new DrawingBorder()).Add(new SelectAllOnFocus()));
    }

    public sealed class SelectAllOnFocus : Behavior<DrawingTextBox>
    {
        public int Attached, Detached;
        protected override void OnAttached() { Attached++; Assert.IsNotNull(AssociatedObject); }
        protected override void OnDetaching() => Detached++;
    }

    [TestMethod]
    public void ChangePropertyActionSetsABindablePropertyWithoutReflection()
    {
        var box = new DrawingTextBox();
        var change = new ChangePropertyAction { Property = DrawingTextBox.TextProperty, Value = "cleared" };
        Interaction.GetTriggers(box).Add(new EventTrigger("GotFocus") { Actions = { change } });
        box.OnGotFocus(EventArgs.Empty);
        Assert.AreEqual("cleared", box.Text);
    }

    /// <summary>A password reset form: TextChanged with CommandParameter="{Binding Text, ElementName=self}".
    /// The box raises TextChanged before bindings observing Text update; the command must still see the new text.
    /// The setup mirrors the code the mxaml compiler generates for the sample view.</summary>
    [TestMethod]
    public void TextChangedSeesTheNewTextThroughAnElementNameParameter()
    {
        var shell = new HeadlessScene();
        var model = new PageViewModel();
        var page = new DrawingStack { DataContext = model };
        var box = new DrawingTextBox { Text = "Type here" };
        page.Children.Add(box);
        box.SetDataContextBinding(EventCommands.TextChangedProperty, typeof(PageViewModel), static source => ((PageViewModel)source).Load, nameof(PageViewModel.Load));
        box.SetSourceBinding(EventCommands.ParameterProperty, DrawingSourceReference.ElementName("Input"),
            static element => ((DrawingTextBox)element).GetValue(DrawingTextBox.TextProperty), DrawingTextBox.TextProperty.Name,
            new DrawingBindingValueOptions(false, null, false, null));
        DrawingTree.AttachGeneratedObjectNameScope(page, ("Input", box));
        shell.Root.Children.Add(page); shell.Layout();
        Assert.AreEqual("Type here", EventCommands.GetParameter(box));

        box.Text = "M400";
        CollectionAssert.AreEqual(new object?[] { "M400" }, model.Loads.Parameters, "The parameter is read after the binding saw the new text.");
        box.Text = "M400-2";
        box.Text = "M400-3";
        CollectionAssert.AreEqual(new object?[] { "M400", "M400-2", "M400-3" }, model.Loads.Parameters, "Each change invokes once, in order.");

        EventCommands.SetTextChanged(box, null);
        box.Text = "after";
        Assert.HasCount(3, model.Loads.Parameters, "Clearing the attached command removes the trigger.");
    }

    [TestMethod]
    public void ARemovedHostIsCollectedWhileItsViewModelLives()
    {
        var shell = new HeadlessScene();
        var model = new PageViewModel();
        var weak = AddAndRemove(shell, model);
        for (var i = 0; i < 5 && weak.IsAlive; i++) { GC.Collect(); GC.WaitForPendingFinalizers(); shell.Layout(); }
        Assert.IsFalse(weak.IsAlive, "Triggers, actions and command bindings do not keep a removed element alive.");
        GC.KeepAlive(model);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference AddAndRemove(HeadlessScene shell, PageViewModel model)
    {
        var host = new DrawingBorder { DataContext = model };
        Interaction.GetTriggers(host).Add(new EventTrigger { Actions = { BoundAction() } });
        Interaction.GetBehaviors(host).Add(new Counter());
        shell.Root.Children.Add(host); shell.Layout();
        shell.Root.Children.Remove(host); shell.Layout();
        return new WeakReference(host);
    }

    public sealed class Counter : Behavior { }

    private sealed class TypeNameConverter : IValueConverter
    {
        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => (value?.GetType().Name ?? "null") + parameter;
        public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
    }
}
