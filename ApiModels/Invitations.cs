using System.ComponentModel.DataAnnotations;
namespace PrepperApiModels;
public sealed class CreateInvitationRequest
{
    [Required, StringLength(100)] public string Name { get; set; } = "";
    [StringLength(100)] public string? Nickname { get; set; }
    [Required, RegularExpression("^(adult|child)$")] public string AgeGroup { get; set; } = PersonAgeGroups.Adult;
    public string Role { get; set; } = HouseholdRoles.FullControl;
    public string[] HouseholdIds { get; set; } = [];
    public string[] VehicleIds { get; set; } = [];
}
public sealed record InvitationOption(string Id, string Name, string? HouseholdId = null);
public sealed record InvitationChoices(InvitationOption[] Households, InvitationOption[] Vehicles);
public sealed record CreatedInvitation(string PersonId, string Name, string InviteLink, DateTime ExpiresAtUtc);
public sealed record RedeemInvitationRequest(string Token);
public sealed record PersonProfile(string Id, string Name, string? Nickname, string? AgeGroup,
    string Role, string[] HouseholdIds, string[] VehicleIds, DateTime CreatedAtUtc);
// The mobile vehicle feature will populate this collection using the same contract.
public sealed record HouseholdVehicle(string Id, string Name, string HouseholdId);
public static class PersonAgeGroups
{
    public const string Adult = "adult";
    public const string Child = "child";
}
public sealed record InvitationPreview(string Name, string Role, string[] Households);
