# Mxui.Interactivity

给 mxui 补一层与 **Microsoft.Xaml.Behaviors（`i:Interaction`）** 同形的交互库：Trigger、Action、Behavior。
WPF 应用迁到 Mxui 时，`EventTrigger` + `InvokeCommandAction` 一类写法能原样或近似保留。

- NuGet 包 `Mxui.Interactivity` 从 `1.0.0-rc.3` 起与 Mxui 用同一个版本号，请选相同的版本。依赖 `Mxui.Core` 和 `Mxui.DrawControls`。
- 全部可裁剪 / NativeAOT（`IsAotCompatible=true`，警告当错误）：**不用反射**。`EventName` 经类型化注册表解析，`ChangePropertyAction` 用 `BindableProperty` 而不是属性名。
- 命名空间：`MicroSugar.Mxui.Interactivity`；类型名沿用 Microsoft.Xaml.Behaviors。

## 项目

| 项目 | 内容 |
| --- | --- |
| `src/MicroSugar.Mxui.Interactivity` | `Interaction`（附加 `Triggers` / `Behaviors`）、`TriggerBase` / `EventTrigger`、`TriggerAction` / `InvokeCommandAction` / `ChangePropertyAction`、`Behavior` / `Behavior<T>`、`InteractivityEvents`（事件注册表）、`EventCommands`（mxaml 属性写法）、`Dragging`（列表项拖动） |
| `tests/MicroSugar.Mxui.Interactivity.Tests` | 单测（MSTest，无窗口 `DrawingScene`）：Loaded / 路由事件 / TextChanged+ElementName 参数、参数优先级与转换器、移除与替换即解绑、未注册事件的提示、Behavior 宿主类型检查、元素可被回收 |
| `tests/Interactivity.AotSmoke` | NativeAOT 冒烟（`PublishAot` + `TrimMode=full`）；发布 0 个裁剪 / AOT 警告 |
| `samples/InteractivitySample` | `dotnet new mxui.single` 生成的示例，mxaml 里用 `EventCommands`；带脚本化自测（WinForms 实窗验证） |

## 用法

### mxaml（当前可用：属性写法）

在 mxaml 中，使用 `EventCommands` 附加属性即可表达 `EventTrigger` 与 `InvokeCommandAction` 的组合。需要完整 Trigger、Action 和 Behavior 模型时，从 C# 访问 `Interaction`。与 Microsoft.Xaml.Behaviors 的迁移差异见下方示例。

```xml
<DrawingUserControl xmlns:i="using:MicroSugar.Mxui.Interactivity" ...>
  <DrawingStack i:EventCommands.Loaded="{Binding LoadedCommand}">
    <DrawingTextBox x:Name="userName"
      i:EventCommands.TextChanged="{Binding RefreshComboCommand}"
      i:EventCommands.Parameter="{Binding Text, ElementName=userName}" />
  </DrawingStack>
</DrawingUserControl>
```

- 内置的事件命令：`Loaded`、`Unloaded`、`GotFocus`、`LostFocus`、`TextChanged`、`Click`、`SelectionChanged`、`KeyDown`、`KeyUp`、`PointerPressed`、`PointerReleased`、`Tapped`、`DoubleTapped`、`RightTapped`。
- `i:EventCommands.Parameter` 作用于该元素的所有事件命令；未设置时参数为 null，设了 `i:EventCommands.PassEventArgs="True"` 则传事件参数。
- 命令按宿主元素的 DataContext 解析（与 WPF 一致）。

### C#（完整模型）

```csharp
var trigger = new EventTrigger("Loaded") { Actions = { new InvokeCommandAction { Command = vm.LoadedCommand } } };
Interaction.GetTriggers(view).Add(trigger);
Interaction.GetBehaviors(view).Add(new MyBehavior());
```

`InvokeCommandAction` 支持 `Command`、`CommandParameter`、`PassEventArgsToCommand`、`EventArgsConverter`、`EventArgsConverterParameter`；参数优先级：显式 `CommandParameter` > 事件参数（经转换器）> null；执行前先问 `CanExecute`。

### 列表项拖动（`Dragging`）

与 **GongSolutions.WPF.DragDrop** 同形：列表内重排、列表之间移动，由 ViewModel 决定能否放下。

```xml
<DrawingListBox xmlns:dd="using:MicroSugar.Mxui.Interactivity.Dragging" ItemsSource="{Binding Steps}"
  dd:ItemDragDrop.IsDragSource="True" dd:ItemDragDrop.IsDropTarget="True"
  dd:ItemDragDrop.UseDefaultDragAdorner="True" dd:ItemDragDrop.DropHandler="{Binding StepDrop}" />
```

```csharp
using MicroSugar.Mxui.Interactivity.Dragging;

public void DragOver(IDropInfo dropInfo)
{
    if (!CanMove(dropInfo.Data as Step)) return;            // Effects 保持 None：不显示插入线，也不会调用 Drop
    dropInfo.Effects = DragDropEffects.Move;
    dropInfo.DropTargetAdorner = DropTargetAdorners.Insert;
}
public void Drop(IDropInfo dropInfo) => Steps.Move(Steps.IndexOf((Step)dropInfo.Data!), ...);
```

