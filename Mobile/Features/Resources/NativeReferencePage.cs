namespace Prepper;

internal sealed class NativeReferencePage : NativeScreen
{
    public NativeReferencePage(NativeAppNavigator app, string kind) : base(app, kind == "medical" ? "Medical resources" : kind == "survival" ? "Survival tips" : "YourPrepared Wiki", "Search downloaded guides and reference articles")
    {
        Field("Search", NativeControls.Input("Search articles")); Body.Add(NativeControls.Notice("No reference content packs downloaded. The library and article reader will be connected in a later pass.")); Link("Resource pack downloads", "/downloads/packs");
    }
}
