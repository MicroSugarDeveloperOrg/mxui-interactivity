using System.Collections.ObjectModel;
using System.Runtime.CompilerServices;
using MicroSugar.Mxui.DrawControls;
using MicroSugar.Mxui.DrawControls.Styles;
using MicroSugar.Mxui.Input;
using MicroSugar.Mxui.Interactivity.Dragging;
using IDropTarget = MicroSugar.Mxui.Interactivity.Dragging.IDropTarget;

namespace MicroSugar.Mxui.Interactivity.Tests;

/// <summary>Every gesture goes through the scene's own pointer entry points, so capture, hit testing and the way the scene
/// reports releases are the real ones.</summary>
[TestClass]
public sealed class DragDropTests
{
    private sealed record Step(string Name) { public override string ToString() => Name; }

    /// <summary>A method editor drop handler: the first step stays first and nothing goes behind "End".</summary>
    private sealed class StepsHandler(ObservableCollection<Step> steps) : IDropTarget
    {
        public List<(object? Data, object? Target, int Insert, DragDropEffects Effects)> Overs { get; } = new();
        public int Drops { get; private set; }
        public Func<IDropInfo, bool>? Allow { get; set; }
        public Action<IDropInfo>? Dropping { get; set; }
        public DropTargetAdorner Adorner { get; set; } = DropTargetAdorners.Insert;

        public void DragOver(IDropInfo dropInfo)
        {
            if (Allow?.Invoke(dropInfo) != false) { dropInfo.Effects = DragDropEffects.Move; dropInfo.DropTargetAdorner = Adorner; }
            Overs.Add((dropInfo.Data, dropInfo.TargetItem, dropInfo.InsertIndex, dropInfo.Effects));
        }

        public void Drop(IDropInfo dropInfo)
        {
            Drops++;
            Dropping?.Invoke(dropInfo);
            if (dropInfo.Data is not Step source) return;
            var from = steps.IndexOf(source);
            var to = dropInfo.TargetItem is Step target ? steps.IndexOf(target) : Math.Min(dropInfo.InsertIndex, steps.Count - 1);
            if (from < 0 || from == to) return;
            steps.Move(from, to);
        }
    }

    private sealed class Host : IDisposable
    {
        private readonly IDisposable _styles;
        public DrawingScene Scene { get; } = new(null) { AnimationsEnabled = false };
        public DrawingStack Root { get; } = new() { Width = 800, Height = 600 };
        public Host()
        {
            _styles = AntDesignStyles.Attach(Scene);
            Scene.Content = Root;
            Scene.OnLoaded(); Scene.OnGotFocus(EventArgs.Empty);
        }

        public DrawingListBox Add(System.Collections.IEnumerable items, bool horizontal = false, Func<object?, IDrawingElement>? template = null, double size = 400)
        {
            var list = new DrawingListBox
            {
                ItemsSource = items,
                ItemTemplate = new DrawingDataTemplate(template ?? (static _ => new DrawingBorder { Width = 60, Height = 30, Child = new DrawingTextBlock { Text = "step" } })),
            };
            if (horizontal)
            {
                list.ItemsPanel = new DrawingItemsPanelTemplate(static () => new DrawingVirtualizingStackPanel { Orientation = Orientation.Horizontal });
                DrawingScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Auto);
                list.Width = size; list.Height = 60;
            }
            else { list.Width = 200; list.Height = size; }
            ItemDragDrop.SetIsDragSource(list, true);
            ItemDragDrop.SetIsDropTarget(list, true);
            Root.Children.Add(list);
            Layout();
            return list;
        }

        public void Layout() { Scene.Measure(800, 600); Scene.Arrange(new(0, 0, 800, 600)); Scene.UpdateLayout(); }

        public DrawingListBoxItem Item(DrawingListBox list, int index) => All(list).OfType<DrawingListBoxItem>().Single(item => item.ItemIndex == index);

        public static IEnumerable<IDrawingElement> All(IDrawingElement root)
        {
            yield return root;
            if (root is IDrawingContainer container)
                foreach (var child in container.Children) foreach (var nested in All(child)) yield return nested;
        }

