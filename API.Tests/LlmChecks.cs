using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using PrepperApiModels;

internal static partial class AccountChecks
{
    private static async Task CheckLlmAsync(bool preview)
    {
        var repository = new MemoryLlmRepository();
        var provider = new EphemeralDataProtectionProvider();
        var saved = new AccountLlmSettingsService(repository, provider);
        var upstream = new FixtureLlmHttpFactory();
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(Program).Assembly.GetName().Name,
            ContentRootPath = Environment.GetEnvironmentVariable("PrepperTestContentRoot") ?? Path.GetFullPath(Path.Combine(Path.GetDirectoryName(SourceFile())!, "..", "API"))
        });
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls(preview ? "http://127.0.0.1:5117" : "http://127.0.0.1:0");
        builder.Services.AddSingleton(saved);
        builder.Services.AddSingleton<IHttpClientFactory>(upstream);
        builder.Services.AddSingleton<AccountLlmClient>();
        builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
        builder.Services.AddAuthentication("LlmFixture").AddScheme<AuthenticationSchemeOptions, LlmFixtureAuthentication>("LlmFixture", _=>{});
        builder.Services.AddAuthorization(options => options.AddPolicy("ServerAdministrator", policy => policy.RequireAuthenticatedUser().RequireRole("ServerAdministrator")));
        builder.Services.AddRateLimiter(options=>options.AddPolicy("accounts", _=>System.Threading.RateLimiting.RateLimitPartition.GetNoLimiter("fixture")));
        builder.Services.AddRazorPages(options=>options.Conventions.AuthorizeFolder("/Admin","ServerAdministrator"));
        LlmFixtureAuthentication.Preview = false;
        await using var app = builder.Build();
        app.UseStaticFiles(); app.UseRouting(); app.UseRateLimiter(); app.UseAuthentication(); app.UseAuthorization();
        app.MapAccountLlmEndpoints(); app.MapLabelEndpoints(); app.MapRazorPages();
        await app.StartAsync();
        var baseAddress = new Uri(app.Urls.Single());
        using var anonymous = new HttpClient { BaseAddress=baseAddress };
        using var a = new HttpClient { BaseAddress=baseAddress };
        using var b = new HttpClient { BaseAddress=baseAddress };
        a.DefaultRequestHeaders.Add("X-Test-Account","a");
        b.DefaultRequestHeaders.Add("X-Test-Account","b");

        Check((await anonymous.GetAsync("/api/account/llm")).StatusCode==HttpStatusCode.Unauthorized, "AI settings require authentication.");
        using(var missingPhoto=new MultipartFormDataContent())
            Check((await anonymous.PostAsync("/api/products/identify-label",missingPhoto)).StatusCode==HttpStatusCode.Unauthorized,
                "Anonymous photo requests cannot use another account's AI.");
        Check(!(await a.GetFromJsonAsync<AccountLlmSettings>("/api/account/llm"))!.Configured,
            "New accounts have no inherited global AI configuration.");
        Check((await a.PutAsJsonAsync("/api/account/llm",new SaveLlmSettingsRequest {
            EndpointUrl="file:///etc/passwd", Model="vision" })).StatusCode==HttpStatusCode.BadRequest,"Invalid endpoint schemes are rejected.");

        var alpha=new SaveLlmSettingsRequest { EndpointUrl="https://alpha.invalid/v1", Model="alpha-vision", ApiKey="alpha-secret" };
        var put=await a.PutAsJsonAsync("/api/account/llm",alpha);
        Check(put.IsSuccessStatusCode, "Account can save its endpoint, key and model.");
        var metadata=await put.Content.ReadAsStringAsync();
        Check(!metadata.Contains("alpha-secret") && !JsonDocument.Parse(metadata).RootElement.TryGetProperty("apiKey",out _),
            "Settings responses never return the saved key.");
        Check(!repository.Documents["a"].ToJson().Contains("alpha-secret"), "Saved keys are encrypted.");
        Check(!(await b.GetFromJsonAsync<AccountLlmSettings>("/api/account/llm"))!.Configured,"Other accounts do not see these settings.");
        var betaResult=await b.PutAsJsonAsync("/api/account/llm",new {
            EndpointUrl="https://beta.invalid", Model="beta-vision", ApiKey="beta-secret",
            ApiFormat="chatCompletions", Enabled=true, AccountId="a"
        });
        Check(betaResult.IsSuccessStatusCode && (await a.GetFromJsonAsync<AccountLlmSettings>("/api/account/llm"))!.Model=="alpha-vision",
            "Account ownership comes from sign-in, not supplied account IDs.");
        var modelsRequest = new DiscoverLlmModelsRequest { EndpointUrl = alpha.EndpointUrl };
        var cookieModelRequest = new HttpRequestMessage(HttpMethod.Post, "/api/account/llm/models") { Content = JsonContent.Create(modelsRequest) };
        Check((await a.SendAsync(cookieModelRequest)).StatusCode == HttpStatusCode.BadRequest, "Browser model discovery requires an antiforgery token.");
        var discovery = await saved.ModelsConnectionAsync("a", modelsRequest, default);
        Check(discovery.Endpoint.AbsoluteUri == "https://alpha.invalid/v1/models" && discovery.ApiKey == "alpha-secret", "Discovery reuses this account's saved key for the same endpoint.");
        Check((await saved.ModelsConnectionAsync("b", modelsRequest, default)).ApiKey is null, "Discovery cannot borrow another account's key.");
        var models = await app.Services.GetRequiredService<AccountLlmClient>().ListModelsAsync("a", modelsRequest, default);
        Check(models.Success && models.Models.SequenceEqual(new[] { "alpha-vision", "beta-vision" }), "OpenAI model discovery returns distinct sorted model IDs.");
        Check((await saved.ReadAsync("a", default)).Model == "alpha-vision", "Loading available models does not change saved settings.");
        var connectionTest=await a.PostAsync("/api/account/llm/test",null);
        var liveTest = (await connectionTest.Content.ReadFromJsonAsync<LlmConnectionTestResult>())!;
        Check(liveTest.Success && liveTest.Reply == "Hello from the fixture model. Keep food cool and dry." && liveTest.RequestUrl == "https://alpha.invalid/v1/chat/completions", "Connection testing makes a generation request and returns the actual model reply and URL.");
        var last=upstream.Calls.Last();
        Check(last.Uri.AbsoluteUri=="https://alpha.invalid/v1/chat/completions" && last.Token=="alpha-secret" && last.Model=="alpha-vision",
            "Chat requests use the correct endpoint, account key and model.");
        await Save(a, new SaveLlmSettingsRequest {EndpointUrl=alpha.EndpointUrl,Model="alpha-new"});
        Check((await saved.ConnectionAsync("a",default))!.ApiKey=="alpha-secret","Blank key preserves the key for an unchanged endpoint.");

        using(var photo=Photo())
        {
            var result=await a.PostAsync("/api/products/identify-label",photo);
            Check(result.IsSuccessStatusCode && (await result.Content.ReadFromJsonAsync<LabelProductDraft>())!.Name=="Fixture beans",
                "Photo identification accepts compatible chat responses, including fenced JSON.");
            Check(upstream.Calls.Last().HasImage && upstream.Calls.Last().Model=="alpha-new",
                "Photo identification uses this account's saved model and image request format.");
        }
        using(var photo=Photo())
        {
            var result=await b.PostAsync("/api/products/identify-barcode",photo);
            Check(result.IsSuccessStatusCode && (await result.Content.ReadFromJsonAsync<BarcodePhotoDraft>())!.Barcode=="0012345678905",
                "Barcode AI uses the second account and preserves leading zeros.");
            Check(upstream.Calls.Last().Uri.Host=="beta.invalid" && upstream.Calls.Last().Token=="beta-secret",
                "Photo routing and API keys stay isolated between accounts.");
        }
        await Save(a,new SaveLlmSettingsRequest{EndpointUrl="http://local.invalid:11434/v1",Model="local-vision"});
        Check(!(await a.GetFromJsonAsync<AccountLlmSettings>("/api/account/llm"))!.HasApiKey,
            "Changing endpoint clears the previous provider's key.");
        Check((await (await a.PostAsync("/api/account/llm/test",null)).Content.ReadFromJsonAsync<LlmConnectionTestResult>())!.Success
            && upstream.Calls.Last().Token is null,"Local endpoints can operate without an API key.");

        await Save(a,new SaveLlmSettingsRequest {EndpointUrl="https://responses.invalid/v1/responses",Model="responses-vision",
            ApiFormat="responses",ApiKey="responses-secret"});
        using(var photo=Photo())
            Check((await a.PostAsync("/api/products/identify-label",photo)).IsSuccessStatusCode && upstream.Calls.Last().Format=="responses",
                "Responses-format providers are supported.");
        await Save(a,new SaveLlmSettingsRequest {EndpointUrl="https://responses.invalid/v1/responses",Model="responses-vision",
            ApiFormat="responses",ClearApiKey=true});
        Check(!(await a.GetFromJsonAsync<AccountLlmSettings>("/api/account/llm"))!.HasApiKey,"Saved keys can be explicitly cleared.");
        await Save(a,new SaveLlmSettingsRequest {EndpointUrl="https://responses.invalid/v1/responses",Model="responses-vision",
            ApiFormat="responses",Enabled=false});
        var calls=upstream.Calls.Count;
        Check(!(await (await a.PostAsync("/api/account/llm/test",null)).Content.ReadFromJsonAsync<LlmConnectionTestResult>())!.Success
            && upstream.Calls.Count==calls,"Disabled settings do not call the provider.");
        await Save(a,new SaveLlmSettingsRequest{EndpointUrl="https://refused.invalid/v1",Model="refused-model",ApiKey="do-not-echo"});
        var failure=(await (await a.PostAsync("/api/account/llm/test",null)).Content.ReadFromJsonAsync<LlmConnectionTestResult>())!;
        Check(!failure.Success && failure.Message.Contains("401") && !failure.Message.Contains("do-not-echo"),
            "Provider failures are actionable without exposing credentials or response bodies.");

        await Save(a,new SaveLlmSettingsRequest{EndpointUrl="https://alpha.invalid/v1",Model="alpha-vision",ApiKey="alpha-secret"});
        using (var nutritionPhoto = Photo())
        {
            var nutritionResult = await a.PostAsync("/api/products/identify-nutrition", nutritionPhoto);
            Check(nutritionResult.IsSuccessStatusCode && (await nutritionResult.Content.ReadFromJsonAsync<NutritionLabelDraft>())!.ToNutrition("400 g").CaloriesPerServing == 150,
                "Nutrition photos use the authenticated model and parse numeric/string serving values.");
        }
        var protectedKey = repository.Documents["a"]["ProtectedApiKey"].DeepClone();
        repository.Documents["b"]["ProtectedApiKey"] = protectedKey;
        Check(!(await (await b.PostAsync("/api/account/llm/test",null)).Content.ReadFromJsonAsync<LlmConnectionTestResult>())!.Success,
            "Encrypted API keys cannot be transplanted between accounts.");
        using (var malformed=JsonDocument.Parse("{\"choices\":[{\"message\":null}]}"))
            Check(AccountLlmClient.ReadText(malformed,"chatCompletions") is null,
                "Malformed provider response shapes are handled without throwing.");
        var html=await a.GetStringAsync("/Admin/Llm");
        Check(html.Contains("OpenAI compatible End Point credentials") && !html.Contains("alpha-secret"),"Admin page shows the same settings without rendering the saved key.");
        var cookies=new CookieContainer();
        using var browser=new HttpClient(new HttpClientHandler{CookieContainer=cookies,AllowAutoRedirect=false}) {BaseAddress=baseAddress};
        browser.DefaultRequestHeaders.Add("X-Test-Account","a");
        html=await browser.GetStringAsync("/Admin/Llm");
        using var modelsMessage = new HttpRequestMessage(HttpMethod.Post, "/api/admin/llm/models")
        { Content = JsonContent.Create(new DiscoverLlmModelsRequest { EndpointUrl = "https://alpha.invalid/v1" }) };
        modelsMessage.Headers.Add("RequestVerificationToken", Token(html));
        var advertised = await browser.SendAsync(modelsMessage);
        Check(advertised.IsSuccessStatusCode && (await advertised.Content.ReadFromJsonAsync<LlmModelsResult>())!.Models.Contains("alpha-vision"),
            "The browser can load models through the authenticated API using its antiforgery token.");
        var form=await Form(browser,"/Admin/Llm?handler=Save",html,new() {
            ["Input.EndpointUrl"]="https://alpha.invalid/v1",["Input.Model"]="web-saved-model",
            ["Input.ApiFormat"]="chatCompletions",["Input.Enabled"]="true"
        });
        Check(form.StatusCode==HttpStatusCode.Redirect && (await a.GetFromJsonAsync<AccountLlmSettings>("/api/admin/llm"))!.Model=="web-saved-model",
            "Website saves configure the server AI endpoint through the administrator API.");
        Check(upstream.Calls.Last().Model == "web-saved-model", "Saving endpoint credentials automatically tests the saved model.");
        var testedPage = await browser.GetStringAsync("/Admin/Llm");
        Check(testedPage.Contains("Connection successful.") && testedPage.Contains("Hello from the fixture model") && !testedPage.Contains("alpha-secret"),
            "The redirected settings page shows the connection test result without exposing the key.");
        Check((await b.GetAsync("/api/admin/llm")).StatusCode == HttpStatusCode.Forbidden, "App users cannot read server AI configuration.");
        Check((await a.GetFromJsonAsync<AccountLlmSettings>("/api/account/llm"))!.Model == "alpha-vision", "Server settings do not replace personal account overrides.");
        Check((await saved.ConnectionAsync("new-person", default))!.Model == "web-saved-model", "App users without overrides use the server AI default.");
        var legacyRepository = new MemoryLlmRepository();
        var legacySettings = new AccountLlmSettingsService(legacyRepository, provider);
        await legacySettings.SaveAsync(LocalUser.AdministratorId, new SaveLlmSettingsRequest { EndpointUrl = "https://legacy.invalid/v1", Model = "legacy-model", ApiKey = "legacy-fixture-secret" }, default);
        Check((await legacySettings.ReadAsync(AccountLlmSettingsService.ServerScope, default)).Model == "legacy-model"
            && (await legacySettings.ConnectionAsync("new-app-user", default))!.ApiKey == "legacy-fixture-secret",
            "Existing administrator credentials migrate into the server default with a correctly protected key.");
        if(preview)
        {
            LlmFixtureAuthentication.Preview = true;
            Console.WriteLine("LLM_PREVIEW_READY "+baseAddress);
            var stop=Environment.GetEnvironmentVariable("PrepperLlmPreviewStop");
            var end=DateTime.UtcNow.AddMinutes(4);
            while(DateTime.UtcNow<end&&(stop is null||!File.Exists(stop)))await Task.Delay(500);
        }
        await app.StopAsync();

        static MultipartFormDataContent Photo()
        {
            var content=new MultipartFormDataContent();
            content.Add(new ByteArrayContent([0x89,0x50,0x4e,0x47,0x0d,0x0a,0x1a,0x0a]),"photo","label.png");
            return content;
        }
        static async Task Save(HttpClient client,SaveLlmSettingsRequest value)
        {
            var result=await client.PutAsJsonAsync("/api/account/llm",value);
            if(!result.IsSuccessStatusCode)throw new Exception("Settings save failed: "+result.StatusCode);
        }
    }
}

