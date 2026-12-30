using PrepperApiModels;

internal sealed class ServerCapabilitiesService(
    ServerConfigurationStore settings,
    MongoAccountStore accounts,
    HouseholdStore households,
    CatalogueStatusService catalogueStatus, AccountLlmSettingsService ai, MapPackStore maps)
{
    public async Task<ServerCapabilities> ReadAsync(CancellationToken cancellationToken)
    {
        var installation = await settings.ReadAsync(cancellationToken);
        var hasAdministrator = await accounts.AdministratorExistsAsync(cancellationToken);
        var hasHousehold = await households.ReadAsync(cancellationToken) is not null;
        var hasMaps = (await maps.ListAsync(cancellationToken)).Length > 0;
        var serverAi = await ai.ReadAsync(AccountLlmSettingsService.ServerScope, cancellationToken);
        var catalogue = await catalogueStatus.ReadAsync(cancellationToken);

        return new ServerCapabilities(
            ApiVersion: "1",
            SetupRequired: !installation.SetupCompleted || string.IsNullOrEmpty(installation.PublicUrl),
            Households: new HouseholdCapabilities(installation.HouseholdMode, RegistrationAllowed: false) { Supported = true, SetupRequired = !hasHousehold },
            Authentication: new AuthenticationCapabilities(Supported: true, Methods: ["local"], RecoveryMethods: ["codes"]),
            Features: new ServerFeatureCapabilities(
                Inventory: Available(),
                OfflineSync: Available(),
                ProductCatalogue: catalogue,
                AiIdentification: new FeatureCapability(true, serverAi.Configured, serverAi.Ready, serverAi.Ready ? "serverDefault" : "accountRequired"),
                LocalAccounts: new FeatureCapability(true, hasAdministrator, hasAdministrator, hasAdministrator ? "available" : "notConfigured"),
                ServerSetup: new FeatureCapability(true, true, true, installation.SetupCompleted && !string.IsNullOrEmpty(installation.PublicUrl) ? "completed" : hasAdministrator ? "inProgress" : "available"))
                { OfflineMaps = new FeatureCapability(true, hasMaps, hasMaps, hasMaps ? "available" : "notConfigured") });
    }

    private static FeatureCapability Available() => new(true, true, true, "available");

}







