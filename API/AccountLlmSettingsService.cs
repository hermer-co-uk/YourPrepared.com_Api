using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.DataProtection;
using MongoDB.Bson;
using PrepperApiModels;

internal sealed class AccountLlmSettingsService(ILlmSettingsRepository repository, IDataProtectionProvider protection)
{
    public const string ServerScope = "server-default";
    private async Task<BsonDocument?> ReadDocumentAsync(string accountId, CancellationToken ct)
    {
        var current = await repository.ReadAsync(accountId, ct);
        if (current is not null || accountId != ServerScope) return current;
        // Preserve the existing administrator endpoint when separating server and app accounts.
        var legacy = await repository.ReadAsync(LocalUser.AdministratorId, ct);
        if (legacy is null) return null;
        var migrated = legacy.DeepClone().AsBsonDocument;
        migrated["_id"] = ServerScope;
        var secret = migrated.GetValue("ProtectedApiKey", BsonNull.Value);
        if (!secret.IsBsonNull) migrated["ProtectedApiKey"] = Protector(ServerScope).Protect(Protector(LocalUser.AdministratorId).Unprotect(secret.AsString));
        await repository.WriteAsync(ServerScope, migrated, ct);
        return migrated;
    }
    public async Task<AccountLlmSettings> EffectiveAsync(string accountId, CancellationToken ct)
    {
        var value = await ReadDocumentAsync(accountId, ct);
        if (value is null && accountId != ServerScope) value = await ReadDocumentAsync(ServerScope, ct);
        return value is null ? new("", "", "chatCompletions", false, false) : Describe(value);
    }
    private IDataProtector Protector(string accountId) => protection.CreateProtector("Prepper.AccountLlm.ApiKey.v1", accountId);

    public async Task<AccountLlmSettings> ReadAsync(string accountId, CancellationToken ct)
    {
        var settings = await ReadDocumentAsync(accountId, ct);
        return settings is null ? new("", "", "chatCompletions", false, false) : Describe(settings);
    }

    public async Task<AccountLlmSettings> SaveAsync(string accountId, SaveLlmSettingsRequest request, CancellationToken ct)
    {
        if (!Validator.TryValidateObject(request, new ValidationContext(request), [], true)
            || string.IsNullOrWhiteSpace(request.Model))
            throw new ArgumentException("Provide a valid endpoint, model name and API format.");
        if (request.ClearApiKey && !string.IsNullOrWhiteSpace(request.ApiKey))
            throw new ArgumentException("Enter a replacement key or select clear key, rather than both.");
        if (request.ApiKey?.Any(char.IsControl) == true)
            throw new ArgumentException("The API key must not contain line breaks or control characters.");

        var endpoint = RequestUri(request.EndpointUrl, request.ApiFormat);
        var current = await ReadDocumentAsync(accountId, ct);
        var sameEndpoint = current is not null
            && RequestUri(current["EndpointUrl"].AsString, current["ApiFormat"].AsString) == endpoint;
        var encrypted = !string.IsNullOrWhiteSpace(request.ApiKey)
            ? Protector(accountId).Protect(request.ApiKey.Trim())
            : !request.ClearApiKey && sameEndpoint ? current!.GetValue("ProtectedApiKey", BsonNull.Value) : BsonNull.Value;
        var document = new BsonDocument
        {
            { "_id", accountId }, { "EndpointUrl", request.EndpointUrl.Trim().TrimEnd('/') },
            { "Model", request.Model.Trim() }, { "ApiFormat", request.ApiFormat },
            { "ProtectedApiKey", encrypted }, { "Enabled", request.Enabled }, { "UpdatedAtUtc", DateTime.UtcNow }
        };
        await repository.WriteAsync(accountId, document, ct);
        return Describe(document);
    }

    public async Task<LlmConnection?> ConnectionAsync(string accountId, CancellationToken ct)
    {
        var document = await ReadDocumentAsync(accountId, ct);
        if (document is null && accountId != ServerScope)
        { accountId = ServerScope; document = await ReadDocumentAsync(accountId, ct); }
        if (document is null || !document["Enabled"].AsBoolean) return null;
        var secret = document.GetValue("ProtectedApiKey", BsonNull.Value);
        var key = secret.IsBsonNull ? null : Protector(accountId).Unprotect(secret.AsString);
        return new LlmConnection(RequestUri(document["EndpointUrl"].AsString, document["ApiFormat"].AsString),
            document["Model"].AsString, document["ApiFormat"].AsString, key);
    }

    public async Task<LlmConnection> ModelsConnectionAsync(string accountId, DiscoverLlmModelsRequest request, CancellationToken ct)
    {
        if (!Validator.TryValidateObject(request, new ValidationContext(request), [], true)
            || request.ApiKey?.Any(char.IsControl) == true)
            throw new ArgumentException("Provide a valid endpoint URL and API format.");
        var endpoint = ModelsUri(request.EndpointUrl, request.ApiFormat);
        var current = await ReadDocumentAsync(accountId, ct);
        string? key = string.IsNullOrWhiteSpace(request.ApiKey) ? null : request.ApiKey.Trim();
        if (key is null && !request.ClearApiKey && current is not null
            && ModelsUri(current["EndpointUrl"].AsString, current["ApiFormat"].AsString) == endpoint)
        {
            var protectedKey = current.GetValue("ProtectedApiKey", BsonNull.Value);
            if (!protectedKey.IsBsonNull) key = Protector(accountId).Unprotect(protectedKey.AsString);
        }
        return new LlmConnection(endpoint, "", request.ApiFormat, key);
    }

    internal static Uri ModelsUri(string endpoint, string format)
    {
        var completion = RequestUri(endpoint, format);
        var suffix = format == "responses" ? "/responses" : "/chat/completions";
        return new UriBuilder(completion) { Path = completion.AbsolutePath[..^suffix.Length] + "/models" }.Uri;
    }
    internal static Uri RequestUri(string endpointUrl, string format)
    {
        if (!Uri.TryCreate(endpointUrl?.Trim(), UriKind.Absolute, out var uri)
            || uri.Scheme is not ("http" or "https") || !string.IsNullOrEmpty(uri.UserInfo)
            || !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment))
            throw new ArgumentException("Use an HTTP or HTTPS base URL without credentials, query parameters or a fragment.");
        var path = uri.AbsolutePath.TrimEnd('/');
        var suffix = format == "responses" ? "/responses" : "/chat/completions";
        if (path.EndsWith("/responses", StringComparison.OrdinalIgnoreCase)
            || path.EndsWith("/chat/completions", StringComparison.OrdinalIgnoreCase))
        {
            if (!path.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("The full endpoint URL does not match the selected API format.");
        }
        else path = (path.Length == 0 ? "/v1" : path) + suffix;
        return new UriBuilder(uri) { Path = path }.Uri;
    }

    private static AccountLlmSettings Describe(BsonDocument value) => new(
        value["EndpointUrl"].AsString, value["Model"].AsString, value["ApiFormat"].AsString,
        !value.GetValue("ProtectedApiKey", BsonNull.Value).IsBsonNull, value["Enabled"].AsBoolean);
}

internal sealed record LlmConnection(Uri Endpoint, string Model, string ApiFormat, string? ApiKey);
