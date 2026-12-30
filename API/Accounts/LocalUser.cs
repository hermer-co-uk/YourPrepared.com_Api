using Microsoft.AspNetCore.Identity;

// Credential storage is API-private. Only LocalAccountSummary crosses the API boundary.
internal sealed class LocalUser : IdentityUser
{
    public const string AdministratorId = "server-administrator";
    public bool CanCreateHousehold { get; set; }
    public bool IsServerAdministrator { get; set; }
    public string[] RecoveryCodeHashes { get; set; } = [];
}
