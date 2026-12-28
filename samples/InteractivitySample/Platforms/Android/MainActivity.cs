using Android.App;
using Android.OS;
using MicroSugar.Mxui.Android;
namespace InteractivitySample;
[Activity(Label = "@string/sdk_application_name", MainLauncher = true, ConfigurationChanges = MxuiActivity.DefaultConfigurationChanges)]
public sealed class MainActivity : MxuiActivity
{
    protected override void OnCreate(Bundle? state)
    { base.OnCreate(state); _ = MxuiStartup.Create().Build().RunAsync(); }
}
