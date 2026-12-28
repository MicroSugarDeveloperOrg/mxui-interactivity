using Microsoft.UI.Xaml;
namespace InteractivitySample;
public partial class NativeApp : Application
{
    public NativeApp() => InitializeComponent();
    protected override async void OnLaunched(LaunchActivatedEventArgs args) => await MxuiStartup.Create().Build().RunAsync();
}
