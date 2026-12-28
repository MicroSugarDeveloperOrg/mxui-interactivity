using MicroSugar.Mxui;
using MicroSugar.Mxui.Wasm;
using MicroSugar.Mxui.Wasm.Rendering;
#if MXUI_RENDER_SKIA
using MicroSugar.Mxui.Wasm.Rendering.Skia;
#elif MXUI_RENDER_GPU
using MicroSugar.Mxui.Wasm.Rendering.WebGL2;
#endif
namespace InteractivitySample;
public static partial class MxuiStartup
{
    static partial void ConfigurePlatform(ApplicationBuilder builder)
    {
        builder.UseWasm();
#if MXUI_RENDER_SKIA
        builder.UseSkiaRender();
#if MXUI_RENDER_GPU
        builder.UseNativeGPURender();
#endif
#elif MXUI_RENDER_GPU
        builder.UseNativeGPURender();
#else
        builder.UseRender();
#endif
    }
}
