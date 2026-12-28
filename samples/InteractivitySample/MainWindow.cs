using MicroSugar.Mxui;
using MicroSugar.Mxui.DrawControls;
using MicroSugar.Mxui.Rendering.Hosting;
using InteractivitySample.Views;
#if MXUI_HOT_RELOAD
using MicroSugar.Mxui.HotReload;
#endif
namespace InteractivitySample;
public sealed class MainWindow : Window
{
    public MainWindow(IMxuiApplication application)
    {
        Title = "Mxui single project"; Width = 1000; Height = 720;
        var scene = new DrawingScene(application);
#if MXUI_HOT_RELOAD
        scene.Content = new HotReloadView(application.GetHotReload(), static () => new MainView());
#else
        scene.Content = new MainView();
#endif
        scene.SetDynamicResource(DrawingElement.BackgroundProperty, "antd.surface");
        Content = new DrawingContentView(scene);
    }
}
