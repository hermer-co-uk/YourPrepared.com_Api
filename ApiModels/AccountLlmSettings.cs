using System.ComponentModel.DataAnnotations;

namespace PrepperApiModels;

public sealed class SaveLlmSettingsRequest
{
    [Required, StringLength(2048), Url]
    public string EndpointUrl { get; set; } = "";
    [Required, StringLength(200)]
    public string Model { get; set; } = "";
    [StringLength(8192)]
    public string? ApiKey { get; set; }
    public bool ClearApiKey { get; set; }
    public bool Enabled { get; set; } = true;
    [Required, RegularExpression("^(chatCompletions|responses)$")]
    public string ApiFormat { get; set; } = "chatCompletions";
}

/// <summary>Account settings visible to web/mobile. The saved API key is never returned.</summary>
public sealed record AccountLlmSettings(
    string EndpointUrl, string Model, string ApiFormat, bool HasApiKey, bool Enabled)
{
    public bool Configured => !string.IsNullOrWhiteSpace(EndpointUrl) && !string.IsNullOrWhiteSpace(Model);
    public bool Ready => Configured && Enabled;
}

public sealed record LlmConnectionTestResult(bool Success, string Message)
{
    public string? Reply { get; init; }
    public string? Model { get; init; }
    public string? RequestUrl { get; init; }
}

public sealed class DiscoverLlmModelsRequest
{
    [Required, StringLength(2048), Url] public string EndpointUrl { get; set; } = "";
    [Required, RegularExpression("^(chatCompletions|responses)$")] public string ApiFormat { get; set; } = "chatCompletions";
    [StringLength(8192)] public string? ApiKey { get; set; }
    public bool ClearApiKey { get; set; }
}
public sealed record LlmModelsResult(bool Success, string Message, string[] Models);