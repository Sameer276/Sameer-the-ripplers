using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TheRipplers.Api.Domain;
using TheRipplers.Api.Infrastructure;
using TheRipplers.Api.Modules.Engagement;

namespace TheRipplers.Api.Tests;

[TestClass]
public sealed class CustomerServiceMigrationTests
{
    private static ServiceSourcePage Source(string slug, string path, string body) => new("https://theripplers.store"+path,slug,200,body,true,Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(body))));
    private static ServiceSourceManifest Manifest()=>new("https://theripplers.store",[
        Source("about-us","/pages/about-us","TEST ONLY source brand description.\n\n## Our approach\n\n- TEST ONLY original wording."),
        Source("shipping-policy","/pages/shipping-details","TEST ONLY exact shipping source. No actual shipping commitment."),
        Source("returns-exchanges","/pages/return-and-exchange-policy","TEST ONLY source conditions and [unresolved contact]."),
        Source("privacy-policy","/pages/private-policy","TEST ONLY source privacy text. Last Updated: [add date]")]);
    [TestMethod]
    public async Task Source_pages_update_existing_drafts_create_only_missing_page_and_are_idempotent_private_and_persistent()
    {
        await using var f=await PostgresFixture.CreateAsync();using var visitor=f.Factory.HttpsClient();
        await using(var scope=f.Factory.Services.CreateAsyncScope()){
            var db=scope.ServiceProvider.GetRequiredService<RipplersDbContext>();var service=scope.ServiceProvider.GetRequiredService<ContentService>();await BusinessDrafts.PrepareAsync(db);
            var original=await db.ContentDocuments.AsNoTracking().SingleAsync(d=>d.Slug=="shipping-policy");
            await CustomerServiceMigration.ImportAsync(db,service,Manifest(),false);Assert.AreEqual(9,await db.ContentDocuments.CountAsync());Assert.AreEqual(original.DraftJson,(await db.ContentDocuments.AsNoTracking().SingleAsync(d=>d.Id==original.Id)).DraftJson);
            await CustomerServiceMigration.ImportAsync(db,service,Manifest(),true);var first=await db.ContentDocuments.AsNoTracking().OrderBy(d=>d.Slug).Select(d=>new{d.Id,d.DraftJson,d.PublishedJson,d.Version}).ToArrayAsync();
            await CustomerServiceMigration.ImportAsync(db,service,Manifest(),true);var second=await db.ContentDocuments.AsNoTracking().OrderBy(d=>d.Slug).Select(d=>new{d.Id,d.DraftJson,d.PublishedJson,d.Version}).ToArrayAsync();CollectionAssert.AreEqual(first,second);
            Assert.HasCount(10,first);Assert.IsTrue(first.All(d=>d.PublishedJson is null));Assert.AreEqual(0,await db.Orders.CountAsync());Assert.AreEqual(0,await db.Customers.CountAsync());
        }
        await using(var persisted=f.OpenDb())foreach(var page in Manifest().Pages){var doc=await persisted.ContentDocuments.SingleAsync(d=>d.Slug==page.TargetSlug);Assert.AreEqual("DRAFT — NOT APPROVED FOR PUBLICATION\n\n"+page.Body,ContentService.Read(doc.DraftJson).Body);Assert.IsNull(doc.PublishedJson);Assert.IsNotNull(await persisted.BrandSettings.SingleOrDefaultAsync(s=>s.Key=="ServiceSource:"+page.TargetSlug));}
        foreach(var page in Manifest().Pages)Assert.AreEqual(System.Net.HttpStatusCode.NotFound,(await visitor.GetAsync("/api/v1/content/pages/"+page.TargetSlug)).StatusCode);
    }
    [TestMethod]
    public async Task Owner_edits_and_existing_publication_are_preserved_instead_of_overwritten()
    {
        await using var f=await PostgresFixture.CreateAsync();using var admin=await AdminCatalogTests.StaffAsync(f);
        await EngagementTests.ContentAsync(admin,ContentKind.Page,"about-us",new("TEST ONLY owner about","TEST ONLY approved owner copy."));
        await using var scope=f.Factory.Services.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<RipplersDbContext>();var service=scope.ServiceProvider.GetRequiredService<ContentService>();var before=await db.ContentDocuments.AsNoTracking().SingleAsync();
        await CustomerServiceMigration.ImportAsync(db,service,Manifest(),true);var after=await db.ContentDocuments.AsNoTracking().SingleAsync(d=>d.Id==before.Id);Assert.AreEqual(before.DraftJson,after.DraftJson);Assert.AreEqual(before.PublishedJson,after.PublishedJson);
        var shipping=await db.ContentDocuments.SingleAsync(d=>d.Slug=="shipping-policy");shipping.DraftJson=JsonSerializer.Serialize(ContentService.Read(shipping.DraftJson) with{Body="TEST ONLY owner-edited shipping draft"},ContentService.Json);await db.SaveChangesAsync();
        await CustomerServiceMigration.ImportAsync(db,service,Manifest(),true);Assert.AreEqual("TEST ONLY owner-edited shipping draft",ContentService.Read((await db.ContentDocuments.AsNoTracking().SingleAsync(d=>d.Id==shipping.Id)).DraftJson).Body);
    }
    [TestMethod]
    public async Task Unverified_unavailable_or_tampered_source_rejects_whole_manifest_before_writes()
    {
        await using var f=await PostgresFixture.CreateAsync();using var visitor=f.Factory.HttpsClient();await using var scope=f.Factory.Services.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<RipplersDbContext>();var service=scope.ServiceProvider.GetRequiredService<ContentService>();
        foreach(var bad in new[]{Manifest().Pages[0] with{HttpStatus=404},Manifest().Pages[0] with{SourceTextVerified=false},Manifest().Pages[0] with{Body="modified"},Manifest().Pages[0] with{SourceUrl="https://other.invalid/pages/about-us"}}){var manifest=Manifest();manifest.Pages[0]=bad;await Assert.ThrowsAsync<DomainException>(()=>CustomerServiceMigration.ImportAsync(db,service,manifest,true));Assert.AreEqual(0,await db.ContentDocuments.CountAsync());}
    }
    [TestMethod]
    public async Task Explicit_approval_publishes_only_exact_source_pages_and_repeat_is_unchanged()
    {
        await using var f=await PostgresFixture.CreateAsync();using var visitor=f.Factory.HttpsClient();await using var scope=f.Factory.Services.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<RipplersDbContext>();var service=scope.ServiceProvider.GetRequiredService<ContentService>();await BusinessDrafts.PrepareAsync(db);
        await CustomerServiceMigration.ImportAsync(db,service,Manifest(),true);await Assert.ThrowsAsync<DomainException>(()=>CustomerServiceMigration.PublishSourceAsync(db,service,Manifest(),false));Assert.AreEqual(0,await db.ContentDocuments.CountAsync(d=>d.PublishedJson!=null));
        await CustomerServiceMigration.PublishSourceAsync(db,service,Manifest(),true);
        foreach(var source in Manifest().Pages){var response=await visitor.GetAsync("/api/v1/content/pages/"+source.TargetSlug);Assert.AreEqual(System.Net.HttpStatusCode.OK,response.StatusCode);var body=await response.Content.ReadFromJsonAsync<JsonElement>();Assert.AreEqual(source.Body,body.GetProperty("content").GetProperty("body").GetString());}
        Assert.AreEqual(4,await db.ContentDocuments.CountAsync(d=>d.PublishedJson!=null));var events=await db.AuditLogs.CountAsync();await CustomerServiceMigration.PublishSourceAsync(db,service,Manifest(),true);Assert.AreEqual(events,await db.AuditLogs.CountAsync());
        Assert.AreEqual(4,await db.AuditLogs.CountAsync(a=>a.Action=="Content.Published"));Assert.IsNull((await db.ContentDocuments.SingleAsync(d=>d.Slug=="cash-on-delivery")).PublishedJson);
    }
    [TestMethod]
    public async Task Approval_does_not_publish_anything_if_a_reviewed_source_draft_changed()
    {
        await using var f=await PostgresFixture.CreateAsync();using var visitor=f.Factory.HttpsClient();await using var scope=f.Factory.Services.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<RipplersDbContext>();var service=scope.ServiceProvider.GetRequiredService<ContentService>();await CustomerServiceMigration.ImportAsync(db,service,Manifest(),true);
        var draft=await db.ContentDocuments.SingleAsync(d=>d.Slug=="privacy-policy");draft.DraftJson=JsonSerializer.Serialize(ContentService.Read(draft.DraftJson) with{Body="TEST ONLY new owner wording not reviewed"},ContentService.Json);await db.SaveChangesAsync();
        await Assert.ThrowsAsync<DomainException>(()=>CustomerServiceMigration.PublishSourceAsync(db,service,Manifest(),true));Assert.AreEqual(0,await db.ContentDocuments.CountAsync(d=>d.PublishedJson!=null));
    }

    [TestMethod]
    public async Task Contact_uses_only_already_published_source_details_without_inventing_information()
    {
        await using var f=await PostgresFixture.CreateAsync();using var visitor=f.Factory.HttpsClient();await using var scope=f.Factory.Services.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<RipplersDbContext>();var service=scope.ServiceProvider.GetRequiredService<ContentService>();await BusinessDrafts.PrepareAsync(db);
        var manifest=Manifest();manifest.Pages[2]=Source("returns-exchanges","/pages/return-and-exchange-policy","TEST ONLY source policy.\n\n## 8. Contact Us\n\nTEST ONLY source contact details.\nWhatsApp: [03120000000]\nEmail: [test-only@example.invalid]");
        await CustomerServiceMigration.ImportAsync(db,service,manifest,true);
        await Assert.ThrowsAsync<DomainException>(()=>CustomerServiceMigration.PublishContactAsync(db,service,manifest,true));
        await CustomerServiceMigration.PublishSourceAsync(db,service,manifest,true);await Assert.ThrowsAsync<DomainException>(()=>CustomerServiceMigration.PublishContactAsync(db,service,manifest,false));
        await CustomerServiceMigration.PublishContactAsync(db,service,manifest,true);var response=await visitor.GetAsync("/api/v1/content/pages/contact");Assert.AreEqual(System.Net.HttpStatusCode.OK,response.StatusCode);var data=await response.Content.ReadFromJsonAsync<JsonElement>();var body=data.GetProperty("content").GetProperty("body").GetString()!;
        Assert.IsTrue(body.Contains("[03120000000](https://wa.me/923120000000)",StringComparison.Ordinal));Assert.IsTrue(body.Contains("[test-only@example.invalid](mailto:test-only@example.invalid)",StringComparison.Ordinal));Assert.IsFalse(body.Contains("APPROVAL REQUIRED",StringComparison.Ordinal));
        var events=await db.AuditLogs.CountAsync();await CustomerServiceMigration.PublishContactAsync(db,service,manifest,true);Assert.AreEqual(events,await db.AuditLogs.CountAsync());Assert.AreEqual(5,await db.ContentDocuments.CountAsync(d=>d.PublishedJson!=null));
    }

}
