using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using MongoDB.Bson;
using MongoDB.Driver;
using PrepperApiModels;

internal static partial class AccountChecks
{
    private static async Task CheckServerSetupAsync(HttpClient owner, HttpClient anonymous)
    {
        Check((await owner.GetAsync("/Admin/Server")).IsSuccessStatusCode, "After recovery codes, server URL and mode can be configured.");
        var html = await owner.GetStringAsync("/Admin/Server");
        var invalid = await Form(owner, "/Admin/Server", html, new() { ["Input.PublicUrl"] = "file:///wrong", ["Input.HouseholdMode"] = "single" });
        Check((await invalid.Content.ReadAsStringAsync()).Contains("HTTP or HTTPS"), "Server setup rejects non-HTTP addresses.");
        var saved = await Form(owner, "/Admin/Server", html, new() { ["Input.PublicUrl"] = "http://prepper.test:5077", ["Input.HouseholdMode"] = "single" });
        Check(saved.StatusCode == HttpStatusCode.Redirect, "Server URL and single-household mode are saved.");
        var capabilities = (await anonymous.GetFromJsonAsync<ServerCapabilities>("/api/capabilities"))!;
        Check(!capabilities.SetupRequired && capabilities.Households.SetupRequired, "Server setup completes independently of app household setup.");
        var dashboard = await owner.GetStringAsync("/Admin");
        Check(dashboard.Contains("/Admin/Invite") && !dashboard.Contains("/Admin/Household"), "Single-household administration offers Invite rather than household creation.");
        var multi = await owner.PutAsJsonAsync("/api/admin/server", new SaveServerConfigurationRequest { PublicUrl = "https://prepper.test", HouseholdMode = "multi" });
        Check(multi.IsSuccessStatusCode && !(await owner.GetStringAsync("/Admin")).Contains("/Admin/Invite"), "Multi-household administration hides invitation and household actions.");
        Check((await owner.GetAsync("/Admin/Invite")).StatusCode == HttpStatusCode.Redirect, "Multi-household mode cannot open the admin invitation form.");
        Check((await owner.PostAsJsonAsync("/api/admin/invitations", new CreateInvitationRequest { Name = "Blocked" })).StatusCode == HttpStatusCode.Conflict,
            "Multi-household mode also rejects invitations through the API.");
        await owner.PutAsJsonAsync("/api/admin/server", new SaveServerConfigurationRequest { PublicUrl = "http://prepper.test:5077", HouseholdMode = "single" });
    }

