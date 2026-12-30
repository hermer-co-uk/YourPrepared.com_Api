namespace Prepper;

internal sealed class NativeResourceLibraryPage : NativeScreen
{
    public NativeResourceLibraryPage(NativeAppNavigator app) : base(app, "Resources", "Offline tools and reference material")
    {
        Link("Offline maps", "/resources/maps", false); Link("Medical resources", "/resources/medical"); Link("Survival tips", "/resources/survival"); Link("YourPrepared Wiki", "/resources/wiki"); Link("Local AI chat", "/resources/chat"); Link("Manage downloads", "/downloads");
    }
}
