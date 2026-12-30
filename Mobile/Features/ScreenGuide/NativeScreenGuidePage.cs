namespace Prepper;

internal sealed class NativeScreenGuidePage : NativeScreen
{
    public NativeScreenGuidePage(NativeAppNavigator app) : base(app, "Screen guide", "Explore the agreed flow one feature at a time.")
    {
        Body.Add(NativeControls.Notice("Household screens require a joined connection. Preview forms stay on this phone; food, stock, invitations and map downloads use the existing services."));
        foreach (var group in NativeScreenCatalog.Screens.GroupBy(s => s.Id[0])) { Section(group.Key switch { 'F' => "Cash", 'W' => "Welcome and accounts", 'O' => "Household setup", 'D' => "Offline downloads", 'H' => "Home and settings", 'P' => "People", 'L' => "Locations and stock", 'A' => "Add resources", 'C' => "Consume and remove", _ => "Resources" }); foreach (var screen in group) { var route = screen.Route == "/welcome" && screen.Id.StartsWith("W05") ? "/invitation" : screen.Route; Body.Add(Button(screen.Id + " · " + screen.Title, () => App.OpenAsync(route), true)); } }
    }
}

