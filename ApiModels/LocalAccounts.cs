using System.ComponentModel.DataAnnotations;

namespace PrepperApiModels;

public sealed class CreateAdministratorRequest
{
    [Required, StringLength(64, MinimumLength = 3)]
    public string UserName { get; set; } = "";
    [Required, StringLength(128, MinimumLength = 12), DataType(DataType.Password)]
    public string Password { get; set; } = "";
    [Required, Compare(nameof(Password)), DataType(DataType.Password)]
    public string ConfirmPassword { get; set; } = "";
}

public sealed class LocalLoginRequest
{
    [Required, StringLength(64)]
    public string UserName { get; set; } = "";
    [Required, StringLength(128), DataType(DataType.Password)]
    public string Password { get; set; } = "";
}

public sealed class RecoverAccountRequest
{
    [Required, StringLength(64)]
    public string UserName { get; set; } = "";
    [Required, StringLength(80)]
    public string RecoveryCode { get; set; } = "";
    [Required, StringLength(128, MinimumLength = 12), DataType(DataType.Password)]
    public string NewPassword { get; set; } = "";
    [Required, Compare(nameof(NewPassword)), DataType(DataType.Password)]
    public string ConfirmPassword { get; set; } = "";
}

public sealed class ChangeLocalPasswordRequest
{
    [Required, StringLength(128), DataType(DataType.Password)]
    public string CurrentPassword { get; set; } = "";
    [Required, StringLength(128, MinimumLength = 12), DataType(DataType.Password)]
    public string NewPassword { get; set; } = "";
    [Required, Compare(nameof(NewPassword)), DataType(DataType.Password)]
    public string ConfirmPassword { get; set; } = "";
}

public sealed record LocalAccountSummary(string Id, string UserName, bool IsServerAdministrator)
{ public bool CanCreateHousehold { get; init; } }
public sealed record RefreshSessionRequest(string RefreshToken);
