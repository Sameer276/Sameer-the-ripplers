using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SkiaSharp;
using TheRipplers.Api.Modules.Engagement;

namespace TheRipplers.Api.Tests;

[TestClass]
public sealed class BusinessConfigurationTests
{
    private const string Root="/api/v1/admin/content/";
    private static async Task<JsonElement> Write(HttpClient admin,Guid id,long version,ContentSaveInput input)
    {using var r=new HttpRequestMessage(HttpMethod.Put,Root+id){Content=JsonContent.Create(input)};r.Headers.Add("If-Match",$"\"{version}\"");var response=await admin.SendAsync(r);Assert.AreEqual(HttpStatusCode.OK,response.StatusCode,await response.Content.ReadAsStringAsync());return await response.Content.ReadFromJsonAsync<JsonElement>();}
    private static async Task<HttpResponseMessage> Action(HttpClient admin,JsonElement doc,string action,object input)
    {using var r=new HttpRequestMessage(HttpMethod.Post,Root+doc.GetProperty("id").GetGuid()+"/"+action){Content=JsonContent.Create(input)};r.Headers.Add("If-Match",$"\"{doc.GetProperty("version").GetInt64()}\"");return await admin.SendAsync(r);}

    [TestMethod]
    public async Task Preparation_is_idempotent_private_and_preserves_existing_content_and_business_records()
    {
        await using var f=await PostgresFixture.CreateAsync();using var admin=await AdminCatalogTests.StaffAsync(f);
        await EngagementTests.ContentAsync(admin,ContentKind.Page,"contact",new("TEST ONLY Existing Contact","TEST ONLY owner supplied content."));
        await using var before=f.OpenDb();var existing=await before.ContentDocuments.AsNoTracking().SingleAsync();
        Assert.AreEqual(HttpStatusCode.OK,(await admin.PostAsJsonAsync(Root+"prepare-business",new{})).StatusCode);Assert.AreEqual(HttpStatusCode.OK,(await admin.PostAsJsonAsync(Root+"prepare-business",new{})).StatusCode);
        await using var check=f.OpenDb();Assert.AreEqual(9,await check.ContentDocuments.CountAsync());var contact=await check.ContentDocuments.SingleAsync(d=>d.Id==existing.Id);Assert.AreEqual(existing.DraftJson,contact.DraftJson);Assert.AreEqual(existing.PublishedJson,contact.PublishedJson);Assert.AreEqual(8,await check.ContentDocuments.CountAsync(d=>d.PublishedJson==null));Assert.AreEqual(0,await check.Orders.CountAsync());Assert.AreEqual(0,await check.Customers.CountAsync());
        using var guest=f.Factory.HttpsClient();Assert.AreEqual(HttpStatusCode.NotFound,(await guest.GetAsync("/api/v1/content/pages/privacy-policy")).StatusCode);var site=await guest.GetFromJsonAsync<JsonElement>("/api/v1/content/site");Assert.AreEqual(JsonValueKind.Null,site.GetProperty("site").ValueKind);Assert.AreEqual(1,site.GetProperty("pages").GetArrayLength());
    }
    [TestMethod]
    public async Task Policy_placeholders_block_publication_then_preview_history_and_unpublish_preserve_drafts()
    {
        await using var f=await PostgresFixture.CreateAsync();using var admin=await AdminCatalogTests.StaffAsync(f);await admin.PostAsJsonAsync(Root+"prepare-business",new{});await using var db=f.OpenDb();var entity=await db.ContentDocuments.SingleAsync(d=>d.Slug=="cash-on-delivery");var doc=await admin.GetFromJsonAsync<JsonElement>(Root+entity.Id);
        Assert.AreEqual(HttpStatusCode.UnprocessableEntity,(await Action(admin,doc,"publish",new PublishInput(true))).StatusCode);
        doc=await Write(admin,entity.Id,doc.GetProperty("version").GetInt64(),new(ContentKind.Page,entity.Slug,new("TEST ONLY COD","TEST ONLY approved synthetic COD wording.")));
        Assert.AreEqual(HttpStatusCode.BadRequest,(await Action(admin,doc,"publish",new PublishInput(false))).StatusCode);var published=await Action(admin,doc,"publish",new PublishInput(true));Assert.AreEqual(HttpStatusCode.OK,published.StatusCode);doc=await published.Content.ReadFromJsonAsync<JsonElement>();
        using var guest=f.Factory.HttpsClient();Assert.AreEqual(HttpStatusCode.OK,(await guest.GetAsync("/api/v1/content/pages/cash-on-delivery")).StatusCode);
        doc=await Write(admin,entity.Id,doc.GetProperty("version").GetInt64(),new(ContentKind.Page,entity.Slug,new("TEST ONLY COD","TEST ONLY private revision.")));
        Assert.IsFalse((await guest.GetStringAsync("/api/v1/content/pages/cash-on-delivery")).Contains("private revision",StringComparison.Ordinal));
        var history=await admin.GetFromJsonAsync<JsonElement>(Root+entity.Id+"/history?page=1");Assert.IsTrue(history.GetProperty("items").EnumerateArray().Any(e=>e.GetProperty("action").GetString()=="Content.DraftSaved"));Assert.IsFalse(history.ToString().Contains("private revision",StringComparison.Ordinal));
        var result=await Action(admin,doc,"unpublish",new{});Assert.AreEqual(HttpStatusCode.OK,result.StatusCode);var unpublished=await result.Content.ReadFromJsonAsync<JsonElement>();Assert.AreEqual("TEST ONLY private revision.",unpublished.GetProperty("draft").GetProperty("body").GetString());Assert.AreEqual(HttpStatusCode.NotFound,(await guest.GetAsync("/api/v1/content/pages/cash-on-delivery")).StatusCode);
        Assert.AreEqual(HttpStatusCode.PreconditionFailed,(await Action(admin,doc,"publish",new PublishInput(true))).StatusCode);Assert.IsTrue(ContentService.Legal("cash-on-delivery"));Assert.IsTrue(ContentService.Legal("cancellation-policy"));
    }
    [TestMethod]
    public async Task Business_validation_rejects_untrusted_links_contacts_and_cross_document_images()
    {
        await using var f=await PostgresFixture.CreateAsync();using var admin=await AdminCatalogTests.StaffAsync(f);var id=Guid.NewGuid();
        foreach(var b in new[]{new BusinessConfiguration(ContactEmail:"bad\r\n@example.invalid"),new BusinessConfiguration(SupportPhone:"+15555555555"),new BusinessConfiguration(SocialLinks:[new("TEST","javascript:alert(1)")]),new BusinessConfiguration(SocialLinks:[new("TEST","https://instagram.com.attacker.invalid/profile")]),new BusinessConfiguration(SocialLinks:[new("TEST","https://user:secret@instagram.com/profile")]),new BusinessConfiguration(LogoId:Guid.NewGuid()),new BusinessConfiguration(BrandName:"Unapproved"),new BusinessConfiguration(DispatchCity:"Karachi")})
        {using var r=new HttpRequestMessage(HttpMethod.Put,Root+id){Content=JsonContent.Create(new ContentSaveInput(ContentKind.Site,"main",new("TEST ONLY Settings","",Business:b)))};r.Headers.Add("If-Match","\"0\"");Assert.AreEqual(HttpStatusCode.BadRequest,(await admin.SendAsync(r)).StatusCode);}
        await using var db=f.OpenDb();Assert.AreEqual(0,await db.ContentDocuments.CountAsync());
    }
    [TestMethod]
    public async Task Business_images_remain_private_until_selected_and_published_and_disappear_on_unpublish()
    {
        await using var f=await PostgresFixture.CreateAsync();using var admin=await AdminCatalogTests.StaffAsync(f);var doc=await EngagementTests.ContentAsync(admin,ContentKind.Site,"main",new("TEST ONLY Business","",Business:new()),false);var id=doc.GetProperty("id").GetGuid();
        using var bitmap=new SKBitmap(100,100);bitmap.Erase(SKColors.DarkSlateGray);using var image=SKImage.FromBitmap(bitmap);using var encoded=image.Encode(SKEncodedImageFormat.Webp,80);using var form=new MultipartFormDataContent();form.Add(new ByteArrayContent(encoded.ToArray()),"file","test-only-business.webp");using var upload=new HttpRequestMessage(HttpMethod.Post,Root+id+"/images"){Content=form};upload.Headers.Add("If-Match",$"\"{doc.GetProperty("version").GetInt64()}\"");var response=await admin.SendAsync(upload);Assert.AreEqual(HttpStatusCode.OK,response.StatusCode);doc=await response.Content.ReadFromJsonAsync<JsonElement>();var asset=doc.GetProperty("assets")[0].GetProperty("id").GetGuid();using var reader=f.Factory.HttpsClient();Assert.AreEqual(HttpStatusCode.NotFound,(await reader.GetAsync("/api/v1/content/assets/"+asset+"/100")).StatusCode);
        doc=await Write(admin,id,doc.GetProperty("version").GetInt64(),new(ContentKind.Site,"main",new("TEST ONLY Business","",Business:new(LogoId:asset,LogoAlt:"TEST ONLY original swatch; not a brand logo",FaviconId:asset))));response=await Action(admin,doc,"publish",new PublishInput(true));Assert.AreEqual(HttpStatusCode.OK,response.StatusCode);doc=await response.Content.ReadFromJsonAsync<JsonElement>();var site=await reader.GetFromJsonAsync<JsonElement>("/api/v1/content/site");Assert.AreNotEqual(JsonValueKind.Null,site.GetProperty("site").GetProperty("logo").ValueKind);Assert.AreNotEqual(JsonValueKind.Null,site.GetProperty("site").GetProperty("favicon").ValueKind);Assert.AreEqual(HttpStatusCode.OK,(await reader.GetAsync(site.GetProperty("site").GetProperty("logo").GetProperty("url").GetString())).StatusCode);
        Assert.AreEqual(HttpStatusCode.OK,(await Action(admin,doc,"unpublish",new{})).StatusCode);Assert.AreEqual(HttpStatusCode.NotFound,(await reader.GetAsync("/api/v1/content/assets/"+asset+"/100")).StatusCode);Assert.AreEqual(JsonValueKind.Null,(await reader.GetFromJsonAsync<JsonElement>("/api/v1/content/site")).GetProperty("site").ValueKind);
    }
    [TestMethod]
    public async Task Business_writes_and_publication_require_admin_while_cms_history_and_csrf_stay_protected()
    {
        await using var f=await PostgresFixture.CreateAsync();using var admin=await AdminCatalogTests.StaffAsync(f);using var editor=await AdminCatalogTests.StaffAsync(f,"ContentEditor");using var support=await AdminCatalogTests.StaffAsync(f,"CustomerSupport");using var anonymous=f.Factory.HttpsClient();var id=Guid.NewGuid();
        Assert.AreEqual(HttpStatusCode.Forbidden,(await editor.PostAsJsonAsync(Root+"prepare-business",new{})).StatusCode);Assert.AreEqual(HttpStatusCode.Forbidden,(await support.GetAsync(Root)).StatusCode);
        var input=new ContentSaveInput(ContentKind.Site,"main",new("TEST ONLY Business","",Business:new()));using var r=new HttpRequestMessage(HttpMethod.Put,Root+id){Content=JsonContent.Create(input)};r.Headers.Add("If-Match","\"0\"");Assert.AreEqual(HttpStatusCode.Forbidden,(await editor.SendAsync(r)).StatusCode);
        var doc=await Write(admin,id,0,input);Assert.AreEqual(HttpStatusCode.Forbidden,(await Action(editor,doc,"publish",new PublishInput(true))).StatusCode);Assert.AreEqual(HttpStatusCode.Forbidden,(await Action(editor,doc,"archive",new{})).StatusCode);Assert.AreEqual(HttpStatusCode.Forbidden,(await Action(editor,doc,"unpublish",new{})).StatusCode);Assert.AreEqual(HttpStatusCode.Unauthorized,(await anonymous.GetAsync(Root+id+"/history")).StatusCode);
        var history=await admin.GetAsync(Root+id+"/history");Assert.IsTrue(history.Headers.CacheControl?.NoStore);admin.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");Assert.AreEqual(HttpStatusCode.BadRequest,(await Action(admin,doc,"unpublish",new{})).StatusCode);
    }
}
