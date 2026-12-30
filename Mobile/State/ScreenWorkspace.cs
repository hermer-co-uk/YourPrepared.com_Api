using System.Text.Json;
using System.Text.RegularExpressions;
using PrepperApiModels;
namespace Prepper;
internal sealed class ScreenWorkspace
{
    private readonly AppConnection connection;
    private readonly string root;
    private readonly SemaphoreSlim gate = new(1, 1);
    private string? loaded;
    private ScreenWorkspaceData data = Empty();
    public ScreenWorkspace(AppConnection connection, string root)
    {
        this.connection = connection; this.root = root;
        connection.Changed += () => { if (loaded != Context) { loaded = null; data = Empty(); } };
    }
    private static ScreenWorkspaceData Empty() => new([], [], [], []);
    private string Context => connection.Active?.Id ?? "design-preview";
    public ScreenWorkspaceData Data => loaded == Context ? data : Empty();
    public async Task LoadAsync()
    {
        await gate.WaitAsync();
        try
        {
            var context = Context;
            if (loaded == context) return;
            var path = PathFor(context);
            var value = File.Exists(path) ? JsonSerializer.Deserialize<ScreenWorkspaceData>(await File.ReadAllTextAsync(path)) ?? Empty() : Empty();
            if (context != Context || connection.Resetting) return;
            data = value; loaded = context;
        }
        finally { gate.Release(); }
    }
    private string PathFor(string context)
    {
        if (!Regex.IsMatch(context, "^(?:[a-f0-9]{32}|design-preview)$")) throw new IOException("Invalid screen workspace.");
        return Path.Combine(root, context + ".json");
    }
    private async Task ChangeAsync(Func<ScreenWorkspaceData, ScreenWorkspaceData> update)
    {
        await LoadAsync(); await gate.WaitAsync();
        try
        {
            if (connection.Resetting || loaded != Context) throw new OperationCanceledException("The active household changed.");
            var next = update(data); Directory.CreateDirectory(root);
            var path = PathFor(Context); var temporary = path + ".tmp";
            await File.WriteAllTextAsync(temporary, JsonSerializer.Serialize(next)); File.Move(temporary, path, true); data = next;
        }
        finally { gate.Release(); }
    }
    public Task SaveLocationAsync(LocationScreenDraft value) => ChangeAsync(state => state with { Locations = state.Locations.Where(item => item.Id != value.Id).Append(value).ToArray() });
    public Task SavePersonAsync(PersonScreenDraft value) => ChangeAsync(state => state with { People = state.People.Where(item => item.Id != value.Id).Append(value).ToArray() });
    public Task SaveMedicineAsync(MedicineScreenDraft value) => ChangeAsync(state => state with { Medicines = state.Medicines.Where(item => item.Id != value.Id).Append(value).ToArray() });
    public Task SaveResourceAsync(ResourceScreenDraft value) => ChangeAsync(state => state with { Resources = state.Resources.Where(item => item.Id != value.Id).Append(value).ToArray() });
    public Task RemovePersonAsync(string id) => ChangeAsync(state => state with { People = state.People.Where(item => item.Id != id).ToArray(), Medicines = state.Medicines.Where(item => item.PersonId != id).ToArray() });
    public Task RemoveResourceAsync(string id) => ChangeAsync(state => state with { Resources = state.Resources.Where(item => item.Id != id).ToArray() });
    public Task SetupAsync(string name, string ai) => ChangeAsync(state => state with { HouseholdName = name, AiChoice = ai });
    public async Task WaitForIdleAsync() { await gate.WaitAsync(); gate.Release(); }
}