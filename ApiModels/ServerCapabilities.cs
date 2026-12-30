namespace PrepperApiModels;

/// <summary>Public server discovery information. Contains no credentials or household data.</summary>
public sealed record ServerCapabilities(
    string ApiVersion,
    bool SetupRequired,
    HouseholdCapabilities Households,
    AuthenticationCapabilities Authentication,
    ServerFeatureCapabilities Features);

public sealed record HouseholdCapabilities(string Mode, bool RegistrationAllowed)
{
    public bool Supported { get; init; }
    public bool SetupRequired { get; init; }
}

public sealed record AuthenticationCapabilities(
    bool Supported, string[] Methods, string[] RecoveryMethods);

public sealed record ServerFeatureCapabilities(
    FeatureCapability Inventory,
    FeatureCapability OfflineSync,
    FeatureCapability ProductCatalogue,
    FeatureCapability AiIdentification,
    FeatureCapability LocalAccounts,
    FeatureCapability ServerSetup)
{ public FeatureCapability OfflineMaps { get; init; } = new(false, false, false, "notConfigured"); }

/// <summary>Ready indicates local prerequisites are satisfied, not a guarantee of remote availability.</summary>
public sealed record FeatureCapability(bool Supported, bool Configured, bool Ready, string Status);

