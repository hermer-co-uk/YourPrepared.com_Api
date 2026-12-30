using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MongoDB.Bson;
using MongoDB.Driver;
using PrepperApiModels;

internal static partial class AccountChecks
{
    private static async Task CheckCatalogueAsync(HttpClient owner, HttpClient anonymous, IMongoClient mongo, IMongoDatabase personal)
    {
        var accountsBefore = await personal.GetCollection<BsonDocument>("users").Find(FilterDefinition<BsonDocument>.Empty).Project(new BsonDocument("_id", 1)).Sort(new BsonDocument("_id", 1)).ToListAsync();
        var stockBefore = await personal.GetCollection<BsonDocument>("stockLots").Find(FilterDefinition<BsonDocument>.Empty).Sort(new BsonDocument("_id", 1)).ToListAsync();
        var initial = (await anonymous.GetFromJsonAsync<ServerCapabilities>("/api/capabilities"))!;
        Check(!initial.Features.ProductCatalogue.Ready, "A new installation has no catalogue.");
        Check((await anonymous.GetAsync("/api/admin/catalogue")).StatusCode == HttpStatusCode.Unauthorized,
            "Catalogue administration requires authentication.");
        Check((await owner.GetAsync("/Admin/Catalogue")).IsSuccessStatusCode,
            "Administrator can open the catalogue installer.");
        Check((await owner.GetStringAsync("/Admin")).Contains("/Admin/Catalogue"),
            "Administration links to catalogue installation.");
        Check((await owner.PostAsJsonAsync("/api/admin/catalogue/import", new CatalogueImportRequest("https://example.com/data.gz"))).StatusCode == HttpStatusCode.BadRequest,
            "Cookie-based API imports require an antiforgery token.");
        var page = await owner.GetStringAsync("/Admin/Catalogue");
        var invalid = await Form(owner, "/Admin/Catalogue", page, new() { ["DownloadUrl"] = "file:///etc/passwd" });
        Check((await invalid.Content.ReadAsStringAsync()).Contains("HTTP or HTTPS"), "Non-HTTP download URLs are rejected.");

        var sourceName = ((RedirectingMongo)mongo).DatabaseName + "_off_src";
        var source = ((RedirectingMongo)mongo).Inner.GetDatabase(sourceName);
        var database = mongo.GetDatabase("off");
        var files = Path.Combine(Path.GetTempPath(), "catalogue-fixture-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(files);
        await using var fixture = WebApplication.Create();
        fixture.Urls.Add("http://0.0.0.0:0");
        var releaseDownload = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.MapGet("/valid.gz", async context =>
        {
            await releaseDownload.Task.WaitAsync(context.RequestAborted);
            await context.Response.SendFileAsync(Path.Combine(files, "fixture.gz"));
        });
        fixture.MapGet("/invalid.gz", () => Results.Text("This is not a Mongo archive."));
        await fixture.StartAsync();
        var fixtureUrl = fixture.Urls.Single().Replace("0.0.0.0", "127.0.0.1");
        try
        {
            await source.GetCollection<BsonDocument>("products").InsertOneAsync(new BsonDocument {
                { "_id", "new-product" }, { "code", "9000000000001" }, { "product_name", "Imported beans" }
            });
            var configPath = Path.Combine(files, "credentials.json");
            await File.WriteAllTextAsync(configPath, JsonSerializer.Serialize(new { password = Environment.GetEnvironmentVariable("PrepperMongoPassword") }));
            if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(configPath, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            var start = new ProcessStartInfo("mongodump") { RedirectStandardOutput = true, RedirectStandardError = true };
            foreach (var argument in new[] { "--host", Environment.GetEnvironmentVariable("PrepperTestMongoHost") ?? "mongo", "--username", "prepper_admin", "--authenticationDatabase", "admin", "--config", configPath, "--db", sourceName, "--collection", "products", "--gzip", "--archive=" + Path.Combine(files, "fixture.gz") }) start.ArgumentList.Add(argument);
            using (var process = Process.Start(start)!)
            {
                var output = process.StandardOutput.ReadToEndAsync();
                var errors = process.StandardError.ReadToEndAsync();
                await process.WaitForExitAsync(); await Task.WhenAll(output, errors);
                Check(process.ExitCode == 0, "Tiny isolated Mongo archive created.");
            }
            async Task Start(string path)
            {
                var html = await owner.GetStringAsync("/Admin/Catalogue");
                var response = await Form(owner, "/Admin/Catalogue", html, new() { ["DownloadUrl"] = fixtureUrl + path });
                Check(response.StatusCode == HttpStatusCode.Redirect, "Import starts as a background job.");
            }
            async Task<CatalogueImportStatus> Finished()
            {
                for (var attempt = 0; attempt < 200; attempt++)
                {
                    var job = (await owner.GetFromJsonAsync<CatalogueImportStatus>("/api/admin/catalogue"))!;
                    if (!job.Running) return job;
                    await Task.Delay(100);
                }
                throw new Exception("Fixture import timed out.");
            }
            await Start("/valid.gz");
            using var duplicateRequest = new HttpRequestMessage(HttpMethod.Post, "/api/admin/catalogue/import")
            { Content = JsonContent.Create(new CatalogueImportRequest(fixtureUrl + "/valid.gz")) };
            duplicateRequest.Headers.Add("RequestVerificationToken", Token(page));
            var duplicate = await owner.SendAsync(duplicateRequest);
            releaseDownload.TrySetResult();
            Check(duplicate.StatusCode == HttpStatusCode.Conflict, "Concurrent imports are rejected.");
            var installed = await Finished();
            Check(installed.State == "completed" && installed.ProductCount == 1, "New catalogue installs successfully.");
            Check(installed.ProgressMessages.Length <= 20 && installed.ProgressMessages.Any(message => message.Contains("document(s) restored"))
                && installed.ProgressMessages.Any(message => message.Contains("Building the barcode index")), "Import status exposes bounded restore output and indexing progress.");
            Check(!JsonSerializer.Serialize(installed).Contains(Environment.GetEnvironmentVariable("PrepperMongoPassword")!), "Import progress does not expose Mongo credentials.");
            Check((await anonymous.GetFromJsonAsync<Product>("/api/products/9000000000001"))!.Name == "Imported beans", "Imported products support barcode lookup.");
            Check((await anonymous.GetFromJsonAsync<ServerCapabilities>("/api/capabilities"))!.Features.ProductCatalogue.Ready, "Capabilities report installed catalogue.");

            await database.GetCollection<BsonDocument>("products").InsertOneAsync(new BsonDocument { { "_id", "old-only" }, { "code", "9000000000002" }, { "product_name", "Old product" } });
            await Start("/invalid.gz");
            Check((await Finished()).State == "failed", "An invalid archive reports a failed import.");
            Check(await database.GetCollection<BsonDocument>("products").CountDocumentsAsync(FilterDefinition<BsonDocument>.Empty) == 2, "Failed updates retain the active catalogue.");
            await Start("/missing.gz");
            Check((await Finished()).State == "failed", "HTTP download failures are reported.");
            await Start("/valid.gz");
            Check((await Finished()).State == "completed", "A failed update can be retried.");
            Check(await database.GetCollection<BsonDocument>("products").CountDocumentsAsync(FilterDefinition<BsonDocument>.Empty) == 1, "Successful updates replace the old catalogue rather than merging it.");
            var accountsAfter = await personal.GetCollection<BsonDocument>("users").Find(FilterDefinition<BsonDocument>.Empty).Project(new BsonDocument("_id", 1)).Sort(new BsonDocument("_id", 1)).ToListAsync();
            var stockAfter = await personal.GetCollection<BsonDocument>("stockLots").Find(FilterDefinition<BsonDocument>.Empty).Sort(new BsonDocument("_id", 1)).ToListAsync();
            Check(accountsBefore.SequenceEqual(accountsAfter) && stockBefore.SequenceEqual(stockAfter), "Catalogue updates preserve personal accounts and stock.");
            using var temporary = await database.ListCollectionNamesAsync(new ListCollectionNamesOptions { Filter = new BsonDocument("name", "products_import") });
            Check(!(await temporary.ToListAsync()).Any(), "Temporary import collection is cleaned up.");
        }
        finally { await fixture.StopAsync(); Directory.Delete(files, recursive: true); }
    }
}