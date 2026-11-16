using Microsoft.EntityFrameworkCore;
using TheRipplers.Api.Domain;
using TheRipplers.Api.Infrastructure;
using TheRipplers.Api.Modules.Identity;
using TheRipplers.Api.Modules.Inventory;

namespace TheRipplers.Api.Modules.Catalog;

public static class AdminCatalogEndpoints
{
    public static void MapAdminCatalogEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/v1/admin/catalog").WithTags("Admin catalog").RequireAuthorization("CatalogWrite").AddEndpointFilter<HttpsFilter>().AddEndpointFilter<UnsafeCsrfFilter>();
        group.AddEndpointFilter(async(c,next)=>{c.HttpContext.Response.Headers.CacheControl="no-store";return await next(c);});
        group.MapCollectionOrdering();
        group.MapPost("/products/{id:guid}/unpublish",async(Guid id,HttpContext c,AdminCatalogService service,CancellationToken ct)=>{await service.SetStatusAsync(id,PublicationStatus.Draft,c.Request,AdminCatalogService.Actor(c),ct);return View(c,await service.GetAsync(id,ct));});
        group.MapGet("/products/{id:guid}/media/{mediaId:guid}/original",async(Guid id,Guid mediaId,HttpContext c,RipplersDbContext db,CatalogObjectStorage storage,CancellationToken ct)=>{var key=await db.ProductMedia.Where(m=>m.ProductId==id&&m.Id==mediaId).Select(m=>m.ObjectKey).SingleOrDefaultAsync(ct)??throw new DomainException(404,"Image not found.");c.Response.Headers.XContentTypeOptions="nosniff";return await storage.OriginalAsync(key,mediaId,ct);});
        group.MapGet("/products", (string? q, string? status, Guid? category, string? availability, int? page, int? pageSize, bool? needsReview, AdminCatalogService service, CancellationToken ct) => service.ListAsync(q, status, category, availability, page ?? 1, pageSize ?? 20, ct,needsReview));
        group.MapGet("/products/{id:guid}", async (Guid id, HttpContext context, AdminCatalogService service, CancellationToken ct) => View(context, await service.GetAsync(id, ct)));
        group.MapPost("/products", async (AdminProductInput input, HttpContext context, AdminCatalogService service, CancellationToken ct) => View(context, await service.SaveAsync(null, input, context.Request, AdminCatalogService.Actor(context), ct)));
        group.MapPut("/products/{id:guid}", async (Guid id, AdminProductInput input, HttpContext context, AdminCatalogService service, CancellationToken ct) => View(context, await service.SaveAsync(id, input, context.Request, AdminCatalogService.Actor(context), ct)));
        group.MapPost("/products/{id:guid}/publish", async (Guid id, HttpContext c, AdminCatalogService service, CancellationToken ct) => { await service.SetStatusAsync(id, PublicationStatus.Active, c.Request, AdminCatalogService.Actor(c), ct); return View(c, await service.GetAsync(id, ct)); });
        group.MapPost("/products/{id:guid}/archive", async (Guid id, HttpContext c, AdminCatalogService service, CancellationToken ct) => { await service.SetStatusAsync(id, PublicationStatus.Archived, c.Request, AdminCatalogService.Actor(c), ct); return View(c, await service.GetAsync(id, ct)); });
        group.MapDelete("/products/{id:guid}", async (Guid id, string confirmation, HttpContext c, AdminCatalogService service, CancellationToken ct) => { await service.DeleteAsync(id, confirmation, c.Request, AdminCatalogService.Actor(c), ct); return Results.NoContent(); });
        group.MapPost("/products/{id:guid}/duplicate", DuplicateAsync);
        group.MapPost("/products/{id:guid}/media", UploadAsync).WithMetadata(new Microsoft.AspNetCore.Http.Features.FormOptions { MultipartBodyLengthLimit = 8 * 1024 * 1024 + 65536 });
        group.MapPut("/products/{id:guid}/media", async (Guid id, AdminMediaInput[] input, HttpContext c, AdminCatalogService service, RipplersDbContext db, CancellationToken ct) =>
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct); await service.LockAsync(id, c.Request, ct);
            var media = await db.ProductMedia.Where(m => m.ProductId == id).ToArrayAsync(ct);
            if (input is null || input.Length != media.Length || input.Select(m => m.Id).Distinct().Count() != media.Length || input.Any(i => i.AltText is null || i.AltText.Length > 300 || i.SortOrder < 0 || !media.Any(m => m.Id == i.Id)) || input.Select(m => m.SortOrder).Distinct().Count() != input.Length) throw new DomainException(400, "Supply each image once, unique ordering and alt text up to 300 characters.");
            foreach (var item in input) { var image = media.Single(m => m.Id == item.Id); image.AltText = item.AltText; image.SortOrder = item.SortOrder; }
            service.Audit(AdminCatalogService.Actor(c), "MediaUpdated", id); await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return View(c, await service.GetAsync(id, ct));
        });
        group.MapDelete("/products/{id:guid}/media/{mediaId:guid}", async (Guid id, Guid mediaId, HttpContext c, AdminCatalogService service, RipplersDbContext db, CancellationToken ct) =>
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct); await service.LockAsync(id, c.Request, ct);
            var media = await db.ProductMedia.Include(m => m.Sources).SingleOrDefaultAsync(m => m.ProductId == id && m.Id == mediaId, ct) ?? throw new DomainException(404, "Image not found.");
            await db.ProductVariants.Where(v => v.ProductId == id && v.MediaId == mediaId).ExecuteUpdateAsync(s => s.SetProperty(v => v.MediaId, (Guid?)null), ct);
            service.QueueDelete(media.Sources.Select(s => s.ObjectKey).Append(media.ObjectKey).ToArray()); db.ProductMediaSources.RemoveRange(media.Sources); db.ProductMedia.Remove(media);
            service.Audit(AdminCatalogService.Actor(c), "MediaRemoved", id); await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return View(c, await service.GetAsync(id, ct));
        });
        group.MapGet("/products/{id:guid}/media/{mediaId:guid}/image", async (Guid id, Guid mediaId, RipplersDbContext db, CatalogObjectStorage storage, CancellationToken ct) =>
        {
            var key = await db.ProductMediaSources.Where(s => s.MediaId == mediaId && s.Media.ProductId == id).OrderBy(s => s.Width < 640).ThenBy(s => s.Width).Select(s => s.ObjectKey).FirstOrDefaultAsync(ct) ?? throw new DomainException(404, "Image derivative not found.");
            return await storage.ImageAsync(key, ct);
        });
        // Bucket remains private: publication is checked on every public asset request.
        app.MapGet("/api/v1/catalog/assets/{**key}", async (string key, HttpContext c, RipplersDbContext db, CatalogObjectStorage storage, CancellationToken ct) =>
        {
            if (key.Length > 500 || !key.StartsWith("public/catalog/", StringComparison.Ordinal) || !await db.ProductMediaSources.AnyAsync(s => s.ObjectKey == key && s.Media.Product.Status == PublicationStatus.Active && s.Media.Product.Variants.Any(v => v.ArchivedAt == null), ct)) throw new DomainException(404, "Image not found.");
            c.Response.Headers.CacheControl = "public,max-age=0,must-revalidate"; return await storage.ImageAsync(key, ct);
        }).AllowAnonymous();
        group.MapGet("/categories", async (int? page, int? pageSize, string? q, RipplersDbContext db, CancellationToken ct) =>
        {
            var p = page ?? 1; var size = pageSize ?? 48; AdminCatalogService.Page(p, size); if (q?.Length > 100) throw new DomainException(400, "Search is limited to 100 characters.");
            var query = db.Categories.AsNoTracking().Where(c => q == null || c.Name.ToLower().Contains(q.ToLower())); var count = await query.CountAsync(ct);
            return Results.Ok(new { items = await query.OrderBy(c => c.Name).ThenBy(c => c.Id).Skip((p - 1) * size).Take(size).Select(c => new { c.Id, c.Version, c.Name, c.Slug, c.ParentId }).ToArrayAsync(ct), totalItems = count, page = p, totalPages = (int)Math.Ceiling(count / (double)size) });
        });
        group.MapPost("/categories", async (AdminTaxonomyInput input, HttpContext c, RipplersDbContext db, AdminCatalogService service, CancellationToken ct) =>
        { ValidateTaxonomy(input); var entity = new Category { Name = input.Name.Trim(), Slug = input.Slug, ParentId = input.ParentId }; db.Categories.Add(entity); service.Audit(AdminCatalogService.Actor(c), "CategoryCreated", entity.Id, "Category"); await db.SaveChangesAsync(ct); return Results.Ok(entity); });
        group.MapPut("/categories/{id:guid}", async (Guid id, AdminTaxonomyInput input, HttpContext c, RipplersDbContext db, AdminCatalogService service, CancellationToken ct) =>
        {
            ValidateTaxonomy(input); await using var tx = await db.Database.BeginTransactionAsync(ct);
            await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(731805)", ct);
            var entity = await db.Categories.SingleOrDefaultAsync(e => e.Id == id, ct) ?? throw new DomainException(404, "Category not found."); AdminCatalogService.CheckVersion(c.Request, entity.Version);
            entity.Name = input.Name.Trim(); entity.Slug = input.Slug; entity.ParentId = input.ParentId; service.Audit(AdminCatalogService.Actor(c), "CategoryUpdated", id, "Category"); await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return Results.Ok(new { entity.Id, entity.Version, entity.Name, entity.Slug, entity.ParentId });
        });
        group.MapDelete("/categories/{id:guid}", async (Guid id, HttpContext c, RipplersDbContext db, AdminCatalogService service, CancellationToken ct) =>
        {
            var entity = await db.Categories.SingleOrDefaultAsync(e => e.Id == id, ct) ?? throw new DomainException(404, "Category not found."); AdminCatalogService.CheckVersion(c.Request, entity.Version);
            if (await db.Categories.AnyAsync(category => category.ParentId == id, ct) || await db.ProductCategories.AnyAsync(link => link.CategoryId == id, ct)) throw new DomainException(409, "This category is assigned to products or subcategories. Remove those assignments before deleting it.");
            db.Categories.Remove(entity); service.Audit(AdminCatalogService.Actor(c), "CategoryDeleted", id, "Category"); await db.SaveChangesAsync(ct); return Results.NoContent();
        });
        group.MapGet("/collections", async (int? page, int? pageSize, string? q, RipplersDbContext db, CancellationToken ct) =>
        {
            var p = page ?? 1; var size = pageSize ?? 48; AdminCatalogService.Page(p, size); if (q?.Length > 100) throw new DomainException(400, "Search is limited to 100 characters.");
            var query = db.Collections.AsNoTracking().Where(c => q == null || c.Name.ToLower().Contains(q.ToLower())); var count = await query.CountAsync(ct);
            return Results.Ok(new { items = await query.OrderBy(c => c.Name).ThenBy(c => c.Id).Skip((p - 1) * size).Take(size).Select(c => new { c.Id, c.Version, c.Name, c.Slug, Status = c.Status.ToString(), c.IsFeatured, c.Description }).ToArrayAsync(ct), totalItems = count, page = p, totalPages = (int)Math.Ceiling(count / (double)size) });
        });
        group.MapPost("/collections", async (AdminTaxonomyInput input, HttpContext c, RipplersDbContext db, AdminCatalogService service, CancellationToken ct) =>
        { ValidateTaxonomy(input); var entity = new Collection { Name = input.Name.Trim(), Slug = input.Slug, Status = input.Status, IsFeatured = input.IsFeatured, Description = input.Description }; db.Collections.Add(entity); service.Audit(AdminCatalogService.Actor(c), "CollectionCreated", entity.Id, "Collection"); await db.SaveChangesAsync(ct); return Results.Ok(new { entity.Id, entity.Version }); });
        group.MapPut("/collections/{id:guid}", async (Guid id, AdminTaxonomyInput input, HttpContext c, RipplersDbContext db, AdminCatalogService service, CancellationToken ct) =>
        {
            ValidateTaxonomy(input); var entity = await db.Collections.SingleOrDefaultAsync(e => e.Id == id, ct) ?? throw new DomainException(404, "Collection not found."); AdminCatalogService.CheckVersion(c.Request, entity.Version);
            entity.Name = input.Name.Trim(); entity.Slug = input.Slug; entity.Description = input.Description; entity.Status = input.Status; entity.IsFeatured = input.IsFeatured;
            service.Audit(AdminCatalogService.Actor(c), "CollectionUpdated", id, "Collection"); await db.SaveChangesAsync(ct); return Results.Ok(new { entity.Id, entity.Version });
        });
        group.MapGet("/locations", async (RipplersDbContext db, CancellationToken ct) => Results.Ok(await db.InventoryLocations.AsNoTracking().Where(l => l.Enabled).OrderBy(l => l.Name).Take(100).Select(l => new { l.Id, l.Name }).ToArrayAsync(ct)));
        group.MapPost("/locations", async (AdminLocationInput input, RipplersDbContext db, HttpContext c, AdminCatalogService service, CancellationToken ct) =>
        { InputValidation.Validate(input); var location = new InventoryLocation { Name = input.Name.Trim(), Address = input.Address }; db.InventoryLocations.Add(location); service.Audit(AdminCatalogService.Actor(c), "LocationCreated", location.Id, "InventoryLocation"); await db.SaveChangesAsync(ct); return Results.Ok(new { location.Id, location.Name }); });
    }
    private static IResult View(HttpContext c, AdminProductView view) { c.Response.Headers.ETag = $"\"{view.Version}\""; return Results.Ok(view); }
    private static void ValidateTaxonomy(AdminTaxonomyInput input)
    { if (input is null || string.IsNullOrWhiteSpace(input.Name) || input.Name.Length > 120 || input.Slug is null || !CatalogQuery.ValidSlug(input.Slug) || !Enum.IsDefined(input.Status) || input.Description is null || input.Description.Length > 10000) throw new DomainException(400, "Supply a name, valid slug and publication status."); }
    private static async Task<IResult> UploadAsync(Guid id, HttpContext c, RipplersDbContext db, AdminCatalogService service, CatalogObjectStorage storage, CancellationToken ct)
    {
        if (!c.Request.HasFormContentType || c.Request.ContentLength is null or > 8454144) throw new DomainException(400, "Upload one image up to 8 MiB.");
        // Antiforgery endpoint filter runs before parsing or processing any file bytes.
        var form = await c.Request.ReadFormAsync(ct); if (form.Files.Count != 1) throw new DomainException(400, "Upload one image per request.");
        await using var tx = await db.Database.BeginTransactionAsync(ct); await service.LockAsync(id, c.Request, ct);
        var count = await db.ProductMedia.CountAsync(m => m.ProductId == id, ct); if (count >= 20) throw new DomainException(400, "A product supports up to 20 images.");
        await using var stream = form.Files[0].OpenReadStream(); var media = await storage.UploadAsync(id, stream, form.Files[0].Length, ct);
        try
        {
            media.SortOrder = count == 0 ? 0 : await db.ProductMedia.Where(m => m.ProductId == id).MaxAsync(m => m.SortOrder, ct) + 1;
            db.ProductMedia.Add(media); service.Audit(AdminCatalogService.Actor(c), "MediaUploaded", id); await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        }
        catch
        {
            await tx.RollbackAsync(CancellationToken.None); db.ChangeTracker.Clear(); service.QueueDelete(media.Sources.Select(s => s.ObjectKey).Append(media.ObjectKey).ToArray()); await db.SaveChangesAsync(CancellationToken.None); throw;
        }
        return View(c, await service.GetAsync(id, ct));
    }
    private static async Task<IResult> DuplicateAsync(Guid id, HttpContext c, RipplersDbContext db, AdminCatalogService service, CatalogObjectStorage storage, CancellationToken ct)
    {
        // Consistent snapshot + parent lock; all copied objects belong to the new draft.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(731805)", ct);
        await service.LockAsync(id, c.Request, ct, touch: false);
        var source = await service.GetAsync(id, ct);
        var input = source.Data with { Title = (source.Data.Title.Length > 190 ? source.Data.Title[..190] : source.Data.Title) + " (copy)", Slug = source.Data.Slug[..Math.Min(160, source.Data.Slug.Length)] + "-copy-" + Guid.NewGuid().ToString("N")[..12], Status = PublicationStatus.Draft,
            Variants = source.Data.Variants.Select(v => v with { Id = null, Sku = null, Barcode = null, Stock = [], MediaId = null }).ToArray() };
        var created = await service.SaveAsync(null, input, c.Request, AdminCatalogService.Actor(c), ct);
        // Copy into a separately owned keyspace and commit the duplicate atomically.
        var originals = await db.ProductMedia.AsNoTracking().Where(m => m.ProductId == id).Include(m => m.Sources).AsSplitQuery().ToArrayAsync(ct);
        var copied = new List<ProductMedia>();
        try
        {
            foreach (var media in originals) copied.Add(await storage.CopyAsync(media, created.Id, ct));
            var mediaMap = originals.Select((media, index) => (media.Id, CopyId: copied[index].Id)).ToDictionary(pair => pair.Id, pair => pair.CopyId);
            var variants = await db.ProductVariants.Where(v => v.ProductId == created.Id && v.ArchivedAt == null).ToArrayAsync(ct);
            foreach (var variant in variants)
            {
                var old = source.Data.Variants.Single(v => AdminCatalogService.Signature(v.Options) == variant.OptionSignature);
                if (old.MediaId.HasValue && mediaMap.TryGetValue(old.MediaId.Value, out var copiedId)) variant.MediaId = copiedId;
            }
            db.ProductMedia.AddRange(copied); service.Audit(AdminCatalogService.Actor(c), "Duplicated", created.Id); await db.SaveChangesAsync(ct); await transaction.CommitAsync(ct);
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            db.ChangeTracker.Clear(); service.QueueDelete(copied.SelectMany(m => m.Sources.Select(s => s.ObjectKey).Append(m.ObjectKey)).ToArray()); await db.SaveChangesAsync(CancellationToken.None);
            throw new DomainException(503, "Duplication failed while copying images. No duplicate was saved; please retry.");
        }
        return View(c, await service.GetAsync(created.Id, ct));
    }
}
