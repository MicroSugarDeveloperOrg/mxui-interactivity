# mxui-interactivity 设计说明 v0.1

## 目标与范围

提供与 WPF 的 `Microsoft.Xaml.Behaviors` 对应的事件触发器、命令操作和行为。常见用法包括在 Loaded 或 TextChanged 时调用命令，以 ElementName 绑定命令参数，或将事件参数传给命令。

## 约束

- **NativeAOT / 完全裁剪**：不用反射找事件（`EventName`）、不按名字找属性。事件名经 `InteractivityEvents` 类型化注册表解析；`ChangePropertyAction.Property` 是 `BindableProperty`。
- **只依赖 mxui 公开 API**（NuGet 1.0.0-rc.1）。包 ID 与程序集名均为 `Mxui.Interactivity`，C# 和 mxaml 命名空间沿用 `MicroSugar.Mxui.Interactivity`。

## 对象模型

```
DrawingElement (宿主)
 ├─ Interaction.Triggers  : TriggerCollection   (附加属性，惰性创建)
 │    └─ TriggerBase (EventTrigger …)          ← 宿主的 LogicalOnlyChildren
 │         └─ Actions : TriggerActionCollection
 │              └─ TriggerAction (InvokeCommandAction, ChangePropertyAction …) ← Trigger 的 LogicalOnlyChildren
 └─ Interaction.Behaviors : BehaviorCollection
      └─ Behavior / Behavior<T>
```

- 所有交互对象都是 `InteractivityElement : DrawingElement`，挂上时加入逻辑父的 `LogicalOnlyChildren`。因此 **DataContext 沿逻辑树继承**，`{Binding LoadedCommand}` 写在 Action 上即按宿主的 DataContext 解析（与 WPF 一致），不需要额外的转发。
- 集合挂上即 attach、移除 / 替换 / 清空即 detach；同一对象同一时刻只能属于一个集合，重复添加或跨宿主复用会抛异常。attach 失败会回滚。
- `Trigger<T>` / `Behavior<T>` / `TriggerAction<T>` 在 attach 时检查宿主类型。
- 解绑后不持有宿主：单测 `ARemovedHostIsCollectedWhileItsViewModelLives` 验证移除后的元素可被 GC。

## 事件注册表（`InteractivityEvents`）

- 键是 `(元素类型, 事件名)`，查找沿 `BaseType` 向上，所以注册在 `DrawingElement` 上的事件对所有元素生效。
- 内置：`Loaded`、`Unloaded`、`GotFocus`、`LostFocus`；输入路由事件 `KeyDown`、`KeyUp`、`Pointer*`、`Tapped`、`DoubleTapped`、`RightTapped`、`Holding`、`TextInput`（经 `DrawingTree.AddHandler`，参数是路由事件参数）；`DrawingTextBox.TextChanged`、`DrawingButton.Click`、`DrawingListBox.SelectionChanged`。
- 扩展：`Register<TElement>(name, subscribe)`、`RegisterRouted(name, routedEvent)`；辅助方法 `Clr` / `ClrAfterPropertyChanged` 返回可释放的订阅。

### TextChanged 的时序（v0.1 内修正的问题）

mxui 的 `DrawingTextBox` 在 Text 属性的 change 回调里触发 `TextChanged`，而 `BindableObject.SetValue` 的顺序是：属性回调 → `INotifyPropertyChanged.PropertyChanged`（绑定在这里得知变化）。所以 `TextChanged` 触发时，`{Binding Text, ElementName=userName}` 还是旧值，WPF 下拿到的是新值。

处理：`ClrAfterPropertyChanged` 在事件里登记一个一次性的 `PropertyChanged("Text")` 处理器，它追加在已有监听（绑定）之后，于是动作在绑定更新之后执行，仍在同一次 `SetValue` 内同步完成，不经过 dispatcher。回归测试：`TextChangedSeesTheNewTextThroughAnElementNameParameter`（不加修正时失败）。

如果以后 mxui 把 `TextChanged` 改到绑定通知之后触发，这层延后会变成空操作，不需要改。

## mxaml 写法与限制

最初设计针对 mxui 0.1.0-preview.1 的 mxaml 编译器。

- 只在与父元素相同的 XML 命名空间里编译属性元素，**不支持附加属性的属性元素**（`<i:Interaction.Triggers>…</i:Interaction.Triggers>` 报 MXUI1001）。
- 支持附加属性的**属性写法**和其中的 `{Binding}`（编译为类型化的 `SetDataContextBinding` / `SetSourceBinding`，AOT 安全）。
- 内容集合需实现 `IList<IDrawingElement>`（否则 MXUI1099）；交互集合已显式实现，`<i:EventTrigger><i:InvokeCommandAction/></i:EventTrigger>` 这一层可以编译。

所以 v0.1 提供 `EventCommands`：每个内置事件一个 `ICommand` 附加属性，加上 `Parameter`、`PassEventArgs`。它在内部为宿主建一个受管的 `EventTrigger` + `InvokeCommandAction`，置 null 即移除。这些用法都能一对一改写成属性写法。


## 验证

参见 [构建与验证](../README.md#构建与验证)。

## 列表项拖动（`Dragging`）

示例场景为横向 `ListBox`，`IsDragSource`、`IsDropTarget`、`UseDefaultDragAdorner`、`DropHandler`；处理器使用 `Data`、`TargetItem`、`InsertIndex`、`Effects`、`DropTargetAdorner`。使用 Mxui 的公开 API。

- **接管按下**：越过阈值时先对原目标发一次标准 `PointerCancelled`（按钮复位、滚动视图放弃触摸、`:pressed` 清除），再用 `TryTransferPointerCapture` 把捕获转给列表。捕获归列表而不归容器，所以自动滚动回收源容器不会中断拖动。
- **释放**：场景在捕获者之外释放时发的是 `PointerCancelled`，但保留 `PointerPhase.Released`；真正丢失捕获时是 `PointerPhase.Cancelled`。据此区分放下与取消。这一行为由测试锁定，主库如改变会立刻失败。
- **命中**：按下的文字会成为捕获目标（`DrawingTextBlock` 实现了 `IDrawingDragCaptureElement`），只有可选择的文字才排除。被动元素不参与命中，所以 `DragSourceIgnore` 按几何位置判断。
- **坐标**：插入位置、插入线与预览都在场景坐标中计算，再换算到源列表；画在源列表的装饰层上，装饰层固定从左到右。应用自己声明的 `DrawingAdornerLayer.Adorner` 保留。
- **自动滚动**：有应用调度器时每 40 ms 滚动一次；无窗口场景只随指针移动滚动。


## 后续可选

- 任意 CLR 事件的 `EventName` 源生成器（编译期为 mxaml 中出现的 `EventName` 生成注册代码），替代手写 `Register`。
- `DataTrigger` / `PropertyChangedTrigger` 一类按值触发的 Trigger。
