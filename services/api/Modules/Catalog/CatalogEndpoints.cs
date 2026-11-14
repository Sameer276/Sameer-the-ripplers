using Microsoft.AspNetCore.Mvc;

namespace TheRipplers.Api.Modules.Catalog;

public static class CatalogEndpoints
{
    public static IEndpointRouteBuilder MapCatalogEndpoints(this IEndpointRouteBuilder app)
    {
        var catalog = app.MapGroup("/api/v1/catalog").WithTags("Public catalog").AllowAnonymous();
        catalog.AddEndpointFilter(async (context, next) =>
        {
            // Public SSR snapshots may hydrate once. HTTP caches must revalidate
            // every read; the explicit availability endpoint is never stored.
            context.HttpContext.Response.Headers.CacheControl = context.HttpContext.Request.Path.Value?.EndsWith("/availability", StringComparison.Ordinal) == true
                ? "no-store" : "public,max-age=0,must-revalidate";
            return await next(context);
        });
        catalog.MapGet("/products", ([AsParameters] CatalogQuery query, CatalogService service, CancellationToken ct) => service.ListAsync(query, ct));
        catalog.MapGet("/products/{slug}", (string slug, CatalogService service, CancellationToken ct) => service.ProductAsync(slug, ct));
        catalog.MapGet("/products/{slug}/variants", (string slug, CatalogService service, CancellationToken ct) => service.VariantsAsync(slug, ct));
        catalog.MapGet("/products/{slug}/media", (string slug, CatalogService service, CancellationToken ct) => service.MediaAsync(slug, ct));
        catalog.MapGet("/products/{slug}/availability", async (string slug, CatalogService service, CancellationToken ct) =>
            (await service.VariantsAsync(slug, ct)).Select(variant => new { variant.Id, variant.Available, variant.AvailableQuantity }));
        catalog.MapGet("/categories", (CatalogService service, CancellationToken ct, int page = 1, int pageSize = 24, string? parent = null) => service.CategoriesAsync(page, pageSize, ct, parent));
        catalog.MapGet("/categories/{slug}", (string slug, CatalogService service, CancellationToken ct) => service.CategoryAsync(slug, ct));
        catalog.MapGet("/collections", (CatalogService service, CancellationToken ct, int page = 1, int pageSize = 24, bool featured = false) => service.CollectionsAsync(page, pageSize, featured, ct));
        catalog.MapGet("/collections/{slug}", (string slug, CatalogService service, CancellationToken ct) => service.CollectionAsync(slug, ct));
        catalog.MapGet("/home", (CatalogService service, CancellationToken ct) => service.HomeAsync(ct));
        return app;
    }
}
