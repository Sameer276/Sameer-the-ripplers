using Microsoft.AspNetCore.Http.Features;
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
        var reviewIds = rows.Select(r => r.Id).ToArray();
        var reviewImages = await db.CustomerReviewImages.AsNoTracking().Where(i => reviewIds.Contains(i.ReviewId)).OrderBy(i => i.DisplayOrder).ThenBy(i => i.Id).ToArrayAsync(ct);
        return rows.Select(r =>
        {
            var product = products.FirstOrDefault(p => p.Id == r.ProductId);
            var image = images.FirstOrDefault(i => i.ProductId == r.ProductId);
            var gallery = reviewImages.Where(i => i.ReviewId == r.Id).Select(i => new ReviewImageView(i.Id,
                $"/api/v1/{(admin ? "admin/" : "")}reviews/{r.Id}/image?imageId={i.Id}&width=640", i.DisplayOrder)).ToArray();
            return new ReviewView(r.Id, admin ? r.Version : 0, r.CustomerName, r.Title, r.Description, r.Rating,
                product?.Id, product is null ? null : new(product.Id, product.Title, product.Slug, image is null ? null : media.Public(image.Image)?.Url),
                r.ReviewDate, r.DisplayOrder, r.IsPublished, r.CreatedAt, r.UpdatedAt,
                gallery.FirstOrDefault()?.ImageUrl, gallery);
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
        var images = await ImagesAsync(id, ct);foreach(var image in images) QueueDelete(image);db.CustomerReviewImages.RemoveRange(images);db.CustomerReviews.Remove(review);Audit(context, "Review.Deleted", id);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
    }
    private Task<CustomerReviewImage[]> ImagesAsync(Guid id, CancellationToken ct) => db.CustomerReviewImages.Where(i => i.ReviewId == id).OrderBy(i => i.DisplayOrder).ThenBy(i => i.Id).ToArrayAsync(ct);
    private void QueueDelete(CustomerReviewImage image)
    {
        var keys = JsonSerializer.Deserialize<MediaSourceRow[]>(image.SourcesJson, ContentService.Json)!.Select(s => s.Key).Append(image.OriginalKey).ToArray();
        db.OutboxMessages.Add(new OutboxMessage { Type = "Catalog.MediaDelete", Payload = JsonSerializer.Serialize(keys) });
    }
    public async Task<ReviewView> UploadAsync(Guid id, HttpContext context, CancellationToken ct, bool append = false, Guid? replaceId = null)
    {
        const long limit = 15 * 1024 * 1024 + 65536;
        var bodyLimit = context.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpMaxRequestBodySizeFeature>();
        if (bodyLimit is { IsReadOnly: false }) bodyLimit.MaxRequestBodySize = limit;
        if (!context.Request.HasFormContentType || context.Request.ContentLength > limit) throw new DomainException(400, "Upload up to 3 JPEG, PNG or WebP photos, maximum 5 MB each.");
        var form = await context.Request.ReadFormAsync(new FormOptions { MultipartBodyLengthLimit = limit }, ct);
        if (form.Files.Count is < 1 or > 3 || ((!append || replaceId.HasValue) && form.Files.Count != 1)) throw new DomainException(400, "Upload 1 to 3 photos; a replacement must contain exactly one photo.");
        if (form.Files.Any(f => f.Length is <= 0 or > 5 * 1024 * 1024)) throw new DomainException(400, "Each review photo must be at most 5 MB.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);var review = await LockAsync(id, context, ct);
        var existing = await ImagesAsync(id, ct);
        var replaced = replaceId.HasValue ? existing.SingleOrDefault(i => i.Id == replaceId) ?? throw new DomainException(404, "Review photo not found.") : !append ? existing.FirstOrDefault() : null;
        if (existing.Length + form.Files.Count - (replaced is null ? 0 : 1) > 3) throw new DomainException(400, "A review can contain a maximum of 3 photos.");
        var uploadedImages = new List<CustomerReviewImage>();
        try
        {
            foreach(var file in form.Files)
            {
                await using var stream = file.OpenReadStream();var uploaded = await storage.UploadAsync(id, stream, file.Length, ct);
                uploadedImages.Add(new CustomerReviewImage { Id = uploaded.Id, ReviewId = id, OriginalKey = uploaded.ObjectKey,
                    DisplayOrder = replaced?.DisplayOrder ?? existing.Length + uploadedImages.Count,
                    SourcesJson = JsonSerializer.Serialize(uploaded.Sources.Select(s => new MediaSourceRow(s.ObjectKey, s.ContentType, s.Width, s.Height)), ContentService.Json) });
            }
            if(replaced is not null){QueueDelete(replaced);db.CustomerReviewImages.Remove(replaced);}
            db.CustomerReviewImages.AddRange(uploadedImages);db.Entry(review).Property(r => r.UpdatedAt).IsModified = true;
            Audit(context, "Review.ImagesUploaded", id);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
        }
        catch
        {
            await tx.RollbackAsync(CancellationToken.None);await tx.DisposeAsync();db.ChangeTracker.Clear();
            foreach(var image in uploadedImages)QueueDelete(image);
            await db.SaveChangesAsync(CancellationToken.None);throw;
        }
        return await GetAsync(id, ct);
    }
    public async Task<ReviewView> RemoveImageAsync(Guid id, HttpContext context, CancellationToken ct, Guid? imageId = null)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);var review = await LockAsync(id, context, ct);
        var images = await ImagesAsync(id, ct);var image = imageId.HasValue ? images.SingleOrDefault(i => i.Id == imageId) ?? throw new DomainException(404, "Review photo not found.") : images.FirstOrDefault();
        if(image is not null){QueueDelete(image);db.CustomerReviewImages.Remove(image);var order=0;foreach(var remaining in images.Where(i=>i.Id!=image.Id))remaining.DisplayOrder=order++;}
        db.Entry(review).Property(r => r.UpdatedAt).IsModified = true;Audit(context, "Review.ImageRemoved", id);
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return await GetAsync(id, ct);
    }
    public async Task<ReviewView> ReorderAsync(Guid id, ReviewImageOrder input, HttpContext context, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);var review = await LockAsync(id, context, ct);var images = await ImagesAsync(id, ct);
        if(input.ImageIds is null || input.ImageIds.Length != images.Length || input.ImageIds.Distinct().Count() != images.Length || input.ImageIds.Any(key=>!images.Any(i=>i.Id==key))) throw new DomainException(400, "Provide every review photo exactly once in the requested order.");
        for(var order=0;order<input.ImageIds.Length;order++)images.Single(i=>i.Id==input.ImageIds[order]).DisplayOrder=order;
        db.Entry(review).Property(r => r.UpdatedAt).IsModified = true;Audit(context, "Review.ImagesReordered", id);
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return await GetAsync(id, ct);
    }
    public async Task<IResult> ImageAsync(Guid id, Guid imageId, bool admin, CancellationToken ct)
    {
        var image = await db.CustomerReviewImages.AsNoTracking().SingleOrDefaultAsync(i => i.ReviewId == id && i.Id == imageId && (admin || i.Review.IsPublished), ct)
            ?? throw new DomainException(404, "Review image not found.");
        var sources = JsonSerializer.Deserialize<MediaSourceRow[]>(image.SourcesJson, ContentService.Json)!;
        var source = sources.MinBy(s => Math.Abs(s.Width - 640)) ?? throw new DomainException(404, "Review image not found.");
        return await storage.ImageAsync(source.Key, ct);
    }
    private void Audit(HttpContext context, string action, Guid id) => CustomerService.Audit(db, AdminCatalogService.Actor(context), action, id, "CustomerReview");
}
