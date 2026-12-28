using MicroSugar.Mxui;
using MicroSugar.Mxui.GTK4;
using MicroSugar.Mxui.GTK4.Rendering;
#if MXUI_RENDER_SKIA
using MicroSugar.Mxui.GTK4.Rendering.Skia;
#elif MXUI_RENDER_GPU
using MicroSugar.Mxui.GTK4.Rendering.OpenGL;
#endif
#if MXUI_RENDER_VULKAN
using MicroSugar.Mxui.GTK4.Rendering.ThreeD.Vulkan;
#endif
namespace InteractivitySample;
public static partial class MxuiStartup
{
    static partial void ConfigurePlatform(ApplicationBuilder builder)
    {
        builder.UseGTK4();
#if MXUI_RENDER_VULKAN
        builder.UseVulkanRender();
#endif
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