internal sealed class MemoryLlmRepository : ILlmSettingsRepository
{
    public ConcurrentDictionary<string,BsonDocument> Documents {get;}=new();
    public Task<BsonDocument?> ReadAsync(string accountId,CancellationToken ct) =>
        Task.FromResult(Documents.TryGetValue(accountId,out var value)?value.DeepClone().AsBsonDocument:null);
    public Task WriteAsync(string accountId,BsonDocument settings,CancellationToken ct)
    {Documents[accountId]=settings.DeepClone().AsBsonDocument;return Task.CompletedTask;}
}
internal sealed class LlmFixtureAuthentication(
    IOptionsMonitor<AuthenticationSchemeOptions> options,ILoggerFactory logger,UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options,logger,encoder)
{
    public static bool Preview;
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var id=Request.Headers["X-Test-Account"].ToString();
        if(string.IsNullOrEmpty(id)&&Preview)id="a";
        if(string.IsNullOrEmpty(id))return Task.FromResult(AuthenticateResult.NoResult());
        var claims=new List<Claim>{new(ClaimTypes.NameIdentifier,id),new(ClaimTypes.Name,"Fixture account")};
        if(id=="a")claims.Add(new(ClaimTypes.Role,"ServerAdministrator"));
        var principal=new ClaimsPrincipal(new ClaimsIdentity(claims,Scheme.Name));
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal,Scheme.Name)));
    }
}
internal sealed class FixtureLlmHttpFactory : IHttpClientFactory
{
    public record Call(Uri Uri,string? Token,string Model,bool HasImage,string Format);
    public List<Call> Calls {get;}=[];
    public HttpClient CreateClient(string name)=>new(new Handler(this));
    private sealed class Handler(FixtureLlmHttpFactory owner) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct)
        {
            if (request.Method == HttpMethod.Get)
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new { data = new[] {
                    new { id = "beta-vision" }, new { id = "alpha-vision" }, new { id = "alpha-vision" } } }) };
            using var body=await request.Content!.ReadFromJsonAsync<JsonDocument>(cancellationToken:ct);
            var format=request.RequestUri!.AbsolutePath.EndsWith("/responses")?"responses":"chatCompletions";
            var parts=format=="responses"?body!.RootElement.GetProperty("input")[0].GetProperty("content"):
                body!.RootElement.GetProperty("messages")[0].GetProperty("content");
            var prompt=parts[0].GetProperty("text").GetString()!;
            var image=parts.GetArrayLength()>1;
            owner.Calls.Add(new(request.RequestUri,request.Headers.Authorization?.Parameter,body.RootElement.GetProperty("model").GetString()!,image,format));
            if(request.RequestUri.Host=="refused.invalid")return new HttpResponseMessage(HttpStatusCode.Unauthorized){Content=new StringContent("do-not-echo")};
            var text=image && prompt.Contains("nutrition information") ? JsonSerializer.Serialize(new { caloriesPerServing = 150, servingsPerItem = "8", servingSize = "50 g", caloriesPer100g = "300", caloriesPer100ml = (string?)null }) : !image?"Hello from the fixture model. Keep food cool and dry.":prompt.Contains("retail label")
                ?JsonSerializer.Serialize(new{name="Fixture beans",brands="Fixture",quantity="400 g",category="Food",barcode="0012345678905"})
                :JsonSerializer.Serialize(new{barcode="0012345678905"});
            if(image&&format=="chatCompletions")text=new string((char)96,3)+"json\n"+text+"\n"+new string((char)96,3);
            object response=format=="responses" ? new{output=new[]{new{content=new[]{new{type="output_text",text}}}}}
                : new{choices=new[]{new{message=new{content=text}}}};
            return new HttpResponseMessage(HttpStatusCode.OK){Content=JsonContent.Create(response)};
        }
    }
}


