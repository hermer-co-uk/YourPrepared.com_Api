namespace Prepper;

internal abstract class NativeScreen : ContentPage
{
    protected NativeAppNavigator App { get; }
    private readonly string? account;
    private bool running;
    private readonly ScreenFrame frame = new();
    protected VerticalStackLayout Body => frame.Body;
    private View? screenContent;
    public View? ScreenContent { get => screenContent; set { if (screenContent is not null) Body.Remove(screenContent); screenContent = value; if (value is not null) Body.Add(value); } }
    protected NativeScreen(NativeAppNavigator app, string title, string? subtitle = null)
    {
        App = app; account = app.Connection.Active?.Id; Title = title; Content = frame;
        BackgroundColor = Color.FromArgb("#E9FEF4"); frame.Describe(title, subtitle);
    }
    protected void Status(string? text) => frame.SetStatus(text);
    protected void Preview(string? text = null) => Body.Add(NativeControls.Notice(text ?? "Screen preview: these details are saved only on this phone. They do not change household stock, memberships or permissions."));
    protected void Field(string label, View control) => Body.Add(NativeControls.Field(label, control));
    protected Button Button(string label, Func<Task> action, bool secondary = false)
    {
        var button = new Button { Text = label, LineBreakMode = LineBreakMode.WordWrap, MinimumHeightRequest = 50, CornerRadius = 12, Padding = new Thickness(16, 12), BackgroundColor = secondary ? Colors.White : NativeControls.Ink, TextColor = secondary ? NativeControls.Ink : Colors.White };
        button.Clicked += async (_, _) => await Run(action); return button;
    }
    protected void Link(string label, string route, bool secondary = true) => Body.Add(Button(label, () => App.OpenAsync(route), secondary));
    protected void Section(string title) => Body.Add(NativeControls.Text(title, true));
    protected void EnsureCurrent()
    {
        if (App.Connection.Resetting || account != App.Connection.Active?.Id) throw new OperationCanceledException("The active household changed.");
    }
    protected async Task Run(Func<Task> action)
    {
        if (running) return;
        running = true; frame.SetBusy(true); Status(null);
        try { EnsureCurrent(); await action(); }
        catch (OperationCanceledException) { Status("The operation was cancelled. You can try again."); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or HttpRequestException or InvalidOperationException or PermissionException or FeatureNotSupportedException or System.Text.Json.JsonException or PrepperApiException or System.Security.Cryptography.CryptographicException) { Status(e.Message); }
        finally { running = false; frame.SetBusy(false); }
    }
    protected virtual Task LoadAsync() => Task.CompletedTask;
    protected override async void OnAppearing() { base.OnAppearing(); await Run(LoadAsync); }
}


