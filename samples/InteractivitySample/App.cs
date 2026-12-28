using MicroSugar.Mxui;
using MicroSugar.Mxui.DrawControls.Styles;
#if MXUI_HOT_RELOAD
using MicroSugar.Mxui.HotReload;
#endif
namespace InteractivitySample;
public sealed class App : MxuiApplication
{
    public App() => Styles.Add(global::InteractivitySample.Resources.Styles.MainViewStyles.Create());
    protected override void OnConfigureApplication(ApplicationBuilder builder)
    {
        builder.UseAntDesignTheme();
#if MXUI_HOT_RELOAD
        builder.UseHotReload();
#endif
    }
    protected override Task<IVirtualView?> OnCreating() => Task.FromResult<IVirtualView?>(new MainWindow(this));
    protected override Task<bool> OnStarting() => Task.FromResult(true);
    protected override Task<bool> OnStopping() => Task.FromResult(true);
    protected override Task<bool> OnStopped() => Task.FromResult(true);
}
