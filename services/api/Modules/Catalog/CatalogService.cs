using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using NpgsqlTypes;
using TheRipplers.Api.Domain;
using TheRipplers.Api.Infrastructure;

namespace TheRipplers.Api.Modules.Catalog;

public sealed class CatalogService(RipplersDbContext db, CatalogMedia media, CatalogCache cache)
{
    private IQueryable<Product> Published => db.Products.AsNoTracking().Where(product => product.Status == PublicationStatus.Active && product.Variants.Any(variant => variant.ArchivedAt == null));
    private IQueryable<ProductVariant> LiveVariants => db.ProductVariants.AsNoTracking().Where(variant => variant.ArchivedAt == null && variant.Product.Status == PublicationStatus.Active);

    private IQueryable<ProductVariant> Variants(CatalogQuery query)
    {
        var variants = LiveVariants;
        if (query.MinPrice.HasValue) variants = variants.Where(variant => variant.Price >= query.MinPrice);
        if (query.MaxPrice.HasValue) variants = variants.Where(variant => variant.Price <= query.MaxPrice);
        if (query.Size is { Length: > 0 })
        {
            var sizes = query.Size.Select(value => value.ToLowerInvariant()).Distinct().ToArray();
            variants = variants.Where(variant => variant.OptionValues.Any(link => link.OptionValue.Option.Name.ToLower() == "size" && sizes.Contains(link.OptionValue.Label.ToLower())));
        }
        if (query.Color is { Length: > 0 })
        {
            var colors = query.Color.Select(value => value.ToLowerInvariant()).Distinct().ToArray();
            variants = variants.Where(variant => variant.OptionValues.Any(link => (link.OptionValue.Option.Name.ToLower() == "color" || link.OptionValue.Option.Name.ToLower() == "colour") && colors.Contains(link.OptionValue.Label.ToLower())));
        }
        if (query.Availability == "in-stock") variants = variants.Where(variant => (!variant.Physical || variant.WeightKg != null) && (!variant.TrackInventory || db.InventoryBalances.Any(balance => balance.VariantId == variant.Id && balance.Location.Enabled && balance.OnHand > balance.Reserved)));
        if (query.Availability == "out-of-stock") variants = variants.Where(variant => variant.TrackInventory && !db.InventoryBalances.Any(balance => balance.VariantId == variant.Id && balance.Location.Enabled && balance.OnHand > balance.Reserved));
        return variants;
    }

    public async Task<CatalogPage> ListAsync(CatalogQuery query, CancellationToken ct, bool includeFacets = true)
    {
        query.Validate();
        var products = Published;
        if (query.Slug is { Length: > 0 }) products = products.Where(product => query.Slug.Contains(product.Slug));
        if (query.Category is not null)
        {
            if (!await db.Categories.AnyAsync(category => category.Slug == query.Category, ct)) throw new DomainException(404, "Category not found.");
            var ids = await db.Database.SqlQuery<Guid>($"""
                WITH RECURSIVE tree AS (
                    SELECT id FROM ripplers.categories WHERE slug = {query.Category}
                    UNION SELECT c.id FROM ripplers.categories c JOIN tree t ON c.parent_id = t.id
                ) SELECT id AS "Value" FROM tree
                """).ToArrayAsync(ct);
            products = products.Where(product => db.ProductCategories.Any(link => link.ProductId == product.Id && ids.Contains(link.CategoryId)));
        }
        if (query.Collection is not null)
        {
            if (!await db.Collections.AnyAsync(collection => collection.Slug == query.Collection && collection.Status == PublicationStatus.Active, ct)) throw new DomainException(404, "Collection not found.");
            products = products.Where(product => db.ProductCollections.Any(link => link.ProductId == product.Id && link.Collection.Slug == query.Collection && link.Collection.Status == PublicationStatus.Active));
        }
        if (query.Featured) products = products.Where(product => product.IsFeatured);
        // Rank only completed, delivered units with recorded COD collection.
        // Pending, cancelled, returned and refunded orders never create popularity.
        var sales=db.OrderItems.AsNoTracking().Where(i=>i.Order.State==TheRipplers.Api.Modules.Shopping.OrderState.Delivered&&i.Order.PaymentState==TheRipplers.Api.Modules.Shopping.CodPaymentState.Collected);
        if(query.Sort=="best-selling")products=products.Where(p=>sales.Any(i=>i.Variant.ProductId==p.Id));
        if (!string.IsNullOrWhiteSpace(query.Q)) products = products.Where(product => EF.Property<NpgsqlTsVector>(product, "SearchVector").Matches(EF.Functions.WebSearchToTsQuery("simple", query.Q)));
        var facets = includeFacets ? await FacetsAsync(products, ct) : new CatalogFacets([], [], null, null);
        var variants = Variants(query);
        products = products.Where(product => variants.Any(variant => variant.ProductId == product.Id));
        var count = await products.CountAsync(ct);
        var sorted = query.Sort switch
        {
            "manual"=>products.OrderBy(p=>db.ProductCollections.Where(l=>l.ProductId==p.Id&&l.Collection.Slug==query.Collection).Select(l=>l.SortOrder).First()).ThenBy(p=>p.Id),
            "best-selling"=>products.OrderByDescending(p=>sales.Where(i=>i.Variant.ProductId==p.Id).Sum(i=>(long?)i.Quantity)??0).ThenBy(p=>p.Id),
            "price-asc" => products.OrderBy(product => variants.Where(variant => variant.ProductId == product.Id).Min(variant => variant.Price)).ThenBy(product => product.Id),
            "price-desc" => products.OrderByDescending(product => variants.Where(variant => variant.ProductId == product.Id).Min(variant => variant.Price)).ThenBy(product => product.Id),
            _ => products.OrderByDescending(product => product.CreatedAt).ThenBy(product => product.Id)
        };
        var cards = await CardsAsync(sorted.Skip((query.Page - 1) * query.PageSize).Take(query.PageSize), variants, ct);
        return new(cards, query.Page, query.PageSize, count, (int)Math.Ceiling((double)count / query.PageSize), facets);
    }

