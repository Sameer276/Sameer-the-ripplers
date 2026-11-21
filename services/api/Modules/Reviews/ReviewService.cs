using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TheRipplers.Api.Domain;
using TheRipplers.Api.Infrastructure;
using TheRipplers.Api.Modules.Catalog;
using TheRipplers.Api.Modules.Engagement;

namespace TheRipplers.Api.Modules.Reviews;

public sealed class ReviewService(RipplersDbContext db, CatalogObjectStorage storage, CatalogMedia media)
{
    public async Task<ReviewPage> ListAsync(bool admin, string? q, string? status, int page, int pageSize, CancellationToken ct)
    {
        AdminCatalogService.Page(page, pageSize);
        if (q?.Length > 100) throw new DomainException(400, "Search up to 100 characters.");
        if (status is not (null or "" or "Draft" or "Published")) throw new DomainException(400, "Choose Draft or Published.");
        var query = db.CustomerReviews.AsNoTracking().Where(r => admin || r.IsPublished);
        if (!string.IsNullOrWhiteSpace(q)) query = query.Where(r => EF.Functions.ILike(r.CustomerName, "%" + q.Trim() + "%") || EF.Functions.ILike(r.Title, "%" + q.Trim() + "%"));
        if (admin && status is "Draft" or "Published") query = query.Where(r => r.IsPublished == (status == "Published"));
        var total = await query.CountAsync(ct);
        var rows = await query.OrderBy(r => r.DisplayOrder).ThenByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id)
            .Skip((page - 1) * pageSize).Take(pageSize).ToArrayAsync(ct);
        return new(await ProjectAsync(rows, admin, ct), page, pageSize, total, (int)Math.Ceiling(total / (double)pageSize));
    }
    public async Task<ReviewView> GetAsync(Guid id, CancellationToken ct) =>
        (await ProjectAsync([await db.CustomerReviews.AsNoTracking().SingleOrDefaultAsync(r => r.Id == id, ct) ?? throw new DomainException(404, "Review not found.")], true, ct))[0];

    private async Task<ReviewView[]> ProjectAsync(CustomerReview[] rows, bool admin, CancellationToken ct)
    {
        var ids = rows.Where(r => r.ProductId.HasValue).Select(r => r.ProductId!.Value).Distinct().ToArray();
        // Three bounded queries per page; no per-review product or image lookups.
        var products = await db.Products.AsNoTracking().Where(p => ids.Contains(p.Id) &&
            (admin || p.Status == PublicationStatus.Active && p.Variants.Any(v => v.ArchivedAt == null)))
            .Select(p => new { p.Id, p.Title, p.Slug, p.Status }).ToArrayAsync(ct);
        var publicIds = products.Where(p => p.Status == PublicationStatus.Active).Select(p => p.Id).ToArray();
        var images = await CatalogMedia.Candidates(db.ProductMedia.AsNoTracking()).Where(m => publicIds.Contains(m.ProductId))
            .OrderBy(m => m.SortOrder).ThenBy(m => m.Id).Select(m => new
            {
                m.ProductId, Image = new MediaRow { Id = m.Id, Key = m.ObjectKey, Type = m.ContentType, Alt = m.AltText,
                    Width = m.Width, Height = m.Height, Sources = m.Sources.Select(s => new MediaSourceRow(s.ObjectKey, s.ContentType, s.Width, s.Height)).ToList() }
            }).ToArrayAsync(ct);
        return rows.Select(r =>
        {
            var product = products.FirstOrDefault(p => p.Id == r.ProductId);
            var image = images.FirstOrDefault(i => i.ProductId == r.ProductId);
            return new ReviewView(r.Id, admin ? r.Version : 0, r.CustomerName, r.Title, r.Description, r.Rating,
                product?.Id, product is null ? null : new(product.Id, product.Title, product.Slug, image is null ? null : media.Public(image.Image)?.Url),
                r.ReviewDate, r.DisplayOrder, r.IsPublished, r.CreatedAt, r.UpdatedAt,
                r.ImageId.HasValue ? $"/api/v1/{(admin ? "admin/" : "")}reviews/{r.Id}/image?imageId={r.ImageId}&width=320" : null);
        }).ToArray();
    }

    private async Task<CustomerReview> LockAsync(Guid id, HttpContext context, CancellationToken ct)
    {
        var review = await db.CustomerReviews.FromSqlInterpolated($"SELECT r.*, r.xmin FROM ripplers.customer_reviews r WHERE id={id} FOR UPDATE").SingleOrDefaultAsync(ct)
            ?? throw new DomainException(404, "Review not found.");
        AdminCatalogService.CheckVersion(context.Request, review.Version);
        return review;
    }
    public async Task<ReviewView> SaveAsync(Guid? id, ReviewInput input, HttpContext context, CancellationToken ct)
    {
        var review = new CustomerReview { CustomerName = input.CustomerName?.Trim() ?? "", Title = input.Title?.Trim() ?? "",
            Description = input.Description?.Trim() ?? "", Rating = input.Rating, ProductId = input.ProductId,
            ReviewDate = input.ReviewDate, DisplayOrder = input.DisplayOrder, IsPublished = input.IsPublished };
        InputValidation.Validate(review);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (input.ProductId.HasValue && !await db.Products.AnyAsync(p => p.Id == input.ProductId, ct)) throw new DomainException(400, "Choose an existing product or leave the product empty.");
        if (id.HasValue)
        {
            var existing = await LockAsync(id.Value, context, ct);
            existing.CustomerName = review.CustomerName;existing.Title = review.Title;existing.Description = review.Description;
            existing.Rating = review.Rating;existing.ProductId = review.ProductId;existing.ReviewDate = review.ReviewDate;
            existing.DisplayOrder = review.DisplayOrder;existing.IsPublished = review.IsPublished;review = existing;
        }
        else db.CustomerReviews.Add(review);
        Audit(context, id.HasValue ? "Review.Updated" : "Review.Created", review.Id);
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return await GetAsync(review.Id, ct);
    }
    public async Task<ReviewView> PublishAsync(Guid id, bool published, HttpContext context, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);var review = await LockAsync(id, context, ct);
        review.IsPublished = published;db.Entry(review).Property(r => r.UpdatedAt).IsModified = true;
        Audit(context, published ? "Review.Published" : "Review.Unpublished", id);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return await GetAsync(id, ct);
    }
    public async Task DeleteAsync(Guid id, HttpContext context, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);var review = await LockAsync(id, context, ct);
        QueueDelete(review);db.CustomerReviews.Remove(review);Audit(context, "Review.Deleted", id);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
    }
    private void QueueDelete(CustomerReview review)
    {
        var keys = JsonSerializer.Deserialize<MediaSourceRow[]>(review.SourcesJson, ContentService.Json)!.Select(s => s.Key).ToList();
        if (review.OriginalKey is not null) keys.Add(review.OriginalKey);
        if (keys.Count > 0) db.OutboxMessages.Add(new OutboxMessage { Type = "Catalog.MediaDelete", Payload = JsonSerializer.Serialize(keys) });
    }
    public async Task<ReviewView> UploadAsync(Guid id, HttpContext context, CancellationToken ct)
    {
        // Enforce the same bound for chunked bodies before multipart buffering starts.
        var bodyLimit = context.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpMaxRequestBodySizeFeature>();
        if (bodyLimit is { IsReadOnly: false }) bodyLimit.MaxRequestBodySize = 8 * 1024 * 1024 + 65536;
        if (!context.Request.HasFormContentType || context.Request.ContentLength > 8 * 1024 * 1024 + 65536) throw new DomainException(400, "Upload one JPEG, PNG or WebP image up to 8 MiB.");
        var form = await context.Request.ReadFormAsync(ct);if (form.Files.Count != 1) throw new DomainException(400, "Upload one image.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);var review = await LockAsync(id, context, ct);
        await using var stream = form.Files[0].OpenReadStream();var uploaded = await storage.UploadAsync(id, stream, form.Files[0].Length, ct);
        try
        {
            QueueDelete(review);review.ImageId = uploaded.Id;review.OriginalKey = uploaded.ObjectKey;
            review.SourcesJson = JsonSerializer.Serialize(uploaded.Sources.Select(s => new MediaSourceRow(s.ObjectKey, s.ContentType, s.Width, s.Height)), ContentService.Json);
            Audit(context, "Review.ImageUploaded", id);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
        }
        catch
        {
            await tx.RollbackAsync(CancellationToken.None);await tx.DisposeAsync();db.ChangeTracker.Clear();
            db.OutboxMessages.Add(new OutboxMessage { Type = "Catalog.MediaDelete", Payload = JsonSerializer.Serialize(uploaded.Sources.Select(s => s.ObjectKey).Append(uploaded.ObjectKey)) });
            await db.SaveChangesAsync(CancellationToken.None);throw;
        }
        return await GetAsync(id, ct);
    }
    public async Task<ReviewView> RemoveImageAsync(Guid id, HttpContext context, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);var review = await LockAsync(id, context, ct);
        QueueDelete(review);review.ImageId = null;review.OriginalKey = null;review.SourcesJson = "[]";Audit(context, "Review.ImageRemoved", id);
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return await GetAsync(id, ct);
    }
    public async Task<IResult> ImageAsync(Guid id, Guid imageId, bool admin, CancellationToken ct)
    {
        var review = await db.CustomerReviews.AsNoTracking().SingleOrDefaultAsync(r => r.Id == id && r.ImageId == imageId && (admin || r.IsPublished), ct)
            ?? throw new DomainException(404, "Review image not found.");
        var sources = JsonSerializer.Deserialize<MediaSourceRow[]>(review.SourcesJson, ContentService.Json)!;
        var source = sources.MinBy(s => Math.Abs(s.Width - 320)) ?? throw new DomainException(404, "Review image not found.");
        return await storage.ImageAsync(source.Key, ct);
    }
    private void Audit(HttpContext context, string action, Guid id) => CustomerService.Audit(db, AdminCatalogService.Actor(context), action, id, "CustomerReview");
}
