using Microsoft.Extensions.Options;
using Microsoft.EntityFrameworkCore;
using TheRipplers.Api.Infrastructure;
using TheRipplers.Api.Modules.Catalog;

namespace TheRipplers.Api.Modules.Store;

public sealed class StoreOptions
{
    public string BrandName { get; set; } = "The Ripplers";
}

public sealed record StoreBootstrap(string BrandName, string Currency, string CountryCode,
    string[] PaymentMethods, bool CatalogPublished, string? LogoUrl);

public static class StoreEndpoints
{
    public static IEndpointRouteBuilder MapStoreEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/v1/store", async (IOptions<StoreOptions> store, RipplersDbContext db, CancellationToken ct) =>
        {
            // An unconfigured setup can show public store metadata. A configured
            // store reports real publication state, never a hardcoded catalog flag.
            var published = !string.IsNullOrWhiteSpace(db.Database.GetConnectionString()) && await db.Products.AsNoTracking()
                .AnyAsync(product => product.Status == PublicationStatus.Active && product.Variants.Any(variant => variant.ArchivedAt == null), ct);
            return new StoreBootstrap(store.Value.BrandName, "PKR", "PK", ["CashOnDelivery"], published, null);
        })
            .AllowAnonymous().WithName("GetStoreBootstrap").WithTags("Store");
        return endpoints;
    }
}
