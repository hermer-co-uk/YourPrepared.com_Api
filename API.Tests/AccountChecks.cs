using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MongoDB.Bson;
using MongoDB.Driver;
using PrepperApiModels;

internal static partial class AccountChecks
{
    public static async Task Main(string[] args)
    {
        if (args.Contains("--maps-only")) { await CheckMapsAsync(); return; }
        if (args.Contains("--llm-only") || args.Contains("--llm-preview")) { await CheckLlmAsync(args.Contains("--llm-preview")); return; }
        var password = Environment.GetEnvironmentVariable("PrepperMongoPassword")
            ?? throw new InvalidOperationException("Set PrepperMongoPassword to run Mongo integration checks.");
        var realMongo = new MongoClient(new MongoClientSettings
        {
            Server = new MongoServerAddress(Environment.GetEnvironmentVariable("PrepperTestMongoHost") ?? "bob.local", int.Parse(Environment.GetEnvironmentVariable("PrepperTestMongoPort") ?? "27017")),
            Credential = Environment.GetEnvironmentVariable("PrepperTestMongoNoAuth") == "1" && Environment.GetEnvironmentVariable("PrepperTestMongoHost") == "127.0.0.1" ? null : MongoCredential.CreateCredential("admin", "prepper_admin", password),
            DirectConnection = true, ServerSelectionTimeout = TimeSpan.FromSeconds(5)
        });
        var databaseName = "prepper_account_tests_" + Guid.NewGuid().ToString("N");
        var redirected = RedirectingMongo.Create(realMongo, databaseName);
        Environment.SetEnvironmentVariable("ASPNETCORE_TEST_CONTENTROOT_API",
            Environment.GetEnvironmentVariable("PrepperTestContentRoot") ?? Path.GetFullPath(Path.Combine(Path.GetDirectoryName(SourceFile())!, "..", "API")));
        try
        {
            await RunAsync(redirected, realMongo.GetDatabase(databaseName), args.Contains("--preview"), args.Contains("--cash-only"));
        }
        finally
        {
            if (!Regex.IsMatch(databaseName, "^prepper_account_tests_[a-f0-9]{32}$"))
                throw new InvalidOperationException("Refusing to remove a non-test database.");
            await realMongo.DropDatabaseAsync(databaseName);
            await realMongo.DropDatabaseAsync(databaseName + "_off");
            await realMongo.DropDatabaseAsync(databaseName + "_off_src");

        }
    }

