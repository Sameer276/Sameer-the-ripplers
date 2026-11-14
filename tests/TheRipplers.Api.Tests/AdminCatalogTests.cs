using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SkiaSharp;
using TheRipplers.Api.Modules.Catalog;
using TheRipplers.Api.Modules.Identity;
using TheRipplers.Api.Modules.Inventory;

namespace TheRipplers.Api.Tests;

[TestClass]
public sealed class AdminCatalogTests
{
    private const string Root = "/api/v1/admin/catalog";
    internal static async Task<HttpClient> StaffAsync(PostgresFixture fixture, string role = "Admin")
    {
        var email = Guid.NewGuid().ToString("N") + "@example.invalid";
        var password = "Aa9!" + Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = new ApplicationUser { UserName = email, Email = email, Kind = AccountKind.Staff };
            Assert.IsTrue((await users.CreateAsync(user,password)).Succeeded);
            Assert.IsTrue((await users.AddToRoleAsync(user,role)).Succeeded);
        }
        var client = fixture.Factory.HttpsClient(); await CsrfAsync(client);
        Assert.AreEqual(HttpStatusCode.OK,(await client.PostAsJsonAsync("/api/v1/auth/admin/login",new LoginRequest(email,password))).StatusCode);
        await CsrfAsync(client); return client;
    }
    private static async Task CsrfAsync(HttpClient client)
    { var data = await client.GetFromJsonAsync<JsonElement>("/api/v1/auth/admin/csrf"); client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");client.DefaultRequestHeaders.Add("X-CSRF-TOKEN",data.GetProperty("token").GetString()); }
    internal static AdminProductInput Input(string suffix = "one") => new("Isolated test garment", "isolated-test-"+suffix,
        "{\"type\":\"doc\",\"content\":[{\"type\":\"paragraph\",\"content\":[{\"type\":\"text\",\"text\":\"Approved test description\",\"marks\":[{\"type\":\"bold\"}]}]}]}", null,
        PublicationStatus.Draft, true, "Test size guide", "Test vendor", "Test type", "Test SEO", "Test metadata", [],[],["fixture"],[],[Variant()]);
    internal static AdminVariantInput Variant(Dictionary<string,string>? options=null) => new(null,options??[],null,null,2500,3000,1000,false,true,true,0.25m,20,15,2,"PK",null,2,false,null,[]);
    private static async Task<AdminProductView> CreatedAsync(HttpClient client, AdminProductInput? input=null)
    { var r=await client.PostAsJsonAsync(Root+"/products",input??Input());Assert.AreEqual(HttpStatusCode.OK,r.StatusCode,await r.Content.ReadAsStringAsync());return (await r.Content.ReadFromJsonAsync<AdminProductView>())!; }
    private static void Version(HttpClient client, uint version) {client.DefaultRequestHeaders.Remove("If-Match");client.DefaultRequestHeaders.TryAddWithoutValidation("If-Match",$"\"{version}\"");}
    [TestMethod]
    public async Task Catalog_requires_identity_role_https_and_csrf()
    {
        await using var f=await PostgresFixture.CreateAsync();using var anonymous=f.Factory.HttpsClient();
        Assert.AreEqual(HttpStatusCode.Unauthorized,(await anonymous.GetAsync(Root+"/products")).StatusCode);
        Assert.AreEqual(HttpStatusCode.Unauthorized,(await anonymous.PostAsync(Root+$"/products/{Guid.NewGuid()}/media",new StringContent("not-a-file"))).StatusCode);
        using var support=await StaffAsync(f,"CustomerSupport");Assert.AreEqual(HttpStatusCode.Forbidden,(await support.GetAsync(Root+"/products")).StatusCode);
        using var manager=await StaffAsync(f,"CatalogManager");Assert.AreEqual(HttpStatusCode.OK,(await manager.GetAsync(Root+"/products")).StatusCode);
        manager.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");Assert.AreEqual(HttpStatusCode.BadRequest,(await manager.PostAsJsonAsync(Root+"/products",Input())).StatusCode);
        Assert.AreEqual(HttpStatusCode.Unauthorized,(await manager.GetAsync("http://localhost"+Root+"/products")).StatusCode); // Secure cookies are not sent over HTTP.
    }
    [TestMethod]
    public async Task Draft_publication_edit_archive_duplicate_and_safe_delete_are_persistent()
    {
        await using var f=await PostgresFixture.CreateAsync();using var c=await StaffAsync(f);var p=await CreatedAsync(c);
        Assert.AreEqual(HttpStatusCode.NotFound,(await c.GetAsync("/api/v1/catalog/products/"+p.Data.Slug)).StatusCode);
        Version(c,p.Version);var published=await c.PostAsJsonAsync(Root+$"/products/{p.Id}/publish",new{});Assert.AreEqual(HttpStatusCode.OK,published.StatusCode,await published.Content.ReadAsStringAsync());p=(await published.Content.ReadFromJsonAsync<AdminProductView>())!;
        var detail=await c.GetFromJsonAsync<CatalogProductDto>("/api/v1/catalog/products/"+p.Data.Slug);Assert.AreEqual(2500m,detail!.Variants[0].Price);StringAssert.Contains(detail.DescriptionHtml!,"<strong>Approved test description</strong>");
        Version(c,p.Version);var edit=await c.PutAsJsonAsync(Root+$"/products/{p.Id}",p.Data with{Title="Updated test garment",Variants=p.Data.Variants.Select(v=>v with{Price=2700}).ToArray()});Assert.AreEqual(HttpStatusCode.OK,edit.StatusCode,await edit.Content.ReadAsStringAsync());p=(await edit.Content.ReadFromJsonAsync<AdminProductView>())!;
        detail=await c.GetFromJsonAsync<CatalogProductDto>("/api/v1/catalog/products/"+p.Data.Slug);Assert.AreEqual("Updated test garment",detail!.Title);Assert.AreEqual(2700m,detail.Variants[0].Price);
        Version(c,p.Version);var duplicate=await c.PostAsJsonAsync(Root+$"/products/{p.Id}/duplicate",new{});Assert.AreEqual(HttpStatusCode.OK,duplicate.StatusCode,await duplicate.Content.ReadAsStringAsync());var copy=(await duplicate.Content.ReadFromJsonAsync<AdminProductView>())!;Assert.AreEqual(PublicationStatus.Draft,copy.Data.Status);Assert.IsNull(copy.Data.Variants[0].Sku);Assert.IsEmpty(copy.Data.Variants[0].Stock);Assert.AreNotEqual(p.Id,copy.Id);
        Version(c,p.Version);var archived=await c.PostAsJsonAsync(Root+$"/products/{p.Id}/archive",new{});Assert.AreEqual(HttpStatusCode.OK,archived.StatusCode);Assert.AreEqual(HttpStatusCode.NotFound,(await c.GetAsync("/api/v1/catalog/products/"+p.Data.Slug)).StatusCode);
        Version(c,copy.Version);Assert.AreEqual(HttpStatusCode.NoContent,(await c.DeleteAsync(Root+$"/products/{copy.Id}?confirmation="+Uri.EscapeDataString(copy.Data.Title))).StatusCode);
        await using var db=f.OpenDb();Assert.IsTrue(await db.AuditLogs.AnyAsync(a=>a.Action=="Catalog.Duplicated"));Assert.AreEqual(1,await db.Products.CountAsync());
    }
    [TestMethod]
    public async Task Twelve_combinations_unique_skus_stock_reservations_and_variant_history_are_safe()
    {
        await using var f=await PostgresFixture.CreateAsync();using var c=await StaffAsync(f);
        var sizes=new[]{"S","M","L","XL"};var colors=new[]{"Black","White","Grey"};
        var rows=sizes.SelectMany(size=>colors.Select(color=>Variant(new(){{"Size",size},{"Color",color}}) with{Sku="TEST-"+size+"-"+color})).ToArray();
        var input=Input() with{Options=[new("Size",sizes),new("Color",colors)],Variants=rows};var p=await CreatedAsync(c,input);Assert.HasCount(12,p.Data.Variants);
        var location=await c.PostAsJsonAsync(Root+"/locations",new AdminLocationInput("Isolated stock room",null));var loc=(await location.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var row=p.Data.Variants[0];Version(c,p.Version);var edited=await c.PutAsJsonAsync(Root+$"/products/{p.Id}",p.Data with{Variants=p.Data.Variants.Select(v=>v.Id==row.Id?v with{Stock=[new(loc,0,5)]}:v).ToArray()});Assert.AreEqual(HttpStatusCode.OK,edited.StatusCode,await edited.Content.ReadAsStringAsync());p=(await edited.Content.ReadFromJsonAsync<AdminProductView>())!;
        Version(c,p.Version);p=(await(await c.PostAsJsonAsync(Root+$"/products/{p.Id}/publish",new{})).Content.ReadFromJsonAsync<AdminProductView>())!;
        await using(var scope=f.Factory.Services.CreateAsyncScope()) await scope.ServiceProvider.GetRequiredService<InventoryService>().ReserveAsync(Guid.NewGuid(),[new(row.Id!.Value,loc,2)],f.Clock.GetUtcNow().AddMinutes(10));
        Version(c,p.Version);var stale=await c.PutAsJsonAsync(Root+$"/products/{p.Id}",p.Data);Assert.AreEqual(HttpStatusCode.PreconditionFailed,stale.StatusCode);
        p=(await c.GetFromJsonAsync<AdminProductView>(Root+$"/products/{p.Id}"))!;Assert.AreEqual(3,p.Data.Variants.Single(v=>v.Id==row.Id).Stock[0].Available);
        var removedSize=row.Options["Size"];var fewer=input with{Options=[new("Size",sizes.Where(s=>s!=removedSize).ToArray()),new("Color",colors)],Variants=p.Data.Variants.Where(v=>v.Options["Size"]!=removedSize).Select(v=>v with{Stock=[]}).ToArray()};Version(c,p.Version);Assert.AreEqual(HttpStatusCode.Conflict,(await c.PutAsJsonAsync(Root+$"/products/{p.Id}",fewer)).StatusCode);
        Version(c,p.Version);Assert.AreEqual(HttpStatusCode.Conflict,(await c.DeleteAsync(Root+$"/products/{p.Id}?confirmation="+Uri.EscapeDataString(p.Data.Title))).StatusCode);
        var invalid=input with{Slug="duplicate-sku",Variants=rows.Select(v=>v with{Sku="SAME"}).ToArray()};Assert.AreEqual(HttpStatusCode.BadRequest,(await c.PostAsJsonAsync(Root+"/products",invalid)).StatusCode);
        var duplicateCombo=input with{Slug="duplicate-combo",Variants=rows.Select(v=>rows[0]).ToArray()};Assert.AreEqual(HttpStatusCode.BadRequest,(await c.PostAsJsonAsync(Root+"/products",duplicateCombo)).StatusCode);
        var usedSku=Input("other") with{Variants=[Variant() with{Sku=rows[0].Sku}]};Assert.AreEqual(HttpStatusCode.Conflict,(await c.PostAsJsonAsync(Root+"/products",usedSku)).StatusCode);
        await using var db=f.OpenDb();Assert.AreEqual(12,await db.ProductVariants.CountAsync());Assert.AreEqual(1,await db.InventoryMovements.CountAsync(m=>m.Kind==MovementKind.Adjustment));
    }
    [TestMethod]
    public async Task Taxonomy_assignments_cycles_pagination_and_concurrency_are_enforced()
    {
        await using var f=await PostgresFixture.CreateAsync();using var c=await StaffAsync(f);
        var cat=await c.PostAsJsonAsync(Root+"/categories",new AdminTaxonomyInput("Test category","test-category",null));var category=await cat.Content.ReadFromJsonAsync<Category>();Assert.IsNotNull(category);
        var sub=await c.PostAsJsonAsync(Root+"/categories",new AdminTaxonomyInput("Test subcategory","test-subcategory",category.Id));var child=await sub.Content.ReadFromJsonAsync<Category>();Assert.IsNotNull(child);
        Version(c,category.Version);Assert.AreEqual(HttpStatusCode.BadRequest,(await c.PutAsJsonAsync(Root+$"/categories/{category.Id}",new AdminTaxonomyInput("Test category","test-category",child.Id))).StatusCode);
        var coll=await c.PostAsJsonAsync(Root+"/collections",new AdminTaxonomyInput("Test collection","test-collection",null,PublicationStatus.Active,true));var collection=(await coll.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var p=await CreatedAsync(c,Input() with{CategoryIds=[child.Id],CollectionIds=[collection]});
        Assert.AreEqual(child.Id,p.Data.CategoryIds[0]);Assert.AreEqual(collection,p.Data.CollectionIds[0]);
        Assert.AreEqual(HttpStatusCode.PreconditionFailed,(await c.PutAsJsonAsync(Root+$"/products/{p.Id}",p.Data)).StatusCode);
        Version(c,p.Version);var updated=await c.PutAsJsonAsync(Root+$"/products/{p.Id}",p.Data with{Title="New title"});Assert.AreEqual(HttpStatusCode.OK,updated.StatusCode);Assert.AreEqual(HttpStatusCode.PreconditionFailed,(await c.PutAsJsonAsync(Root+$"/products/{p.Id}",p.Data)).StatusCode);
        var list=await c.GetFromJsonAsync<JsonElement>(Root+"/products?page=1&pageSize=1&q=New&category="+child.Id);Assert.AreEqual(1,list.GetProperty("totalItems").GetInt32());Assert.AreEqual(1,list.GetProperty("items").GetArrayLength());
        Version(c,child.Version);Assert.AreEqual(HttpStatusCode.Conflict,(await c.DeleteAsync(Root+$"/categories/{child.Id}")).StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest,(await c.GetAsync(Root+"/products?pageSize=10000")).StatusCode);
    }
    [TestMethod]
    public async Task Real_storage_uploads_sniff_bytes_make_derivatives_hide_drafts_and_queue_cleanup()
    {
        await using var f=await PostgresFixture.CreateAsync();f.MediaBaseUrl="https://localhost/api/v1/catalog/assets";using var c=await StaffAsync(f);var p=await CreatedAsync(c);
        using var bitmap=new SKBitmap(800,1000);using(var canvas=new SKCanvas(bitmap))canvas.Clear(SKColors.SlateGray);using var image=SKImage.FromBitmap(bitmap);using var encoded=image.Encode(SKEncodedImageFormat.Png,90);
        Version(c,p.Version);using(var bad=new MultipartFormDataContent()){bad.Add(new ByteArrayContent("<svg onload='alert(1)'/>"u8.ToArray()),"file","photo.jpg");Assert.AreEqual(HttpStatusCode.BadRequest,(await c.PostAsync(Root+$"/products/{p.Id}/media",bad)).StatusCode);}
        using(var tinyBitmap=new SKBitmap(32,32))using(var tinyImage=SKImage.FromBitmap(tinyBitmap))using(var tiny=tinyImage.Encode(SKEncodedImageFormat.Png,90))using(var tinyForm=new MultipartFormDataContent()){tinyForm.Add(new ByteArrayContent(tiny.ToArray()),"file","tiny.png");Assert.AreEqual(HttpStatusCode.BadRequest,(await c.PostAsync(Root+$"/products/{p.Id}/media",tinyForm)).StatusCode);}
        using(var oversize=new MultipartFormDataContent()){oversize.Add(new ByteArrayContent(new byte[8*1024*1024+1]),"file","large.png");Assert.AreEqual(HttpStatusCode.BadRequest,(await c.PostAsync(Root+$"/products/{p.Id}/media",oversize)).StatusCode);}
        using(var data=new MultipartFormDataContent()){data.Add(new ByteArrayContent(encoded.ToArray()),"file","../../untrusted-name.svg");var r=await c.PostAsync(Root+$"/products/{p.Id}/media",data);Assert.AreEqual(HttpStatusCode.OK,r.StatusCode,await r.Content.ReadAsStringAsync());p=(await r.Content.ReadFromJsonAsync<AdminProductView>())!;}
        Assert.HasCount(1,p.Media);var adminImage=await c.GetAsync(p.Media[0].Url);Assert.AreEqual(HttpStatusCode.OK,adminImage.StatusCode);Assert.AreEqual("image/webp",adminImage.Content.Headers.ContentType!.MediaType);
        Version(c,p.Version);var assigned=await c.PutAsJsonAsync(Root+$"/products/{p.Id}",p.Data with{Media=[new(p.Media[0].Id,"Approved test alt text",0)],Variants=p.Data.Variants.Select(v=>v with{MediaId=p.Media[0].Id}).ToArray()});Assert.AreEqual(HttpStatusCode.OK,assigned.StatusCode);p=(await assigned.Content.ReadFromJsonAsync<AdminProductView>())!;
        string key;await using(var db=f.OpenDb()){Assert.IsGreaterThan(1,await db.ProductMediaSources.CountAsync());key=await db.ProductMediaSources.OrderBy(s=>s.Width).Select(s=>s.ObjectKey).FirstAsync();Assert.IsTrue((await db.ProductMedia.SingleAsync()).ObjectKey.StartsWith("private/catalog/",StringComparison.Ordinal));}
        Assert.AreEqual(HttpStatusCode.NotFound,(await c.GetAsync("/api/v1/catalog/assets/"+key)).StatusCode);
        Version(c,p.Version);var rpub=await c.PostAsJsonAsync(Root+$"/products/{p.Id}/publish",new{});Assert.AreEqual(HttpStatusCode.OK,rpub.StatusCode);p=(await rpub.Content.ReadFromJsonAsync<AdminProductView>())!;
        Assert.AreEqual(HttpStatusCode.OK,(await c.GetAsync("/api/v1/catalog/assets/"+key)).StatusCode);
        var detail=await c.GetFromJsonAsync<CatalogProductDto>("/api/v1/catalog/products/"+p.Data.Slug);Assert.HasCount(1,detail!.Media);Assert.AreEqual("Approved test alt text",detail.Media[0].Alt);Assert.AreEqual(p.Media[0].Id,detail.Variants[0].MediaId);Assert.IsFalse(JsonSerializer.Serialize(detail).Contains("private/catalog/",StringComparison.Ordinal));
        Version(c,p.Version);var dup=await c.PostAsJsonAsync(Root+$"/products/{p.Id}/duplicate",new{});Assert.AreEqual(HttpStatusCode.OK,dup.StatusCode,await dup.Content.ReadAsStringAsync());var copied=(await dup.Content.ReadFromJsonAsync<AdminProductView>())!;Assert.HasCount(1,copied.Media);Assert.AreEqual(copied.Media[0].Id,copied.Data.Variants[0].MediaId);
        Version(c,p.Version);var removed=await c.DeleteAsync(Root+$"/products/{p.Id}/media/{p.Media[0].Id}");Assert.AreEqual(HttpStatusCode.OK,removed.StatusCode);Assert.AreEqual(HttpStatusCode.NotFound,(await c.GetAsync("/api/v1/catalog/assets/"+key)).StatusCode);
        await using(var db=f.OpenDb())Assert.AreEqual(1,await db.OutboxMessages.CountAsync(o=>o.Type=="Catalog.MediaDelete"));
        using var cleanup=new CatalogMediaCleanup(f.Factory.Services.GetRequiredService<IServiceScopeFactory>(),Microsoft.Extensions.Logging.Abstractions.NullLogger<CatalogMediaCleanup>.Instance);
        Assert.AreEqual(1,await cleanup.ProcessBatchAsync(CancellationToken.None));Assert.AreEqual(0,await cleanup.ProcessBatchAsync(CancellationToken.None));
        var gone=await Assert.ThrowsExactlyAsync<TheRipplers.Api.Domain.DomainException>(()=>f.Factory.Services.GetRequiredService<CatalogObjectStorage>().ImageAsync(key,CancellationToken.None));Assert.AreEqual(404,gone.Status);
    }
    [TestMethod]
    public async Task Rich_description_rejects_unsafe_links_and_unknown_nodes()
    {
        await using var f=await PostgresFixture.CreateAsync();using var c=await StaffAsync(f);
        var p=Input() with{DescriptionDocument="{\"type\":\"doc\",\"content\":[{\"type\":\"script\"}]}"};Assert.AreEqual(HttpStatusCode.BadRequest,(await c.PostAsJsonAsync(Root+"/products",p)).StatusCode);
        p=Input() with{DescriptionDocument="{\"type\":\"doc\",\"content\":[{\"type\":\"paragraph\",\"content\":[{\"type\":\"text\",\"text\":\"bad link\",\"marks\":[{\"type\":\"link\",\"attrs\":{\"href\":\"javascript:alert(1)\"}}]}]}]}"};Assert.AreEqual(HttpStatusCode.BadRequest,(await c.PostAsJsonAsync(Root+"/products",p)).StatusCode);
        Assert.AreEqual(0,await f.OpenDb().Products.CountAsync());
    }
    [TestMethod]
    public async Task Variant_retirement_and_restoration_keep_identifiers_without_fabricating_stock()
    {
        await using var f=await PostgresFixture.CreateAsync();using var c=await StaffAsync(f);
        var input=Input() with{Options=[new("Size",["S","M"])],Variants=[Variant(new(){{"Size","S"}}),Variant(new(){{"Size","M"}})]};var p=await CreatedAsync(c,input);var original=p.Data.Variants.ToDictionary(v=>v.Options["Size"],v=>v.Id);
        Version(c,p.Version);var small=p.Data with{Options=[new("Size",["S"])],Variants=p.Data.Variants.Where(v=>v.Options["Size"]=="S").ToArray()};var reduced=await c.PutAsJsonAsync(Root+$"/products/{p.Id}",small);Assert.AreEqual(HttpStatusCode.OK,reduced.StatusCode);p=(await reduced.Content.ReadFromJsonAsync<AdminProductView>())!;
        Version(c,p.Version);var restored=await c.PutAsJsonAsync(Root+$"/products/{p.Id}",input);Assert.AreEqual(HttpStatusCode.OK,restored.StatusCode,await restored.Content.ReadAsStringAsync());p=(await restored.Content.ReadFromJsonAsync<AdminProductView>())!;foreach(var v in p.Data.Variants)Assert.AreEqual(original[v.Options["Size"]],v.Id);
        var bad=p.Data with{Variants=p.Data.Variants.Select(v=>v with{Stock=[new(Guid.NewGuid(),0,-1)]}).ToArray()};Version(c,p.Version);Assert.AreEqual(HttpStatusCode.BadRequest,(await c.PutAsJsonAsync(Root+$"/products/{p.Id}",bad)).StatusCode);
        await using var db=f.OpenDb();Assert.AreEqual(2,await db.ProductVariants.CountAsync());Assert.AreEqual(0,await db.InventoryBalances.CountAsync());
    }
    [TestMethod]
    public async Task Legacy_images_without_derivatives_show_an_unavailable_preview_not_a_broken_thumbnail()
    {
        await using var f=await PostgresFixture.CreateAsync();using var c=await StaffAsync(f);var p=await CreatedAsync(c);
        await using(var db=f.OpenDb()){db.ProductMedia.Add(new ProductMedia{ProductId=p.Id,ObjectKey="private/legacy/unavailable.jpg",ContentType="image/jpeg",Width=100,Height=100,SizeBytes=100});await db.SaveChangesAsync();}
        var list=await c.GetFromJsonAsync<JsonElement>(Root+"/products");Assert.AreEqual(JsonValueKind.Null,list.GetProperty("items")[0].GetProperty("imageId").ValueKind);
        var detail=await c.GetFromJsonAsync<AdminProductView>(Root+$"/products/{p.Id}");Assert.HasCount(1,detail!.Media);Assert.IsNull(detail.Media[0].Url);
    }
}
