using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using StackExchange.Redis;
using TheRipplers.Api.Modules.Catalog;
using TheRipplers.Api.Modules.Inventory;
using TheRipplers.Api.Modules.Store;

namespace TheRipplers.Api.Tests;

[TestClass]
public sealed class CatalogTests
{
    [TestMethod]
    public async Task Recommendations_return_five_unique_public_products_and_exclude_the_current_product()
    {
        await using var fixture = await PostgresFixture.CreateAsync();var seed=await CatalogFixture.SeedAsync(fixture);
        await using(var db=fixture.OpenDb())
        {
            var child=await db.Categories.SingleAsync(c=>c.Slug=="test-child");
            for(var i=0;i<8;i++)
            {
                var product=new Product{Title="TEST recommendation "+i,Slug="test-recommendation-"+i,Status=i<6?PublicationStatus.Active:i==6?PublicationStatus.Draft:PublicationStatus.Archived,
                    Variants=[new TheRipplers.Api.Modules.Catalog.ProductVariant{Price=1200,TrackInventory=false}]};
                db.Products.Add(product);db.ProductCategories.Add(new ProductCategory{Product=product,Category=child});
            }
            await db.SaveChangesAsync();
        }
        using var client=fixture.Factory.HttpsClient();var detail=(await client.GetFromJsonAsync<CatalogProductDto>("/api/v1/catalog/products/test-cotton-study"))!;
        Assert.HasCount(5,detail.Related);Assert.AreEqual(5,detail.Related.Select(p=>p.Id).Distinct().Count());
        Assert.IsFalse(detail.Related.Any(p=>p.Id==seed.First.Id||p.Slug=="test-recommendation-6"||p.Slug=="test-recommendation-7"||p.Id==seed.Draft.Id));
        foreach(var item in detail.Related)Assert.IsTrue((await client.GetAsync("/api/v1/catalog/products/"+item.Slug)).IsSuccessStatusCode);
    }
    [TestMethod]
    public async Task Public_catalog_is_paginated_projected_and_excludes_every_unpublished_path()
    {
        await using var fixture = await PostgresFixture.CreateAsync();
        var seed = await CatalogFixture.SeedAsync(fixture);
        using var client = fixture.Factory.HttpsClient();
        var page = await client.GetFromJsonAsync<CatalogPage>("/api/v1/catalog/products?pageSize=1");
        Assert.IsNotNull(page); Assert.AreEqual(2, page.TotalItems); Assert.AreEqual(2, page.TotalPages); Assert.AreEqual(seed.Second.Id, page.Items.Single().Id);
        var second = await client.GetFromJsonAsync<CatalogPage>("/api/v1/catalog/products?pageSize=1&page=2");
        Assert.AreEqual(seed.First.Id, second!.Items.Single().Id);
        foreach (var slug in new[] { seed.Draft.Slug, seed.Archived.Slug, "test-no-variant", "test-archived-only" })
            foreach (var suffix in new[] { "", "/variants", "/media", "/availability" })
                Assert.AreEqual(HttpStatusCode.NotFound, (await client.GetAsync($"/api/v1/catalog/products/{slug}{suffix}")).StatusCode);
        var text = await client.GetStringAsync("/api/v1/catalog/products/test-cotton-study");
        Assert.IsFalse(text.Contains("PRIVATE-FIXTURE-SKU") || text.Contains("\"cost\"") || text.Contains("private/originals"));
    }

    [TestMethod]
    public async Task Filters_match_one_variant_and_ignore_disabled_or_reserved_stock()
    {
        await using var fixture = await PostgresFixture.CreateAsync(); await CatalogFixture.SeedAsync(fixture);
        using var client = fixture.Factory.HttpsClient();
        foreach (var query in new[] { "size=S&color=Blue", "size=M&maxPrice=1000", "size=M&availability=in-stock", "minPrice=900&maxPrice=1200" })
            Assert.AreEqual(0, (await client.GetFromJsonAsync<CatalogPage>("/api/v1/catalog/products?" + query))!.TotalItems, query);
        var page = (await client.GetFromJsonAsync<CatalogPage>("/api/v1/catalog/products?size=m&color=blue&availability=out-of-stock"))!;
        Assert.AreEqual(1, page.TotalItems); Assert.AreEqual(1500m, page.Items.Single().Price); Assert.IsFalse(page.Items.Single().Available);
        Assert.AreEqual(2, (await client.GetFromJsonAsync<CatalogPage>("/api/v1/catalog/products?availability=in-stock"))!.TotalItems);
        Assert.AreEqual(1, (await client.GetFromJsonAsync<CatalogPage>("/api/v1/catalog/products?size=S&size=M&color=Black&color=Blue"))!.TotalItems);
    }

