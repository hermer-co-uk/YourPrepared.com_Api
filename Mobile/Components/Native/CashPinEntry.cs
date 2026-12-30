namespace Prepper;
// No clipboard/share/persistence functionality. Disable password-manager autofill for this PIN.
internal sealed class CashPinEntry : Entry
{
    public CashPinEntry()
    {
        IsPassword = true; Keyboard = Keyboard.Numeric; MaxLength = 12;
        IsTextPredictionEnabled = false; IsSpellCheckEnabled = false;
        Placeholder = "6–12 digits"; TextColor = NativeControls.Ink;
        HandlerChanged += (_, _) =>
        {
#if ANDROID
            if (OperatingSystem.IsAndroidVersionAtLeast(26) && Handler?.PlatformView is Android.Widget.EditText input)
                input.ImportantForAutofill = Android.Views.ImportantForAutofill.NoExcludeDescendants;
#endif
        };
    }
    public void ClearPin() => Text = "";
}