- 鼠标和触控笔移动超过 4 像素开始拖动；**触摸要先长按**，直接滑动仍是滚动列表。Esc、失去指针捕获、列表卸载都会取消。
- 横向、纵向与从右到左的列表按实际排列计算插入位置；指针停在边缘时列表自动滚动，虚拟化回收源容器不会中断拖动。
- 拖动开始时取消按下的按钮等内部控件，松手不会触发点击。文本框、滑块、可选择的文字不会触发拖动；其他部分可用 `ItemDragDrop.DragSourceIgnore` 排除。
- 没有设置 `DropHandler` 时使用 `DefaultDropHandler`，在可编辑的 `IList` 之间移动。
- 与 gong 的差异：附加属性类叫 `ItemDragDrop`（Mxui 已有原生拖放的 `DragDrop`）；一次只拖一项；普通列表与 `DrawingItemsControl` 共享同一组附加属性，DataGrid 用 `IsRowDragSource`、`IsRowDropTarget`，勿在表格上用列表开关。ComboBox、TabControl 会抛 `NotSupportedException`；没有 `IDragSource`；只在同一窗口内拖动。同时 `using MicroSugar.Mxui.Input` 时，用别名区分 `IDropTarget`。

### 其他事件

`EventName` 不走反射。不在内置表里的事件注册一次即可（类型及其子类生效）：

```csharp
InteractivityEvents.Register<MyChart>("RangeChanged", static (chart, raise) =>
    InteractivityEvents.Clr<MyChart, RangeChangedEventArgs>(chart, raise,
        static (c, h) => c.RangeChanged += h, static (c, h) => c.RangeChanged -= h));
InteractivityEvents.RegisterRouted("MyRouted", MyEvents.MyRoutedEvent);
```

未注册的事件在挂上时抛 `InvalidOperationException`，消息里给出要写的 `Register` 调用。

## 与 Microsoft.Xaml.Behaviors 的差异

- WPF 的 `EventTrigger` 可以按名称解析 CLR 事件。Mxui 走类型化注册表，内置事件可直接使用，应用自定义事件需要显式注册。
- 在 mxaml 中用 `EventCommands` 附加属性连接事件与命令。多 Action 或自定义 Behavior 使用 C# 的 `Interaction.GetTriggers`、`Interaction.GetBehaviors`。
- `ChangePropertyAction` 使用 Mxui 的 `BindableProperty` 实例标识属性。值从 Mxui 的属性系统读取和写入。
- 包和程序集名称为 `Mxui.Interactivity`，现有 `using:MicroSugar.Mxui.Interactivity` 的 mxaml 命名空间继续适用。

## 构建与验证

```powershell
dotnet build Mxui.Interactivity.slnx
dotnet test tests/MicroSugar.Mxui.Interactivity.Tests
dotnet publish tests/Interactivity.AotSmoke -c Release -r win-x64
dotnet build samples/InteractivitySample -p:MxuiPlatform=WinForms -c Release
```

示例自测：设置环境变量 `MXUI_INTERACTIVITY_SELFTEST=<日志路径>` 后运行示例 exe，它检查 Loaded 命令与 TextChanged + ElementName 参数，成功退出码 0。

设计说明见 [docs/design-v0.1.md](docs/design-v0.1.md)。

## 基座依赖

- **日常开发**：直接构建和测试，默认从 NuGet 还原 `Directory.Build.props` 中登记的 Mxui 基座版本。本库与 Mxui 用同一个版本号，每次发布一起更新。
- **验证基座源码**：运行 `pwsh ./scripts/test-mxui-source.ps1 -MxuiSourceRoot <基座检出> -Platform WinForms`。也可在单条 `dotnet build` 或 `dotnet test` 中传 `-p:MxuiSourceRoot=<基座检出>`，或设置 `MXUI_SOURCE_ROOT`。只在显式指定路径时切换源码。示例的样式编译由 Mxui SDK 调用同一检出的编译器。
- **发布构建**：在包模式下从封存的 NuGet Feed 还原，用 `dotnet pack <项目> -c Release -p:Version=<兼容库版本> -p:MxuiVersion=<发行清单基座版本> -p:RestoreSources=<封存Feed>`。按发行清单传入精确版本，打包后核对 `.nuspec` 中的 Mxui 依赖，无需改项目文件。


### 卡片与表格行

普通 ItemsControl 的 TargetItem 是指针下的卡片，InsertIndex 按最近容器的前后半区计算。应用可以在 Drop 中按 TargetItem 交换两张卡片，或按 InsertIndex 插入。按钮不参与拖动时用 DragSourceIgnore。表格的行索引对应当前视图，排序或过滤后请用 DropHandler 按数据对象定位原集合，列头不作为放置行。VisualSource 与 VisualTarget、附加属性宿主由 DrawingListBox 扩为 DrawingElement，已有应用需重编，使用列表专属成员时先做类型判断。
