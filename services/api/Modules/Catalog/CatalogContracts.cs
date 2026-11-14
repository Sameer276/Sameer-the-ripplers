using Microsoft.AspNetCore.Mvc;
using TheRipplers.Api.Domain;

namespace TheRipplers.Api.Modules.Catalog;

public sealed class CatalogQuery(string? Q = null, string? Category = null, string? Collection = null,
    [FromQuery(Name = "size")] string[]? Size = null, [FromQuery(Name = "color")] string[]? Color = null,
    decimal? MinPrice = null, decimal? MaxPrice = null, string? Availability = null,
    string Sort = "newest", int Page = 1, int PageSize = 12, bool Featured = false,
    [FromQuery(Name = "slug")] string[]? Slug = null)
{
    public string? Q { get; set; } = Q;
    public string? Category { get; set; } = Category;
    public string? Collection { get; set; } = Collection;
    public string[]? Size { get; set; } = Size;
    public string[]? Color { get; set; } = Color;
    public decimal? MinPrice { get; set; } = MinPrice;
    public decimal? MaxPrice { get; set; } = MaxPrice;
    public string? Availability { get; set; } = Availability;
    public string Sort { get; set; } = Sort;
    public int Page { get; set; } = Page;
    public int PageSize { get; set; } = PageSize;
    public bool Featured { get; set; } = Featured;
    public string[]? Slug { get; set; } = Slug;

    public void Validate()
    {
        Q = Q?.Trim();
        var errors = new Dictionary<string, string[]>();
        if (Q?.Length > 100) errors["q"] = ["Search is limited to 100 characters."];
        if (Slug?.Length > 48 || (Slug ?? []).Any(value => !ValidSlug(value))) errors["slug"] = ["Use up to 48 valid product slugs."];
        foreach (var (key, value) in new[] { ("category", Category), ("collection", Collection) })
            if (value is not null && !ValidSlug(value)) errors[key] = ["Use a valid catalog slug up to 200 characters."];
        if (Size?.Length > 12 || Color?.Length > 12 || (Size ?? []).Concat(Color ?? []).Any(value => string.IsNullOrWhiteSpace(value) || value.Length > 100))
            errors["options"] = ["Use up to 12 nonempty size/color values, each up to 100 characters."];
        if (MinPrice is < 0 or > 9999999999999999.99m || MaxPrice is < 0 or > 9999999999999999.99m || MinPrice > MaxPrice ||
            (MinPrice.HasValue && decimal.Round(MinPrice.Value, 2) != MinPrice) || (MaxPrice.HasValue && decimal.Round(MaxPrice.Value, 2) != MaxPrice))
            errors["price"] = ["Use a valid ordered PKR range with at most two decimal places."];
        if (Availability is not null and not "in-stock" and not "out-of-stock") errors["availability"] = ["Use in-stock or out-of-stock."];
        if (Sort is not "newest" and not "price-asc" and not "price-desc" and not "best-selling" and not "manual" || Sort=="manual"&&Collection is null) errors["sort"] = ["Use newest, price-asc, price-desc or best-selling; manual requires a collection."];
        if (Page is < 1 or > 10000 || PageSize is < 1 or > 48) errors["page"] = ["Use page 1–10000 and pageSize 1–48."];
        if (errors.Count > 0) throw new InputException(errors);
    }
    public static bool ValidSlug(string value) => value.Length is > 0 and <= 200 && System.Text.RegularExpressions.Regex.IsMatch(value, "^[a-z0-9]+(-[a-z0-9]+)*$", System.Text.RegularExpressions.RegexOptions.NonBacktracking);
}

public sealed record ImageSourceDto(string Url, int Width, int Height);
public sealed record CatalogMediaDto(Guid Id, string Url, string Alt, int Width, int Height, ImageSourceDto[] Sources);
public sealed record ColorDto(string Label, string? Hex);
public sealed record CatalogOptionDto(string Name, string Value, string? Color);
public sealed record CatalogVariantDto(Guid Id, decimal Price, decimal? CompareAtPrice, string Currency, bool Available, long? AvailableQuantity, CatalogOptionDto[] Options, Guid? MediaId = null);
public sealed record CatalogCardDto(Guid Id, string Slug, string Title, decimal Price, decimal MaxPrice, decimal? CompareAtPrice, string Currency, bool Available, CatalogMediaDto? Image, ColorDto[] Colors);
public sealed record CategoryDto(Guid Id, string Slug, string Name, Guid? ParentId, int SortOrder);
public sealed record CollectionDto(Guid Id, string Slug, string Name, string Description, bool IsFeatured);
public sealed record CatalogFacets(string[] Sizes, ColorDto[] Colors, decimal? MinPrice, decimal? MaxPrice);
public sealed record CatalogPage(CatalogCardDto[] Items, int Page, int PageSize, int TotalItems, int TotalPages, CatalogFacets Facets);
public sealed record TaxonomyPage<T>(T[] Items, int Page, int PageSize, int TotalItems, int TotalPages);
public sealed record CatalogProductDto(Guid Id, string Slug, string Title, string Description, string? SeoTitle, string? SeoDescription,
    string? SizeGuide, string? Vendor, string? ProductType, string[] Tags, CategoryDto[] Categories,
    CatalogVariantDto[] Variants, CatalogMediaDto[] Media, CatalogCardDto[] Related, string Currency, string? ShippingInformation, string? ReturnPolicy, string? DescriptionHtml = null, ProductAttributeInput[]? Attributes = null);
public sealed record CatalogHomeDto(CatalogCardDto[] NewArrivals, CatalogCardDto[] FeaturedProducts, CategoryDto[] Categories,
    CollectionDto[] FeaturedCollections, CatalogCardDto[] BestSellers, bool PopularitySupported);
