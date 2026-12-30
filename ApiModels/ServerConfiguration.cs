namespace PrepperApiModels;

/// <summary>Persisted installation settings, separate from household data and service credentials.</summary>
public sealed record ServerConfiguration(
    string Id,
    int SchemaVersion,
    bool SetupCompleted,
    string HouseholdMode,
    bool RegistrationAllowed,
    DateTime CreatedAtUtc)
{
    public string? PublicUrl { get; init; }
    public bool RecoveryCodesSaved { get; init; }
}

public sealed class SaveServerConfigurationRequest
{
    public string PublicUrl { get; set; } = "";
    public string HouseholdMode { get; set; } = "single";
}
