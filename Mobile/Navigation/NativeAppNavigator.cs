namespace Prepper;

internal sealed class NativeAppNavigator(AppConnection connection, StashUiSession session, ScreenWorkspace workspace,
    DeviceCaptureService device, OfflineMapService maps, LocalProductPhotoStore photos, MobileAppResetService reset, CashClient cash)
{
    public CashClient Cash => cash;
    public AppConnection Connection => connection;
    public StashUiSession Session => session;
    public ScreenWorkspace Workspace => workspace;
    public DeviceCaptureService Device => device;
    public OfflineMapService Maps => maps;
    public LocalProductPhotoStore Photos => photos;
    public MobileAppResetService Reset => reset;
    private Window? window;
    private NavigationPage? stack;
    private string? context;
    private bool foreground;
    private IDispatcherTimer? syncTimer;
    private readonly SemaphoreSlim gate = new(1, 1);

    public Window CreateWindow()
    {
        stack = Wrap(new NativeLoadingPage(this));
        window = new Window(stack);
        connection.Changed += Changed;
        Connectivity.Current.ConnectivityChanged += ConnectivityChanged;
        syncTimer = window.Dispatcher.CreateTimer();
        syncTimer.Interval = TimeSpan.FromSeconds(30);
        syncTimer.Tick += async (_, _) => await SyncAsync();
        window.Activated += async (_, _) => { foreground = true; syncTimer.Start(); await SyncAsync(); };
        window.Deactivated += (_, _) => cash.Lock();
        window.Stopped += (_, _) => { foreground = false; cash.Lock(); syncTimer.Stop(); };
        window.Destroying += (_, _) => { syncTimer.Stop(); connection.Changed -= Changed; Connectivity.Current.ConnectivityChanged -= ConnectivityChanged; };
        return window;
    }

    private NavigationPage Wrap(Page root)
    {
        var page = new NavigationPage(root) { BarBackgroundColor = Color.FromArgb("#E9FEF4"), BarTextColor = NativeControls.Ink };
        page.Popped += (_, args) => { if (args.Page is NativeInvitationPage && connection.ShowJoin) connection.CancelJoin(); };
        page.PoppedToRoot += (_, _) => { if (connection.ShowJoin) connection.CancelJoin(); };
        return page;
    }

    public async Task StartAsync()
    {
        await connection.InitializeAsync();
        await ReconcileAsync();
    }

    private void ConnectivityChanged(object? sender, ConnectivityChangedEventArgs args) => MainThread.BeginInvokeOnMainThread(async () => await SyncAsync());
    private async Task SyncAsync()
    {
        if (!foreground || Root() != "home" || session.Syncing) return;
        var account = connection.Active?.Id;
        try { await session.RefreshAsync(); await cash.TrySyncAsync(); }
        catch (Exception e) when (e is IOException or HttpRequestException or OperationCanceledException or System.Text.Json.JsonException)
        {
            if (!connection.Resetting && connection.Active?.Id == account)
                session.Notify("Sync could not finish. Your saved stock remains available on this phone.");
        }
    }

    private string Root()
    {
        var active = connection.Active;
        return NativeStartup.Root(connection.Initialized, connection.Resetting, active is not null,
            active?.MembershipKnown == true, active?.HouseholdId is not null,
            active?.MapsReviewed == true, active?.ResourcesReviewed == true);
    }

    private void Changed() => MainThread.BeginInvokeOnMainThread(async () =>
    {
        try { await ReconcileAsync(); }
        catch (InvalidOperationException)
        {
            if (stack?.CurrentPage is { } page)
                await page.DisplayAlertAsync("Navigation", "Could not open the updated connection. Close and reopen the app.", "OK");
        }
    });

    private async Task ReconcileAsync()
    {
        await gate.WaitAsync();
        try
        {
            if (window is null) return;
            var root = Root();
            var key = connection.Active?.Id + "|" + root;
            if (context != key)
            {
                context = key;
                Page page = root switch
                {
                    "home" => new NativeHomePage(this),
                    "setup" => new NativeJoinSetupPage(this),
                    "welcome" => new NativeWelcomePage(this),
                    _ => new NativeLoadingPage(this)
                };
                await CloseModalsAsync();
                stack = Wrap(page);
                window.Page = stack;
            }
            if (!connection.Resetting && connection.ShowJoin)
            {
                await CloseModalsAsync();
                if (stack!.CurrentPage is NativeInvitationPage invitation) invitation.RequestRefresh();
                else await stack.PushAsync(new NativeInvitationPage(this));
            }
        }
        finally { gate.Release(); }
    }

    private async Task CloseModalsAsync()
    {
        if (stack is not null)
            while (stack.Navigation.ModalStack.Count > 0) await stack.Navigation.PopModalAsync(false);
    }

    public async Task HomeAsync()
    {
        await ReconcileAsync();
        if (stack is not null) await stack.PopToRootAsync();
    }

    public async Task OpenAsync(string route)
    {
        await gate.WaitAsync();
        try
        {
            if (stack is null || connection.Resetting) return;
            var destination = NativeRoutes.Resolve(route);
            if (!destination.IsPublic && Root() != "home")
                throw new InvalidOperationException("Join a household and finish connection setup to open this screen.");
            if (destination.Screen == "home") { await stack.PopToRootAsync(); return; }
            var page = CreatePage(destination);
            await stack.PushAsync(page);
        }
        finally { gate.Release(); }
    }

    private Page CreatePage(NativeDestination destination)
    {
        var id = destination.Value;
        return destination.Screen switch
        {
            "welcome" => new NativeWelcomePage(this),
            "invitation" => new NativeInvitationPage(this),
            "invitation/problem" => new NativeInvitationProblemPage(this),
            "connection" => new NativeConnectionPage(this),
            "sign-up" => new NativeSignUpPage(this),
            "sign-in" => new NativeSignInPage(this),
            "connect-server" => new NativeConnectServerPage(this),
            "screens" => new NativeScreenGuidePage(this),
            "cash" => new NativeCashPage(this),
            "cash/add" => new NativeAddCashPage(this),
            "cash/adjust" => new NativeAdjustCashPage(this),
            "cash/access" => new NativeCashAccessPage(this),
            "cash-location" => new NativeCashHintPage(this, id!),
            "households" => new NativeHouseholdsPage(this),
            "settings" => new NativeSettingsPage(this),
            "downloads" => new NativeDownloadsPage(this),
            "downloads/maps" => new NativeMapDownloadsPage(this),
            "downloads/ai" => new NativeLocalAiPage(this),
            "downloads/packs" => new NativeResourcePacksPage(this),
            "settings/ai" => new NativeAiOptionsPage(this),
            "settings/ai/endpoint" => new NativeEndpointPage(this),
            "people" => new NativePeoplePage(this),
            "people/new" => new NativePersonPage(this),
            "person" => new NativePersonPage(this, id),
            "people/invite" => new NativePersonInvitePage(this, id),
            "people/medications" => new NativeMedicationsPage(this, id),
            "people/map" => new NativePeopleMapPage(this),
            "people/remove" => new NativeRemovePersonPage(this, id),
            "locations" or "vehicles" => new NativeLocationsPage(this, destination.Screen == "vehicles"),
            "locations/new" => new NativeLocationPage(this),
            "vehicles/new" => new NativeLocationPage(this, vehicle: true),
            "place-edit" => new NativeLocationPage(this, id, destination.Flag),
            "place" => new NativeLocationOverviewPage(this, id!),
            "locations/move" => new NativeMoveStockPage(this, id),
            "add" => new NativeAddResourcePage(this),
            "add/food" => new NativeFoodEntryPage(this),
            "add/manual" => new NativeProductPage(this),
            "add/review" => new NativeResourceReviewPage(this, id),
            "resource-entry" => new NativeResourceEntryPage(this, id!),
            "inventory" => new NativeInventoryPage(this),
            "consume" => new NativeConsumeListPage(this),
            "consume/equipment" => new NativeRemoveEquipmentPage(this),
            "consume-item" => new NativeConsumePage(this, id!),
            "product" => new NativeProductPage(this, session.Data.Products.FirstOrDefault(p => p.Id == id)
                ?? throw new InvalidOperationException("This product is not saved on this phone.")),
            "resources" => new NativeResourceLibraryPage(this),
            "resources/maps" => new NativeMapsPage(this),
            "resources/chat" => new NativeChatPage(this),
            "reference" => new NativeReferencePage(this, id!),
            "onboarding" => new NativeSetupWizardPage(this, id!),
            _ => throw new InvalidOperationException("This screen is not available.")
        };
    }
}
internal sealed class NativeLoadingPage(NativeAppNavigator app) : NativeScreen(app, "YourPrepared", "Opening your saved connection…")
{
    protected override Task LoadAsync() => App.Connection.Resetting ? Task.CompletedTask : App.StartAsync();
}





