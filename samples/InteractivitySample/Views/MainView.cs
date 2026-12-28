using MicroSugar.Mxui.DrawControls;
using InteractivitySample.ViewModels;
namespace InteractivitySample.Views;
public partial class MainView : DrawingUserControl
{
    public MainView() { DataContext = new MainViewModel(); InitializeModule(); SelfTest.StartIfRequested(this); }
}
