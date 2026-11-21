using System.ComponentModel.DataAnnotations;

namespace TheRipplers.Api.Modules.Catalog;

public sealed record AdminProductInput(
    string Title, string Slug, string? DescriptionDocument, string? Description,
    PublicationStatus Status, bool IsFeatured, string? SizeGuide, string? Vendor, string? ProductType,
    string? SeoTitle, string? SeoDescription, Guid[] CategoryIds, Guid[] CollectionIds, string[] Tags,
    AdminOptionInput[] Options, AdminVariantInput[] Variants, AdminMediaInput[]? Media = null, ProductAttributeInput[]? Attributes = null);
public sealed record ProductAttributeInput(string Name,string Value);
public sealed record AdminOptionInput(string Name, string[] Values, Dictionary<string, string?>? ColorValues = null);
public sealed record AdminVariantInput(Guid? Id, Dictionary<string, string> Options, string? Sku, string? Barcode,
    decimal Price, decimal? CompareAtPrice, decimal? Cost, bool Taxable, bool TrackInventory, bool Physical,
    decimal? WeightKg, decimal LengthCm, decimal WidthCm, decimal HeightCm, string? CountryOfOrigin, string? HsCode,
    int LowStockThreshold, bool ContinueSellingWhenOutOfStock, Guid? MediaId, AdminStockInput[] Stock);
public sealed record AdminStockInput(Guid LocationId, uint Version, int Available);
public sealed record AdminMediaInput(Guid Id, string AltText, int SortOrder);
public sealed record AdminTaxonomyInput(string Name, string Slug, Guid? ParentId, PublicationStatus Status = PublicationStatus.Draft, bool IsFeatured = false, string Description = "");
public sealed record AdminLocationInput([property: Required, MaxLength(160)] string Name, [property: MaxLength(500)] string? Address);