    private async Task<CatalogFacets> FacetsAsync(IQueryable<Product> products, CancellationToken ct)
    {
        var variants = LiveVariants.Where(variant => products.Any(product => product.Id == variant.ProductId));
        var values = await db.VariantOptionValues.AsNoTracking().Where(link => variants.Any(variant => variant.Id == link.VariantId))
            .Select(link => new { Name = link.OptionValue.Option.Name.ToLower(), link.OptionValue.Label, link.OptionValue.ColorValue }).Distinct().ToArrayAsync(ct);
        var prices = await variants.GroupBy(_ => 1).Select(group => new { Min = group.Min(variant => variant.Price), Max = group.Max(variant => variant.Price) }).SingleOrDefaultAsync(ct);
        return new(values.Where(value => value.Name == "size").Select(value => value.Label).Distinct().Order().ToArray(),
            values.Where(value => value.Name is "color" or "colour").Select(value => new ColorDto(value.Label, value.ColorValue)).Distinct().OrderBy(value => value.Label).ToArray(), prices?.Min, prices?.Max);
    }

    private async Task<CatalogCardDto[]> CardsAsync(IQueryable<Product> products, IQueryable<ProductVariant> variants, CancellationToken ct)
    {
        var publicImages = CatalogMedia.Candidates(db.ProductMedia.AsNoTracking());
        // Project only public data; split collection projections have a fixed query
        // count per page, never one query per product. Stock is never read from Redis.
        var rows = await products.Select(product => new
        {
            product.Id, product.Slug, product.Title,
            Price = variants.Where(variant => variant.ProductId == product.Id).OrderBy(variant => variant.Price).ThenBy(variant => variant.Id)
                .Select(variant => new { variant.Price, variant.CompareAtPrice }).First(),
            MaxPrice = variants.Where(variant => variant.ProductId == product.Id).Max(variant => variant.Price),
            Available = variants.Any(variant => variant.ProductId == product.Id && (!variant.Physical || variant.WeightKg != null) && (!variant.TrackInventory || db.InventoryBalances.Any(balance => balance.VariantId == variant.Id && balance.Location.Enabled && balance.OnHand > balance.Reserved))),
            Media = publicImages.Where(image => image.ProductId == product.Id).OrderBy(image => image.SortOrder).ThenBy(image => image.Id).Take(1).Select(image => new MediaRow
            {
                Id = image.Id, Key = image.ObjectKey, Type = image.ContentType, Alt = image.AltText, Width = image.Width, Height = image.Height,
                Sources = image.Sources.OrderBy(source => source.Width).Select(source => new MediaSourceRow(source.ObjectKey, source.ContentType, source.Width, source.Height)).ToList()
            }).ToList(),
            Colors = db.VariantOptionValues.Where(link => link.Variant.ProductId == product.Id && link.Variant.ArchivedAt == null &&
                    (link.OptionValue.Option.Name.ToLower() == "color" || link.OptionValue.Option.Name.ToLower() == "colour"))
                .Select(link => new ColorDto(link.OptionValue.Label, link.OptionValue.ColorValue)).Distinct().ToList()
        }).AsSplitQuery().ToArrayAsync(ct);
        return rows.Select(row => new CatalogCardDto(row.Id, row.Slug, row.Title, row.Price.Price, row.MaxPrice,
            row.Price.CompareAtPrice > row.Price.Price ? row.Price.CompareAtPrice : null, "PKR", row.Available,
            row.Media.Select(media.Public).OfType<CatalogMediaDto>().FirstOrDefault(), row.Colors.OrderBy(color => color.Label).ToArray())).ToArray();
    }

