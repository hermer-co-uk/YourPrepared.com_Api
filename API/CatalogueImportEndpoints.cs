using Microsoft.AspNetCore.Antiforgery;
using PrepperApiModels;

internal static class CatalogueImportEndpoints
{
    public static void MapCatalogueImportEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/admin/catalogue").RequireAuthorization("ServerAdministrator");
        group.MapGet("", (CatalogueImportService imports, HttpResponse response) =>
        {
            response.Headers.CacheControl = "no-store";
            return Results.Ok(imports.Read());
        });
        group.MapPost("/import", async (CatalogueImportRequest request, CatalogueImportService imports,
            IAntiforgery antiforgery, HttpContext context, CancellationToken ct) =>
        {
            // Browser sessions use antiforgery; authenticated mobile clients use bearer tokens.
            if (!context.Request.Headers.Authorization.ToString().StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            {
                try { await antiforgery.ValidateRequestAsync(context); }
                catch (AntiforgeryValidationException) { return Results.BadRequest("A valid antiforgery token is required."); }
            }
            try { return Results.Accepted("/api/admin/catalogue", await imports.QueueAsync(request.DownloadUrl, ct)); }
            catch (ArgumentException error) { return Results.BadRequest(error.Message); }
            catch (InvalidOperationException error) { return Results.Conflict(error.Message); }
        });
    }
}