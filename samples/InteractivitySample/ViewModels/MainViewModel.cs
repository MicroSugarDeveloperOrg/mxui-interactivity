using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Input;
using MicroSugar.Mxui.Interactivity.Dragging;
namespace InteractivitySample.ViewModels;

public sealed class StepViewModel(string name) { public string Name { get; } = name; }

/// <summary>Reorders the steps; the first and the last one keep their place.</summary>
public sealed class StepDropHandler(ObservableCollection<StepViewModel> steps, Action moved) : IDropTarget
{
    private bool CanMove(object? step) => step is StepViewModel item && steps.IndexOf(item) is var index && index > 0 && index < steps.Count - 1;
    public void DragOver(IDropInfo dropInfo)
    {
        if (!CanMove(dropInfo.Data) || dropInfo.InsertIndex == 0 || dropInfo.InsertIndex >= steps.Count) return;
        dropInfo.Effects = DragDropEffects.Move;
        dropInfo.DropTargetAdorner = DropTargetAdorners.Insert;
    }
    public void Drop(IDropInfo dropInfo)
    {
        if (dropInfo.Data is not StepViewModel step) return;
        var from = steps.IndexOf(step);
        var to = dropInfo.InsertIndex > from ? dropInfo.InsertIndex - 1 : dropInfo.InsertIndex;
        if (from < 0 || from == to) return;
        steps.Move(from, to);
        moved();
    }
}

/// <summary>Plain MVVM: the view model knows nothing about triggers or elements.</summary>
public sealed class MainViewModel : INotifyPropertyChanged
{
    private int _loads;
    private string _echo = "";
    public string Platform => PlatformName.Value;
    public string LoadedText => $"Loaded command ran {_loads} time(s)";
    public string EchoText => $"TextChanged command received: {_echo}";
    public ObservableCollection<StepViewModel> Steps { get; } =
        new(new[] { "Prime", "Baseline", "Associate", "Dissociate", "Regenerate", "Rinse", "Load", "Clean", "Wash", "End" }.Select(name => new StepViewModel(name)));
    public IDropTarget StepDrop { get; }
    public string OrderText => "Order: " + string.Join(", ", Steps.Select(step => step.Name));
    public ICommand LoadedCommand { get; }
    public ICommand TextChangedCommand { get; }
    public event PropertyChangedEventHandler? PropertyChanged;
    public MainViewModel()
    {
        StepDrop = new StepDropHandler(Steps, () => Changed(nameof(OrderText)));
        LoadedCommand = new Relay(_ => { _loads++; Changed(nameof(LoadedText)); });
        TextChangedCommand = new Relay(text => { _echo = text as string ?? ""; Changed(nameof(EchoText)); });
    }
    private void Changed(string name) => PropertyChanged?.Invoke(this, new(name));
    private sealed class Relay(Action<object?> execute) : ICommand
    {
        public bool CanExecute(object? parameter) => true;
        public void Execute(object? parameter) => execute(parameter);
        public event EventHandler? CanExecuteChanged { add { } remove { } }
    }
}