    public async Task<CatalogProductDto> ProductAsync(string slug, CancellationToken ct)
    {
        RequireSlug(slug);
        var product = await Published.Where(product => product.Slug == slug).Select(product => new
        {
            product.Id, product.Slug, product.Title, product.Description, product.DescriptionDocument, product.SeoTitle, product.SeoDescription, product.SizeGuide, product.AttributesJson,
            Vendor = product.Vendor == null ? null : product.Vendor.Name, ProductType = product.ProductType == null ? null : product.ProductType.Name
        }).SingleOrDefaultAsync(ct) ?? throw new DomainException(404, "Product not found.");
        var variants = await VariantDtosAsync(product.Id, ct);
        var images = await MediaAsync(slug, ct);
        var categories = await db.ProductCategories.AsNoTracking().Where(link => link.ProductId == product.Id).OrderBy(link => link.Category.SortOrder).ThenBy(link => link.CategoryId)
            .Select(link => new CategoryDto(link.Category.Id, link.Category.Slug, link.Category.Name, link.Category.ParentId, link.Category.SortOrder)).ToArrayAsync(ct);
        var tags = await db.ProductTags.AsNoTracking().Where(link => link.ProductId == product.Id && !link.Tag.Name.StartsWith("migration-")).OrderBy(link => link.Tag.Name).Select(link => link.Tag.Name).ToArrayAsync(ct);
        var policies = await db.CommerceSettings.AsNoTracking().Where(setting => setting.Key == "shipping.public_information" || setting.Key == "returns.public_policy").ToDictionaryAsync(setting => setting.Key, setting => setting.Value, ct);
        var publishedPolicies=await db.ContentDocuments.AsNoTracking().Where(d=>d.Kind==TheRipplers.Api.Modules.Engagement.ContentKind.Page&&!d.Archived&&d.PublishedJson!=null&&(d.Slug=="shipping-policy"||d.Slug=="returns-exchanges")).Select(d=>new{d.Slug,d.PublishedJson}).ToDictionaryAsync(d=>d.Slug,d=>TheRipplers.Api.Modules.Engagement.ContentService.Read(d.PublishedJson!).Body,ct);
        var categoryIds = categories.Select(category => category.Id).ToArray();
        var related = await CardsAsync(Published.Where(item => item.Id != product.Id && db.ProductCategories.Any(link => link.ProductId == item.Id && categoryIds.Contains(link.CategoryId)))
            .OrderByDescending(item => item.CreatedAt).ThenBy(item => item.Id).Take(5), LiveVariants, ct);
        return new(product.Id, product.Slug, product.Title, product.Description, product.SeoTitle, product.SeoDescription, product.SizeGuide,
            product.Vendor, product.ProductType, tags, categories, variants, images, related, "PKR", publishedPolicies.GetValueOrDefault("shipping-policy")??policies.GetValueOrDefault("shipping.public_information"), publishedPolicies.GetValueOrDefault("returns-exchanges")??policies.GetValueOrDefault("returns.public_policy"), RichDescription.Parse(product.DescriptionDocument, product.Description).Html,System.Text.Json.JsonSerializer.Deserialize<ProductAttributeInput[]>(product.AttributesJson,TheRipplers.Api.Modules.Engagement.ContentService.Json)??[]);
    }

