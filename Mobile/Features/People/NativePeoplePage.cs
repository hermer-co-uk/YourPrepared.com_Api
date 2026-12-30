namespace Prepper;

internal sealed class NativePeoplePage : NativeScreen
{
    public NativePeoplePage(NativeAppNavigator app) : base(app, "People", "Manage people, assignments, invitations and critical medicines.") { }
    protected override async Task LoadAsync() { await App.Workspace.LoadAsync(); Body.Clear(); Preview(); Link("Add person", "/people/new", false); foreach (var person in App.Workspace.Data.People) { Body.Add(NativeControls.Card(NativeControls.Text(person.Name, true), NativeControls.Text((person.AgeGroup == "child" ? "Child" : "Adult") + " · " + NativeControls.RoleTitle(person.Role)), Button("View person", () => App.OpenAsync("/people/" + person.Id), true))); } if (App.Workspace.Data.People.Length == 0) Body.Add(NativeControls.Text("No people added to this preview yet. Set up places and vehicles first.")); Link("View people on map", "/people/map"); Link("Connected households", "/households"); }
}

