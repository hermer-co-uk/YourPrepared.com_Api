namespace PrepperApiModels;

public sealed record CatalogueImportRequest(string DownloadUrl);

public sealed record CatalogueImportStatus
{
    public string State { get; init; } = "idle";
    public string Message { get; init; } = "No catalogue import has been started.";
    public string[] ProgressMessages { get; init; } = [];
    public long DownloadedBytes { get; init; }
    public long? TotalBytes { get; init; }
    public long? ProductCount { get; init; }
    public DateTimeOffset? StartedAt { get; init; }
    public DateTimeOffset? CompletedAt { get; init; }
    public DateTimeOffset? LastSuccessfulImportAt { get; init; }
    public bool Running => State is "queued" or "downloading" or "importing" or "validating" or "publishing";
}