    [TestMethod]
    public async Task Full_text_search_parent_categories_published_collections_and_sorting_work()
    {
        await using var fixture = await PostgresFixture.CreateAsync(); await CatalogFixture.SeedAsync(fixture);
        using var client = fixture.Factory.HttpsClient();
        Assert.AreEqual(1, (await client.GetFromJsonAsync<CatalogPage>("/api/v1/catalog/products?q=cotton"))!.TotalItems);
        Assert.AreEqual(0, (await client.GetFromJsonAsync<CatalogPage>("/api/v1/catalog/products?q=secret"))!.TotalItems);
        Assert.AreEqual(2, (await client.GetFromJsonAsync<CatalogPage>("/api/v1/catalog/products?category=test-parent"))!.TotalItems);
        Assert.AreEqual(1, (await client.GetFromJsonAsync<CatalogPage>("/api/v1/catalog/products?collection=test-collection"))!.TotalItems);
        Assert.AreEqual(HttpStatusCode.NotFound, (await client.GetAsync("/api/v1/catalog/products?collection=test-private")).StatusCode);
        var asc = (await client.GetFromJsonAsync<CatalogPage>("/api/v1/catalog/products?sort=price-asc"))!;
        var desc = (await client.GetFromJsonAsync<CatalogPage>("/api/v1/catalog/products?sort=price-desc"))!;
        Assert.AreEqual(800m, asc.Items[0].Price); Assert.AreEqual(2000m, desc.Items[0].Price);
        Assert.AreEqual(2, (await client.GetFromJsonAsync<TaxonomyPage<CategoryDto>>("/api/v1/catalog/categories"))!.TotalItems);
        Assert.AreEqual("test-child", (await client.GetFromJsonAsync<TaxonomyPage<CategoryDto>>("/api/v1/catalog/categories?parent=test-parent"))!.Items.Single().Slug);
        Assert.AreEqual(1, (await client.GetFromJsonAsync<TaxonomyPage<CollectionDto>>("/api/v1/catalog/collections"))!.TotalItems);
    }

    [TestMethod]
    public async Task Details_media_options_facets_related_and_home_use_verified_data()
    {
        await using var fixture = await PostgresFixture.CreateAsync(); var seed = await CatalogFixture.SeedAsync(fixture);
        await using (var db = fixture.OpenDb())
        {
            db.CommerceSettings.AddRange(new() { Key = "shipping.public_information", Value = "Approved test shipping information." },
                new() { Key = "returns.public_policy", Value = "Approved test returns information." },
                new() { Key = "private.integration_setting", Value = "PRIVATE_TEST_CONFIGURATION" });
            await db.SaveChangesAsync();
        }
        using var client = fixture.Factory.HttpsClient();
        var detail = (await client.GetFromJsonAsync<CatalogProductDto>("/api/v1/catalog/products/test-cotton-study"))!;
        Assert.HasCount(2, detail.Variants); Assert.AreEqual(2L, detail.Variants.Single(variant => variant.Id == seed.Small.Id).AvailableQuantity);
        Assert.IsFalse(detail.Variants.Single(variant => variant.Id == seed.Medium.Id).Available);
        Assert.HasCount(1, detail.Media); Assert.HasCount(3, detail.Media[0].Sources); Assert.StartsWith("https://media.example.test/public/catalog/", detail.Media[0].Url);
        Assert.AreEqual("Cotton fixture SEO", detail.SeoTitle); Assert.IsNotNull(detail.SizeGuide);
        Assert.AreEqual("Approved test shipping information.", detail.ShippingInformation);
        Assert.AreEqual("Approved test returns information.", detail.ReturnPolicy);
        Assert.DoesNotContain("PRIVATE_TEST_CONFIGURATION", await client.GetStringAsync("/api/v1/catalog/products/test-cotton-study"));
        Assert.AreEqual(seed.Second.Id, detail.Related.Single().Id);
        var list = (await client.GetFromJsonAsync<CatalogPage>("/api/v1/catalog/products"))!;
        CollectionAssert.AreEquivalent(new[] { "M", "S" }, list.Facets.Sizes); Assert.HasCount(2, list.Facets.Colors);
        Assert.AreEqual(1000m, list.Items.Single(item => item.Id == seed.First.Id).CompareAtPrice);
        Assert.IsNotNull(list.Items.Single(item => item.Id == seed.First.Id).Image, "An unpublished first image must not hide a later published image.");
        var home = (await client.GetFromJsonAsync<CatalogHomeDto>("/api/v1/catalog/home"))!;
        Assert.IsTrue((await client.GetFromJsonAsync<StoreBootstrap>("/api/v1/store"))!.CatalogPublished);
        Assert.HasCount(2, home.NewArrivals); Assert.AreEqual(seed.First.Id, home.FeaturedProducts.Single().Id);
        Assert.AreEqual(seed.Collection.Id, home.FeaturedCollections.Single().Id); Assert.IsFalse(home.PopularitySupported); Assert.IsEmpty(home.BestSellers);
    }

