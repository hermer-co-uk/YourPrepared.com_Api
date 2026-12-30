using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using MongoDB.Bson;
using MongoDB.Driver;
using PrepperApiModels;
internal static partial class AccountChecks
{
    private static async Task CheckCashAsync(IMongoClient mongo)
    {
        await using var factory=Factory(mongo,false);
        using var owner=Client(factory);using var member=Client(factory);using var anonymous=Client(factory);
        var ownerTokens=await Login(owner,"TestPassphrase123!");owner.DefaultRequestHeaders.Authorization=new AuthenticationHeaderValue("Bearer",ownerTokens.AccessToken);
        var login=await member.PostAsJsonAsync("/api/auth/login",new LocalLoginRequest{UserName="outsider",Password="OutsiderPassphrase123!"});login.EnsureSuccessStatusCode();
        var tokens=(await login.Content.ReadFromJsonAsync<SessionTokens>())!;member.DefaultRequestHeaders.Authorization=new AuthenticationHeaderValue("Bearer",tokens.AccessToken);
        var database=mongo.GetDatabase("prepper");var households=database.GetCollection<Household>("households");var house=(await owner.GetFromJsonAsync<Household>("/api/households/current"))!;
        Check((await anonymous.GetAsync("/api/cash")).StatusCode==HttpStatusCode.Unauthorized,"Cash totals require authentication.");
        Check((await member.GetAsync("/api/cash")).StatusCode==HttpStatusCode.Forbidden,"An unrelated account cannot read cash.");
        Check((await anonymous.GetAsync("/api/backup")).StatusCode==HttpStatusCode.Unauthorized,"Anonymous backup cannot bypass cash privacy.");
        await households.UpdateOneAsync(h=>h.Id==house.Id,Builders<Household>.Update.AddToSet(h=>h.Members,new HouseholdMembership("outsider",HouseholdRoles.FullControl)));
        const string pin="837492";const string secret="fixture-only cash hint behind the green book";
        var request=new CreateCashStashRequest{RequestId=Guid.NewGuid(),Currency="GBP",Amount=100.25m,Hint=secret,Pin=pin};
        var created=await owner.PostAsJsonAsync("/api/cash/stashes",request);created.EnsureSuccessStatusCode();var stash=(await created.Content.ReadFromJsonAsync<CashStashSummary>())!;
        var replay=await owner.PostAsJsonAsync("/api/cash/stashes",request);replay.EnsureSuccessStatusCode();Check((await replay.Content.ReadFromJsonAsync<CashStashSummary>())!.Id==stash.Id,"Cash creation is idempotent.");
        var raw=await database.GetCollection<BsonDocument>("cashStashes").Find(new BsonDocument("_id",stash.Id)).SingleAsync();
        Check(!raw.ToJson().Contains(pin)&&!raw.ToJson().Contains(secret)&&raw.Contains("PinHash"),"Mongo holds a salted PIN hash and encrypted hint, not plaintext secrets.");
        var all=await owner.GetStringAsync("/api/cash");Check(!all.Contains(pin)&&!all.Contains(secret)&&!all.Contains("pinHash",StringComparison.OrdinalIgnoreCase),"Cash overview never returns a PIN, hash or plaintext hint.");
        Check(CashHintProtection.Open(pin,stash.OfflineHint!,stash.Id)==secret,"Permitted offline envelope unlocks with the PIN.");
        var total=(await member.GetFromJsonAsync<CashOverview>("/api/cash"))!;
        Check(total.Totals.Single().Amount==100.25m&&total.Stashes.Length==0&&!total.CanViewLocations&&!total.CanManageCash,"Even a new Full Control member defaults to totals only, without stash details or encrypted hints.");
        Check((await member.PostAsJsonAsync("/api/cash/stashes/"+Uri.EscapeDataString(stash.Id)+"/location",new RevealCashHintRequest{Pin=pin})).StatusCode==HttpStatusCode.Forbidden,"Knowing a PIN cannot bypass location permission.");
        Check((await member.PutAsJsonAsync("/api/cash/access/outsider",new CashAccessRequest(true))).StatusCode==HttpStatusCode.Forbidden,"Members cannot grant their own location access.");
        (await owner.PutAsJsonAsync("/api/cash/access/outsider",new CashAccessRequest(true))).EnsureSuccessStatusCode();
        var reveal=await member.PostAsJsonAsync("/api/cash/stashes/"+Uri.EscapeDataString(stash.Id)+"/location",new RevealCashHintRequest{Pin=pin});reveal.EnsureSuccessStatusCode();
        Check((await reveal.Content.ReadFromJsonAsync<CashLocationHint>())!.Hint==secret&&reveal.Headers.CacheControl?.NoStore==true,"Explicit permission and the PIN reveal a non-cacheable location hint.");
        var change=new AdjustCashRequest(Guid.NewGuid(),-20m);var url="/api/cash/stashes/"+Uri.EscapeDataString(stash.Id)+"/adjust";
        var changes=await Task.WhenAll(owner.PostAsJsonAsync(url,change),owner.PostAsJsonAsync(url,change));foreach(var response in changes)response.EnsureSuccessStatusCode();
        Check((await owner.GetFromJsonAsync<CashOverview>("/api/cash"))!.Totals.Single().Amount==80.25m,"Concurrent cash retries change the balance once.");
        Check((await owner.PostAsJsonAsync(url,new AdjustCashRequest(Guid.NewGuid(),-1000))).StatusCode==HttpStatusCode.Conflict,"Cash withdrawals cannot make the balance negative.");
        (await owner.PutAsJsonAsync("/api/cash/access/outsider",new CashAccessRequest(false))).EnsureSuccessStatusCode();
        Check((await member.GetFromJsonAsync<CashOverview>("/api/cash"))!.Stashes.Length==0,"Revoked users receive totals only on their next sync.");
        await using var lockFactory=Factory(mongo,false);using var lockedClient=Client(lockFactory);var lockedTokens=await Login(lockedClient,"TestPassphrase123!");lockedClient.DefaultRequestHeaders.Authorization=new("Bearer",lockedTokens.AccessToken);
        for(var i=0;i<5;i++)Check((await lockedClient.PostAsJsonAsync("/api/cash/stashes/"+Uri.EscapeDataString(stash.Id)+"/location",new RevealCashHintRequest{Pin="111111"})).StatusCode==HttpStatusCode.Forbidden,"Incorrect cash PIN denied.");
        Check((await lockedClient.PostAsJsonAsync("/api/cash/stashes/"+Uri.EscapeDataString(stash.Id)+"/location",new RevealCashHintRequest{Pin=pin})).StatusCode==HttpStatusCode.TooManyRequests,"Repeated incorrect PINs cause a persisted server lockout.");
        await households.UpdateOneAsync(h=>h.Id==house.Id,Builders<Household>.Update.Set(h=>h.Members,house.Members));
    }
}
