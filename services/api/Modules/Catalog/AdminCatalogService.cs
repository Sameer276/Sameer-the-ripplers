using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using TheRipplers.Api.Domain;
using TheRipplers.Api.Infrastructure;
using TheRipplers.Api.Modules.Inventory;

namespace TheRipplers.Api.Modules.Catalog;

public sealed record AdminMediaView(Guid Id, string AltText, int SortOrder, int Width, int Height, string? Url, bool OriginalAvailable=false);
public sealed record AdminProductView(Guid Id, uint Version, AdminProductInput Data, AdminMediaView[] Media);

public sealed class AdminCatalogService(RipplersDbContext db, InventoryService inventory, TimeProvider clock)
{
    public static Guid Actor(HttpContext context) => Guid.Parse(context.User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    public void Audit(Guid actor, string action, Guid id, string type = "Product") => db.AuditLogs.Add(new AuditLog
    { ActorId = actor, Action = "Catalog." + action, EntityType = type, EntityId = id, Summary = "Catalog " + action.ToLowerInvariant() + "." });
    public static void CheckVersion(HttpRequest request, uint version)
    {
        if (!request.Headers.TryGetValue("If-Match", out var match)) throw new DomainException(428, "Reload this record before saving (If-Match required).");
        if (match.ToString() != $"\"{version}\"") throw new DomainException(412, "This record changed. Reload before saving; your changes have not been applied.");
    }
    public async Task<Product> LockAsync(Guid id, HttpRequest request, CancellationToken ct, bool touch = true)
    {
        var product = await db.Products.FromSqlInterpolated($"SELECT p.*, p.xmin FROM ripplers.products p WHERE id = {id} FOR UPDATE").SingleOrDefaultAsync(ct)
            ?? throw new DomainException(404, "Product not found.");
        CheckVersion(request, product.Version);
        if (touch) db.Entry(product).Property(p => p.UpdatedAt).IsModified = true;
        return product;
    }
    public async Task<object> ListAsync(string? q, string? status, Guid? category, string? availability, int page, int pageSize, CancellationToken ct, bool? needsReview=null)
    {
        Page(page, pageSize);
        if (q?.Length > 100 || status is not (null or "" or "Draft" or "Active" or "Archived") || availability is not (null or "" or "in-stock" or "out-of-stock")) throw new DomainException(400, "Invalid product filters.");
        var query = db.Products.AsNoTracking();
        if(needsReview==true)query=query.Where(p=>db.ProductTags.Any(t=>t.ProductId==p.Id&&t.Tag.Name=="migration-needs-review"));
        if (!string.IsNullOrWhiteSpace(q)) query = query.Where(p => p.Title.ToLower().Contains(q.Trim().ToLower()) || p.Slug.Contains(q.Trim().ToLower()));
        if (!string.IsNullOrEmpty(status)) { var state = Enum.Parse<PublicationStatus>(status); query = query.Where(p => p.Status == state); }
        if (category.HasValue) query = query.Where(p => db.ProductCategories.Any(c => c.ProductId == p.Id && c.CategoryId == category));
        if (!string.IsNullOrEmpty(availability))
        {
            var available = availability == "in-stock";
            query = query.Where(p => p.Variants.Any(v => v.ArchivedAt == null && (!v.TrackInventory || db.InventoryBalances.Any(b => b.VariantId == v.Id && b.Location.Enabled && b.OnHand > b.Reserved))) == available);
        }
        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(p => p.CreatedAt).ThenBy(p => p.Id).Skip((page - 1) * pageSize).Take(pageSize).Select(p => new
        {
            p.Id, p.Version, p.Title, p.Slug, Status = p.Status.ToString(), p.CreatedAt,
            NeedsReview=db.ProductTags.Any(t=>t.ProductId==p.Id&&t.Tag.Name=="migration-needs-review"),
            StockConfigured=db.InventoryBalances.Any(b=>b.Variant.ProductId==p.Id),
            Price = p.Variants.Where(v => v.ArchivedAt == null).Min(v => (decimal?)v.Price),
            Inventory = db.InventoryBalances.Where(b => b.Variant.ProductId == p.Id && b.Variant.ArchivedAt == null && b.Location.Enabled).Sum(b => (long?)(b.OnHand - b.Reserved)) ?? 0,
            Untracked = p.Variants.Any(v => v.ArchivedAt == null && !v.TrackInventory),
            Categories = db.ProductCategories.Where(c => c.ProductId == p.Id).OrderBy(c => c.Category.Name).Select(c => c.Category.Name).ToArray(),
            ImageId = db.ProductMedia.Where(m => m.ProductId == p.Id && m.Sources.Any()).OrderBy(m => m.SortOrder).ThenBy(m => m.Id).Select(m => (Guid?)m.Id).FirstOrDefault()
        }).AsSplitQuery().ToArrayAsync(ct);
        return new { items, totalItems = total, page, pageSize, totalPages = (int)Math.Ceiling(total / (double)pageSize) };
    }
    public async Task<AdminProductView> GetAsync(Guid id, CancellationToken ct)
    {
        var p = await db.Products.AsNoTracking().Include(p => p.Vendor).Include(p => p.ProductType).SingleOrDefaultAsync(p => p.Id == id, ct) ?? throw new DomainException(404, "Product not found.");
        var optionRows = await db.ProductOptions.AsNoTracking().Where(o => o.ProductId == id && o.IsActive)
            .Include(o => o.Values.Where(v => v.IsActive)).OrderBy(o => o.SortOrder).ToArrayAsync(ct);
        var options = optionRows.Select(o => new AdminOptionInput(o.Name,
            o.Values.OrderBy(v => v.SortOrder).Select(v => v.Label).ToArray(),
            IsColor(o.Name) ? o.Values.ToDictionary(v => v.Label, v => v.ColorValue) : null)).ToArray();
        var variants = await db.ProductVariants.AsNoTracking().Where(v => v.ProductId == id && v.ArchivedAt == null).Include(v => v.OptionValues).ThenInclude(l => l.OptionValue).ThenInclude(v => v.Option).AsSplitQuery().ToArrayAsync(ct);
        // Keep the editor in configured option/value order after every save,
        // rather than shuffling newly generated combinations by their GUIDs.
        variants=variants.OrderBy(v=>string.Join("|",v.OptionValues.OrderBy(l=>l.OptionValue.Option.SortOrder).ThenBy(l=>l.OptionId).Select(l=>l.OptionValue.SortOrder.ToString("D3",System.Globalization.CultureInfo.InvariantCulture))),StringComparer.Ordinal).ThenBy(v=>v.Id).ToArray();
        var balances = await db.InventoryBalances.AsNoTracking().Where(b => b.Variant.ProductId == id).OrderBy(b => b.LocationId).ToArrayAsync(ct);
        var data = new AdminProductInput(p.Title, p.Slug, p.DescriptionDocument, p.Description, p.Status, p.IsFeatured, p.SizeGuide, p.Vendor?.Name, p.ProductType?.Name, p.SeoTitle, p.SeoDescription,
            await db.ProductCategories.Where(l => l.ProductId == id).Select(l => l.CategoryId).ToArrayAsync(ct), await db.ProductCollections.Where(l => l.ProductId == id).Select(l => l.CollectionId).ToArrayAsync(ct),
            await db.ProductTags.Where(l => l.ProductId == id).OrderBy(l => l.Tag.Name).Select(l => l.Tag.Name).ToArrayAsync(ct), options,
            variants.Select(v => new AdminVariantInput(v.Id, v.OptionValues.OrderBy(l => l.OptionValue.Option.SortOrder).ToDictionary(l => l.OptionValue.Option.Name, l => l.OptionValue.Label), v.Sku, v.Barcode,
                v.Price, v.CompareAtPrice, v.Cost, v.Taxable, v.TrackInventory, v.Physical, v.WeightKg, v.LengthCm, v.WidthCm, v.HeightCm, v.CountryOfOrigin, v.HsCode, v.LowStockThreshold, v.ContinueSellingWhenOutOfStock, v.MediaId,
                balances.Where(b => b.VariantId == v.Id).Select(b => new AdminStockInput(b.LocationId, b.Version, b.OnHand - b.Reserved)).ToArray())).ToArray(),Attributes:System.Text.Json.JsonSerializer.Deserialize<ProductAttributeInput[]>(p.AttributesJson,TheRipplers.Api.Modules.Engagement.ContentService.Json)??[]);
        var media = await db.ProductMedia.AsNoTracking().Where(m => m.ProductId == id).OrderBy(m => m.SortOrder).ThenBy(m => m.Id).Select(m => new AdminMediaView(m.Id, m.AltText, m.SortOrder, m.Width, m.Height, m.Sources.Any() ? $"/api/v1/admin/catalog/products/{id}/media/{m.Id}/image" : null,m.ObjectKey.StartsWith("private/catalog/")&&m.ObjectKey.Contains("/original."))).ToArrayAsync(ct);
        return new(id, p.Version, data, media);
    }
    public async Task<AdminProductView> SaveAsync(Guid? id, AdminProductInput input, HttpRequest request, Guid actor, CancellationToken ct)
    {
        Validate(input);
        await using var transaction = db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(ct) : null;
        // Serialize taxonomy creation; unique indexes remain the final arbiter.
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(731805)", ct);
        var product = id.HasValue ? await LockAsync(id.Value, request, ct) : new Product();
        if (!id.HasValue) db.Products.Add(product);
        var rich = RichDescription.Parse(input.DescriptionDocument, input.Description ?? "");
        product.Title = input.Title.Trim(); product.Slug = input.Slug; product.Description = rich.Text; product.DescriptionDocument = rich.Document;
        product.Status = input.Status; product.IsFeatured = input.IsFeatured; product.SizeGuide = Clean(input.SizeGuide); product.SeoTitle = Clean(input.SeoTitle); product.SeoDescription = Clean(input.SeoDescription);
        // Omitted attributes preserve older clients; an explicit empty array clears them.
        if(input.Attributes is not null)product.AttributesJson=System.Text.Json.JsonSerializer.Serialize(input.Attributes.Select(a=>new ProductAttributeInput(a.Name.Trim(),a.Value.Trim())),TheRipplers.Api.Modules.Engagement.ContentService.Json);
        product.VendorId = await VendorAsync(input.Vendor, ct); product.ProductTypeId = await TypeAsync(input.ProductType, ct);
        var productImages = await db.ProductMedia.Where(m => m.ProductId == product.Id).ToArrayAsync(ct);
        var mediaIds = productImages.Select(m => m.Id).ToHashSet();
        if (input.Media is not null)
        {
            var images = productImages;
            if (input.Media.Length != images.Length || input.Media.Select(m => m.Id).Distinct().Count() != images.Length || input.Media.Any(m => m is null || m.AltText is null || m.AltText.Length > 300 || m.SortOrder < 0 || !images.Any(i => i.Id == m.Id)) || input.Media.Select(m => m.SortOrder).Distinct().Count() != images.Length) throw new DomainException(400, "Supply every product image once with unique ordering and alt text up to 300 characters.");
            foreach (var media in input.Media) { var image = images.Single(i => i.Id == media.Id); image.AltText = media.AltText; image.SortOrder = media.SortOrder; }
        }
        if (await db.Categories.CountAsync(c => input.CategoryIds.Contains(c.Id), ct) != input.CategoryIds.Length || await db.Collections.CountAsync(c => input.CollectionIds.Contains(c.Id), ct) != input.CollectionIds.Length)
            throw new DomainException(400, "Select existing categories and collections.");
        await db.SaveChangesAsync(ct);
        var collectionPositions=await db.ProductCollections.AsNoTracking().Where(l=>l.ProductId==product.Id).ToDictionaryAsync(l=>l.CollectionId,l=>l.SortOrder,ct);
        var positions=new Dictionary<Guid,int>();foreach(var cid in input.CollectionIds)positions[cid]=collectionPositions.TryGetValue(cid,out var position)?position:checked((await db.ProductCollections.Where(l=>l.CollectionId==cid).MaxAsync(l=>(int?)l.SortOrder,ct)??-1)+1);
        await db.ProductCategories.Where(l => l.ProductId == product.Id).ExecuteDeleteAsync(ct);
        await db.ProductCollections.Where(l => l.ProductId == product.Id).ExecuteDeleteAsync(ct);
        await db.ProductTags.Where(l => l.ProductId == product.Id).ExecuteDeleteAsync(ct);
        db.ProductCategories.AddRange(input.CategoryIds.Select(cid => new ProductCategory { ProductId = product.Id, CategoryId = cid }));
        db.ProductCollections.AddRange(input.CollectionIds.Select(cid => new ProductCollection { ProductId = product.Id, CollectionId = cid, SortOrder=positions[cid] }));
        var tagNames = input.Tags.Select(t => t.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var existingTags = await db.Tags.Where(t => tagNames.Contains(t.Name)).ToDictionaryAsync(t => t.Name, ct);
        foreach (var name in tagNames)
        {
            var tag = existingTags.GetValueOrDefault(name);
            if (tag is null) { tag = new Tag { Name = name }; db.Tags.Add(tag); }
            db.ProductTags.Add(new ProductTag { ProductId = product.Id, TagId = tag.Id });
        }
        var oldOptions = await db.ProductOptions.Where(o => o.ProductId == product.Id).Include(o => o.Values).ToArrayAsync(ct);
        foreach (var option in oldOptions) { option.IsActive = false; foreach (var value in option.Values) value.IsActive = false; }
        var valueMap = new Dictionary<string, ProductOptionValue>(StringComparer.Ordinal);
        for (var oi = 0; oi < input.Options.Length; oi++)
        {
            var incoming = input.Options[oi];
            var option = oldOptions.SingleOrDefault(o => o.Name == incoming.Name);
            if (option is null) { option = new ProductOption { ProductId = product.Id, Name = incoming.Name }; db.ProductOptions.Add(option); }
            option.IsActive = true; option.SortOrder = oi;
            for (var vi = 0; vi < incoming.Values.Length; vi++)
            {
                var label = incoming.Values[vi]; var value = option.Values.SingleOrDefault(v => v.Label == label);
                if (value is null) { value = new ProductOptionValue { ProductId = product.Id, OptionId = option.Id, Label = label }; option.Values.Add(value); }
                // Omitted mappings preserve older clients; an explicit null clears a configured swatch.
                if (incoming.ColorValues?.TryGetValue(label, out var color) == true) value.ColorValue = color?.ToLowerInvariant();
                value.IsActive = true; value.SortOrder = vi; valueMap[incoming.Name + "\0" + label] = value;
            }
        }
        var existing = await db.ProductVariants.FromSqlInterpolated($"SELECT v.*, v.xmin FROM ripplers.product_variants v WHERE product_id = {product.Id} ORDER BY id FOR UPDATE").Include(v => v.OptionValues).ThenInclude(l => l.OptionValue).ThenInclude(v => v.Option).AsSplitQuery().ToArrayAsync(ct);
        var reservedVariantIds = (await db.InventoryBalances.Where(b => b.Variant.ProductId == product.Id && b.Reserved > 0).Select(b => b.VariantId).Distinct().ToArrayAsync(ct)).ToHashSet();
        var stockLocations = input.Variants.SelectMany(v => v.Stock.Select(s => s.LocationId)).Distinct().ToArray();
        if (await db.InventoryLocations.CountAsync(l => stockLocations.Contains(l.Id) && l.Enabled, ct) != stockLocations.Length) throw new DomainException(400, "Select enabled inventory locations.");
        var keep = new HashSet<Guid>();
        foreach (var row in input.Variants)
        {
            var signature = Signature(row.Options);
            var variant = row.Id.HasValue ? existing.SingleOrDefault(v => v.Id == row.Id) : existing.SingleOrDefault(v => Signature(v.OptionValues.ToDictionary(l => l.OptionValue.Option.Name, l => l.OptionValue.Label)) == signature);
            if (row.Id.HasValue && variant is null) throw new DomainException(400, "Variant does not belong to this product.");
            if (variant is not null && Signature(variant.OptionValues.ToDictionary(l => l.OptionValue.Option.Name, l => l.OptionValue.Label)) != signature)
                throw new DomainException(409, "An existing variant combination cannot be reassigned. Generate a new combination instead.");
            if (variant is null)
            {
                variant = new ProductVariant { ProductId = product.Id }; db.ProductVariants.Add(variant);
                foreach (var pair in row.Options)
                { var value = valueMap[pair.Key + "\0" + pair.Value]; variant.OptionValues.Add(new VariantOptionValue { ProductId = product.Id, VariantId = variant.Id, OptionId = value.OptionId, OptionValueId = value.Id }); }
            }
            if (!keep.Add(variant.Id)) throw new DomainException(400, "Duplicate variant identity.");
            if (row.MediaId.HasValue && !mediaIds.Contains(row.MediaId.Value)) throw new DomainException(400, "Select an image belonging to this product.");
            if (!row.TrackInventory && reservedVariantIds.Contains(variant.Id)) throw new DomainException(409, "Release existing reservations before disabling tracking.");
            variant.OptionSignature = signature; variant.ArchivedAt = null; variant.Sku = Clean(row.Sku)?.ToUpperInvariant(); variant.Barcode = Clean(row.Barcode);
            variant.Price = row.Price; variant.CompareAtPrice = row.CompareAtPrice; variant.Cost = row.Cost; variant.Taxable = row.Taxable; variant.TrackInventory = row.TrackInventory; variant.Physical = row.Physical;
            variant.WeightKg = row.WeightKg; variant.LengthCm = row.LengthCm; variant.WidthCm = row.WidthCm; variant.HeightCm = row.HeightCm; variant.CountryOfOrigin = Clean(row.CountryOfOrigin)?.ToUpperInvariant(); variant.HsCode = Clean(row.HsCode);
            variant.LowStockThreshold = row.LowStockThreshold; variant.ContinueSellingWhenOutOfStock = row.ContinueSellingWhenOutOfStock; variant.MediaId = row.MediaId;
        }
        var removed = existing.Where(v => v.ArchivedAt == null && !keep.Contains(v.Id)).ToArray();
        var removedIds = removed.Select(v => v.Id).ToArray();
        if (await db.InventoryBalances.AnyAsync(b => removedIds.Contains(b.VariantId) && (b.OnHand > 0 || b.Reserved > 0), ct)) throw new DomainException(409, "Set stock to zero and release reservations before removing variants. Their history will be retained.");
        foreach (var v in removed) v.ArchivedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
        var savedVariants = db.ChangeTracker.Entries<ProductVariant>().Where(e => e.Entity.ProductId == product.Id && e.Entity.ArchivedAt == null).ToDictionary(e => e.Entity.OptionSignature!, e => e.Entity);
        foreach (var row in input.Variants.OrderBy(row => savedVariants[Signature(row.Options)].Id))
        {
            var variant = savedVariants[Signature(row.Options)];
            foreach (var stock in row.Stock.OrderBy(s => s.LocationId))
            {
                var balance = await db.InventoryBalances.FromSqlInterpolated($"SELECT b.*, b.xmin FROM ripplers.inventory_balances b WHERE variant_id = {variant.Id} AND location_id = {stock.LocationId} FOR UPDATE").AsNoTracking().SingleOrDefaultAsync(ct);
                if (stock.Version != (balance?.Version ?? 0)) throw new DomainException(412, "Stock changed. Reload before adjusting availability.");
                if (balance is null) { db.InventoryBalances.Add(new InventoryBalance { VariantId = variant.Id, LocationId = stock.LocationId }); await db.SaveChangesAsync(ct); }
                var delta = checked(stock.Available - ((balance?.OnHand ?? 0) - (balance?.Reserved ?? 0)));
                if (delta != 0) await inventory.AdjustAsync(Guid.NewGuid(), variant.Id, stock.LocationId, delta, "Availability changed in product editor.", actor, ct);
            }
        }
        if(input.Status==PublicationStatus.Active)await EnsurePublishableAsync(product.Id,ct);
        Audit(actor, id.HasValue ? "Updated" : "Created", product.Id);
        await db.SaveChangesAsync(ct); if (transaction is not null) await transaction.CommitAsync(ct);
        db.ChangeTracker.Clear(); return await GetAsync(product.Id, ct);
    }
    public async Task SetStatusAsync(Guid id, PublicationStatus status, HttpRequest request, Guid actor, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct); var p = await LockAsync(id, request, ct);
        if (status == PublicationStatus.Active && (!await db.ProductVariants.AnyAsync(v => v.ProductId == id && v.ArchivedAt == null, ct) || await db.ProductVariants.AnyAsync(v => v.ProductId == id && v.ArchivedAt == null && v.Price <= 0, ct))) throw new DomainException(400, "Publishing requires at least one variant with a positive PKR price.");
        if(status==PublicationStatus.Active)await EnsurePublishableAsync(id,ct);
        p.Status = status; Audit(actor, status.ToString(), id); await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
    }
    private async Task EnsurePublishableAsync(Guid id,CancellationToken ct)
    {
        // Publication controls display. Inventory and shipping readiness control purchase.
        if(!await db.ProductVariants.AnyAsync(v=>v.ProductId==id&&v.ArchivedAt==null,ct)||await db.ProductVariants.AnyAsync(v=>v.ProductId==id&&v.ArchivedAt==null&&v.Price<=0,ct))throw new DomainException(400,"Publishing requires variants with positive PKR prices.");
    }
    public async Task DeleteAsync(Guid id, string confirmation, HttpRequest request, Guid actor, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct); var p = await LockAsync(id, request, ct);
        if (p.Status == PublicationStatus.Active || confirmation != p.Title) throw new DomainException(409, "Archive or unpublish first and confirm the exact product title.");
        if (await db.InventoryMovements.AnyAsync(m => m.Balance.Variant.ProductId == id, ct) || await db.InventoryAllocations.AnyAsync(a => a.Balance.Variant.ProductId == id, ct) || await db.InventoryBalances.AnyAsync(b => b.Variant.ProductId == id && (b.OnHand != 0 || b.Reserved != 0), ct)) throw new DomainException(409, "This product has inventory history. Archive it to preserve references.");
        var keys = await db.ProductMedia.Where(m => m.ProductId == id).Select(m => m.ObjectKey).Concat(db.ProductMediaSources.Where(s => s.Media.ProductId == id).Select(s => s.ObjectKey)).ToArrayAsync(ct);
        QueueDelete(keys);
        await db.ProductVariants.Where(v => v.ProductId == id).ExecuteUpdateAsync(s => s.SetProperty(v => v.MediaId, (Guid?)null), ct);
        await db.InventoryBalances.Where(b => b.Variant.ProductId == id).ExecuteDeleteAsync(ct);
        await db.VariantOptionValues.Where(v => v.ProductId == id).ExecuteDeleteAsync(ct);
        await db.ProductVariants.Where(v => v.ProductId == id).ExecuteDeleteAsync(ct);
        await db.ProductOptionValues.Where(v => v.ProductId == id).ExecuteDeleteAsync(ct);
        await db.ProductOptions.Where(v => v.ProductId == id).ExecuteDeleteAsync(ct);
        await db.ProductCategories.Where(v => v.ProductId == id).ExecuteDeleteAsync(ct);
        await db.ProductCollections.Where(v => v.ProductId == id).ExecuteDeleteAsync(ct);
        await db.ProductTags.Where(v => v.ProductId == id).ExecuteDeleteAsync(ct);
        await db.ProductMediaSources.Where(s => s.Media.ProductId == id).ExecuteDeleteAsync(ct);
        await db.ProductMedia.Where(v => v.ProductId == id).ExecuteDeleteAsync(ct);
        db.Products.Remove(p); Audit(actor, "Deleted", id); await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
    }
    public void QueueDelete(string[] keys) { if (keys.Length > 0) db.OutboxMessages.Add(new OutboxMessage { Type = "Catalog.MediaDelete", Payload = System.Text.Json.JsonSerializer.Serialize(keys) }); }
    private async Task<Guid?> VendorAsync(string? name, CancellationToken ct)
    { name = Clean(name); if (name is null) return null; var v = await db.Vendors.SingleOrDefaultAsync(v => v.Name == name, ct); if (v is null) { v = new Vendor { Name = name }; db.Vendors.Add(v); } return v.Id; }
    private async Task<Guid?> TypeAsync(string? name, CancellationToken ct)
    { name = Clean(name); if (name is null) return null; var v = await db.ProductTypes.SingleOrDefaultAsync(v => v.Name == name, ct); if (v is null) { v = new ProductType { Name = name }; db.ProductTypes.Add(v); } return v.Id; }
    public static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    public static string Signature(Dictionary<string, string> options) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(System.Text.Json.JsonSerializer.Serialize(options.OrderBy(p => p.Key, StringComparer.Ordinal)))));
    public static void Page(int page, int size) { if (page is < 1 or > 10000 || size is < 1 or > 48) throw new DomainException(400, "Use page 1–10000 and pageSize 1–48."); }
    private static bool IsColor(string name) => name.Equals("Color", StringComparison.OrdinalIgnoreCase) || name.Equals("Colour", StringComparison.OrdinalIgnoreCase);
    public static void Validate(AdminProductInput p)
    {
        if (p is null || string.IsNullOrWhiteSpace(p.Title) || p.Title.Length > 200 || p.Slug is null || !CatalogQuery.ValidSlug(p.Slug) || !Enum.IsDefined(p.Status) || p.Options is null || p.Variants is null || p.CategoryIds is null || p.CollectionIds is null || p.Tags is null) throw new DomainException(400, "Provide a title, valid slug, status, options, variants and organization lists.");
        if (p.Options.Length > 3 || p.Variants.Length is < 1 or > 100 || p.CategoryIds.Length > 20 || p.CollectionIds.Length > 30 || p.Tags.Length > 30 || p.Tags.Any(t => string.IsNullOrWhiteSpace(t) || t.Length > 100) || p.CategoryIds.Distinct().Count() != p.CategoryIds.Length || p.CollectionIds.Distinct().Count() != p.CollectionIds.Length) throw new DomainException(400, "Use at most 3 options, 100 variants, 20 categories, 30 collections and 30 tags without duplicates.");
        if (p.Media is { Length: > 20 } || p.Media?.Any(m => m is null) == true) throw new DomainException(400, "Use up to 20 valid product images.");
        if(p.Attributes is {Length:>30}||p.Attributes?.Any(a=>a is null||string.IsNullOrWhiteSpace(a.Name)||a.Name.Length>100||a.Name.Any(char.IsControl)||string.IsNullOrWhiteSpace(a.Value)||a.Value.Length>2000||a.Value.Any(c=>char.IsControl(c)&&c is not ('\n' or '\r' or '\t')))==true||p.Attributes?.Select(a=>a.Name.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=p.Attributes?.Length)throw new DomainException(400,"Use up to 30 unique named clothing attributes, names up to 100 characters and plain text values up to 2000 characters.");
        if (p.Options.Any(o => o is null || string.IsNullOrWhiteSpace(o.Name) || o.Name != o.Name.Trim() || o.Name.Length > 80 || o.Values is null || o.Values.Length is < 1 or > 30 || o.Values.Any(v => string.IsNullOrWhiteSpace(v) || v != v.Trim() || v.Length > 100) || o.Values.Distinct(StringComparer.OrdinalIgnoreCase).Count() != o.Values.Length) || p.Options.Select(o => o.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() != p.Options.Length) throw new DomainException(400, "Option names and values must be nonempty and unique.");
        foreach (var option in p.Options)
        {
            if (option.ColorValues is not null && ((!IsColor(option.Name) && option.ColorValues.Count > 0) ||
                option.ColorValues.Count > option.Values.Length || option.ColorValues.Any(pair => !option.Values.Contains(pair.Key) ||
                (pair.Value is not null && !System.Text.RegularExpressions.Regex.IsMatch(pair.Value, "^#[0-9a-fA-F]{6}$")))))
                throw new DomainException(400, "Swatches must belong to existing Color or Colour values and use six-digit hex colors such as #2457ab, or null to clear.");
        }
        var combinations = p.Options.Aggregate(1, (n, o) => checked(n * o.Values.Length));
        if (p.Variants.Length != combinations || p.Variants.Any(v => v is null || v.Options is null || v.Options.Count != p.Options.Length || p.Options.Any(o => !v.Options.TryGetValue(o.Name, out var value) || !o.Values.Contains(value))) || p.Variants.Select(v => Signature(v.Options)).Distinct().Count() != combinations) throw new DomainException(400, "Supply every option combination exactly once.");
        var skus = p.Variants.Select(v => Clean(v.Sku)?.ToUpperInvariant()).Where(v => v is not null).ToArray();
        if (skus.Distinct().Count() != skus.Length) throw new DomainException(400, "Each SKU must be unique.");
        foreach (var v in p.Variants)
        {
            var amounts = new[] { v.Price, v.CompareAtPrice ?? 0, v.Cost ?? 0, v.WeightKg ?? 0, v.LengthCm, v.WidthCm, v.HeightCm };
            if (amounts.Any(a => a < 0 || a > 9999999999999999.99m || decimal.Round(a, 2) != a) || v.CompareAtPrice.HasValue && v.CompareAtPrice < v.Price || v.LowStockThreshold is < 0 or > 1000000 || v.Stock is null || v.Stock.Length > 30 || v.Stock.Any(s => s is null || s.Available is < 0 or > 1000000) || v.Stock.Select(s => s.LocationId).Distinct().Count() != v.Stock.Length) throw new DomainException(400, "Check prices, dimensions, thresholds and available stock (0–1,000,000). Prices support two decimal places; compare-at must be at least the selling price.");
            if (p.Status == PublicationStatus.Active && v.Price <= 0) throw new DomainException(400, "Publishing requires positive variant prices.");
            if (Clean(v.CountryOfOrigin) is { } country && (country.Length != 2 || !country.All(char.IsAsciiLetter))) throw new DomainException(400, "Country of origin must be a two-letter ISO code.");
        }
    }
}
