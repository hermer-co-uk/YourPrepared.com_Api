namespace PrepperApiModels;
// Device-only screen previews. These are not yet server CRUD contracts or inventory records.
public sealed record LocationScreenDraft(string Id, string Name, string Description, string Kind = "fixed", string? VehicleType = null);
public sealed record PersonScreenDraft(string Id, string Name, string AgeGroup, string Role, string[] LocationIds, string[] VehicleIds, string? LocationDays = null);
public sealed record MedicineScreenDraft(string Id, string PersonId, string Name, string Strength, string RecordedDose, decimal Quantity, string Unit, DateOnly? Expiry);
public sealed record ResourceScreenDraft(string Id, string Kind, string Name, decimal Quantity, string Unit, string Location,
    string? Subtype = null, string? Use = null, string? PersonId = null, string? RecordedDose = null,
    DateOnly? Expiry = null, DateOnly? Reminder = null, decimal? OutputKw = null, decimal? LitresPerHour = null,
    decimal? KwhPerDay = null, string? Notes = null, bool Reviewed = false);
public sealed record ScreenWorkspaceData(LocationScreenDraft[] Locations, PersonScreenDraft[] People,
    MedicineScreenDraft[] Medicines, ResourceScreenDraft[] Resources, string HouseholdName = "", string AiChoice = "server");