    [TestMethod]
    public async Task Reservations_and_archival_are_immediately_reflected_without_stale_stock_cache()
    {
        await using var fixture = await PostgresFixture.CreateAsync(); var seed = await CatalogFixture.SeedAsync(fixture);
        using var client = fixture.Factory.HttpsClient();
        var live = await client.GetAsync("/api/v1/catalog/products/test-cotton-study/availability");
        Assert.IsTrue(live.Headers.CacheControl?.NoStore);
        await client.GetAsync("/api/v1/catalog/products");
        await using (var db = fixture.OpenDb()) await new InventoryService(db, fixture.Clock).ReserveAsync(Guid.NewGuid(), [new(seed.Small.Id, seed.Location.Id, 2)], fixture.Clock.GetUtcNow().AddHours(1));
        var variants = (await client.GetFromJsonAsync<CatalogVariantDto[]>("/api/v1/catalog/products/test-cotton-study/variants"))!;
        Assert.AreEqual(0L, variants.Single(variant => variant.Id == seed.Small.Id).AvailableQuantity);
        Assert.IsFalse((await client.GetFromJsonAsync<CatalogPage>("/api/v1/catalog/products?q=cotton"))!.Items.Single().Available);
        await using (var db = fixture.OpenDb()) await db.Products.Where(product => product.Id == seed.First.Id).ExecuteUpdateAsync(setters => setters.SetProperty(product => product.Status, PublicationStatus.Draft));
        Assert.AreEqual(HttpStatusCode.NotFound, (await client.GetAsync("/api/v1/catalog/products/test-cotton-study")).StatusCode);
        Assert.IsEmpty((await client.GetFromJsonAsync<CatalogHomeDto>("/api/v1/catalog/home"))!.FeaturedProducts);
        await using (var db = fixture.OpenDb()) await db.Products.Where(product => product.Id == seed.Second.Id).ExecuteUpdateAsync(setters => setters.SetProperty(product => product.Status, PublicationStatus.Archived));
        Assert.IsFalse((await client.GetFromJsonAsync<StoreBootstrap>("/api/v1/store"))!.CatalogPublished);
    }

