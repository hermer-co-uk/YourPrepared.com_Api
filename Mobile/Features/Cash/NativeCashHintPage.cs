namespace Prepper;

internal sealed class NativeCashHintPage : NativeScreen
{
    private readonly string id;
    private readonly CashPinEntry pin = new();
    private readonly Label hint = NativeControls.Text("");
    private bool listening;
    public NativeCashHintPage(NativeAppNavigator app, string id) : base(app, "Cash location hint", "Location permission is required, even when you know the PIN.")
    {
        this.id = id;
        Field("PIN (if protected)", pin);
        Body.Add(Button("Reveal hint", Reveal)); Body.Add(hint);
        Body.Add(NativeControls.Text("PINs must be shared in person. This app cannot retrieve or share them."));
        Body.Add(Button("Hide hint", () => { App.Cash.Lock(); return Task.CompletedTask; }, true));
    }
    private async Task Reveal()
    {
        hint.Text = "";
        var version = App.Cash.LockVersion;
        try
        {
            var result = await App.Cash.RevealAsync(id, NativeControls.Clean(pin.Text));
            EnsureCurrent();
            if (version == App.Cash.LockVersion && listening) hint.Text = result.Hint;
        }
        finally { pin.ClearPin(); }
    }
    private void Lock() => Dispatcher.Dispatch(() => { hint.Text = ""; pin.ClearPin(); });
    protected override void OnAppearing() { listening = true; App.Cash.Locked += Lock; base.OnAppearing(); }
    protected override void OnDisappearing() { listening = false; App.Cash.Locked -= Lock; hint.Text = ""; pin.ClearPin(); base.OnDisappearing(); }
}
