using System.Diagnostics;
using System.Text.Json;
using System.Threading.Channels;
using MongoDB.Bson;
using MongoDB.Driver;
using PrepperApiModels;

// A single API instance owns the import worker. Its last result survives restarts in Mongo.
internal sealed class CatalogueImportService(
    IMongoClient mongo, IHttpClientFactory clients, IConfiguration configuration,
    ILogger<CatalogueImportService> logger) : BackgroundService
{
    private readonly Channel<Uri> queue = Channel.CreateBounded<Uri>(1);
    private readonly SemaphoreSlim gate = new(1, 1);
    private CatalogueImportStatus status = new();
    private readonly object progressLock = new();
    private IMongoCollection<BsonDocument> Metadata => mongo.GetDatabase("prepper").GetCollection<BsonDocument>("metadata");
    public CatalogueImportStatus Read() => Volatile.Read(ref status);

    public override async Task StartAsync(CancellationToken ct)
    {
        var saved = await Metadata.Find(new BsonDocument("_id", "catalogueImport")).FirstOrDefaultAsync(ct);
        if (saved is not null)
        {
            status = JsonSerializer.Deserialize<CatalogueImportStatus>(saved["status"].AsString)!;
            if (status.Running)
            {
                status = status with { State = "interrupted", Message = "The server restarted during the import. Start again to retry.", CompletedAt = DateTimeOffset.UtcNow };
                await SaveAsync(ct);
            }
        }
        await base.StartAsync(ct);
    }

    public async Task<CatalogueImportStatus> QueueAsync(string downloadUrl, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(downloadUrl) || !Uri.TryCreate(downloadUrl, UriKind.Absolute, out var url)
            || url.Scheme is not ("https" or "http") || !string.IsNullOrEmpty(url.UserInfo)
            || downloadUrl.Length > 4096)
            throw new ArgumentException("Enter an HTTP or HTTPS download URL without embedded credentials.");
        await gate.WaitAsync(ct);
        try
        {
            if (Read().Running) throw new InvalidOperationException("A catalogue import is already running.");
            var previous = Read();
            status = new CatalogueImportStatus { State = "queued", Message = "Waiting to download the catalogue.",
                StartedAt = DateTimeOffset.UtcNow, LastSuccessfulImportAt = previous.LastSuccessfulImportAt };
            try { await SaveAsync(ct); }
            catch { status = previous; throw; }
            if (!queue.Writer.TryWrite(url)) throw new InvalidOperationException("The import queue is unavailable.");
            return Read();
        }
        finally { gate.Release(); }
    }

#if DEBUG
    public async Task<bool> TryResetPersonalDataAsync(Func<CancellationToken, Task> reset, CancellationToken ct)
    {
        // Use the import queue gate so a reset cannot race a newly queued restore.
        await gate.WaitAsync(ct);
        try
        {
            if (Read().Running) return false;
            await reset(ct);
            status = new CatalogueImportStatus();
            return true;
        }
        finally { gate.Release(); }
    }
