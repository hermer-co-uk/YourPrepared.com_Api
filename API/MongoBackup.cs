using System.IO.Compression;
using System.Text;
using MongoDB.Bson;
using MongoDB.Bson.IO;
using MongoDB.Driver;

internal static class MongoBackup
{
    private static readonly JsonWriterSettings JsonSettings = new()
    {
        OutputMode = JsonOutputMode.CanonicalExtendedJson,
        Indent = true
    };

    public static async Task<FileStream> CreateAsync(IMongoDatabase database, CancellationToken cancellationToken)
    {
        var archive = new FileStream(Path.Combine(Path.GetTempPath(), $"prepper-backup-{Guid.NewGuid():N}.zip"),
            new FileStreamOptions
            {
                Mode = FileMode.CreateNew,
                Access = FileAccess.ReadWrite,
                Share = FileShare.None,
                Options = FileOptions.Asynchronous | FileOptions.SequentialScan | FileOptions.DeleteOnClose
            });

        try
        {
            // Finish the archive before returning it, so database errors cannot produce a partial download.
            using (var zip = new ZipArchive(archive, ZipArchiveMode.Create, leaveOpen: true))
            {
                using var collections = await database.ListCollectionNamesAsync(cancellationToken: cancellationToken);
                while (await collections.MoveNextAsync(cancellationToken))
                {
                    foreach (var name in collections.Current)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        var folder = CollectionFolder(name);
                        zip.CreateEntry(folder); // Preserve collections that have no documents.
                        var collection = database.GetCollection<BsonDocument>(name);
                        using var documents = await collection.FindAsync(FilterDefinition<BsonDocument>.Empty,
                            new FindOptions<BsonDocument> { BatchSize = 100 }, cancellationToken);
                        long index = 0;
                        while (await documents.MoveNextAsync(cancellationToken))
                        {
                            foreach (var document in documents.Current)
                            {
                                cancellationToken.ThrowIfCancellationRequested();
                                // Numbered names work with every Mongo _id type, without path or filename collisions.
                                var entry = zip.CreateEntry($"{folder}{++index:D12}.json", CompressionLevel.Fastest);
                                await using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(false));
                                await writer.WriteAsync(document.ToJson(JsonSettings).AsMemory(), cancellationToken);
                                await writer.WriteAsync("\n".AsMemory(), cancellationToken);
                            }
                        }
                    }
                }
            }

            archive.Position = 0;
            return archive; // ASP.NET disposes the download stream, deleting the temporary file.
        }
        catch
        {
            await archive.DisposeAsync();
            throw;
        }
    }

    private static string CollectionFolder(string name)
    {
        var escaped = Uri.EscapeDataString(name);
        if (escaped is "." or "..") escaped = escaped.Replace(".", "%2E");
        return escaped + "/";
    }
}