        /// <summary>A scene point inside an element, as a fraction of its size.</summary>
        public Point At(IDrawingElement element, double fx = .5, double fy = .5)
        {
            var point = new Point(element.LayoutRect.Width * fx, element.LayoutRect.Height * fy);
            for (IDrawingElement? current = element; current is not null && current is not DrawingScene; current = current.VisualParent)
                Assert.IsTrue(DrawingPresentation.TryToParent(current, point, out point));
            return point;
        }

        private static PointerEventArgs Args(PointerPhase phase, Point point, PointerDeviceType device, int id)
            => new(phase, device) { PointerId = id, X = point.X, Y = point.Y, Button = device == PointerDeviceType.Touch ? MouseButton.None : MouseButton.Left };

        public void Press(Point point, PointerDeviceType device = PointerDeviceType.Mouse, int id = 1) => Scene.OnPointerPressed(Args(PointerPhase.Pressed, point, device, id));
        public void Move(Point point, PointerDeviceType device = PointerDeviceType.Mouse, int id = 1) { Scene.OnPointerMoved(Args(PointerPhase.Moved, point, device, id)); Layout(); }
        public void Release(Point point, PointerDeviceType device = PointerDeviceType.Mouse, int id = 1) { Scene.OnPointerReleased(Args(PointerPhase.Released, point, device, id)); Layout(); }
        public void Hold(Point point)
        {
            var target = Scene.GetCapturedElement(1)!;
            DrawingTree.RaiseEvent(target, DrawingInputRoutedEvents.Holding,
                new DrawingHoldingEventArgs(HoldingState.Started, Args(PointerPhase.Pressed, point, PointerDeviceType.Touch, 1)));
            Layout();
        }
        public void Drag(Point from, Point to) { Press(from); Move(new Point(from.X + 6, from.Y + 6)); Move(to); Release(to); }

