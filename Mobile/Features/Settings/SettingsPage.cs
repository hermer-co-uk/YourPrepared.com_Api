namespace Prepper;
internal sealed class SettingsPage : ContentPage
{
    public SettingsPage(AppConnection connection, MobileAppResetService reset)
    {
        Title = "Settings";
        var scanner = new Picker { Title = "Barcode scanner", ItemsSource = new[] { "Google ML Kit", "ZXing" },
            SelectedIndex = ScannerSettings.Provider == ScannerProvider.Google ? 0 : 1 };
        scanner.SelectedIndexChanged += (_, _) => { if (scanner.SelectedIndex >= 0) ScannerSettings.Provider = scanner.SelectedIndex == 0 ? ScannerProvider.Google : ScannerProvider.ZXing; };
        var sessions = new Picker { Title = "Connected households", ItemsSource = connection.Sessions.Select(value => value.HouseholdName ?? new Uri(value.Server).Host).ToArray(),
            SelectedIndex = connection.Sessions.ToList().FindIndex(value => value.Id == connection.Active?.Id) };
        sessions.SelectedIndexChanged += async (_, _) =>
        {
            if (sessions.SelectedIndex < 0) return;
            try { await connection.SelectAsync(connection.Sessions[sessions.SelectedIndex].Id); await Navigation.PopToRootAsync(); }
            catch (IOException) { await DisplayAlertAsync("Could not switch households", "This phone could not save the selection. Try again.", "OK"); }
        };
        var join = new Button { Text = "Join using an invitation" };
        join.Clicked += async (_, _) => { connection.BeginJoin(); await Navigation.PopToRootAsync(); };
        var maps = new Button { Text = "Offline maps", IsEnabled = connection.Active is not null };
        maps.Clicked += async (_, _) => { await connection.CompleteMapsAsync(false); await Navigation.PopToRootAsync(); };
        var clear = new Button { Text = "Reset this app", BackgroundColor = Color.FromArgb("#922c22"), TextColor = Colors.White };
        clear.Clicked += async (_, _) =>
        {
            if (!await DisplayAlertAsync("Reset this app?", "This removes all saved sign-ins, downloaded stock, local photos, app preferences and unsynced changes from this phone. Server data is kept. You will need a new invitation to join again.", "Reset app", "Cancel")) return;
            clear.IsEnabled = false; join.IsEnabled = false;
            try { await reset.ResetAsync(); await Navigation.PopToRootAsync(); }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException or System.Security.Cryptography.CryptographicException)
            { await DisplayAlertAsync("Reset could not finish", "Close and reopen the app, then try again. Server data has not been changed.", "OK"); }
            finally { clear.IsEnabled = true; join.IsEnabled = true; }
        };
        Content = new ScrollView { Content = new VerticalStackLayout { Padding = 24, Spacing = 16, Children = {
            new Label { Text = "Server", FontAttributes = FontAttributes.Bold },
            new Label { Text = connection.Active?.Server ?? "Not connected" }, sessions, join, maps,
            new Label { Text = "Barcode scanner", FontAttributes = FontAttributes.Bold }, scanner,
            new Label { Text = "App data", FontAttributes = FontAttributes.Bold },
            new Label { Text = "Reset returns this phone to the welcome screen. It does not reset the server or delete the product catalogue." }, clear } } };
    }
}