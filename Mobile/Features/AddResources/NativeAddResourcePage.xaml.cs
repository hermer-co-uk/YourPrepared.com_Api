namespace Prepper;

internal sealed partial class NativeAddResourcePage : NativeScreen
{
    public NativeAddResourcePage(NativeAppNavigator app) : base(app, "Add resources", "Choose what you are putting into your stash.") => InitializeComponent();
    private async void Navigate_Clicked(object? sender, EventArgs args)
    {
        if (sender is Button { CommandParameter: string route }) await Run(() => App.OpenAsync(route));
    }
}