    private static async Task CheckFirstAppOwnerAsync(IMongoClient mongo)
    {
        await using var factory = Factory(mongo, false);
        using var admin = Client(factory);
        using var app = Client(factory);
        var tokens = await Login(admin, "TestPassphrase123!");
        admin.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);
        var response = await admin.PostAsJsonAsync("/api/admin/invitations", new CreateInvitationRequest { Name = "First app owner" });
        response.EnsureSuccessStatusCode();
        var invitation = (await response.Content.ReadFromJsonAsync<CreatedInvitation>())!;
        var token = Regex.Match(invitation.InviteLink, @"[?&]token=([^&]+)").Groups[1].Value;
        var redeem = await app.PostAsJsonAsync("/api/invitations/redeem", new RedeemInvitationRequest(token));
        redeem.EnsureSuccessStatusCode();
        var session = (await redeem.Content.ReadFromJsonAsync<SessionTokens>())!;
        app.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.AccessToken);
        var created = await app.PostAsJsonAsync("/api/households", new SaveHouseholdRequest { Name = "Created in the app" });
        Check(created.StatusCode == HttpStatusCode.Created, "The first invited Full Control app user can create the household without becoming a server administrator.");
        var household = (await created.Content.ReadFromJsonAsync<Household>())!;
        Check(household.PrimaryAccountHolderId == invitation.PersonId, "The app user becomes the household owner, independently of the server administrator.");
        var database = mongo.GetDatabase("prepper");
        if (!Regex.IsMatch(database.DatabaseNamespace.DatabaseName, "^prepper_account_tests_[a-f0-9]{32}$")) throw new Exception("Refusing fixture cleanup outside a test database.");
        await database.GetCollection<Household>("households").DeleteOneAsync(value => value.Id == household.Id && value.PrimaryAccountHolderId == invitation.PersonId);
    }
    private static async Task CheckInvitationsAsync(IMongoClient mongo)
    {
        await using var factory = Factory(mongo, false);
        using var admin = Client(factory);
        using var anonymous = Client(factory);
        var tokens = await Login(admin, "TestPassphrase123!");
        admin.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);
        var database = mongo.GetDatabase("prepper");
        var household = (await admin.GetFromJsonAsync<Household>("/api/households/current"))!;
        await database.GetCollection<HouseholdVehicle>("vehicles").InsertOneAsync(new HouseholdVehicle("fixture-vehicle", "Family car", household.Id));
        var choices = (await admin.GetFromJsonAsync<InvitationChoices>("/api/admin/invitations/choices"))!;
        Check(choices.Households.Any(value => value.Id == household.Id) && choices.Vehicles.Any(value => value.Id == "fixture-vehicle"),
            "Invitations offer existing app-created households and vehicles.");
        Check((await anonymous.GetAsync("/api/admin/invitations/choices")).StatusCode == HttpStatusCode.Unauthorized, "Invitation administration requires server administrator access.");
        var forged = await admin.PostAsJsonAsync("/api/admin/invitations", new CreateInvitationRequest { Name = "Wrong assignment", HouseholdIds = ["other-household"] });
        Check(forged.StatusCode == HttpStatusCode.BadRequest, "Invitations reject unknown household assignments.");
        var created = await admin.PostAsJsonAsync("/api/admin/invitations", new CreateInvitationRequest {
            Name = "Grandma", Nickname = "Gran", Role = HouseholdRoles.ReadOnly, HouseholdIds = [household.Id], VehicleIds = ["fixture-vehicle"] });
        created.EnsureSuccessStatusCode();
        var invitation = (await created.Content.ReadFromJsonAsync<CreatedInvitation>())!;
        Check(invitation.InviteLink.StartsWith("yourprepared://join?server="), "Invitation encodes the configured server URL and a join token.");
        var token = Regex.Match(invitation.InviteLink, @"[?&]token=([^&]+)").Groups[1].Value;
        var stored = await database.GetCollection<BsonDocument>("invitations").Find(new BsonDocument("UserId", invitation.PersonId)).SingleAsync();
        Check(!stored.ToJson().Contains(token), "Only a hash of the invitation token is stored.");
        var previewResponse = await anonymous.PostAsJsonAsync("/api/invitations/preview", new RedeemInvitationRequest(token));
        Check(previewResponse.IsSuccessStatusCode && (await previewResponse.Content.ReadFromJsonAsync<InvitationPreview>())!.Name == "Gran",
            "The app can preview the invited person without consuming the token.");
        var redemptions = await Task.WhenAll(anonymous.PostAsJsonAsync("/api/invitations/redeem", new RedeemInvitationRequest(token)),
            anonymous.PostAsJsonAsync("/api/invitations/redeem", new RedeemInvitationRequest(token)));
        Check(redemptions.Count(response => response.IsSuccessStatusCode) == 1 && redemptions.Count(response => response.StatusCode == HttpStatusCode.Unauthorized) == 1,
            "An invitation can be redeemed exactly once even with concurrent requests.");
        var session = (await redemptions.Single(response => response.IsSuccessStatusCode).Content.ReadFromJsonAsync<SessionTokens>())!;
        using var app = Client(factory);
        app.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.AccessToken);
        var me = (await app.GetFromJsonAsync<LocalAccountSummary>("/api/auth/me"))!;
        Check(!me.IsServerAdministrator && me.Id == invitation.PersonId, "Invitation creates an ordinary app session without credentials or administrator privileges.");
        var joined = (await app.GetFromJsonAsync<Household>("/api/households/current"))!;
        Check(joined.Members.Any(value => value.UserId == me.Id && value.Role == HouseholdRoles.ReadOnly), "Redeeming joins the selected household with the assigned permissions.");
        Check((await app.GetAsync("/api/admin/server")).StatusCode == HttpStatusCode.Forbidden, "Invited users cannot configure the server.");
        Check((await app.GetAsync("/api/admin/llm")).StatusCode == HttpStatusCode.Forbidden, "Invited users cannot inspect server AI credentials.");
        var readOnlyNutrition = new Nutrition("serving", "50 g", 150, null, null, null, null, null, null, null, null, null) { CaloriesPerServing = 150, ServingsPerItem = 8 };
        Check((await app.PutAsJsonAsync("/api/products/manual-household-fixture/nutrition", readOnlyNutrition)).StatusCode == HttpStatusCode.Forbidden,
            "Read-only household members cannot change product nutrition.");
        var profile = await database.GetCollection<PersonProfile>("people").Find(value => value.Id == me.Id).SingleAsync();
        Check(profile.VehicleIds.Contains("fixture-vehicle"), "Vehicle assignments are retained for the app.");
        Check(profile.AgeGroup == PersonAgeGroups.Adult, "Adult/Child classification is saved in the person profile.");
        var childResponse = await admin.PostAsJsonAsync("/api/admin/invitations", new CreateInvitationRequest { Name = "Child fixture", AgeGroup = PersonAgeGroups.Child, Role = HouseholdRoles.ReadOnly, HouseholdIds = [household.Id] });
        childResponse.EnsureSuccessStatusCode();
        var childInvite = (await childResponse.Content.ReadFromJsonAsync<CreatedInvitation>())!;
        var childProfile = await database.GetCollection<BsonDocument>("people").Find(new BsonDocument("_id", childInvite.PersonId)).SingleAsync();
        Check(childProfile["AgeGroup"] == "child" && !childProfile.Contains("DateOfBirth"), "Child classification is stored without a date of birth.");
        var invalidAgeGroup = await admin.PostAsJsonAsync("/api/admin/invitations", new CreateInvitationRequest { Name = "Invalid fixture", AgeGroup = "teen", HouseholdIds = [household.Id] });
        Check(invalidAgeGroup.StatusCode == HttpStatusCode.BadRequest, "Only Adult or Child is accepted.");
        await database.GetCollection<BsonDocument>("people").UpdateOneAsync(new BsonDocument("_id", childInvite.PersonId), new BsonDocument("$set", new BsonDocument("DateOfBirth", DateTime.UtcNow.AddYears(-10))));
        await new PersonProfileMigration(mongo).StartAsync(default);
        var migratedPerson = await database.GetCollection<BsonDocument>("people").Find(new BsonDocument("_id", childInvite.PersonId)).SingleAsync();
        Check(!migratedPerson.Contains("DateOfBirth") && migratedPerson["AgeGroup"] == "child", "The startup migration removes legacy dates of birth and preserves existing classification.");
        var page = await admin.GetStringAsync("/Admin/Invite");
        Check(page.Contains("Input_AgeGroup") && !page.Contains("Input_DateOfBirth"), "The invite form offers Adult/Child in place of a date field.");
        var rendered = await Form(admin, "/Admin/Invite", page, new() { ["Input.Name"] = "Another person", ["Input.Role"] = HouseholdRoles.ReadOnly, ["Input.HouseholdIds"] = household.Id });
        Check(WebUtility.HtmlDecode(await rendered.Content.ReadAsStringAsync()).Contains("data:image/svg+xml;base64,"), "The admin form generates its invitation QR code locally.");
        var expiredResponse = await admin.PostAsJsonAsync("/api/admin/invitations", new CreateInvitationRequest { Name = "Expired", HouseholdIds = [household.Id] });
        var expiredInvite = (await expiredResponse.Content.ReadFromJsonAsync<CreatedInvitation>())!;
        await database.GetCollection<BsonDocument>("invitations").UpdateOneAsync(new BsonDocument("UserId", expiredInvite.PersonId),
            new BsonDocument("$set", new BsonDocument("ExpiresAtUtc", DateTime.UtcNow.AddDays(-1))));
        var expiredToken = Regex.Match(expiredInvite.InviteLink, @"[?&]token=([^&]+)").Groups[1].Value;
        Check((await anonymous.PostAsJsonAsync("/api/invitations/redeem", new RedeemInvitationRequest(expiredToken))).StatusCode == HttpStatusCode.Unauthorized,
            "Expired invitations cannot establish an app session.");
    }
}
