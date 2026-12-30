# InteractivitySample

This application uses `Mxui.Sdk/1.0.0-rc.3`. Configure a NuGet source containing
that SDK and the `Mxui.*` runtime packages before building. For a framework
checkout, keep the SDK source configured and pass
`-p:MxuiSourceRoot=/absolute/path/to/mxui` to use its runtime project references.

```powershell
dotnet build InteractivitySample.csproj -p:MxuiPlatform=WinForms
dotnet build InteractivitySample.csproj -p:MxuiPlatform=Android
dotnet build InteractivitySample.csproj -p:MxuiPlatform=WinForms -p:MxuiRenderMode=NativeGpu
```

Open `InteractivitySample.slnx` in Visual Studio and choose a host in its standard
Platform selector. In VS Code with Mxui 0.1.12+, use **Mxui: Select Single-Project
Target**, then **Build Selected Target** or **Run Selected Target**. Native
workloads and debug adapters remain required. The selector stores early SDK
properties in `Mxui.Platform.props`; stop debugging before changing them.

Shared App, Views, ViewModels and Resources compile for the selected host.
Only that host's Platforms folder participates. Keep platform-neutral services
and themes in App; keep native registration in the platform startup partial.
Software, NativeGpu, SkiaSoftware and SkiaGpu remain explicit choices; Wasm's
current CanvasKit bridge supports SkiaGpu, not SkiaSoftware.

The creation option `--backend software|nativegpu|skia|skiagpu|vulkan` sets
`Mxui.Platform.props`. Vulkan selects NativeGpu 2D plus native Vulkan 3D;
`--vulkan` can also opt into 3D alongside another 2D backend. Changing
`MxuiEnableVulkan` uses separate restore/output directories. Wasm has no Vulkan
backend and fails with an explicit diagnostic instead of falling back.
