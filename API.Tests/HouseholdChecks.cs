using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Identity;
using MongoDB.Bson;
using MongoDB.Driver;
using PrepperApiModels;

internal static partial class AccountChecks
{
    private static async Task CheckHouseholdsAsync(HttpClient owner, HttpClient anonymous, IMongoClient mongo, IMongoDatabase database)
    {
        Check((await anonymous.GetAsync("/api/households/current")).StatusCode == HttpStatusCode.Unauthorized,
            "Household details require sign-in.");
        Check((await anonymous.PostAsJsonAsync("/api/households", new SaveHouseholdRequest { Name="No access" })).StatusCode==HttpStatusCode.Unauthorized,
            "Anonymous clients cannot claim the stash.");
        Check((await owner.GetAsync("/api/households/current")).StatusCode == HttpStatusCode.NotFound,
            "Unconfigured household is reported accurately.");
        var product = new Product(null, "Legacy beans", "Pantry", "400 g") { Id="manual-household-fixture", Category="Food" };
        await database.GetCollection<Product>("products").InsertOneAsync(product);
        var lotId=Guid.NewGuid().ToString("D");
        var removalId=Guid.NewGuid();
        var legacyLot=new BsonDocument {
            { "_id", lotId }, { "ProductId", product.Id }, { "ProductName", product.Name },
            { "Quantity", new BsonDecimal128(5m) }, { "Unit", "each" }, { "Location", "Pantry" },
            { "BestBefore", BsonNull.Value }, { "ReceivedAtUtc", new BsonDateTime(DateTime.UtcNow) },
            { "RemainingQuantity", new BsonDecimal128(4m) },
            { "Removals", new BsonArray { new BsonDocument {
                { "RequestId", removalId.ToString("D") }, { "Quantity", new BsonDecimal128(1m) },
                { "RemovedAtUtc", new BsonDateTime(DateTime.UtcNow) } } } }
        };
        await database.GetCollection<BsonDocument>("stockLots").InsertOneAsync(legacyLot);
        var metadata = database.GetCollection<BsonDocument>("metadata");
        await metadata.UpdateOneAsync(new BsonDocument("_id", "stash"), Builders<BsonDocument>.Update.Set("LegacyMarker", "keep"));
        var beforeMetadata=await metadata.Find(new BsonDocument("_id", "stash")).SingleAsync();
        var before=await anonymous.GetFromJsonAsync<PersonalSnapshot>("/api/sync");
        Check(before!.HouseholdId is null && before.Lots.Single().AvailableQuantity==4 && before.Removals.Length==1,
            "Existing anonymous sync works before household setup.");
        Check((await owner.PostAsJsonAsync("/api/households", new SaveHouseholdRequest {Name="   "})).StatusCode==HttpStatusCode.BadRequest,
            "Blank household names are rejected.");

        var request = new { Name="Ben's household", PrimaryAccountHolderId="forged-owner",
            Members=new[] { new { UserId="forged-owner", Role="fullControl" } } };
        var creations=await Task.WhenAll(owner.PostAsJsonAsync("/api/households", request), owner.PostAsJsonAsync("/api/households", request));
        Check(creations.Count(response=>response.StatusCode==HttpStatusCode.Created)==1
            && creations.Count(response=>response.StatusCode==HttpStatusCode.OK)==1,
            "Concurrent household creation produces one household and an idempotent replay.");
        var household=(await creations[0].Content.ReadFromJsonAsync<Household>())!;
        var replay=(await creations[1].Content.ReadFromJsonAsync<Household>())!;
        Check(household.CreatedAtUtc==replay.CreatedAtUtc && household.Id==replay.Id, "Retries preserve household identity and creation time.");
        Check(household.PrimaryAccountHolderId=="server-administrator" && household.Members is [{ UserId:"server-administrator", Role:HouseholdRoles.FullControl }],
            "Ownership and Full Control come from the signed-in account, never client-supplied fields.");
        Check(household.StashId==before.StashId && household.Id==before.StashId, "Household links to the existing stash identity.");
        Check(await database.GetCollection<BsonDocument>("households").CountDocumentsAsync(FilterDefinition<BsonDocument>.Empty)==1,
            "Only one household exists on the single-household server.");
        Check((await owner.PostAsJsonAsync("/api/households", new SaveHouseholdRequest {Name="Different household"})).StatusCode==HttpStatusCode.Conflict,
            "A second household cannot replace the configured household.");
        var after=await anonymous.GetFromJsonAsync<PersonalSnapshot>("/api/sync");
        Check(after!.StashId==before.StashId && after.HouseholdId==household.Id && after.Removals.Length==1,
            "Offline stash identity and consumption history survive household linking.");
        var afterLot=await database.GetCollection<BsonDocument>("stockLots").Find(new BsonDocument("_id",lotId)).SingleAsync();
        Check(afterLot.Equals(legacyLot) && (await metadata.Find(new BsonDocument("_id","stash")).SingleAsync()).Equals(beforeMetadata),
            "Legacy stock documents and metadata are unchanged.");
        var capabilities=(await anonymous.GetFromJsonAsync<ServerCapabilities>("/api/capabilities"))!;
        Check(capabilities.Households.Supported && !capabilities.Households.SetupRequired && !capabilities.SetupRequired,
            "Capabilities report household setup complete.");
        Check((await owner.GetAsync("/Admin/Household")).StatusCode == HttpStatusCode.Redirect,
            "Household administration redirects to the server dashboard; household management is app-only.");
        var renamed=await owner.PutAsJsonAsync("/api/households/current",new SaveHouseholdRequest {Name="Renamed household"});
        Check(renamed.IsSuccessStatusCode
            && (await owner.GetFromJsonAsync<Household>("/api/households/current"))!.Name=="Renamed household",
            "Household rename API remains available for the app and main website.");
        await using var otherFactory=Factory(mongo,false);
        using var other=Client(otherFactory);
        var identity=new IdentityUser("outsider");
        var hash=new PasswordHasher<IdentityUser>().HashPassword(identity,"OutsiderPassphrase123!");
        await database.GetCollection<BsonDocument>("users").InsertOneAsync(new BsonDocument {
            {"_id","outsider"}, {"UserName","outsider"}, {"NormalizedUserName","OUTSIDER"}, {"PasswordHash",hash},
            {"SecurityStamp",Guid.NewGuid().ToString()}, {"ConcurrencyStamp",Guid.NewGuid().ToString()},
            {"LockoutEnabled",true}, {"IsServerAdministrator",false}, {"RecoveryCodeHashes",new BsonArray()}
        });
        var signIn=await other.PostAsJsonAsync("/api/auth/login",new LocalLoginRequest {UserName="outsider",Password="OutsiderPassphrase123!"});
        signIn.EnsureSuccessStatusCode();
        var tokens=(await signIn.Content.ReadFromJsonAsync<SessionTokens>())!;
        other.DefaultRequestHeaders.Authorization=new AuthenticationHeaderValue("Bearer",tokens.AccessToken);
        Check((await other.GetAsync("/api/households/current")).StatusCode==HttpStatusCode.NotFound,
            "An unrelated account cannot read household details.");
        Check((await other.PutAsJsonAsync("/api/households/current",new SaveHouseholdRequest {Name="Hijacked"})).StatusCode==HttpStatusCode.NotFound,
            "An unrelated account cannot rename the household.");
        Check((await other.PostAsJsonAsync("/api/households",new SaveHouseholdRequest {Name="Hijacked"})).StatusCode==HttpStatusCode.Forbidden,
            "An unrelated account cannot claim the legacy stash.");
        Check((await other.GetAsync("/Admin/Household")).StatusCode==HttpStatusCode.Redirect
            || (await other.GetAsync("/Admin/Household")).StatusCode==HttpStatusCode.Forbidden,
            "Household administration is restricted to the server administrator.");

        var receipt=new ReceiveStockRequest(Guid.NewGuid(),product.Id,2,"each","Garage",null);
        Check((await anonymous.PostAsJsonAsync("/api/stock/lots",receipt)).StatusCode==HttpStatusCode.Created,
            "Existing mobile stock intake still works after household setup.");
        Check((await anonymous.PostAsJsonAsync($"/api/stock/lots/{lotId}/remove",new RemoveStockRequest(removalId,1))).IsSuccessStatusCode,
            "Existing offline consumption retries remain idempotent.");
        var finalSnapshot=(await anonymous.GetFromJsonAsync<PersonalSnapshot>("/api/sync"))!;
        Check(finalSnapshot.HouseholdId==household.Id && finalSnapshot.Lots.Length==2
            && finalSnapshot.Lots.Single(lot=>lot.Id==lotId).AvailableQuantity==4,
            "New stock and retained stock share the linked household stash.");
        foreach(var response in creations) response.Dispose();
    }
}

