namespace PrepperApiModels;
public sealed record MapBounds(double West, double South, double East, double North)
{
    public bool Contains(double latitude, double longitude) => longitude >= West && longitude <= East && latitude >= South && latitude <= North;
}
public sealed record MapRegionDefinition(string Id, string Name, string FileName, string Version, string Sha256,
    MapBounds Bounds, int MinZoom, int MaxZoom, string Attribution);
public sealed record OfflineMapRegion(string Id, string Name, string Version, string Sha256, MapBounds Bounds,
    int MinZoom, int MaxZoom, string Attribution, long SizeBytes, string DownloadPath);
