namespace Prepper;

internal sealed class NativeLocalAiPage : NativeScreen
{
    public NativeLocalAiPage(NativeAppNavigator app) : base(app, "Local AI", "Optional model for offline use")
    {
        Preview("Local model download and execution will be connected in a later feature pass."); Body.Add(NativeControls.Card(NativeControls.Text("Gemma · 4B target", true), NativeControls.Text("Device compatibility, model format, size and licence: to be confirmed."), new Button { Text = "Download and test", IsEnabled = false }));
    }
}
