using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SkiaSharp;
using TheRipplers.Api.Modules.Catalog;
using TheRipplers.Api.Modules.Engagement;
using TheRipplers.Api.Modules.Shopping;

namespace TheRipplers.Api.Tests;

[TestClass]
public sealed class CatalogPolishTests
{
    private const string Root="/api/v1/admin/catalog";
    private static void Version(HttpClient c,uint version){c.DefaultRequestHeaders.Remove("If-Match");c.DefaultRequestHeaders.Add("If-Match",$"\"{version}\"");}
    private static async Task<AdminProductView> Create(HttpClient c,string suffix,Guid[]? collections=null)
    {var response=await c.PostAsJsonAsync(Root+"/products",AdminCatalogTests.Input(suffix) with{Title="TEST ONLY "+suffix,CollectionIds=collections??[]});Assert.AreEqual(HttpStatusCode.OK,response.StatusCode,await response.Content.ReadAsStringAsync());return(await response.Content.ReadFromJsonAsync<AdminProductView>())!;}
    private static async Task<AdminProductView> Publish(HttpClient c,AdminProductView p)
    {Version(c,p.Version);var response=await c.PostAsJsonAsync(Root+"/products/"+p.Id+"/publish",new{});Assert.AreEqual(HttpStatusCode.OK,response.StatusCode,await response.Content.ReadAsStringAsync());return(await response.Content.ReadFromJsonAsync<AdminProductView>())!;}
    [TestMethod]
    public async Task Configurable_attributes_and_three_options_persist_without_changing_variant_identity()
    {
        await using var f=await PostgresFixture.CreateAsync();using var c=await AdminCatalogTests.StaffAsync(f);var options=new[]{new AdminOptionInput("Waist",["28","32"]),new AdminOptionInput("Shade",["TEST ONLY Ink"]),new AdminOptionInput("Length",["Regular","Long"])};
        var rows=(from waist in options[0].Values from shade in options[1].Values from length in options[2].Values select AdminCatalogTests.Variant(new(){{"Waist",waist},{"Shade",shade},{"Length",length}})).ToArray();
        var response=await c.PostAsJsonAsync(Root+"/products",AdminCatalogTests.Input("attributes") with{Title="TEST ONLY configurable garment",Options=options,Variants=rows,Attributes=[new("Fabric","TEST ONLY cotton fixture"),new("Care instructions","TEST ONLY care\nOwner to verify"),new("Measurements (cm)","TEST ONLY waist: 32")]});Assert.AreEqual(HttpStatusCode.OK,response.StatusCode,await response.Content.ReadAsStringAsync());var p=(await response.Content.ReadFromJsonAsync<AdminProductView>())!;Assert.HasCount(3,p.Data.Attributes!);Assert.HasCount(4,p.Data.Variants);var ids=p.Data.Variants.Select(v=>v.Id).Order().ToArray();
        CollectionAssert.AreEqual(new[]{"28/Regular","28/Long","32/Regular","32/Long"},p.Data.Variants.Select(v=>v.Options["Waist"]+"/"+v.Options["Length"]).ToArray());
        Assert.AreEqual(HttpStatusCode.NotFound,(await c.GetAsync("/api/v1/catalog/products/"+p.Data.Slug)).StatusCode);p=await Publish(c,p);var published=await c.GetFromJsonAsync<CatalogProductDto>("/api/v1/catalog/products/"+p.Data.Slug);Assert.AreEqual("TEST ONLY cotton fixture",published!.Attributes![0].Value);
        Version(c,p.Version);response=await c.PutAsJsonAsync(Root+"/products/"+p.Id,p.Data with{Attributes=[new("Fit","TEST ONLY relaxed")]});Assert.AreEqual(HttpStatusCode.OK,response.StatusCode);p=(await response.Content.ReadFromJsonAsync<AdminProductView>())!;CollectionAssert.AreEqual(ids,p.Data.Variants.Select(v=>v.Id).Order().ToArray());
        Version(c,p.Version);Assert.AreEqual(HttpStatusCode.OK,(await c.PostAsJsonAsync(Root+"/products/"+p.Id+"/unpublish",new{})).StatusCode);Assert.AreEqual(HttpStatusCode.NotFound,(await c.GetAsync("/api/v1/catalog/products/"+p.Data.Slug)).StatusCode);
    }
    [TestMethod]
    public async Task Attribute_validation_rejects_duplicate_names_control_characters_and_excessive_values()
    {
        await using var f=await PostgresFixture.CreateAsync();using var c=await AdminCatalogTests.StaffAsync(f);
        foreach(var attrs in new ProductAttributeInput[][]{[new("Fabric","TEST"),new(" fabric ","TEST")],[new("Fit\n","TEST")],[new("Care","TEST\0")],[new("Fit",new string('x',2001))],[null!]})
            Assert.AreEqual(HttpStatusCode.BadRequest,(await c.PostAsJsonAsync(Root+"/products",AdminCatalogTests.Input("bad-attributes") with{Attributes=attrs})).StatusCode);
        await using var db=f.OpenDb();Assert.AreEqual(0,await db.Products.CountAsync());
    }
    [TestMethod]
    public async Task Collection_order_survives_product_saves_and_rejects_stale_or_unassigned_moves()
    {
        await using var f=await PostgresFixture.CreateAsync();using var c=await AdminCatalogTests.StaffAsync(f);Guid id;await using(var db=f.OpenDb()){var collection=new Collection{Name="TEST ONLY Seasonal edit",Slug="test-seasonal-edit",Status=PublicationStatus.Active};db.Collections.Add(collection);await db.SaveChangesAsync();id=collection.Id;}
        var a=await Publish(c,await Create(c,"order-a",[id]));var b=await Publish(c,await Create(c,"order-b",[id]));var members=await c.GetFromJsonAsync<JsonElement>(Root+"/collections/"+id+"/products");var version=members.GetProperty("collection").GetProperty("version").GetUInt32();Version(c,version);Assert.AreEqual(HttpStatusCode.OK,(await c.PostAsJsonAsync(Root+"/collections/"+id+"/move-product",new MoveCollectionProduct(b.Id,-1))).StatusCode);Assert.AreEqual(HttpStatusCode.PreconditionFailed,(await c.PostAsJsonAsync(Root+"/collections/"+id+"/move-product",new MoveCollectionProduct(b.Id,1))).StatusCode);
        var listed=await c.GetFromJsonAsync<CatalogPage>("/api/v1/catalog/products?collection=test-seasonal-edit&sort=manual");CollectionAssert.AreEqual(new[]{b.Id,a.Id},listed!.Items.Select(p=>p.Id).ToArray());
        Version(c,a.Version);var edit=await c.PutAsJsonAsync(Root+"/products/"+a.Id,a.Data with{Title="TEST ONLY renamed garment"});Assert.AreEqual(HttpStatusCode.OK,edit.StatusCode);listed=await c.GetFromJsonAsync<CatalogPage>("/api/v1/catalog/products?collection=test-seasonal-edit&sort=manual");CollectionAssert.AreEqual(new[]{b.Id,a.Id},listed!.Items.Select(p=>p.Id).ToArray());Assert.AreEqual(HttpStatusCode.BadRequest,(await c.GetAsync("/api/v1/catalog/products?sort=manual")).StatusCode);
        members=await c.GetFromJsonAsync<JsonElement>(Root+"/collections/"+id+"/products");Version(c,members.GetProperty("collection").GetProperty("version").GetUInt32());Assert.AreEqual(HttpStatusCode.BadRequest,(await c.PostAsJsonAsync(Root+"/collections/"+id+"/move-product",new MoveCollectionProduct(Guid.NewGuid(),-1))).StatusCode);
    }
    [TestMethod]
    public async Task Best_sellers_use_only_delivered_collected_units_and_drop_returned_or_refunded_orders()
    {
        await using var f=await PostgresFixture.CreateAsync();ShoppingFixture.Configure(f);var seed=await ShoppingFixture.SeedAsync(f,50);using var guest=await ShoppingFixture.GuestAsync(f);await ShoppingFixture.ItemAsync(guest,seed.VariantId,2);var placed=await seed.PlaceAsync(guest,await seed.QuoteAsync(guest),Guid.NewGuid());Assert.AreEqual(HttpStatusCode.OK,placed.StatusCode);
        Assert.IsFalse((await guest.GetFromJsonAsync<CatalogHomeDto>("/api/v1/catalog/home"))!.PopularitySupported);
        // This query fixture changes only its disposable order states. Full order
        // lifecycle/stock/COD actions remain covered by existing integration suites.
        await using(var db=f.OpenDb())await db.Orders.ExecuteUpdateAsync(s=>s.SetProperty(o=>o.State,OrderState.Delivered).SetProperty(o=>o.PaymentState,CodPaymentState.Collected));
        var home=await guest.GetFromJsonAsync<CatalogHomeDto>("/api/v1/catalog/home");Assert.IsTrue(home!.PopularitySupported);Assert.AreEqual(seed.ProductId,home.BestSellers.Single().Id);
        await using(var db=f.OpenDb())await db.Orders.ExecuteUpdateAsync(s=>s.SetProperty(o=>o.PaymentState,CodPaymentState.Refunded));Assert.IsEmpty((await guest.GetFromJsonAsync<CatalogPage>("/api/v1/catalog/products?sort=best-selling"))!.Items);
        await using(var db=f.OpenDb())await db.Orders.ExecuteUpdateAsync(s=>s.SetProperty(o=>o.State,OrderState.Returned).SetProperty(o=>o.PaymentState,CodPaymentState.Collected));Assert.IsEmpty((await guest.GetFromJsonAsync<CatalogHomeDto>("/api/v1/catalog/home"))!.BestSellers);
        await using(var db=f.OpenDb())await db.Orders.ExecuteUpdateAsync(s=>s.SetProperty(o=>o.State,OrderState.Delivered));await using(var db=f.OpenDb())await db.Products.Where(p=>p.Id==seed.ProductId).ExecuteUpdateAsync(s=>s.SetProperty(p=>p.Status,PublicationStatus.Archived));Assert.IsEmpty((await guest.GetFromJsonAsync<CatalogHomeDto>("/api/v1/catalog/home"))!.BestSellers);
    }
    [TestMethod]
    public async Task Original_bytes_are_private_downloadable_attachments_and_duplicates_retain_their_own_original()
    {
        await using var f=await PostgresFixture.CreateAsync();using var c=await AdminCatalogTests.StaffAsync(f);var p=await Create(c,"original");using var bitmap=new SKBitmap(128,128);bitmap.Erase(SKColors.DarkSlateGray);using var image=SKImage.FromBitmap(bitmap);using var encoded=image.Encode(SKEncodedImageFormat.Png,100);var original=encoded.ToArray().Concat("TEST ONLY source bytes retained"u8.ToArray()).ToArray();using var form=new MultipartFormDataContent();form.Add(new ByteArrayContent(original),"file","../../TEST-ONLY-source.png");Version(c,p.Version);var uploaded=await c.PostAsync(Root+"/products/"+p.Id+"/media",form);Assert.AreEqual(HttpStatusCode.OK,uploaded.StatusCode,await uploaded.Content.ReadAsStringAsync());p=(await uploaded.Content.ReadFromJsonAsync<AdminProductView>())!;Assert.IsTrue(p.Media.Single().OriginalAvailable);
        var path=Root+"/products/"+p.Id+"/media/"+p.Media[0].Id+"/original";using var anonymous=f.Factory.HttpsClient();Assert.AreEqual(HttpStatusCode.Unauthorized,(await anonymous.GetAsync(path)).StatusCode);var download=await c.GetAsync(path);CollectionAssert.AreEqual(original,await download.Content.ReadAsByteArrayAsync());Assert.AreEqual("attachment",download.Content.Headers.ContentDisposition!.DispositionType);Assert.AreEqual("application/octet-stream",download.Content.Headers.ContentType!.MediaType);Assert.IsTrue(download.Headers.CacheControl!.NoStore);
        Version(c,p.Version);var copyResponse=await c.PostAsJsonAsync(Root+"/products/"+p.Id+"/duplicate",new{});Assert.AreEqual(HttpStatusCode.OK,copyResponse.StatusCode,await copyResponse.Content.ReadAsStringAsync());var copy=(await copyResponse.Content.ReadFromJsonAsync<AdminProductView>())!;download=await c.GetAsync(Root+"/products/"+copy.Id+"/media/"+copy.Media[0].Id+"/original");CollectionAssert.AreEqual(original,await download.Content.ReadAsByteArrayAsync());
        p=await Publish(c,p);var product=await c.GetFromJsonAsync<CatalogProductDto>("/api/v1/catalog/products/"+p.Data.Slug);Assert.IsTrue(product!.Media.Single().Url.EndsWith(".webp",StringComparison.Ordinal));await using var db=f.OpenDb();var key=(await db.ProductMedia.SingleAsync(m=>m.ProductId==p.Id)).ObjectKey;Assert.AreEqual(HttpStatusCode.NotFound,(await anonymous.GetAsync("/api/v1/catalog/assets/"+key)).StatusCode);
    }
    [TestMethod]
    public async Task Homepage_curation_requires_public_products_preserves_manual_sequence_and_hides_later_drafts()
    {
        await using var f=await PostgresFixture.CreateAsync();using var c=await AdminCatalogTests.StaffAsync(f);var a=await Publish(c,await Create(c,"curation-a"));var b=await Publish(c,await Create(c,"curation-b"));
        await EngagementTests.ContentAsync(c,ContentKind.Site,"main",new("TEST ONLY Merchandising","",FeaturedProductIds:[b.Id,a.Id]));var home=await c.GetFromJsonAsync<CatalogHomeDto>("/api/v1/catalog/home");CollectionAssert.AreEqual(new[]{b.Id,a.Id},home!.FeaturedProducts.Select(p=>p.Id).ToArray());
        Version(c,a.Version);await c.PostAsJsonAsync(Root+"/products/"+a.Id+"/unpublish",new{});home=await c.GetFromJsonAsync<CatalogHomeDto>("/api/v1/catalog/home");Assert.AreEqual(b.Id,home!.FeaturedProducts.Single().Id);Assert.IsEmpty(home.BestSellers);Assert.IsFalse(home.PopularitySupported);
    }
}
