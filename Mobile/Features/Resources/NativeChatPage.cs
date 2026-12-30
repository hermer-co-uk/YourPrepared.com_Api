namespace Prepper;

internal sealed class NativeChatPage : NativeScreen
{
    public NativeChatPage(NativeAppNavigator app) : base(app, "Local AI chat", "Conversation screen preview")
    {
        Preview("No model is running. Messages are not sent or saved."); var message = NativeControls.Input("Your message"); var reply = new Label(); Field("Ask a question", message); Body.Add(Button("Preview message", () => { reply.Text = string.IsNullOrWhiteSpace(message.Text) ? "Enter a message first." : message.Text + "\n\nPreview only: connect a local model in a later feature pass."; message.Text = ""; return Task.CompletedTask; })); Body.Add(reply); Link("Local model options", "/downloads/ai");
    }
}
