namespace Prepper;

public sealed class MainPage : ContentPage
{
    private readonly Label _syncStatus = new() { FontSize = 13 };
    private IDispatcherTimer? _syncTimer;
    private bool _syncing;
#if ANDROID
    private static readonly Uri ApiAddress = new("http://192.168.68.211:5077/");
#else
    private const string AddressPreference = "PrepperApiAddress";
    private readonly Entry _apiAddress = new()
    {
        Keyboard = Keyboard.Url,
        Placeholder = "https://your-api-address"
    };
#endif

    public MainPage()
    {
        Title = "Prepper";
        var settings = new ToolbarItem { Text = "Settings" };
        settings.Clicked += async (_, _) => await Application.Current!.Handler!.MauiContext!.Services.GetRequiredService<DeviceCaptureService>().OpenSettingsAsync();
        ToolbarItems.Add(settings);
        var sync = new ToolbarItem { Text = "Sync" };
        sync.Clicked += async (_, _) => await SyncAsync();
        ToolbarItems.Add(sync);
        var details = new Button { Text = "Sync details" };
        details.Clicked += async (_, _) =>
        {
            if (GetApi() is { } api)
                await Navigation.PushAsync(new SyncStatusPage(api));
        };
#if !ANDROID
        _apiAddress.Text = Preferences.Default.Get(AddressPreference,
#if DEBUG
            "http://localhost:5077"
#else
            ""
#endif
        );
#endif

        var heading = new Label { Text = "Prepper", HorizontalOptions = LayoutOptions.Start };
        heading.SetDynamicResource(StyleProperty, "Headline");
        SemanticProperties.SetHeadingLevel(heading, SemanticHeadingLevel.Level1);
        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = new Thickness(24, 32),
                Spacing = 16,
                MaximumWidthRequest = 560,
                Children =
                {
                    heading,
                    PageButton("Add Product", api => new AddProductPage(api)),
                    PageButton("Remove Product", api => new StockPage(api, remove: true)),
                    PageButton("View Stock", api => new StockPage(api, remove: false)),
                    _syncStatus,
                    details,
#if !ANDROID
                    new Label { Text = "Prepper API address", Margin = new Thickness(0, 16, 0, 0) },
                    _apiAddress
#endif
                }
            }
        };
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _syncTimer ??= Dispatcher.CreateTimer();
        _syncTimer.Interval = TimeSpan.FromSeconds(30);
        _syncTimer.Tick -= OnSyncTick;
        _syncTimer.Tick += OnSyncTick;
        _syncTimer.Start();
        Connectivity.Current.ConnectivityChanged -= OnConnectivityChanged;
        Connectivity.Current.ConnectivityChanged += OnConnectivityChanged;
        await SyncAsync();
    }

    private async void OnSyncTick(object? sender, EventArgs args) => await SyncAsync();
    private void OnConnectivityChanged(object? sender, ConnectivityChangedEventArgs args) =>
        Dispatcher.Dispatch(async () => await SyncAsync());

    private PrepperApiClient? GetApi()
    {
#if ANDROID
        return PrepperApiClient.For(ApiAddress);
#else
        return Uri.TryCreate(_apiAddress.Text?.Trim(), UriKind.Absolute, out var address)
            && address.Scheme is "http" or "https" ? PrepperApiClient.For(address) : null;
#endif
    }

    private async Task SyncAsync()
    {
        if (_syncing || GetApi() is not { } api)
        {
            return;
        }
        _syncing = true;
        try
        {
            await api.SyncAsync();
            _syncStatus.Text = api.Status;
        }
        catch (Exception exception) when (exception is IOException or System.Text.Json.JsonException)
        {
            _syncStatus.Text = "The phone's saved stash could not be read or saved. Free some space and try again.";
        }
        finally
        {
            _syncing = false;
        }
    }

    private Button PageButton(string text, Func<PrepperApiClient, Page> createPage)
    {
        var button = new Button { Text = text, MinimumHeightRequest = 54 };
        button.Clicked += async (_, _) => await OpenAsync(createPage);
        return button;
    }

    private async Task OpenAsync(Func<PrepperApiClient, Page> createPage)
    {
#if ANDROID
        var address = ApiAddress;
#else
        if (!Uri.TryCreate(_apiAddress.Text?.Trim(), UriKind.Absolute, out var address)
            || address.Scheme is not ("http" or "https")
            || address.UserInfo.Length != 0 || address.Query.Length != 0 || address.Fragment.Length != 0)
        {
            await DisplayAlertAsync("API address", "Enter the URL where the Prepper API is running.", "OK");
            return;
        }

        Preferences.Default.Set(AddressPreference, address.AbsoluteUri);
#endif
        await Navigation.PushAsync(createPage(PrepperApiClient.For(address)));
    }
}
