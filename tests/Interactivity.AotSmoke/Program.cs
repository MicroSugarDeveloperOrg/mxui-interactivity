using System.Collections.ObjectModel;
using System.Windows.Input;
using MicroSugar.Mxui.DrawControls;
using MicroSugar.Mxui.DrawControls.Styles;
using MicroSugar.Mxui.Input;
using MicroSugar.Mxui.Interactivity;
using MicroSugar.Mxui.Interactivity.Dragging;
using IDropTarget = MicroSugar.Mxui.Interactivity.Dragging.IDropTarget;

// Exercises triggers, actions and behaviors in a NativeAOT binary with full trimming: lifetime and
// control events by name, routed events, a DataContext-bound command, ChangePropertyAction and a custom
// event registration. Exit code 0 means every check passed.
var failures = new List<string>();
void Check(bool condition, string what)
{
    Console.WriteLine($"{(condition ? "PASS" : "FAIL")} {what}");
    if (!condition) failures.Add(what);
}

try
{
    var root = new DrawingCanvas { Width = 400, Height = 300 };
    var scene = new DrawingScene(null) { Content = root, AnimationsEnabled = false };
    scene.OnLoaded();
    void Layout() { scene.Measure(400, 300); scene.Arrange(new(0, 0, 400, 300)); scene.UpdateLayout(); }
    Layout();

    var model = new Model();
    var host = new DrawingTextBox { DataContext = model };
    var loaded = new InvokeCommandAction();
    loaded.SetDataContextBinding(InvokeCommandAction.CommandProperty, typeof(Model), static m => ((Model)m).Command, nameof(Model.Command));
    Interaction.GetTriggers(host).Add(new EventTrigger { Actions = { loaded } });
    Interaction.GetTriggers(host).Add(new EventTrigger("TextChanged") { Actions = { new InvokeCommandAction(model.Command) { CommandParameter = "text" } } });
    Interaction.GetTriggers(host).Add(new EventTrigger("PointerPressed") { Actions = { new InvokeCommandAction(model.Command) { PassEventArgsToCommand = true } } });
    Interaction.GetTriggers(host).Add(new EventTrigger("GotFocus") { Actions = { new ChangePropertyAction { Property = DrawingTextBox.TextProperty, Value = "focused" } } });
    var behavior = new Probe();
    Interaction.GetBehaviors(host).Add(behavior);

    root.Children.Add(host); Layout();
    Check(model.Command.Calls.Count == 1 && model.Command.Calls[0] is null, "Loaded trigger with DataContext-bound command");
    host.Text = "x";
    Check(model.Command.Calls.Count == 2 && Equals(model.Command.Calls[1], "text"), "TextChanged trigger with CommandParameter");
    DrawingInputRoutedEvents.RaisePointer(host, DrawingInputRoutedEvents.PointerPressed, new PointerEventArgs(PointerPhase.Pressed, PointerDeviceType.Mouse) { PointerId = 1 });
    Check(model.Command.Calls.Count == 3 && model.Command.Calls[2] is DrawingRoutedPointerEventArgs, "routed PointerPressed passes event args");
    host.OnGotFocus(EventArgs.Empty);
    Check(host.Text == "focused", "ChangePropertyAction by BindableProperty");
    Check(behavior.Host is DrawingTextBox, "Behavior<T> attached");

    var custom = new Lamp();
    InteractivityEvents.Register<Lamp>("Lit", static (lamp, raise) => InteractivityEvents.Clr(lamp, raise, static (l, h) => l.Lit += h, static (l, h) => l.Lit -= h));
    var lit = new Command();
    Interaction.GetTriggers(custom).Add(new EventTrigger("Lit") { Actions = { new InvokeCommandAction(lit) } });
    custom.Light();
    Check(lit.Calls.Count == 1, "custom event registration");

    // Item dragging through the scene's pointer entry points, with the theme's templates: the handler decides, the
    // preview is built from the item template, and the release drops.
    using var styles = AntDesignStyles.Attach(scene);
    var letters = new ObservableCollection<string> { "a", "b", "c" };
    var list = new DrawingListBox { ItemsSource = letters, Width = 200, Height = 200, ItemTemplate = new DrawingDataTemplate(static _ => new DrawingBorder { Height = 40 }) };
    ItemDragDrop.SetIsDragSource(list, true); ItemDragDrop.SetIsDropTarget(list, true); ItemDragDrop.SetUseDefaultDragAdorner(list, true);
    root.Children.Add(list); Layout();
    var over = 0;
    void Drag(double from, double to)
    {
        PointerEventArgs At(PointerPhase phase, double y) => new(phase, PointerDeviceType.Mouse) { PointerId = 7, Button = MouseButton.Left, X = 60, Y = y };
        scene.OnPointerPressed(At(PointerPhase.Pressed, from));
        scene.OnPointerMoved(At(PointerPhase.Moved, from + 8)); Layout();
        scene.OnPointerMoved(At(PointerPhase.Moved, to)); Layout();
        if (DrawingAdornerLayer.GetAdorner(list) is not null) over++;
        scene.OnPointerReleased(At(PointerPhase.Released, to)); Layout();
    }
    Drag(10, 190);
    Check(over == 1 && string.Join("", letters) == "bca" && DrawingAdornerLayer.GetAdorner(list) is null, "item drag with the default handler");
    var handler = new Refuse();
    ItemDragDrop.SetDropHandler(list, handler);
    Drag(10, 190);
    Check(handler.Overs > 0 && handler.Drops == 0 && string.Join("", letters) == "bca", "a refusing drop handler");

    var before = model.Command.Calls.Count;
    Interaction.GetTriggers(host).Clear();
    Interaction.GetBehaviors(host).Clear();
    host.Text = "y";
    Check(model.Command.Calls.Count == before && behavior.Host is null, "detached triggers and behaviors stop");
}
catch (Exception error)
{
    Check(false, "unexpected exception: " + error);
}

Console.WriteLine(failures.Count == 0 ? "ALL PASSED" : $"{failures.Count} FAILED");
return failures.Count == 0 ? 0 : 1;

sealed class Model
{
    public Command Command { get; } = new();
}

sealed class Command : ICommand
{
    public List<object?> Calls { get; } = new();
    public event EventHandler? CanExecuteChanged { add { } remove { } }
    public bool CanExecute(object? parameter) => true;
    public void Execute(object? parameter) => Calls.Add(parameter);
}

sealed class Probe : Behavior<DrawingTextBox>
{
    public DrawingTextBox? Host { get; private set; }
    protected override void OnAttached() => Host = AssociatedObject;
    protected override void OnDetaching() => Host = null;
}

sealed class Refuse : IDropTarget
{
    public int Overs, Drops;
    public void DragOver(IDropInfo dropInfo) => Overs++;
    public void Drop(IDropInfo dropInfo) => Drops++;
}

sealed class Lamp : DrawingBorder
{
    public event EventHandler? Lit;
    public void Light() => Lit?.Invoke(this, EventArgs.Empty);
}