    [TestMethod]
    public async Task Invalid_catalog_queries_return_consistent_problem_details()
    {
        await using var fixture = await PostgresFixture.CreateAsync(); using var client = fixture.Factory.HttpsClient();
        foreach (var query in new[] { "page=0", "pageSize=49", "minPrice=-1", "minPrice=10&maxPrice=5", "minPrice=1.111", "sort=popularity", "availability=maybe", "category=BAD_SLUG", "page=invalid" })
        {
            var response = await client.GetAsync("/api/v1/catalog/products?" + query);
            Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode, query);
            StringAssert.Contains(response.Content.Headers.ContentType!.MediaType!, "application/problem+json");
        }
    }

    [TestMethod]
    public async Task Page_query_count_is_bounded_as_product_count_grows()
    {
        await using var fixture = await PostgresFixture.CreateAsync(); await CatalogFixture.SeedAsync(fixture);
        await using (var db = fixture.OpenDb())
        {
            db.Products.AddRange(Enumerable.Range(0, 12).Select(index => new Product
            {
                Title = $"Additional test record {index}", Slug = $"additional-test-{index}", Status = PublicationStatus.Active,
                Variants = [new TheRipplers.Api.Modules.Catalog.ProductVariant { Price = 500, TrackInventory = false }]
            }));
            await db.SaveChangesAsync();
        }
        using var client = fixture.Factory.HttpsClient();
        await client.GetAsync("/api/v1/catalog/products");
        fixture.Queries.Reset(); await client.GetFromJsonAsync<CatalogPage>("/api/v1/catalog/products?pageSize=1"); var one = fixture.Queries.Count;
        fixture.Queries.Reset(); await client.GetFromJsonAsync<CatalogPage>("/api/v1/catalog/products?pageSize=48"); var many = fixture.Queries.Count;
        // EF skips the nested derivative query when a page has no image rows.
        Assert.IsTrue(one <= 12 && many <= 12 && many <= one + 1, $"Query counts: one={one}, page={many}");
    }

    [TestMethod]
    public async Task Redis_taxonomy_cache_is_invalidated_by_committed_direct_sql_and_not_rollback()
    {
        await using var fixture = await PostgresFixture.CreateAsync(); var seed = await CatalogFixture.SeedAsync(fixture);
        var redis = Environment.GetEnvironmentVariable("RIPPLERS_TEST_REDIS");
        if (string.IsNullOrWhiteSpace(redis))
        {
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory is not null && !File.Exists(Path.Combine(directory.FullName, ".env"))) directory = directory.Parent;
            if (directory is null) throw new InvalidOperationException("Configure RIPPLERS_TEST_REDIS; cache integration tests use real Redis.");
            var password = File.ReadAllLines(Path.Combine(directory.FullName, ".env")).Single(line => line.StartsWith("REDIS_PASSWORD=", StringComparison.Ordinal)).Split('=', 2)[1];
            redis = "127.0.0.1:6379,password=" + password;
        }
        fixture.CacheConnection = redis;
        using var mux = await ConnectionMultiplexer.ConnectAsync(redis);
        using var client = fixture.Factory.HttpsClient();
        await client.GetFromJsonAsync<TaxonomyPage<CollectionDto>>("/api/v1/catalog/collections");
        fixture.Queries.Reset(); await client.GetFromJsonAsync<TaxonomyPage<CollectionDto>>("/api/v1/catalog/collections");
        Assert.AreEqual(1, fixture.Queries.Count, "A cache hit only reads the PostgreSQL revision.");
        await using (var db = fixture.OpenDb())
        {
            var before = await db.Database.SqlQuery<long>($"SELECT revision AS \"Value\" FROM ripplers.catalog_revision").SingleAsync();
            await using (var transaction = await db.Database.BeginTransactionAsync())
            { await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE ripplers.collections SET status = 'Draft' WHERE id = {seed.Collection.Id}"); await transaction.RollbackAsync(); }
            Assert.AreEqual(before, await db.Database.SqlQuery<long>($"SELECT revision AS \"Value\" FROM ripplers.catalog_revision").SingleAsync());
            await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE ripplers.collections SET status = 'Draft' WHERE id = {seed.Collection.Id}");
        }
        Assert.AreEqual(0, (await client.GetFromJsonAsync<TaxonomyPage<CollectionDto>>("/api/v1/catalog/collections"))!.TotalItems);
    }

    [TestMethod]
    public async Task Redis_failure_bypasses_cache_and_reads_real_PostgreSQL()
    {
        await using var fixture = await PostgresFixture.CreateAsync(); await CatalogFixture.SeedAsync(fixture);
        fixture.CacheConnection = "127.0.0.1:1,abortConnect=false";
        using var client = fixture.Factory.HttpsClient();
        Assert.AreEqual(1, (await client.GetFromJsonAsync<TaxonomyPage<CollectionDto>>("/api/v1/catalog/collections"))!.TotalItems);
        Assert.IsGreaterThan(1, fixture.Queries.Count);
    }
}
