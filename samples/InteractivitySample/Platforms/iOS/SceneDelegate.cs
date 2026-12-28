using Foundation;
using MicroSugar.Mxui.iOS;
using UIKit;

namespace InteractivitySample;

[Register("MxuiTemplateSceneDelegate")]
[Preserve(AllMembers = true)]
public sealed class SceneDelegate : UIWindowSceneDelegate
{
    private static Task<bool>? s_startup;
    private UIWindowScene? _connectedScene;

    public override UIWindow? Window { get; set; }

    public override async void WillConnect(UIScene scene, UISceneSession session, UISceneConnectionOptions connectionOptions)
    {
        if (scene is not UIWindowScene windowScene)
            return;

        _connectedScene = windowScene;
        // A scene can reconnect while the single-window app process is still running.
        if (!await (s_startup ??= MxuiStartup.Create().Build().RunAsync()) || _connectedScene != windowScene)
            return;

        if (IOSContext.MainWindow is not { } window)
            return;

        Window = window;
        if (window.WindowScene != windowScene)
        {
            window.WindowScene = windowScene;
            window.MakeKeyAndVisible();
        }
    }

    public override void DidDisconnect(UIScene scene)
    {
        if (_connectedScene != scene)
            return;

        _connectedScene = null;
        Window = null;
    }
}