    private static async Task RunAsync(IMongoClient mongo, IMongoDatabase database, bool preview, bool cashOnly = false)
    {
        await using var factory = Factory(mongo, preview);
        if (preview)
        {
            using var initialise = Client(factory);
            var server = factory.Services.GetRequiredService<Microsoft.AspNetCore.Hosting.Server.IServer>();
            var address = new Uri(server.Features.Get<Microsoft.AspNetCore.Hosting.Server.Features.IServerAddressesFeature>()!.Addresses.Last());
            initialise.BaseAddress = new UriBuilder(address) { Host = "127.0.0.1" }.Uri;
            await initialise.GetAsync("/Setup");
            Console.WriteLine("PREVIEW_READY " + initialise.BaseAddress);
            var stop = Environment.GetEnvironmentVariable("PrepperAccountPreviewStop");
            var expires = DateTime.UtcNow.AddMinutes(4);
            while (DateTime.UtcNow < expires && (stop is null || !File.Exists(stop)))
                await Task.Delay(500);
            return;
        }
        using var browser = Client(factory);
        using var anonymous = Client(factory);
        Check((await anonymous.GetAsync("/Admin")).StatusCode == HttpStatusCode.Redirect, "Administration requires sign-in.");
        Check((await anonymous.GetAsync("/api/auth/me")).StatusCode == HttpStatusCode.Unauthorized, "Anonymous account details rejected.");
        var initial = await anonymous.GetFromJsonAsync<ServerCapabilities>("/api/capabilities");
        Check(initial!.SetupRequired && !initial.Features.LocalAccounts.Configured
            && initial.Authentication.RecoveryMethods.SequenceEqual(["codes"]), "First-run capabilities advertise code-only recovery.");

        var setup = await browser.GetStringAsync("/Setup");
        var rejected = await anonymous.PostAsync("/Setup", new FormUrlEncodedContent(new Dictionary<string,string> {
            ["Input.UserName"]="ignored", ["Input.Password"]="TestPassphrase123!", ["Input.ConfirmPassword"]="TestPassphrase123!" }));
        Check(rejected.StatusCode == HttpStatusCode.BadRequest, "Setup rejects missing antiforgery token.");

        var created = await Form(browser, "/Setup", setup, new() {
            ["Input.UserName"]="testadmin", ["Input.Password"]="TestPassphrase123!", ["Input.ConfirmPassword"]="TestPassphrase123!" });
        var createdHtml = await created.Content.ReadAsStringAsync();
        Check(created.IsSuccessStatusCode, "First administrator created.");
        var codes = Codes(createdHtml);
        Check(codes.Length == 10 && codes.Distinct().Count() == 10, "Ten unique recovery codes displayed.");
        var stored = await database.GetCollection<BsonDocument>("users").Find(new BsonDocument("_id", "server-administrator")).SingleAsync();
        Check(!stored.ToJson().Contains("TestPassphrase123!") && codes.All(code=>!stored.ToJson().Contains(code.Replace("-",""))),
            "Passwords and recovery codes are not stored in plaintext.");
        Check((await browser.GetAsync("/api/auth/me")).IsSuccessStatusCode, "Browser session established.");
        Check((await anonymous.GetAsync("/Setup")).StatusCode == HttpStatusCode.Redirect, "Bootstrap closes after administrator creation.");
        var repeat = await Form(anonymous, "/Setup", await anonymous.GetStringAsync("/Account/Login"), new() {
            ["Input.UserName"]="anotheradmin", ["Input.Password"]="AnotherPassphrase!", ["Input.ConfirmPassword"]="AnotherPassphrase!" });
        Check(repeat.StatusCode == HttpStatusCode.Conflict
            && await database.GetCollection<BsonDocument>("users").CountDocumentsAsync(FilterDefinition<BsonDocument>.Empty) == 1,
            "A second bootstrap cannot create another administrator.");
        var dashboard = await browser.GetStringAsync("/Admin");
        Check(!dashboard.Contains(codes[0]), "Recovery codes are not redisplayed on subsequent requests.");
        var completion = await Form(browser, "/Admin/CompleteSetup", dashboard, new() { ["Saved"]="true" });
        Check(completion.StatusCode == HttpStatusCode.Redirect
            && (await browser.GetFromJsonAsync<ServerCapabilities>("/api/capabilities"))!.Households.SetupRequired, "Acknowledging codes advances to server setup.");

        await CheckServerSetupAsync(browser, anonymous);
        await CheckFirstAppOwnerAsync(mongo);
        await CheckHouseholdsAsync(browser, anonymous, mongo, database);
        await CheckInvitationsAsync(mongo);
        await CheckCashAsync(mongo);
        if(cashOnly)return;

        await CheckStockMcpAsync(mongo);
        await CheckCatalogueAsync(browser, anonymous, mongo, database);
        await CheckNutritionAsync(browser, anonymous, mongo);
        using var mobile = Client(factory);
        var token = await Login(mobile, "TestPassphrase123!");
        mobile.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.AccessToken);
        Check((await mobile.GetAsync("/api/auth/me")).IsSuccessStatusCode, "Mobile bearer sign-in works.");
        var refresh = await anonymous.PostAsJsonAsync("/api/auth/refresh", new RefreshSessionRequest(token.RefreshToken));
        Check(refresh.IsSuccessStatusCode, "Session refresh works.");

        var recovery = new RecoverAccountRequest {
            UserName="testadmin", RecoveryCode=codes[0], NewPassword="RecoveredPassphrase123!", ConfirmPassword="RecoveredPassphrase123!" };
        Check((await anonymous.PostAsJsonAsync("/api/auth/recover", recovery)).StatusCode == HttpStatusCode.NoContent,
            "Recovery code resets the password without email.");
        Check((await anonymous.PostAsJsonAsync("/api/auth/recover", recovery)).StatusCode == HttpStatusCode.BadRequest,
            "Used recovery code cannot be reused.");
        Check(!(await mobile.GetAsync("/api/auth/me")).IsSuccessStatusCode, "Recovery invalidates existing bearer sessions.");
        Check(!(await browser.GetAsync("/api/auth/me")).IsSuccessStatusCode, "Recovery invalidates existing browser sessions.");
        Check((await anonymous.PostAsJsonAsync("/api/auth/refresh", new RefreshSessionRequest(token.RefreshToken))).StatusCode == HttpStatusCode.Unauthorized,
            "Recovery invalidates old refresh tokens.");

