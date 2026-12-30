using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using PrepperApiModels;

namespace Prepper;

internal sealed class RemotePrepperApi(Uri address, HttpClient? client = null)
{
    private static readonly HttpClient SharedHttp = new() { Timeout = TimeSpan.FromSeconds(65) };
    private readonly HttpClient Http = client ?? SharedHttp;
    private readonly Uri _baseAddress = new(address.AbsoluteUri.TrimEnd('/') + "/");

    public async Task<PersonalSnapshot> SnapshotAsync()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        using var response = await Http.GetAsync(Url("api/sync"), timeout.Token);
        return await ReadAsync<PersonalSnapshot>(response);
    }

    public async Task<Product?> FindByIdAsync(string id)
    {
        using var response = await Http.GetAsync(Url($"api/products/by-id/{Uri.EscapeDataString(id)}"));
        return response.StatusCode == HttpStatusCode.NotFound ? null : await ReadAsync<Product>(response);
    }

    public async Task<Product?> LookupAsync(string barcode)
    {
        using var response = await Http.GetAsync(Url($"api/products/{Uri.EscapeDataString(barcode)}"));
        if (response.StatusCode != HttpStatusCode.NotFound)
        {
            return await ReadAsync<Product>(response);
        }

        return barcode.StartsWith('0') && ScannedBarcode.FromGtin14(barcode) is { } shorterCode
            ? await LookupAsync(shorterCode)
            : null;
    }

    public Task<Product> CreateProductAsync(CreateProductRequest request) =>
        PostAsync<CreateProductRequest, Product>("api/products", request);

    public Task<StockLot> ReceiveAsync(ReceiveStockRequest request) =>
        PostAsync<ReceiveStockRequest, StockLot>("api/stock/lots", request);

    public Task<StockLot> RemoveAsync(string id, RemoveStockRequest request) =>
        PostAsync<RemoveStockRequest, StockLot>($"api/stock/lots/{Uri.EscapeDataString(id)}/remove", request);

    public Task<LabelProductDraft> IdentifyAsync(FileResult photo) =>
        PostPhotoAsync<LabelProductDraft>("api/products/identify-label", photo);

    public Task<BarcodePhotoDraft> IdentifyBarcodeAsync(FileResult photo) =>
        PostPhotoAsync<BarcodePhotoDraft>("api/products/identify-barcode", photo);

    public Task<BarcodePhotoDraft> IdentifyBarcodeAsync(byte[] photo) =>
        PostPhotoAsync<BarcodePhotoDraft>("api/products/identify-barcode", "barcode-frame.jpg", new ByteArrayContent(photo));

    private async Task<TDraft> PostPhotoAsync<TDraft>(string path, FileResult photo)
    {
        await using var stream = await photo.OpenReadAsync();
        return await PostPhotoAsync<TDraft>(path, photo.FileName, new StreamContent(stream));
    }

    private async Task<TDraft> PostPhotoAsync<TDraft>(string path, string filename, HttpContent photo)
    {
        using var form = new MultipartFormDataContent();
        form.Add(photo, "photo", filename);
        using var response = await Http.PostAsync(Url(path), form);
        return await ReadAsync<TDraft>(response);
    }

    private async Task<TResult> PostAsync<TRequest, TResult>(string path, TRequest request)
    {
        using var response = await Http.PostAsJsonAsync(Url(path), request);
        return await ReadAsync<TResult>(response);
    }

    public Task<NutritionLabelDraft> IdentifyNutritionAsync(byte[] photo) =>
        PostPhotoAsync<NutritionLabelDraft>("api/products/identify-nutrition", "nutrition-label.jpg", new ByteArrayContent(photo));
    public async Task<Product> SaveNutritionAsync(string productId, Nutrition nutrition)
    {
        using var response = await Http.PutAsJsonAsync(Url($"api/products/{Uri.EscapeDataString(productId)}/nutrition"), nutrition);
        return await ReadAsync<Product>(response);
    }
    private Uri Url(string path) => new(_baseAddress, path);

    private static async Task<TResult> ReadAsync<TResult>(HttpResponseMessage response)
    {
        if (response.IsSuccessStatusCode)
        {
            return await response.Content.ReadFromJsonAsync<TResult>()
                ?? throw new PrepperApiException(response.StatusCode, "The API returned an empty response.");
        }

        var message = $"The Prepper API returned HTTP {(int)response.StatusCode}.";
        try
        {
            using var problem = await response.Content.ReadFromJsonAsync<JsonDocument>();
            if (problem?.RootElement.ValueKind == JsonValueKind.String)
            {
                message = problem.RootElement.GetString() ?? message;
            }
            else if (problem?.RootElement.ValueKind == JsonValueKind.Object
                && problem.RootElement.TryGetProperty("title", out var title)
                && title.ValueKind == JsonValueKind.String)
            {
                message = title.GetString() ?? message;
            }
        }
        catch (Exception exception) when (exception is JsonException or NotSupportedException)
        {
            // A proxy or a server error can return a response without a JSON body.
        }

        throw new PrepperApiException(response.StatusCode, message);
    }
}


