namespace Prepper;

internal sealed class NativePeopleMapPage : NativeScreen
{
    public NativePeopleMapPage(NativeAppNavigator app) : base(app, "People on map", "Location sharing will be designed separately.")
    {
        Preview("No location is collected or shared by this screen."); Body.Add(NativeControls.Notice("Map placeholder")); Body.Add(new Button { Text = "Send location-sharing request", IsEnabled = false });
    }
}
