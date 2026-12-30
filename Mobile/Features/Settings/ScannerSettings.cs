namespace Prepper;

internal enum ScannerProvider
{
    Google,
    ZXing
}

internal static class ScannerSettings
{
    private const string PreferenceKey = "BarcodeScannerProvider";

    public static ScannerProvider Provider
    {
        get => Preferences.Default.Get(PreferenceKey, "Google") == "ZXing"
            ? ScannerProvider.ZXing : ScannerProvider.Google;
        set => Preferences.Default.Set(PreferenceKey, value.ToString());
    }
}
