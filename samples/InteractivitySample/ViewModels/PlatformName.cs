namespace InteractivitySample.ViewModels;
internal static class PlatformName
{
#if MXUI_WINFORMS
    internal const string Value = "WinForms";
#elif MXUI_WINUI
    internal const string Value = "WinUI";
#elif MXUI_GTK3
    internal const string Value = "GTK3";
#elif MXUI_GTK4
    internal const string Value = "GTK4";
#elif MXUI_ANDROID
    internal const string Value = "Android";
#elif MXUI_IOS
    internal const string Value = "iOS";
#elif MXUI_MACOS
    internal const string Value = "macOS";
#elif MXUI_WASM
    internal const string Value = "Wasm";
#else
#error The Mxui.Sdk platform macro is missing.
#endif
}