    public async Task<CatalogVariantDto[]> VariantsAsync(string slug, CancellationToken ct) => await VariantDtosAsync(await ProductIdAsync(slug, ct), ct);
    private async Task<CatalogVariantDto[]> VariantDtosAsync(Guid id, CancellationToken ct)
    {
        var rows = await LiveVariants.Where(variant => variant.ProductId == id).OrderBy(variant => variant.Price).ThenBy(variant => variant.Id).Select(variant => new
        {
            variant.Id, variant.Price, variant.CompareAtPrice, variant.TrackInventory, variant.MediaId,
            Configured = !variant.Physical || variant.WeightKg!=null,
            Quantity = db.InventoryBalances.Where(balance => balance.VariantId == variant.Id && balance.Location.Enabled).Sum(balance => (long?)(balance.OnHand - balance.Reserved)) ?? 0,
            Options = variant.OptionValues.OrderBy(link => link.OptionValue.Option.SortOrder).ThenBy(link => link.OptionId)
                .Select(link => new CatalogOptionDto(link.OptionValue.Option.Name, link.OptionValue.Label, link.OptionValue.ColorValue)).ToArray()
        }).AsSplitQuery().ToArrayAsync(ct);
        return rows.Select(row => new CatalogVariantDto(row.Id, row.Price, row.CompareAtPrice > row.Price ? row.CompareAtPrice : null, "PKR",
            row.Configured && (!row.TrackInventory || row.Quantity > 0), row.TrackInventory ? row.Quantity : null, row.Options, row.MediaId)).ToArray();
    }
    private async Task<Guid> ProductIdAsync(string slug, CancellationToken ct)
    {
        RequireSlug(slug);
        return await Published.Where(product => product.Slug == slug).Select(product => (Guid?)product.Id).SingleOrDefaultAsync(ct) ?? throw new DomainException(404, "Product not found.");
    }
    public async Task<CatalogMediaDto[]> MediaAsync(string slug, CancellationToken ct)
    {
        var id = await ProductIdAsync(slug, ct);
        var rows = await CatalogMedia.Candidates(db.ProductMedia.AsNoTracking()).Where(image => image.ProductId == id).OrderBy(image => image.SortOrder).ThenBy(image => image.Id).Select(image => new MediaRow
        {
            Id = image.Id, Key = image.ObjectKey, Type = image.ContentType, Alt = image.AltText, Width = image.Width, Height = image.Height,
            Sources = image.Sources.OrderBy(source => source.Width).Select(source => new MediaSourceRow(source.ObjectKey, source.ContentType, source.Width, source.Height)).ToList()
        }).AsSplitQuery().ToArrayAsync(ct);
        return rows.Select(media.Public).OfType<CatalogMediaDto>().ToArray();
    }

