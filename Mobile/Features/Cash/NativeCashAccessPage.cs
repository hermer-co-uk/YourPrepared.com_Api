namespace Prepper;

internal sealed class NativeCashAccessPage : NativeScreen
{
    public NativeCashAccessPage(NativeAppNavigator app) : base(app, "Cash location access", "New members see totals only. Grant access separately from their normal role.") { }
    protected override async Task LoadAsync()
    {
        var members = await App.Cash.MembersAsync(); EnsureCurrent(); Body.Clear();
        foreach (var member in members)
        {
            Section(member.Name);
            if (member.IsOwner) { Body.Add(NativeControls.Text("Household owner · controls access")); continue; }
            Body.Add(NativeControls.Text(member.CanViewCashLocations ? "Can view cash location hints (PIN still required when protected)" : "Totals only · no cash locations or hints"));
            Body.Add(Button(member.CanViewCashLocations ? "Remove location access" : "Allow location access", async () => { await App.Cash.GrantAsync(member.UserId, !member.CanViewCashLocations); await LoadAsync(); }, true));
        }
        Body.Add(NativeControls.Text("Granting permission does not send or share a PIN. Tell the person the PIN in person."));
    }
}