#endif

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var url in queue.Reader.ReadAllAsync(stoppingToken))
        {
            using var job = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
            try { await ImportAsync(url, job.Token); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { return; }
            catch (Exception exception)
            {
                logger.LogError("Catalogue import failed ({ErrorType}). The active catalogue was retained.", exception.GetType().Name);
                status = Read() with { State = "failed", CompletedAt = DateTimeOffset.UtcNow,
                    Message = exception is CatalogueImportException ? exception.Message : "Import failed. Check the download URL, free disk space, Mongo connection and restore-tool installation, then retry. The active catalogue has been retained." };
                try { await SaveAsync(stoppingToken); }
                catch (Exception saveError) { logger.LogWarning("Unable to save catalogue import status ({ErrorType}).", saveError.GetType().Name); }
            }
        }
    }

    private async Task ImportAsync(Uri url, CancellationToken ct)
    {
        // The only collection this job can restore or replace is the product catalogue.
        var database = mongo.GetDatabase("off");
        var staging = "products_import";
        var directory = Path.Combine(Path.GetTempPath(), "yourprepared-catalogue-" + Guid.NewGuid().ToString("N"));
        if (OperatingSystem.IsWindows()) Directory.CreateDirectory(directory);
        else Directory.CreateDirectory(directory, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        try
        {
            await database.DropCollectionAsync(staging, ct);
            await UpdateAsync(Read() with { State = "downloading", Message = "Downloading the MongoDB gzip archive. You can leave this page open or return later." }, ct);
            var archivePath = Path.Combine(directory, "catalogue.gz");
            using var client = clients.CreateClient("catalogue-download");
            using var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
            if (!response.IsSuccessStatusCode)
                throw new CatalogueImportException($"The download server returned HTTP {(int)response.StatusCode}. Check the URL and retry. The active catalogue has been retained.");
            status = Read() with { TotalBytes = response.Content.Headers.ContentLength };
            await using (var source = await response.Content.ReadAsStreamAsync(ct))
            await using (var destination = new FileStream(archivePath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 131072, true))
            {
                var buffer = new byte[131072];
                long downloaded = 0;
                var updated = Stopwatch.StartNew();
                int count;
                while ((count = await source.ReadAsync(buffer, ct)) > 0)
                {
                    await destination.WriteAsync(buffer.AsMemory(0, count), ct);
                    downloaded += count;
                    status = Read() with { DownloadedBytes = downloaded };
                    if (updated.Elapsed > TimeSpan.FromSeconds(10)) { await SaveAsync(ct); updated.Restart(); }
                }
                if (downloaded == 0 || (Read().TotalBytes is long expected && expected != downloaded))
                    throw new CatalogueImportException("The download was empty or incomplete. Retry the import. The active catalogue has been retained.");
            }
            // Avoid passing passwords on the command line or recording them in logs.
            var credentialsPath = Path.Combine(directory, "restore.json");
            await File.WriteAllTextAsync(credentialsPath, JsonSerializer.Serialize(new { password = configuration["PrepperMongoPassword"] }), ct);
            if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(credentialsPath, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            await UpdateAsync(Read() with { State = "importing", Message = "Download complete. Restoring products into a temporary collection. This can take up to an hour; keep the API running." }, ct);
            var start = new ProcessStartInfo(configuration["Catalogue:RestoreExecutable"] ?? "mongorestore")
            { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
            string[] arguments = ["--host", configuration["Mongo:Host"] ?? "127.0.0.1",
                "--port", configuration.GetValue<int>("Mongo:Port", 27017).ToString(),
                "--username", "prepper_admin", "--authenticationDatabase", "admin", "--config", credentialsPath,
                "--gzip", "--archive=" + archivePath,
                "--nsInclude=" + (configuration["Catalogue:SourceNamespace"] ?? "off.products"),
                "--nsFrom=" + (configuration["Catalogue:SourceNamespace"] ?? "off.products"),
                "--nsTo=" + database.DatabaseNamespace.DatabaseName + "." + staging,
                "--noIndexRestore", "--stopOnError"];
            foreach (var argument in arguments) start.ArgumentList.Add(argument);
            using var process = Process.Start(start) ?? throw new CatalogueImportException("Could not start mongorestore. Install MongoDB Database Tools or use the supplied Docker image.");
            // Drain both pipes concurrently without accumulating a multi-hour restore log in memory.
            var output = ReadRestoreProgressAsync(process.StandardOutput, directory, ct);
            var errors = ReadRestoreProgressAsync(process.StandardError, directory, ct);
            try { await process.WaitForExitAsync(ct); await Task.WhenAll(output, errors); }
            finally { if (!process.HasExited) { process.Kill(entireProcessTree: true); await process.WaitForExitAsync(CancellationToken.None); } }
            if (process.ExitCode != 0)
                throw new CatalogueImportException("MongoDB could not restore this file. Use a gzip-compressed mongodump archive containing off.products, and check free disk space and database credentials. The active catalogue has been retained.");
            await UpdateAsync(Read() with { State = "validating", Message = "Restore complete. Counting imported products and checking their barcode and product-name fields." }, ct);
            var collection = database.GetCollection<BsonDocument>(staging);
            var countProducts = await collection.CountDocumentsAsync(FilterDefinition<BsonDocument>.Empty, cancellationToken: ct);
            var validProduct = await collection.Find(new BsonDocument { { "code", new BsonDocument("$type", "string") }, { "product_name", new BsonDocument("$type", "string") } }).Limit(1).AnyAsync(ct);
            if (countProducts == 0 || !validProduct)
                throw new CatalogueImportException("The archive contains no usable products. The active catalogue has been retained.");
            await UpdateAsync(Read() with { ProductCount = countProducts, Message = $"Validated {countProducts:N0} products. Building the barcode index; this may take several minutes." }, ct);
            await collection.Indexes.CreateOneAsync(new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("code")), cancellationToken: ct);
            await UpdateAsync(Read() with { State = "publishing", ProductCount = countProducts, Message = "Replacing the active catalogue with the verified import." }, ct);
            await database.RenameCollectionAsync(staging, "products", new RenameCollectionOptions { DropTarget = true }, ct);
            status = Read() with { State = "completed", Message = "The product catalogue is ready.", CompletedAt = DateTimeOffset.UtcNow, LastSuccessfulImportAt = DateTimeOffset.UtcNow };
            // Publishing has succeeded. A status write failure must not misreport a failed restore.
            try { await SaveAsync(ct); }
            catch (Exception exception) { logger.LogWarning("Catalogue is ready, but its status could not be saved ({ErrorType}).", exception.GetType().Name); }
        }
        finally
        {
            try { await database.DropCollectionAsync(staging, CancellationToken.None); }
            catch (Exception exception) { logger.LogWarning("Could not remove the temporary catalogue collection ({ErrorType}).", exception.GetType().Name); }
            try { Directory.Delete(directory, recursive: true); }
            catch (IOException) { logger.LogWarning("Could not remove temporary catalogue download files."); }
        }
    }

    private async Task ReadRestoreProgressAsync(StreamReader reader, string directory, CancellationToken ct)
    {
        while (await reader.ReadLineAsync(ct) is { } line)
        {
            // Tool output can contain paths or connection details; keep credentials out of the status API.
            var password = configuration["PrepperMongoPassword"];
            if (!string.IsNullOrEmpty(password)) line = line.Replace(password, "[redacted]", StringComparison.Ordinal);
            line = line.Replace(directory, "[temporary download]", StringComparison.Ordinal);
            line = System.Text.RegularExpressions.Regex.Replace(line, @"mongodb(?:\+srv)?://\S+", "[Mongo connection]", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            line = new string(line.Where(character => !char.IsControl(character)).ToArray()).Trim();
            if (line.Length == 0) continue;
            if (line.Length > 600) line = line[..600] + "…";
            AddProgress(line);
        }
    }

    private void AddProgress(string message)
    {
        lock (progressLock)
        {
            var current = Read();
            status = current with { ProgressMessages = current.ProgressMessages.Append(message).TakeLast(20).ToArray() };
        }
    }

    private async Task UpdateAsync(CatalogueImportStatus value, CancellationToken ct)
    {
        status = value;
        AddProgress($"{DateTimeOffset.UtcNow:HH:mm:ss} UTC — {value.Message}");
        await SaveAsync(ct);
    }
    private Task SaveAsync(CancellationToken ct) => Metadata.ReplaceOneAsync(new BsonDocument("_id", "catalogueImport"),
        new BsonDocument { { "_id", "catalogueImport" }, { "status", JsonSerializer.Serialize(Read()) } }, new ReplaceOptions { IsUpsert = true }, ct);
    private sealed class CatalogueImportException(string message) : Exception(message);
}