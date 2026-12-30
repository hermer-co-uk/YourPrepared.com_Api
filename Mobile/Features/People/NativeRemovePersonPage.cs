namespace Prepper;

internal sealed class NativeRemovePersonPage : NativeScreen
{
    private readonly string? id;
    public NativeRemovePersonPage(NativeAppNavigator app, string? id = null) : base(app, "Remove person preview", "This removes local preview details only.") { this.id = id; }
    protected override async Task LoadAsync() { await App.Workspace.LoadAsync(); Body.Clear(); Preview(); var people = App.Workspace.Data.People; var choice = NativeControls.Choice("Person", people.Select(p => p.Name), people.FirstOrDefault(p => p.Id == id)?.Name); Field("Person", choice); Body.Add(Button("Remove preview", async () => { if (choice.SelectedIndex < 0) throw new InvalidOperationException("Choose a person."); var person = people[choice.SelectedIndex]; if (!await DisplayAlertAsync("Remove preview?", person.Name + " and their local medication previews will be removed.", "Remove", "Cancel")) return; await App.Workspace.RemovePersonAsync(person.Id); await Navigation.PopAsync(); })); }
}
