using System.Net.Http.Headers;
using System.Text.Json;
using PrepperApiModels;

internal sealed class AccountLlmClient(AccountLlmSettingsService settings, IHttpClientFactory clients)
{
    public async Task<LlmConnectionTestResult> TestAsync(string accountId, CancellationToken ct)
    {
        var configured = await settings.EffectiveAsync(accountId, ct);
        var requestUrl = configured.Configured
            ? AccountLlmSettingsService.RequestUri(configured.EndpointUrl, configured.ApiFormat).AbsoluteUri : null;
        try
        {
            var prompt = $"Say hello to the YourPrepared.com user in one short sentence, then give one practical food-storage tip. The current UTC date is {DateTimeOffset.UtcNow:yyyy-MM-dd}. Do not claim to have inspected their stock.";
            var reply = await SendAsync(accountId, prompt, null, ct, connectionTest: true);
            return new(!string.IsNullOrWhiteSpace(reply), string.IsNullOrWhiteSpace(reply)
                ? "The model returned no text." : "The model answered successfully. Image support is checked when identifying a photo.")
            { Reply = reply, Model = configured.Model, RequestUrl = requestUrl };
        }
        catch (LlmRequestException exception)
        { return new(false, exception.Message) { Model = configured.Model, RequestUrl = requestUrl }; }
    }
    public async Task<LlmModelsResult> ListModelsAsync(string accountId, DiscoverLlmModelsRequest request, CancellationToken ct)
    {
        try
        {
            var connection = await settings.ModelsConnectionAsync(accountId, request, ct);
            using var message = new HttpRequestMessage(HttpMethod.Get, connection.Endpoint);
            if (connection.ApiKey is not null) message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", connection.ApiKey);
            using var client = clients.CreateClient("labels");
            using var response = await client.SendAsync(message, ct);
            if (!response.IsSuccessStatusCode)
                return new(false, $"Model discovery returned HTTP {(int)response.StatusCode}. Check the endpoint and API key, or enter the model name manually if this provider does not support /models.", []);
            using var json = await response.Content.ReadFromJsonAsync<JsonDocument>(cancellationToken: ct);
            if (json?.RootElement.ValueKind != JsonValueKind.Object
                || !json.RootElement.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Array)
                return new(false, "The endpoint did not return an OpenAI-compatible model list. Enter the model name manually.", []);
            var models = data.EnumerateArray().Where(item => item.ValueKind == JsonValueKind.Object
                && item.TryGetProperty("id", out var id) && id.ValueKind == JsonValueKind.String)
                .Select(item => item.GetProperty("id").GetString()!).Where(id => !string.IsNullOrWhiteSpace(id))
                .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).Take(1000).ToArray();
            return new(true, models.Length == 0 ? "No models were advertised. Install a model or enter its name manually."
                : $"Found {models.Length} models. Choose one below, or enter a model name manually.", models);
        }
        catch (System.Security.Cryptography.CryptographicException) { return new(false, "Re-enter the API key before loading models.", []); }
        catch (HttpRequestException) { return new(false, "Could not reach the model-list endpoint. Check its address and availability.", []); }
        catch (JsonException) { return new(false, "The model list was unreadable. Enter the model name manually.", []); }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        { return new(false, "Loading models timed out. Try again or enter the model name manually.", []); }
    }
    public async Task<string?> SendAsync(string accountId, string instructions, string? photoUrl, CancellationToken ct, bool connectionTest = false)
    {
        LlmConnection? connection;
        try { connection = await settings.ConnectionAsync(accountId, ct); }
        catch (System.Security.Cryptography.CryptographicException)
        { throw new LlmRequestException(503, "The saved API key could not be read. Re-enter it in your AI settings."); }
        if (connection is null) throw new LlmRequestException(503, "Configure and enable AI settings for your account first.");

        object payload;
        if (connection.ApiFormat == "responses")
        {
            var content = new List<object> { new { type = "input_text", text = instructions } };
            if (photoUrl is not null) content.Add(new { type = "input_image", image_url = photoUrl });
            payload = new { model = connection.Model, store = false, max_output_tokens = 512,
                input = new[] { new { role = "user", content } } };
        }
        else
        {
            var content = new List<object> { new { type = "text", text = instructions } };
            if (photoUrl is not null) content.Add(new { type = "image_url", image_url = new { url = photoUrl } });
            payload = new { model = connection.Model, max_tokens = 512,
                messages = new[] { new { role = "user", content } } };
        }
        using var message = new HttpRequestMessage(HttpMethod.Post, connection.Endpoint)
            { Content = JsonContent.Create(payload) };
        if (connection.ApiKey is not null) message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", connection.ApiKey);
        try
        {
            using var client = clients.CreateClient(connectionTest ? "llm-test" : "labels");
            using var response = await client.SendAsync(message, ct);
            if (!response.IsSuccessStatusCode)
                throw new LlmRequestException(502, response.StatusCode == System.Net.HttpStatusCode.NotFound
                    ? "The model request returned HTTP 404. Check the selected API format and exact installed model name (use ollama list for Ollama). The request URL and model are shown below."
                    : $"The AI endpoint returned HTTP {(int)response.StatusCode}. Check the endpoint, model and API key.");
            using var json = await response.Content.ReadFromJsonAsync<JsonDocument>(cancellationToken: ct);
            return ReadText(json, connection.ApiFormat);
        }
        catch (HttpRequestException) { throw new LlmRequestException(502, "Could not reach the AI endpoint. Check its address and availability."); }
        catch (JsonException) { throw new LlmRequestException(502, "The AI endpoint returned an unreadable response."); }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        { throw new LlmRequestException(504, "The AI endpoint did not respond in time."); }
    }

    internal static string? ReadText(JsonDocument? json, string format)
    {
        if (json?.RootElement.ValueKind != JsonValueKind.Object) return null;
        if (format == "chatCompletions")
        {
            if (!json.RootElement.TryGetProperty("choices", out var choices) || choices.ValueKind != JsonValueKind.Array
                || choices.GetArrayLength() == 0 || choices[0].ValueKind != JsonValueKind.Object || !choices[0].TryGetProperty("message", out var message) || message.ValueKind != JsonValueKind.Object
                || !message.TryGetProperty("content", out var content)) return null;
            if (content.ValueKind == JsonValueKind.String) return content.GetString();
            return TextParts(content, "text");
        }
        if (!json.RootElement.TryGetProperty("output", out var output) || output.ValueKind != JsonValueKind.Array) return null;
        var parts = output.EnumerateArray().Where(item => item.ValueKind == JsonValueKind.Object && item.TryGetProperty("content", out _))
            .Select(item => TextParts(item.GetProperty("content"), "output_text")).Where(text => text is not null);
        return string.Join("", parts);
    }

    private static string? TextParts(JsonElement content, string type)
    {
        if (content.ValueKind != JsonValueKind.Array) return null;
        return string.Join("", content.EnumerateArray().Where(item => item.ValueKind == JsonValueKind.Object
            && item.TryGetProperty("type", out var kind) && kind.ValueKind == JsonValueKind.String && kind.GetString() == type
            && item.TryGetProperty("text", out var text) && text.ValueKind == JsonValueKind.String)
            .Select(item => item.GetProperty("text").GetString()));
    }
}

internal sealed class LlmRequestException(int statusCode, string message) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}