    public async Task<TaxonomyPage<CategoryDto>> CategoriesAsync(int page, int pageSize, CancellationToken ct, string? parentSlug = null)
    {
        ValidatePage(page, pageSize);
        if (parentSlug is not null) { RequireSlug(parentSlug); if (!await db.Categories.AnyAsync(category => category.Slug == parentSlug, ct)) throw new DomainException(404, "Category not found."); }
        var key = await RevisionKeyAsync($"categories:{page}:{pageSize}:{parentSlug}", ct);
        if (await cache.ReadAsync<TaxonomyPage<CategoryDto>>(key, ct) is { } hit) return hit;
        var query = db.Categories.AsNoTracking().Where(category => parentSlug == null || category.Parent != null && category.Parent.Slug == parentSlug);
        var count = await query.CountAsync(ct);
        var items = await query.OrderBy(category => category.SortOrder).ThenBy(category => category.Name).ThenBy(category => category.Id)
            .Skip((page - 1) * pageSize).Take(pageSize).Select(category => new CategoryDto(category.Id, category.Slug, category.Name, category.ParentId, category.SortOrder)).ToArrayAsync(ct);
        var result = new TaxonomyPage<CategoryDto>(items, page, pageSize, count, (int)Math.Ceiling((double)count / pageSize));
        await cache.WriteAsync(key, result, ct); return result;
    }
    public async Task<TaxonomyPage<CollectionDto>> CollectionsAsync(int page, int pageSize, bool featured, CancellationToken ct)
    {
        ValidatePage(page, pageSize);
        var key = await RevisionKeyAsync($"collections:{page}:{pageSize}:{featured}", ct);
        if (await cache.ReadAsync<TaxonomyPage<CollectionDto>>(key, ct) is { } hit) return hit;
        var query = db.Collections.AsNoTracking().Where(collection => collection.Status == PublicationStatus.Active && (!featured || collection.IsFeatured));
        var count = await query.CountAsync(ct);
        var items = await query.OrderByDescending(collection => collection.CreatedAt).ThenBy(collection => collection.Id).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(collection => new CollectionDto(collection.Id, collection.Slug, collection.Name, collection.Description, collection.IsFeatured)).ToArrayAsync(ct);
        var result = new TaxonomyPage<CollectionDto>(items, page, pageSize, count, (int)Math.Ceiling((double)count / pageSize));
        await cache.WriteAsync(key, result, ct); return result;
    }
    public async Task<CategoryDto> CategoryAsync(string slug, CancellationToken ct)
    {
        RequireSlug(slug);
        return await db.Categories.AsNoTracking().Where(category => category.Slug == slug).Select(category => new CategoryDto(category.Id, category.Slug, category.Name, category.ParentId, category.SortOrder))
            .SingleOrDefaultAsync(ct) ?? throw new DomainException(404, "Category not found.");
    }
    public async Task<CollectionDto> CollectionAsync(string slug, CancellationToken ct)
    {
        RequireSlug(slug);
        return await db.Collections.AsNoTracking().Where(collection => collection.Slug == slug && collection.Status == PublicationStatus.Active)
            .Select(collection => new CollectionDto(collection.Id, collection.Slug, collection.Name, collection.Description, collection.IsFeatured))
            .SingleOrDefaultAsync(ct) ?? throw new DomainException(404, "Collection not found.");
    }
    private async Task<string> RevisionKeyAsync(string suffix, CancellationToken ct)
    {
        var revision = await db.Database.SqlQuery<long>($"SELECT revision AS \"Value\" FROM ripplers.catalog_revision WHERE id = TRUE").SingleAsync(ct);
        var connection = db.Database.GetDbConnection();
        var database = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(connection.DataSource + "|" + connection.Database)))[..16];
        return $"ripplers:catalog:v1:{database}:{revision}:{suffix}";
    }
    public async Task<CatalogHomeDto> HomeAsync(CancellationToken ct)
    {
        var arrivals = await ListAsync(new CatalogQuery { PageSize = 4 }, ct, false);
        var featured = await ListAsync(new CatalogQuery { PageSize = 4, Featured = true }, ct, false);
        var settings=await db.ContentDocuments.AsNoTracking().Where(d=>d.Kind==TheRipplers.Api.Modules.Engagement.ContentKind.Site&&!d.Archived&&d.PublishedJson!=null).Select(d=>d.PublishedJson).SingleOrDefaultAsync(ct);
        var site=settings is null?null:TheRipplers.Api.Modules.Engagement.ContentService.Read(settings);var featuredCategories=site?.FeaturedCategoryIds??[];var featuredCollections=site?.FeaturedCollectionIds??[];
        var categories = await db.Categories.AsNoTracking().Where(category => featuredCategories.Length>0?featuredCategories.Contains(category.Id):category.ParentId == null).OrderBy(category => category.SortOrder).ThenBy(category => category.Name).ThenBy(category => category.Id)
            .Take(featuredCategories.Length>0?12:3).Select(category => new CategoryDto(category.Id, category.Slug, category.Name, category.ParentId, category.SortOrder)).ToArrayAsync(ct);
        var collections=featuredCollections.Length>0?await db.Collections.AsNoTracking().Where(c=>c.Status==PublicationStatus.Active&&featuredCollections.Contains(c.Id)).OrderBy(c=>c.Name).Take(12).Select(c=>new CollectionDto(c.Id,c.Slug,c.Name,c.Description,c.IsFeatured)).ToArrayAsync(ct):(await CollectionsAsync(1,4,true,ct)).Items;
        var selectedProducts=site?.FeaturedProductIds??[];
        var featuredCards=selectedProducts.Length==0?featured.Items:(await CardsAsync(Published.Where(p=>selectedProducts.Contains(p.Id)).OrderBy(p=>p.Id),LiveVariants,ct)).OrderBy(p=>Array.IndexOf(selectedProducts,p.Id)).ToArray();
        if(featuredCategories.Length>0)categories=categories.OrderBy(c=>Array.IndexOf(featuredCategories,c.Id)).ToArray();
        if(featuredCollections.Length>0)collections=collections.OrderBy(c=>Array.IndexOf(featuredCollections,c.Id)).ToArray();
        var best=await ListAsync(new CatalogQuery(Sort:"best-selling",PageSize:4),ct,false);
        return new(arrivals.Items, featuredCards, categories, collections, best.Items, best.TotalItems>0);
    }
    private static void RequireSlug(string slug) { if (!CatalogQuery.ValidSlug(slug)) throw new DomainException(404, "Catalog item not found."); }
    private static void ValidatePage(int page, int pageSize) { if (page is < 1 or > 10000 || pageSize is < 1 or > 100) throw new InputException(new() { ["page"] = ["Use page 1–10000 and pageSize 1–100."] }); }
}
