namespace Prepper;

internal sealed class NativeAiOptionsPage : NativeScreen
{
    public NativeAiOptionsPage(NativeAppNavigator app) : base(app, "AI options", "Choose how you want to use AI") { }
    protected override async Task LoadAsync() { await App.Workspace.LoadAsync(); Body.Clear(); Preview("These choices are local previews. Configure working AI through server administration for now."); var ai = NativeControls.Choice("AI service", ["Use server AI", "Use my own endpoint", "No AI"], App.Workspace.Data.AiChoice == "custom" ? "Use my own endpoint" : App.Workspace.Data.AiChoice == "none" ? "No AI" : "Use server AI"); Field("Server AI / my own endpoint / no AI", ai); Link("OpenAI-compatible endpoint", "/settings/ai/endpoint"); Link("Local AI download", "/downloads/ai"); Body.Add(Button("Save choice preview", async () => { await App.Workspace.SetupAsync(App.Workspace.Data.HouseholdName, ai.SelectedIndex == 1 ? "custom" : ai.SelectedIndex == 2 ? "none" : "server"); await Navigation.PopAsync(); })); }
}

