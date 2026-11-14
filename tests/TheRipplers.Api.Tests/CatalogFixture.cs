using Microsoft.EntityFrameworkCore;
using TheRipplers.Api.Modules.Catalog;
using TheRipplers.Api.Modules.Inventory;

namespace TheRipplers.Api.Tests;

// Explicit test records live only in the fixture's disposable PostgreSQL database.
internal sealed record CatalogFixture(Product First, Product Second, Product Draft, Product Archived, ProductVariant Small, ProductVariant Medium, InventoryLocation Location, Collection Collection, Category Parent)
{
    public static async Task<CatalogFixture> SeedAsync(PostgresFixture fixture)
    {
        await using var db = fixture.OpenDb();
        var parent = new Category { Name = "Test parent", Slug = "test-parent" };
        var child = new Category { Name = "Test child", Slug = "test-child", Parent = parent };
        var collection = new Collection { Name = "Test collection", Slug = "test-collection", Status = PublicationStatus.Active, IsFeatured = true };
        var privateCollection = new Collection { Name = "Private test collection", Slug = "test-private" };
        var first = new Product { Title = "Test cotton study", AttributesJson = Environment.GetEnvironmentVariable("RIPPLERS_PERFORMANCE_FIXTURE")=="1" ? """[{"name":"Fabric","value":"TEST ONLY material fixture; not real product information"},{"name":"Care instructions","value":"TEST ONLY owner verification required"}]""" : "[]", Slug = "test-cotton-study", Description = "Cotton fixture description", SeoTitle = "Cotton fixture SEO", SeoDescription = "Verified fixture metadata", SizeGuide = "Test measurements only: M 40 cm.", Status = PublicationStatus.Active, IsFeatured = true };
        var second = new Product { Title = "Test wool study", Slug = "test-wool-study", Description = "Wool fixture description", Status = PublicationStatus.Active };
        var draft = new Product { Title = "Secret draft fixture", Slug = "test-secret-draft" };
        var archived = new Product { Title = "Archived fixture", Slug = "test-archived", Status = PublicationStatus.Archived };
        var noVariant = new Product { Title = "No variant fixture", Slug = "test-no-variant", Status = PublicationStatus.Active };
        var archivedOnly = new Product { Title = "Archived variants fixture", Slug = "test-archived-only", Status = PublicationStatus.Active };
        var size = new ProductOption { Product = first, Name = "Size" };
        var color = new ProductOption { Product = first, Name = "Color", SortOrder = 1 };
        var small = new ProductOptionValue { ProductId = first.Id, Option = size, Label = "S" };
        var medium = new ProductOptionValue { ProductId = first.Id, Option = size, Label = "M" };
        var black = new ProductOptionValue { ProductId = first.Id, Option = color, Label = "Black", ColorValue = "#101010" };
        var blue = new ProductOptionValue { ProductId = first.Id, Option = color, Label = "Blue", ColorValue = "#345678" };
        var a = new ProductVariant { Product = first, Price = 800, CompareAtPrice = 1000, Cost = 200, Sku = "PRIVATE-FIXTURE-SKU" };
        var b = new ProductVariant { Product = first, Price = 1500 };
        var retired = new ProductVariant { Product = first, Price = 1, ArchivedAt = fixture.Clock.GetUtcNow() };
        var location = new InventoryLocation { Name = "Fixture enabled location" };
        var disabled = new InventoryLocation { Name = "Fixture disabled location", Enabled = false };
        db.AddRange(parent, child, collection, privateCollection, first, second, draft, archived, noVariant, archivedOnly, location, disabled, a, b, retired, small, medium, black, blue);
        foreach (var (variant, value) in new[] { (a, small), (a, black), (b, medium), (b, blue) })
            db.VariantOptionValues.Add(new VariantOptionValue { ProductId = first.Id, Variant = variant, OptionId = value.Option.Id, OptionValue = value });
        db.ProductVariants.AddRange(new ProductVariant { Product = second, Price = 2000, TrackInventory = false }, new ProductVariant { Product = draft, Price = 1 },
            new ProductVariant { Product = archived, Price = 1 }, new ProductVariant { Product = archivedOnly, Price = 1, ArchivedAt = fixture.Clock.GetUtcNow() });
        db.InventoryBalances.AddRange(new InventoryBalance { Variant = a, Location = location, OnHand = 3, Reserved = 1 }, new InventoryBalance { Variant = b, Location = location, OnHand = 2, Reserved = 2 }, new InventoryBalance { Variant = b, Location = disabled, OnHand = 100 });
        db.ProductCategories.AddRange(new ProductCategory { Product = first, Category = child }, new ProductCategory { Product = second, Category = child }, new ProductCategory { Product = draft, Category = child });
        db.ProductCollections.AddRange(new ProductCollection { Product = first, Collection = collection }, new ProductCollection { Product = draft, Collection = collection }, new ProductCollection { Product = second, Collection = privateCollection });
        var image = new ProductMedia { Product = first, ObjectKey = "private/originals/fixture.jpg", ContentType = "image/jpeg", Width = 2400, Height = 3200, SizeBytes = 10000, AltText = "Test image fixture" };
        image.Sources.AddRange([
            new ProductMediaSource { ObjectKey = "public/catalog/fixture-640.webp", ContentType = "image/webp", Width = 640, Height = 427, SizeBytes = 16912 },
            new ProductMediaSource { ObjectKey = "public/catalog/fixture-1024.webp", ContentType = "image/webp", Width = 1024, Height = 683, SizeBytes = 44922 },
            new ProductMediaSource { ObjectKey = "public/catalog/fixture-1536.webp", ContentType = "image/webp", Width = 1536, Height = 1024, SizeBytes = 106958 }
        ]);
        db.ProductMedia.Add(image);
        db.ProductMedia.Add(new ProductMedia { Product = first, ObjectKey = "private/originals/not-published.jpg", ContentType = "image/jpeg", Width = 800, Height = 800, SizeBytes = 1000, SortOrder = -1 });
        db.ProductMedia.Add(new ProductMedia { Product = first, ObjectKey = "public/catalog/../private.jpg", ContentType = "image/jpeg", Width = 800, Height = 800, SizeBytes = 1000, SortOrder = 1 });
        await db.SaveChangesAsync();
        fixture.Clock.Advance(TimeSpan.FromMinutes(1));
        second.Title = "Test wool study, newest";
        // CreatedAt is immutable through EF; explicitly model a later publication fixture.
        await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE ripplers.products SET created_at = {fixture.Clock.GetUtcNow()} WHERE id = {second.Id}");
        return new(first, second, draft, archived, a, b, location, collection, parent);
    }
}