        using var fresh = Client(factory);
        var loginHtml = await fresh.GetStringAsync("/Account/Login");
        var recoveredLogin = await Form(fresh, "/Account/Login", loginHtml, new() {
            ["Input.UserName"]="testadmin", ["Input.Password"]="RecoveredPassphrase123!" });
        Check(recoveredLogin.StatusCode == HttpStatusCode.Redirect, "Browser accepts the recovered password.");
        var existingCookie = string.Join("; ", recoveredLogin.Headers.GetValues("Set-Cookie")
            .Where(value => value.StartsWith("Prepper.Session")).Select(value => value.Split(';')[0]));
        var replacementHtml = await fresh.GetStringAsync("/Admin/RecoveryCodes");
        var replacement = await Form(fresh, "/Admin/RecoveryCodes", replacementHtml,
            new() { ["CurrentPassword"]="RecoveredPassphrase123!" });
        var newCodes = Codes(await replacement.Content.ReadAsStringAsync());
        Check(newCodes.Length == 10 && !newCodes.Intersect(codes).Any(), "Replacement codes are freshly generated.");
        var afterReplacement = await database.GetCollection<BsonDocument>("users").Find(new BsonDocument("_id", "server-administrator")).SingleAsync();
        Check(afterReplacement["RecoveryCodeHashes"].AsBsonArray.Count == 10, "Replacement discards all previous recovery hashes.");

        await using var restartedFactory = Factory(mongo, false);
        using var restart = Client(restartedFactory);
        var restartToken = await Login(restart, "RecoveredPassphrase123!");
        restart.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", restartToken.AccessToken);
        Check((await restart.GetAsync("/api/auth/me")).IsSuccessStatusCode, "Accounts survive an API restart.");
        using var existingSession = Client(restartedFactory);
        existingSession.DefaultRequestHeaders.Add("Cookie", existingCookie);
        Check((await existingSession.GetAsync("/api/auth/me")).IsSuccessStatusCode,
            "Existing browser cookies survive an API restart using persisted protection keys.");
        using var recoveryClient = Client(restartedFactory);
        var oldUnusedCode = new RecoverAccountRequest {
            UserName="testadmin", RecoveryCode=codes[1], NewPassword="ConcurrentPassphrase123!", ConfirmPassword="ConcurrentPassphrase123!" };
        Check((await recoveryClient.PostAsJsonAsync("/api/auth/recover", oldUnusedCode)).StatusCode == HttpStatusCode.BadRequest,
            "Replacing codes invalidates unused old codes.");
        var competingRecovery = new RecoverAccountRequest {
            UserName="testadmin", RecoveryCode=newCodes[0], NewPassword="ConcurrentPassphrase123!", ConfirmPassword="ConcurrentPassphrase123!" };
        var concurrent = await Task.WhenAll(
            recoveryClient.PostAsJsonAsync("/api/auth/recover", competingRecovery),
            recoveryClient.PostAsJsonAsync("/api/auth/recover", competingRecovery));
        Check(concurrent.Count(response=>response.StatusCode==HttpStatusCode.NoContent)==1
            && concurrent.Count(response=>response.StatusCode==HttpStatusCode.BadRequest)==1,
            "Concurrent use of one recovery code succeeds exactly once.");
        foreach (var response in concurrent) response.Dispose();

        await using var lockoutFactory = Factory(mongo, false);
        using var attempts = Client(lockoutFactory);
        for (var index=0; index<5; index++)
            Check((await attempts.PostAsJsonAsync("/api/auth/login",
                new LocalLoginRequest { UserName="testadmin", Password="IncorrectPassphrase!" })).StatusCode==HttpStatusCode.Unauthorized,
                "Incorrect password rejected.");
        Check((await attempts.PostAsJsonAsync("/api/auth/login",
            new LocalLoginRequest { UserName="testadmin", Password="ConcurrentPassphrase123!" })).StatusCode==HttpStatusCode.Unauthorized,
            "Five failures lock the account even with the correct password.");
        var unlock = new RecoverAccountRequest {
            UserName="testadmin", RecoveryCode=newCodes[1], NewPassword="UnlockedPassphrase123!", ConfirmPassword="UnlockedPassphrase123!" };
        Check((await attempts.PostAsJsonAsync("/api/auth/recover", unlock)).StatusCode==HttpStatusCode.NoContent,
            "Recovery clears account lockout.");
        var unlockedToken = await Login(attempts, "UnlockedPassphrase123!");
        attempts.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", unlockedToken.AccessToken);
        using var passwordBrowser = Client(lockoutFactory);
        var passwordLogin = await passwordBrowser.GetStringAsync("/Account/Login");
        await Form(passwordBrowser, "/Account/Login", passwordLogin, new() {
            ["Input.UserName"]="testadmin", ["Input.Password"]="UnlockedPassphrase123!" });
        var passwordForm = await passwordBrowser.GetStringAsync("/Admin/Password");
        var changedPassword = await Form(passwordBrowser, "/Admin/Password", passwordForm, new() {
            ["Input.CurrentPassword"]="UnlockedPassphrase123!", ["Input.NewPassword"]="ChangedPassphrase123!",
            ["Input.ConfirmPassword"]="ChangedPassphrase123!" });
        Check((await changedPassword.Content.ReadAsStringAsync()).Contains("Password changed."), "Authenticated password change succeeds.");
        Check((await passwordBrowser.GetAsync("/api/auth/me")).IsSuccessStatusCode, "Password change refreshes the current browser session.");
        Check(!(await attempts.GetAsync("/api/auth/me")).IsSuccessStatusCode, "Password change invalidates other sessions.");

