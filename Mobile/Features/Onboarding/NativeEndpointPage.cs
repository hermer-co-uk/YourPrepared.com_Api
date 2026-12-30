namespace Prepper;

internal sealed class NativeEndpointPage : NativeScreen
{
    public NativeEndpointPage(NativeAppNavigator app) : base(app, "OpenAI-compatible endpoint", "Endpoint credentials and model choices")
    {
        Preview("Mobile endpoint settings are a preview. No key is saved or sent; use server administration to configure the working endpoint."); Field("Endpoint URL", NativeControls.Input("http://your-host:11434/v1", keyboard: Keyboard.Url)); Field("API key (optional)", new Entry { IsPassword = true, Placeholder = "Leave blank if not needed" }); Body.Add(new Button { Text = "Load available models", IsEnabled = false }); Field("Model", NativeControls.Choice("Model", [])); Body.Add(new Button { Text = "Test connection", IsEnabled = false });
    }
}
