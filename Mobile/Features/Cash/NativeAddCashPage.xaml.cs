using PrepperApiModels;
namespace Prepper;

internal sealed partial class NativeAddCashPage : NativeScreen
{
    private readonly Guid requestId = Guid.NewGuid();
    public NativeAddCashPage(NativeAppNavigator app) : base(app, "Add cash stash", "Cash uses a private location hint instead of the normal location picker.") => InitializeComponent();
    private void Protect_Toggled(object? sender, ToggledEventArgs args) { PinFields.IsVisible = args.Value; if (!args.Value) { Pin.ClearPin(); ConfirmPin.ClearPin(); } }
    private async void Save_Clicked(object? sender, EventArgs args) => await Run(async () =>
    {
        if (!NativeControls.Quantity(Amount.Text, out var amount) || decimal.Round(amount, 2) != amount || string.IsNullOrWhiteSpace(Hint.Text)) throw new InvalidOperationException("Enter an amount with up to two decimals and a location hint.");
        string? pin = null;
        if (Protect.IsToggled)
        {
            if (Pin.Text is not { Length: >= 6 and <= 12 } value || !value.All(char.IsAsciiDigit) || value != ConfirmPin.Text) throw new InvalidOperationException("Enter matching PINs of 6–12 digits.");
            pin = value;
        }
        var request = new CreateCashStashRequest { RequestId = requestId, Amount = amount, Currency = Currency.Text ?? "", Hint = Hint.Text, Pin = pin };
        try { await App.Cash.CreateAsync(request); EnsureCurrent(); Hint.Text = ""; await Navigation.PopAsync(); }
        finally { request.Pin = null; Pin.ClearPin(); ConfirmPin.ClearPin(); }
    });
    private void Lock() => Dispatcher.Dispatch(() => { Pin.ClearPin(); ConfirmPin.ClearPin(); });
    protected override void OnAppearing() { App.Cash.Locked += Lock; base.OnAppearing(); }
    protected override void OnDisappearing() { App.Cash.Locked -= Lock; Pin.ClearPin(); ConfirmPin.ClearPin(); base.OnDisappearing(); }
}

