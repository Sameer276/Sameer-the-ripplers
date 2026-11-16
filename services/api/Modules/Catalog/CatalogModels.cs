using System.ComponentModel.DataAnnotations;
using TheRipplers.Api.Domain;

namespace TheRipplers.Api.Modules.Catalog;

public enum PublicationStatus { Draft, Active, Archived }

public sealed class Product : Entity
{
    [Required, MaxLength(200)] public string Title { get; set; } = "";
    [Required, MaxLength(200), RegularExpression("^[a-z0-9]+(-[a-z0-9]+)*$")] public string Slug { get; set; } = "";
    // Searchable plain text derived from the validated editor document.
    [MaxLength(50000)] public string Description { get; set; } = "";
    public string? DescriptionDocument { get; set; }
    public string AttributesJson { get; set; } = "[]";
    public PublicationStatus Status { get; set; } = PublicationStatus.Draft;
    public bool IsFeatured { get; set; }
    [MaxLength(10000)] public string? SizeGuide { get; set; }
    public Guid? VendorId { get; set; }
    public Vendor? Vendor { get; set; }
    public Guid? ProductTypeId { get; set; }
    public ProductType? ProductType { get; set; }
    [MaxLength(70)] public string? SeoTitle { get; set; }
    [MaxLength(320)] public string? SeoDescription { get; set; }
    public List<ProductVariant> Variants { get; set; } = [];
    public List<ProductOption> Options { get; set; } = [];
}

public sealed class Vendor : Entity
{
    [Required, MaxLength(120)] public string Name { get; set; } = "";
}
public sealed class ProductType : Entity
{
    [Required, MaxLength(120)] public string Name { get; set; } = "";
}
public sealed class Category : Entity
{
    [Required, MaxLength(120)] public string Name { get; set; } = "";
    [Required, MaxLength(200), RegularExpression("^[a-z0-9]+(-[a-z0-9]+)*$")] public string Slug { get; set; } = "";
    public Guid? ParentId { get; set; }
    public Category? Parent { get; set; }
    public int SortOrder { get; set; }
}
public sealed class Collection : Entity
{
    [Required, MaxLength(120)] public string Name { get; set; } = "";
    [Required, MaxLength(200), RegularExpression("^[a-z0-9]+(-[a-z0-9]+)*$")] public string Slug { get; set; } = "";
    [MaxLength(10000)] public string Description { get; set; } = "";
    public PublicationStatus Status { get; set; } = PublicationStatus.Draft;
    public bool IsFeatured { get; set; }
}
public sealed class ProductCategory
{
    public Guid ProductId { get; set; }
    public Product Product { get; set; } = null!;
    public Guid CategoryId { get; set; }
    public Category Category { get; set; } = null!;
}
public sealed class ProductCollection
{
    public Guid ProductId { get; set; }
    public Product Product { get; set; } = null!;
    public Guid CollectionId { get; set; }
    public Collection Collection { get; set; } = null!;
    public int SortOrder { get; set; }
}
public sealed class ProductVariant : Entity
{
    public Guid ProductId { get; set; }
    public Product Product { get; set; } = null!;
    [MaxLength(100)] public string? Sku { get; set; }
    [MaxLength(100)] public string? Barcode { get; set; }
    [Required, MaxLength(3)] public string Currency { get; set; } = "PKR";
    [Range(typeof(decimal), "0", "9999999999999999.99")] public decimal Price { get; set; }
    public decimal? CompareAtPrice { get; set; }
    public decimal? Cost { get; set; }
    public bool Taxable { get; set; }
    public bool TrackInventory { get; set; } = true;
    public bool Physical { get; set; } = true;
    public decimal? WeightKg { get; set; } = 0;
    public decimal LengthCm { get; set; }
    public decimal WidthCm { get; set; }
    public decimal HeightCm { get; set; }
    [MaxLength(2)] public string? CountryOfOrigin { get; set; }
    [MaxLength(20)] public string? HsCode { get; set; }
    public DateTimeOffset? ArchivedAt { get; set; }
    [MaxLength(64)] public string? OptionSignature { get; set; }
    [Range(0, 1000000)] public int LowStockThreshold { get; set; }
    public bool ContinueSellingWhenOutOfStock { get; set; }
    public Guid? MediaId { get; set; }
    public List<VariantOptionValue> OptionValues { get; set; } = [];
}
public sealed class ProductOption : Entity
{
    public bool IsActive { get; set; } = true;
    public Guid ProductId { get; set; }
    public Product Product { get; set; } = null!;
    [Required, MaxLength(80)] public string Name { get; set; } = "";
    public int SortOrder { get; set; }
    public List<ProductOptionValue> Values { get; set; } = [];
}
public sealed class ProductOptionValue : Entity
{
    public bool IsActive { get; set; } = true;
    public Guid ProductId { get; set; }
    public Guid OptionId { get; set; }
    public ProductOption Option { get; set; } = null!;
    [Required, MaxLength(100)] public string Label { get; set; } = "";
    [MaxLength(7), RegularExpression("^#[0-9a-fA-F]{6}$")] public string? ColorValue { get; set; }
    public int SortOrder { get; set; }
}
public sealed class VariantOptionValue
{
    public Guid ProductId { get; set; }
    public Guid VariantId { get; set; }
    public ProductVariant Variant { get; set; } = null!;
    public Guid OptionId { get; set; }
    public Guid OptionValueId { get; set; }
    public ProductOptionValue OptionValue { get; set; } = null!;
}
public sealed class Tag : Entity
{
    [Required, MaxLength(100)] public string Name { get; set; } = "";
}
public sealed class ProductTag
{
    public Guid ProductId { get; set; }
    public Product Product { get; set; } = null!;
    public Guid TagId { get; set; }
    public Tag Tag { get; set; } = null!;
}
public sealed class ProductMedia : Entity
{
    public Guid ProductId { get; set; }
    public Product Product { get; set; } = null!;
    [Required, MaxLength(500)] public string ObjectKey { get; set; } = "";
    [Required, MaxLength(100)] public string ContentType { get; set; } = "";
    [MaxLength(300)] public string AltText { get; set; } = "";
    public long SizeBytes { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    public int SortOrder { get; set; }
    public List<ProductMediaSource> Sources { get; set; } = [];
}

// Only explicitly published image derivatives are returned by the public catalog.
public sealed class ProductMediaSource : Entity
{
    public Guid MediaId { get; set; }
    public ProductMedia Media { get; set; } = null!;
    [Required, MaxLength(500)] public string ObjectKey { get; set; } = "";
    [Required, MaxLength(100)] public string ContentType { get; set; } = "";
    public int Width { get; set; }
    public int Height { get; set; }
    public long SizeBytes { get; set; }
}