        await using var rateFactory = Factory(mongo, false);
        using var limited = Client(rateFactory);
        Check((await limited.GetAsync("/Account/Login")).IsSuccessStatusCode, "Reading login page does not disable request throttling.");
        for (var index=0; index<10; index++)
            await limited.PostAsJsonAsync("/api/auth/login", new LocalLoginRequest { UserName="testadmin", Password="IncorrectPassphrase!" });
        Check((await limited.PostAsJsonAsync("/api/auth/login", new LocalLoginRequest {
            UserName="testadmin", Password="IncorrectPassphrase!" })).StatusCode==HttpStatusCode.TooManyRequests,
            "Login attempts are rate limited after first viewing the page.");
        Check((await limited.GetAsync("/Account/Login")).IsSuccessStatusCode,
            "Exhausted sign-in attempts do not block reading the recovery links.");
#if DEBUG
        var reset = await anonymous.GetAsync("/api/reset");
        Check(reset.IsSuccessStatusCode, "Debug reset is callable without an administrator session.");
        Check((await anonymous.GetStringAsync("/Setup")).Contains("Create administrator"), "Reset reopens first-run administrator creation.");
        var resetCapabilities = (await anonymous.GetFromJsonAsync<ServerCapabilities>("/api/capabilities"))!;
        Check(resetCapabilities.SetupRequired && !resetCapabilities.Features.LocalAccounts.Configured,
            "Reset clears accounts and installation setup.");
        Check(resetCapabilities.Features.ProductCatalogue.Ready, "Debug reset preserves the installed product catalogue.");
        Check(await database.GetCollection<BsonDocument>("stockLots").CountDocumentsAsync(FilterDefinition<BsonDocument>.Empty) == 0,
            "Debug reset clears personal stock.");
#endif
    }
    private static WebApplicationFactory<Program> Factory(IMongoClient mongo, bool kestrel)
    {
        var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string,string?> {
                    ["Catalogue:SourceNamespace"] = ((RedirectingMongo)mongo).DatabaseName + "_off_src.products"
                })).ConfigureServices(services =>
            {
                services.RemoveAll<IMongoClient>(); services.AddSingleton(mongo);
                services.AddLogging(logging=>logging.ClearProviders());
            }));
        if (kestrel) factory.UseKestrel(5113);
        return factory;
    }

    private static HttpClient Client(WebApplicationFactory<Program> factory) =>
        factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect=false, HandleCookies=true });

    private static string[] Codes(string html) =>
        Regex.Matches(html, "<code>([A-F0-9-]+)</code>").Select(match=>match.Groups[1].Value).ToArray();
    private static string Token(string html) => WebUtility.HtmlDecode(
        Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value);
    private static Task<HttpResponseMessage> Form(HttpClient client, string url, string html, Dictionary<string,string> values)
    {
        values["__RequestVerificationToken"] = Token(html);
        return client.PostAsync(url, new FormUrlEncodedContent(values));
    }
    private static async Task<SessionTokens> Login(HttpClient client, string password)
    {
        var response = await client.PostAsJsonAsync("/api/auth/login", new LocalLoginRequest { UserName="testadmin", Password=password });
        Check(response.IsSuccessStatusCode, "Token endpoint accepts valid credentials.");
        return (await response.Content.ReadFromJsonAsync<SessionTokens>())!;
    }
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
        Console.WriteLine("PASS: " + message);
    }
    private static string SourceFile([CallerFilePath] string path="") => path;
    private sealed record SessionTokens(string AccessToken, string RefreshToken);
}

public class RedirectingMongo : DispatchProxy
{
    public IMongoClient Inner = null!;
    public string DatabaseName = "";
    public static IMongoClient Create(IMongoClient inner, string databaseName)
    {
        var proxy = Create<IMongoClient, RedirectingMongo>();
        ((RedirectingMongo)proxy).Inner=inner; ((RedirectingMongo)proxy).DatabaseName=databaseName;
        return proxy;
    }
    protected override object? Invoke(MethodInfo? method, object?[]? args)
    {
        if (method!.Name == "GetDatabase" && (string)args![0]! == "prepper") args[0]=DatabaseName;
        else if (method.Name == "GetDatabase" && (string)args![0]! == "off") args[0]=DatabaseName+"_off";
        try { return method.Invoke(Inner,args); }
        catch (TargetInvocationException exception) { System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(exception.InnerException!).Throw(); throw; }
    }
}












