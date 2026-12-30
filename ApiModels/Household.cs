using System.ComponentModel.DataAnnotations;

namespace PrepperApiModels;

public sealed record Household(
    string Id,
    string Name,
    string PrimaryAccountHolderId,
    string StashId,
    DateTime CreatedAtUtc,
    HouseholdMembership[] Members);

public sealed record HouseholdMembership(string UserId, string Role);

public static class HouseholdRoles
{
    public const string FullControl = "fullControl";
    public const string ReadOnly = "readOnly";
    public const string StashConsumer = "stashConsumer";
}

public sealed class SaveHouseholdRequest
{
    [Required, StringLength(100, MinimumLength = 1)]
    public string Name { get; set; } = "";
}
