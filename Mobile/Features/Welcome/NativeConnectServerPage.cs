namespace Prepper;

internal sealed class NativeConnectServerPage : NativeScreen
{
    private readonly Entry address = NativeControls.Input("http://your-server:5077", keyboard: Keyboard.Url);
    public NativeConnectServerPage(NativeAppNavigator app) : base(app, "Connect to your server", "Use an address this phone can reach. Localhost means this phone.")
    {
        Field("Server URL", address); Body.Add(Button("Check connection", Check)); Link("Scan or paste invitation", "/invitation");
    }
    private async Task Check()
    {
        if (!Uri.TryCreate(address.Text?.Trim(), UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https") || uri.UserInfo.Length > 0 || uri.Query.Length > 0 || uri.Fragment.Length > 0) throw new InvalidOperationException("Enter an HTTP or HTTPS address without credentials or query parameters.");
        using var http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(10) };
        using var response = await http.GetAsync(new Uri(new Uri(uri.AbsoluteUri.TrimEnd('/') + "/"), "api/capabilities")); response.EnsureSuccessStatusCode();
        using var json = System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Status(json.RootElement.TryGetProperty("apiVersion", out _) ? "YourPrepared server found. Use an invitation to join." : "The server did not identify itself as YourPrepared.");
    }
}
