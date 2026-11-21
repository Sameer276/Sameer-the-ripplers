using System.ComponentModel.DataAnnotations;
using TheRipplers.Api.Domain;
using TheRipplers.Api.Modules.Catalog;

namespace TheRipplers.Api.Modules.Reviews;

public sealed class CustomerReview : Entity
{
    [Required, MaxLength(100)] public string CustomerName { get; set; } = "";
    [Required, MaxLength(150)] public string Title { get; set; } = "";
    [Required, MaxLength(2000)] public string Description { get; set; } = "";
    [Range(1, 5)] public int Rating { get; set; }
    public Guid? ProductId { get; set; }
    public Product? Product { get; set; }
    public DateOnly? ReviewDate { get; set; }
    [Range(0, 1_000_000)] public int DisplayOrder { get; set; }
    public bool IsPublished { get; set; }
    public Guid? ImageId { get; set; }
    [MaxLength(500)] public string? OriginalKey { get; set; }
    public string SourcesJson { get; set; } = "[]";
}

public sealed record ReviewInput(string CustomerName, string Title, string Description, int Rating,
    Guid? ProductId = null, DateOnly? ReviewDate = null, int DisplayOrder = 0, bool IsPublished = false);
public sealed record ReviewPublishInput(bool IsPublished);
public sealed record ReviewProduct(Guid Id, string Name, string Slug, string? ImageUrl);
public sealed record ReviewView(Guid Id, long Version, string CustomerName, string Title, string Description,
    int Rating, Guid? ProductId, ReviewProduct? Product, DateOnly? ReviewDate, int DisplayOrder, bool IsPublished,
    DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, string? ImageUrl);
public sealed record ReviewPage(ReviewView[] Items, int Page, int PageSize, int TotalItems, int TotalPages);
