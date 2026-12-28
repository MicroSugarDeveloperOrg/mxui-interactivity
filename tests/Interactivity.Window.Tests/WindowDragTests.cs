using MicroSugar.Mxui.Contexts;
using MicroSugar.Mxui.DrawControls;
using MicroSugar.Mxui.DrawControls.Styles;
using MicroSugar.Mxui.Input;
using MicroSugar.Mxui.Interactivity.Dragging;
using System.Collections.ObjectModel;

namespace MicroSugar.Mxui.Interactivity.Tests;

[TestClass]
public sealed class WindowDragTests
{
    // Window construction uses the process-wide application. Keep this test in its own
    // test assembly so the headless drag tests retain their dispatcher-free semantics.
    private sealed class App : MxuiApplication
    {
        protected override Task<IVirtualView?> OnCreating() => Task.FromResult<IVirtualView?>(null);
        protected override Task<bool> OnStarting() => Task.FromResult(true);
        protected override Task<bool> OnStopping() => Task.FromResult(true);
        protected override Task<bool> OnStopped() => Task.FromResult(true);
    }

    private sealed class LifeCycle : IApplicationLifeCycle
    {
        public Task<bool> OnStarting() => Task.FromResult(true);
        public Task<bool> OnStopping() => Task.FromResult(true);
        public Task<bool> OnStopped() => Task.FromResult(true);
        public void RequestShutdown() { }
    }

    private sealed class WindowProvider : ViewHandlerProviderBase
    {
        protected override IViewHandler? OnCreateViewHandler(Type type)
            => type == typeof(Window) ? new WindowHandler() : null;
    }

    private sealed class WindowHandler : IViewHandler
    {
        public IVirtualView? VirtualView { get; private set; }
        public IPlatformView? PlatformView => null;
        public void SetVirtualView(IVirtualView view) => VirtualView = view;
        public void UpdateValue(string property) { }
        public bool Invoke(string command, object? args = null) => false;
        public void DisconnectHandler() => VirtualView = null;
    }

    [TestMethod]
    public void WindowDeactivationReleasesCaptureAndCancelsThePendingDrop()
    {
        ApplicationBuilder.UseMxuiApp<App>().Use(() => new LifeCycle()).UseViewHandler(() => new WindowProvider()).Build();
        using var window = new Window();
        using var scene = new DrawingScene(null) { Window = window, AnimationsEnabled = false };
        using var styles = AntDesignStyles.Attach(scene);
        var items = new ObservableCollection<string> { "A", "B", "C" };
        var list = new DrawingListBox
        {
            ItemsSource = items,
            ItemTemplate = new DrawingDataTemplate(_ => new DrawingBorder { Width = 100, Height = 40 })
        };
        ItemDragDrop.SetIsDragSource(list, true);
        ItemDragDrop.SetIsDropTarget(list, true);
        scene.Content = list;
        scene.OnLoaded();
        window.OnActivated(EventArgs.Empty);
        scene.OnGotFocus(EventArgs.Empty);
        scene.Measure(400, 360);
        scene.Arrange(new(0, 0, 400, 360));
        scene.UpdateLayout();

        var from = AtItem(list, 0);
        var to = AtItem(list, 2);
        void StartDrag()
        {
            scene.OnPointerPressed(Pointer(PointerPhase.Pressed, from));
            scene.OnPointerMoved(Pointer(PointerPhase.Moved, to));
            Assert.IsNotNull(scene.GetCapturedElement(1));
            Assert.IsNotNull(DrawingAdornerLayer.GetAdorner(list));
        }
        StartDrag();
        window.OnDeactivated(EventArgs.Empty);
        Assert.IsNull(scene.GetCapturedElement(1), "Deactivation must release capture before button-up.");
        Assert.IsNull(DrawingAdornerLayer.GetAdorner(list));
        scene.OnPointerReleased(Pointer(PointerPhase.Released, to));
        CollectionAssert.AreEqual(new[] { "A", "B", "C" }, items);

        window.OnActivated(EventArgs.Empty);
        StartDrag();
        scene.OnPointerReleased(Pointer(PointerPhase.Released, to));
        CollectionAssert.AreEqual(new[] { "B", "C", "A" }, items);
    }

    private static PointerEventArgs Pointer(PointerPhase phase, Point point)
        => new(phase, PointerDeviceType.Mouse) { PointerId = 1, X = point.X, Y = point.Y, Button = MouseButton.Left };

    private static Point AtItem(DrawingListBox list, int index)
    {
        var item = FindItem(list, index) ?? throw new AssertFailedException("Expected a realized list item.");
        var point = new Point(item.LayoutRect.Width / 2, item.LayoutRect.Height * .75);
        for (IDrawingElement? e = item; e is not null && e is not DrawingScene; e = e.VisualParent)
            Assert.IsTrue(DrawingPresentation.TryToParent(e, point, out point));
        return point;
    }

    private static DrawingListBoxItem? FindItem(IDrawingElement element, int index)
    {
        if (element is DrawingListBoxItem item && item.ItemIndex == index) return item;
        if (element is IDrawingContainer container)
            foreach (var child in container.Children)
                if (FindItem(child, index) is { } found) return found;
        return null;
    }
}