        public DrawingAdorner? Adorner(DrawingListBox list) => DrawingAdornerLayer.GetAdorner(list) as DrawingAdorner;
        public DrawingBorder? Mark(DrawingListBox list) => Adorner(list) is { } adorner ? All(adorner).OfType<DrawingBorder>().First() : null;
        public void Dispose() { _styles.Dispose(); Scene.Dispose(); }
    }

    private static ObservableCollection<Step> Steps(int count) => new(Enumerable.Range(0, count).Select(i => new Step("s" + i)));
    private static string Text(IEnumerable<Step> steps) => string.Join(",", steps);

    [TestMethod]
    public void TwoColumnCardsExposeTargetAndInsertionSeparately()
    {
        using var host = new Host();
        var items = Steps(2);
        var cards = new DrawingItemsControl
        {
            ItemsSource = items, Width = 400, Height = 120,
            ItemsPanel = new DrawingItemsPanelTemplate(() => new DrawingUniformGrid { Columns = 2 }),
            ItemTemplate = new DrawingDataTemplate(_ => new DrawingButton { Content = "card", HorizontalAlignment = HorizontalAlignment.Center, Width = 100, Height = 40 })
        };
        var handler = new StepsHandler(items);
        ItemDragDrop.SetIsDragSource(cards, true);
        ItemDragDrop.SetIsDropTarget(cards, true);
        ItemDragDrop.SetDropHandler(cards, handler);
        host.Root.Children.Add(cards);
        host.Layout();
        var buttons = Host.All(cards).OfType<DrawingButton>().ToArray();
        var clicks = 0;
        buttons[0].Click += (_, _) => clicks++;
        var target = items[1];
        host.Drag(host.At(buttons[0]), host.At(buttons[1], .8));
        Assert.AreEqual(1, handler.Drops);
        Assert.AreSame(target, handler.Overs.Last().Target);
        Assert.AreEqual(2, handler.Overs.Last().Insert);
        Assert.AreSame(target, items[0]);
        Assert.AreEqual(0, clicks);
    }

    [TestMethod]
    public void PassiveCardsCanBeDraggedWithoutAButton()
    {
        using var host = new Host();
        var items = Steps(2);
        var cards = new DrawingItemsControl
        {
            ItemsSource = items, Width = 400, Height = 120,
            ItemsPanel = new DrawingItemsPanelTemplate(() => new DrawingUniformGrid { Columns = 2 }),
            ItemTemplate = new DrawingDataTemplate(_ => new DrawingTextBlock { Text = "instrument" })
        };
        var handler = new StepsHandler(items);
        ItemDragDrop.SetIsDragSource(cards, true);
        ItemDragDrop.SetIsDropTarget(cards, true);
        ItemDragDrop.SetDropHandler(cards, handler);
        host.Root.Children.Add(cards);
        host.Layout();
        var target = items[1];
        host.Drag(host.At(cards.ItemContainers[0]), host.At(cards.ItemContainers[1]));
        Assert.AreEqual(1, handler.Drops);
        Assert.AreSame(target, handler.Overs.Last().Target);
    }

    [TestMethod]
    public void GridRowOptInUsesRowIndex()
    {
        using var host = new Host();
        var items = Steps(3);
        var grid = new DrawingDataGrid { ItemsSource = items, Width = 400, Height = 300 };
        grid.Columns.Add(new DrawingDataGridTextColumn { Header = "Step", Binding = new DrawingDataGridValueAccessor<Step, string>(s => s.Name) });
        var handler = new StepsHandler(items);
        handler.Dropping = info =>
        {
            Assert.AreSame(items, info.DragInfo.SourceCollection);
            Assert.AreSame(items, info.TargetCollection);
        };
        ItemDragDrop.SetIsRowDragSource(grid, true);
        ItemDragDrop.SetIsRowDropTarget(grid, true);
        ItemDragDrop.SetDropHandler(grid, handler);
        host.Root.Children.Add(grid);
        host.Layout();
        var target = items[2];
        host.Drag(host.At(host.Item(grid, 0), .1), host.At(host.Item(grid, 2), .1, .8));
        Assert.AreEqual(1, handler.Drops);
        Assert.AreSame(target, handler.Overs.Last().Target);
        Assert.AreEqual(3, handler.Overs.Last().Insert);
    }

    [TestMethod]
    public void DraggingReordersAHorizontalListThroughItsHandler()
    {
        using var host = new Host();
        var steps = Steps(5); var handler = new StepsHandler(steps);
        var list = host.Add(steps, horizontal: true);
        ItemDragDrop.SetDropHandler(list, handler);

        host.Press(host.At(host.Item(list, 0)));
        host.Move(host.At(host.Item(list, 3), .25));
        Assert.AreEqual((steps[0], steps[3], 3, DragDropEffects.Move), handler.Overs[^1], "The left half inserts before the item.");
        host.Move(host.At(host.Item(list, 3), .75));
        Assert.AreEqual((steps[0], steps[3], 4, DragDropEffects.Move), handler.Overs[^1], "The right half inserts after the item.");
        var mark = host.Mark(list)!;
        Assert.IsTrue(mark.IsVisible); Assert.IsGreaterThan(mark.Width, mark.Height, "A row shows an upright insertion line.");
        Assert.AreEqual(host.At(host.Item(list, 3), 1).X, host.At(mark).X, 1.01, "The line is at the trailing edge of the item.");
        host.Release(host.At(host.Item(list, 3), .75));
        Assert.AreEqual(1, handler.Drops);
        Assert.AreEqual("s1,s2,s3,s0,s4", Text(steps));
        Assert.IsNull(host.Adorner(list), "Nothing of the drag remains.");
    }

    [TestMethod]
    public void APressOnItemTextDragsUnlessTheTextIsSelectable()
    {
        using var host = new Host();
        var steps = Steps(5); var handler = new StepsHandler(steps);
        var list = host.Add(steps, horizontal: true, size: 780, template: static item => new DrawingBorder { Width = 110, Height = 44, Child = new DrawingTextBlock { Text = item!.ToString()!, Width = 60, Height = 20 } });
        ItemDragDrop.SetDropHandler(list, handler);
        var text = Host.All(host.Item(list, 1)).OfType<DrawingTextBlock>().Single();
        host.Press(host.At(text));
        Assert.AreSame(text, host.Scene.GetCapturedElement(1), "The press really lands on the text, as in a real window.");
        host.Release(host.At(text));
        host.Drag(host.At(text), host.At(host.Item(list, 3), .75));
        Assert.AreEqual(1, handler.Drops);
        Assert.AreEqual("s0,s2,s3,s1,s4", Text(steps));

        handler.Overs.Clear();
        text = Host.All(host.Item(list, 1)).OfType<DrawingTextBlock>().Single();
        text.IsSelectable = true;
        host.Drag(host.At(text), host.At(host.Item(list, 3), .75));
        Assert.IsEmpty(handler.Overs, "Selecting text wins over dragging the item.");
    }
    [TestMethod]
    public void AVerticalListUsesTheVerticalAxisAndTheDefaultHandlerMoves()
    {
        using var host = new Host();
        var steps = Steps(5);
        var list = host.Add(steps);
        host.Press(host.At(host.Item(list, 4)));
        host.Move(host.At(host.Item(list, 1), .9, .2));
        var mark = host.Mark(list)!;
        Assert.IsTrue(mark.IsVisible); Assert.IsGreaterThan(mark.Height, mark.Width);
        host.Release(host.At(host.Item(list, 1), .9, .2));
        Assert.AreEqual("s0,s4,s1,s2,s3", Text(steps), "Before item 1.");
        host.Drag(host.At(host.Item(list, 0)), host.At(host.Item(list, 3), .5, .8));
        Assert.AreEqual("s4,s1,s2,s0,s3", Text(steps), "Moving down accounts for the removed item.");
        host.Drag(host.At(host.Item(list, 2)), host.At(host.Item(list, 2), .5, .9));
        Assert.AreEqual("s4,s1,s2,s0,s3", Text(steps), "Dropping an item on itself changes nothing.");
    }

    [TestMethod]
    public void RightToLeftRowsInsertOnTheOtherSide()
    {
        using var host = new Host();
        var steps = Steps(4); var handler = new StepsHandler(steps);
        var list = host.Add(steps, horizontal: true);
        list.FlowDirection = DrawingFlowDirection.RightToLeft;
        host.Layout();
        Assert.IsGreaterThan(host.At(host.Item(list, 1)).X, host.At(host.Item(list, 0)).X, "The fixture really runs right to left.");
        ItemDragDrop.SetDropHandler(list, handler);
        var target = host.Item(list, 2);
        var right = host.At(target, .5); right = new Point(right.X + target.LayoutRect.Width / 4, right.Y);
        host.Press(host.At(host.Item(list, 0)));
        host.Move(right);
        Assert.AreEqual(2, handler.Overs[^1].Insert, "The physical right half comes before the item.");
        host.Move(new Point(right.X - target.LayoutRect.Width / 2, right.Y));
        Assert.AreEqual(3, handler.Overs[^1].Insert);
        host.Release(right);
    }

    [TestMethod]
    public void ARefusedPositionShowsNoMarkAndDoesNotDrop()
    {
        using var host = new Host();
        var steps = Steps(4);
        var handler = new StepsHandler(steps) { Allow = info => info.InsertIndex != 0 };
        var list = host.Add(steps, horizontal: true);
        ItemDragDrop.SetDropHandler(list, handler);
        host.Press(host.At(host.Item(list, 2)));
        host.Move(host.At(host.Item(list, 1), .25));
        Assert.IsTrue(host.Mark(list)!.IsVisible);
        host.Move(host.At(host.Item(list, 0), .25));
        Assert.IsFalse(host.Mark(list)!.IsVisible);
        host.Release(host.At(host.Item(list, 0), .25));
        Assert.AreEqual(0, handler.Drops);
        Assert.AreEqual("s0,s1,s2,s3", Text(steps));
    }

    [TestMethod]
    public void AClickStaysAClickAndADragCancelsTheButtonUnderThePress()
    {
        using var host = new Host();
        var steps = Steps(3); var handler = new StepsHandler(steps);
        var clicks = 0;
        var list = host.Add(steps, template: _ => { var button = new DrawingButton { Width = 100, Height = 40 }; button.Click += (_, _) => clicks++; return button; });
        ItemDragDrop.SetDropHandler(list, handler);
        var button = Host.All(host.Item(list, 0)).OfType<DrawingButton>().Single();
        var inside = host.At(button);

        host.Press(inside); host.Move(new Point(inside.X + 2, inside.Y)); host.Release(inside);
        Assert.AreEqual(1, clicks, "Movement within the threshold is still a click.");
        Assert.IsEmpty(handler.Overs);

        host.Press(inside); host.Move(new Point(inside.X + 20, inside.Y)); host.Move(inside);
        Assert.IsNotEmpty(handler.Overs);
        host.Release(inside);
        Assert.AreEqual(1, clicks, "Releasing over the same button after a drag must not click it.");
        Assert.IsFalse(Host.All(list).OfType<DrawingListBoxItem>().Any(item => item.StyleStates.Contains("pressed")), "No item stays pressed.");

        host.Press(inside); host.Release(inside);
        Assert.AreEqual(2, clicks, "The next click works.");
    }

    [TestMethod]
    public void EscapeAndLostCaptureEndTheDragWithoutDropping()
    {
        using var host = new Host();
        var steps = Steps(4); var handler = new StepsHandler(steps);
        var list = host.Add(steps);
        ItemDragDrop.SetDropHandler(list, handler);
        host.Press(host.At(host.Item(list, 0)));
        host.Move(host.At(host.Item(list, 2)));
        Assert.IsNotNull(host.Adorner(list));
        var escape = new KeyEventArgs(Key.Escape);
        host.Scene.OnKeyDown(escape);
        Assert.IsTrue(escape.Handled); Assert.IsNull(host.Adorner(list));
        Assert.IsNull(host.Scene.GetCapturedElement(1), "Cancellation releases capture while the pointer is still down.");
        host.Move(host.At(host.Item(list, 3))); host.Release(host.At(host.Item(list, 3)));
        Assert.AreEqual(0, handler.Drops);

        host.Press(host.At(host.Item(list, 0)));
        host.Move(host.At(host.Item(list, 2)));
        host.Scene.OnPointerCancelled(new PointerEventArgs(PointerPhase.Cancelled, PointerDeviceType.Mouse) { PointerId = 1 });
        Assert.IsNull(host.Adorner(list));
        Assert.AreEqual(0, handler.Drops);

        host.Press(host.At(host.Item(list, 0)));
        host.Move(host.At(host.Item(list, 2)));
        host.Root.Children.Remove(list); host.Layout();
        Assert.IsNull(host.Adorner(list), "Unloading the list ends the drag.");
        Assert.AreEqual(0, handler.Drops);
    }

    [TestMethod]
    public void TouchSwipesScrollAndOnlyAHoldLifts()
    {
        using var host = new Host();
        var steps = Steps(40); var handler = new StepsHandler(steps);
        var list = host.Add(steps, size: 200);
        ItemDragDrop.SetDropHandler(list, handler);
        var start = host.At(host.Item(list, 3));
        host.Press(start, PointerDeviceType.Touch);
        for (var i = 1; i <= 6; i++) host.Move(new Point(start.X, start.Y - i * 10), PointerDeviceType.Touch);
        host.Release(new Point(start.X, start.Y - 60), PointerDeviceType.Touch);
        Assert.IsEmpty(handler.Overs, "A swipe never drags.");
        Assert.IsGreaterThan(0d, list.Scroll!.VerticalOffset, "The swipe scrolled the list.");

        list.Scroll.ScrollTo(0); host.Layout();
        start = host.At(host.Item(list, 3));
        host.Press(start, PointerDeviceType.Touch);
        host.Hold(start);
        Assert.IsNotEmpty(handler.Overs, "Press-and-hold lifts the item.");
        host.Move(host.At(host.Item(list, 1), .5, .2), PointerDeviceType.Touch);
        Assert.AreEqual(0d, list.Scroll.VerticalOffset, "The lifted finger no longer pans the list.");
        host.Release(host.At(host.Item(list, 1), .5, .2), PointerDeviceType.Touch);
        Assert.AreEqual(1, handler.Drops);
        Assert.AreEqual("s0,s3,s1,s2", Text(steps.Take(4)));
    }

    [TestMethod]
    public void AutoScrollRecyclesTheSourceContainerWithoutEndingTheDrag()
    {
        using var host = new Host();
        var steps = Steps(200); var handler = new StepsHandler(steps);
        var list = host.Add(steps, horizontal: true, size: 300);
        ItemDragDrop.SetDropHandler(list, handler);
        var source = steps[0];
        var edge = host.At(list, .99);
        host.Press(host.At(host.Item(list, 0)));
        for (var i = 0; i < 120; i++) host.Move(new Point(edge.X - i % 2, edge.Y));
        var scroll = (IDrawingContentScrollViewer)list.Scroll!;
        Assert.IsGreaterThan(600d, scroll.HorizontalOffset, "Pointing at the edge scrolls a horizontal list.");
        Assert.IsFalse(Host.All(list).OfType<DrawingListBoxItem>().Any(item => ReferenceEquals(item.Item, source)), "The source container is gone.");
        var target = Host.All(list).OfType<DrawingListBoxItem>().Where(item => item.ItemIndex > 0).OrderBy(item => item.ItemIndex).ElementAt(1);
        var index = target.ItemIndex;
        host.Move(host.At(target, .75));
        Assert.AreSame(source, handler.Overs[^1].Data);
        host.Release(host.At(target, .75));
        Assert.AreEqual(1, handler.Drops);
        Assert.AreSame(source, steps[index]);
    }

    [TestMethod]
    public void ItemsMoveBetweenListsIncludingAnEmptyOne()
    {
        using var host = new Host();
        var first = Steps(3); var second = new ObservableCollection<Step>();
        var a = host.Add(first, size: 150); var b = host.Add(second, size: 150);
        host.Drag(host.At(host.Item(a, 1)), host.At(b));
        Assert.AreEqual("s0,s2", Text(first)); Assert.AreEqual("s1", Text(second));
        host.Drag(host.At(host.Item(a, 0)), host.At(host.Item(b, 0), .5, .2));
        Assert.AreEqual("s2", Text(first)); Assert.AreEqual("s0,s1", Text(second));
        ItemDragDrop.SetIsDropTarget(b, false);
        host.Drag(host.At(host.Item(a, 0)), host.At(b));
        Assert.AreEqual("s2", Text(first), "A list that is not a drop target refuses items.");
    }

    [TestMethod]
    public void AMismatchedTargetCollectionKeepsTheItem()
    {
        using var host = new Host();
        var steps = Steps(2); var numbers = new ObservableCollection<int> { 1 };
        var a = host.Add(steps, size: 150); var b = host.Add(numbers, size: 150);
        Assert.Throws<ArgumentException>(() => host.Drag(host.At(host.Item(a, 0)), host.At(host.Item(b, 0))));
        Assert.AreEqual("s0,s1", Text(steps));
        Assert.HasCount(1, numbers);
        Assert.IsNull(host.Adorner(a), "The failed drop still ends the drag.");
    }

    [TestMethod]
    public void ThePreviewFollowsThePointerAndReleasesTheItem()
    {
        using var host = new Host();
        var steps = Steps(3); var handler = new StepsHandler(steps);
        var list = host.Add(steps, horizontal: true);
        ItemDragDrop.SetDropHandler(list, handler);
        ItemDragDrop.SetUseDefaultDragAdorner(list, true);
        var start = host.At(host.Item(list, 0), .25, .5);
        host.Press(start);
        host.Move(new Point(start.X + 50, start.Y + 10));
        var preview = Host.All(host.Adorner(list)!).OfType<DrawingContentControl>().First(control => ReferenceEquals(control.Content, steps[0]));
        var origin = host.At(preview, 0, 0); var item = host.At(host.Item(list, 0), 0, 0);
        Assert.AreEqual(item.X + 50, origin.X, .01); Assert.AreEqual(item.Y + 10, origin.Y, .01);
        Assert.AreEqual(host.Item(list, 0).LayoutRect.Width, preview.LayoutRect.Width, .01);
        Assert.IsTrue(Host.All(preview).OfType<DrawingBorder>().Any(border => border.Width == 60), "The preview is built from the item template.");
        host.Release(new Point(start.X + 50, start.Y + 10));
        Assert.IsTrue(preview.IsDisposed); Assert.IsNull(preview.Content);
    }

    [TestMethod]
    public void AnAdornerDeclaredByTheApplicationIsKept()
    {
        using var host = new Host();
        var steps = Steps(3); var list = host.Add(steps);
        var own = new DrawingBorder { Width = 5, Height = 5 };
        DrawingAdornerLayer.SetAdorner(list, own); host.Layout();
        host.Press(host.At(host.Item(list, 0)));
        host.Move(host.At(host.Item(list, 2), .5, .8));
        Assert.AreSame(own, DrawingAdornerLayer.GetAdorner(list));
        Assert.HasCount(2, DrawingAdornerLayer.GetAdornerLayer(list)!.GetAdorners(list));
        host.Release(host.At(host.Item(list, 2), .5, .8));
        Assert.AreSame(own, DrawingAdornerLayer.GetAdorner(list));
        Assert.HasCount(1, DrawingAdornerLayer.GetAdornerLayer(list)!.GetAdorners(list));
        Assert.AreEqual("s1,s2,s0", Text(steps));
    }

    [TestMethod]
    public void HighlightFramesTheItemUnderThePointer()
    {
        using var host = new Host();
        var steps = Steps(3); var handler = new StepsHandler(steps) { Adorner = DropTargetAdorners.Highlight };
        var list = host.Add(steps);
        ItemDragDrop.SetDropHandler(list, handler);
        host.Press(host.At(host.Item(list, 0)));
        host.Move(host.At(host.Item(list, 1)));
        var mark = host.Mark(list)!;
        Assert.AreEqual(host.Item(list, 1).LayoutRect.Height, mark.LayoutRect.Height, .01);
        Assert.AreEqual(host.At(host.Item(list, 1)).Y, host.At(mark).Y, .01);
        host.Release(host.At(host.Item(list, 1)));
    }

    [TestMethod]
    public void EditorsAndIgnoredPartsDoNotStartADrag()
    {
        using var host = new Host();
        var steps = Steps(2); var handler = new StepsHandler(steps);
        var ignored = new List<DrawingBorder>();
        var list = host.Add(steps, template: _ =>
        {
            var stack = new DrawingStack { Orientation = Orientation.Horizontal };
            var part = new DrawingBorder { Width = 40, Height = 30, Background = new Media.SolidColorBrush(Media.Color.FromRgb(1, 2, 3)) };
            ItemDragDrop.SetDragSourceIgnore(part, true); ignored.Add(part);
            stack.Children.Add(part);
            stack.Children.Add(new DrawingTextBox { Width = 60, Height = 30 });
            stack.Children.Add(new DrawingSlider { Width = 60, Height = 30 });
            return stack;
        });
        ItemDragDrop.SetDropHandler(list, handler);
        var to = host.At(host.Item(list, 1));
        foreach (var part in new IDrawingElement[] { ignored[0], Host.All(host.Item(list, 0)).OfType<DrawingTextBox>().Single(), Host.All(host.Item(list, 0)).OfType<DrawingSlider>().Single() })
        {
            var from = host.At(part);
            host.Drag(from, to);
            Assert.IsEmpty(handler.Overs, $"{part.GetType().Name} at {from}, hit {host.Scene.HitTest(from)}");
        }
        Assert.IsEmpty(handler.Overs);
    }

    [TestMethod]
    public void OtherPointersAndButtonsDoNotDisturbADrag()
    {
        using var host = new Host();
        var steps = Steps(4); var handler = new StepsHandler(steps);
        var list = host.Add(steps);
        ItemDragDrop.SetDropHandler(list, handler);
        var right = new PointerEventArgs(PointerPhase.Pressed, PointerDeviceType.Mouse) { PointerId = 1, Button = MouseButton.Right, X = host.At(host.Item(list, 0)).X, Y = host.At(host.Item(list, 0)).Y };
        host.Scene.OnPointerPressed(right); host.Move(host.At(host.Item(list, 2)));
        Assert.IsEmpty(handler.Overs, "The right button never drags.");

        host.Press(host.At(host.Item(list, 0)));
        host.Move(host.At(host.Item(list, 2)));
        host.Press(host.At(host.Item(list, 1)), PointerDeviceType.Touch, id: 2);
        host.Release(host.At(host.Item(list, 1)), PointerDeviceType.Touch, id: 2);
        Assert.IsNotNull(host.Adorner(list), "A second contact leaves the drag running.");
        host.Release(host.At(host.Item(list, 2)));
        Assert.AreEqual(1, handler.Drops);
    }

    [TestMethod]
    public void AThrowingHandlerEndsTheDrag()
    {
        using var host = new Host();
        var steps = Steps(3);
        var handler = new StepsHandler(steps) { Allow = _ => throw new InvalidOperationException("over") };
        var list = host.Add(steps);
        ItemDragDrop.SetDropHandler(list, handler);
        host.Press(host.At(host.Item(list, 0)));
        Assert.Throws<InvalidOperationException>(() => host.Move(host.At(host.Item(list, 2))));
        Assert.IsNull(host.Adorner(list));
        handler.Allow = null; handler.Dropping = _ => throw new InvalidOperationException("drop");
        host.Release(host.At(host.Item(list, 2)));
        host.Press(host.At(host.Item(list, 0)));
        host.Move(host.At(host.Item(list, 2)));
        Assert.Throws<InvalidOperationException>(() => host.Release(host.At(host.Item(list, 2))));
        Assert.IsNull(host.Adorner(list));
    }

    [TestMethod]
    public void TurningTheSourceOffStopsDragsAndUnsupportedHostsAreRefused()
    {
        using var host = new Host();
        var steps = Steps(3); var handler = new StepsHandler(steps);
        var list = host.Add(steps);
        ItemDragDrop.SetDropHandler(list, handler);
        host.Press(host.At(host.Item(list, 0)));
        host.Move(host.At(host.Item(list, 2)));
        ItemDragDrop.SetIsDragSource(list, false);
        Assert.IsNull(host.Adorner(list));
        host.Release(host.At(host.Item(list, 2)));
        host.Drag(host.At(host.Item(list, 0)), host.At(host.Item(list, 2)));
        Assert.AreEqual(0, handler.Drops);
        Assert.Throws<NotSupportedException>(() => ItemDragDrop.SetIsDragSource(new DrawingDataGrid(), true));
        Assert.Throws<NotSupportedException>(() => ItemDragDrop.SetIsDropTarget(new DrawingComboBox(), true));
    }

    [TestMethod]
    public void ARemovedListIsCollectedWhileItsItemsLive()
    {
        using var host = new Host();
        var steps = Steps(3);
        var weak = Run(host, steps);
        for (var i = 0; i < 8 && weak.IsAlive; i++) { host.Layout(); GC.Collect(); GC.WaitForPendingFinalizers(); }
        Assert.IsFalse(weak.IsAlive);
        GC.KeepAlive(steps);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference Run(Host host, ObservableCollection<Step> steps)
    {
        var list = host.Add(steps);
        ItemDragDrop.SetUseDefaultDragAdorner(list, true);
        host.Drag(host.At(host.Item(list, 0)), host.At(host.Item(list, 2), .5, .8));
        host.Root.Children.Remove(list);
        list.ItemsSource = null; list.Dispose();
        host.Move(new Point(700, 500));
        host.Layout();
        return new WeakReference(list);
    }
}
