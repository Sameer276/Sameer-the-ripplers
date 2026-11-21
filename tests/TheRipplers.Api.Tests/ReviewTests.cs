using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SkiaSharp;
using TheRipplers.Api.Modules.Reviews;
using TheRipplers.Api.Modules.Catalog;

namespace TheRipplers.Api.Tests;

[TestClass]
public sealed class ReviewTests
{
 private const string Root="/api/v1/admin/reviews";
 private static ReviewInput Input(string title="TEST ONLY review")=>new("TEST ONLY customer",title,"TEST ONLY isolated customer feedback, not a real endorsement.",4);
 private static void Version(HttpClient client,ReviewView review){client.DefaultRequestHeaders.Remove("If-Match");client.DefaultRequestHeaders.Add("If-Match",$"\"{review.Version}\"");}
 private static async Task<ReviewView> Create(HttpClient client,ReviewInput? input=null){var response=await client.PostAsJsonAsync(Root,input??Input());Assert.AreEqual(HttpStatusCode.OK,response.StatusCode,await response.Content.ReadAsStringAsync());return(await response.Content.ReadFromJsonAsync<ReviewView>())!;}

 [TestMethod]
 public async Task Review_lifecycle_persists_and_publication_changes_are_visible_without_stale_cache()
 {
  await using var f=await PostgresFixture.CreateAsync();using var admin=await AdminCatalogTests.StaffAsync(f);using var visitor=f.Factory.HttpsClient();
  var review=await Create(admin);Assert.IsFalse(review.IsPublished);Assert.HasCount(0,(await visitor.GetFromJsonAsync<ReviewPage>("/api/v1/reviews"))!.Items);
  Version(admin,review);var published=await admin.PatchAsJsonAsync(Root+$"/{review.Id}/publish",new ReviewPublishInput(true));review=(await published.Content.ReadFromJsonAsync<ReviewView>())!;
  var response=await visitor.GetAsync("/api/v1/reviews");Assert.IsTrue(response.Headers.CacheControl!.NoStore);Assert.HasCount(1,(await response.Content.ReadFromJsonAsync<ReviewPage>())!.Items);
  Version(admin,review);var edited=await admin.PutAsJsonAsync(Root+$"/{review.Id}",Input("TEST ONLY edited") with{IsPublished=true});Assert.AreEqual(HttpStatusCode.OK,edited.StatusCode);review=(await edited.Content.ReadFromJsonAsync<ReviewView>())!;
  Assert.AreEqual("TEST ONLY edited",(await visitor.GetFromJsonAsync<ReviewPage>("/api/v1/reviews"))!.Items.Single().Title);
  Version(admin,review);review=(await(await admin.PatchAsJsonAsync(Root+$"/{review.Id}/publish",new ReviewPublishInput(false))).Content.ReadFromJsonAsync<ReviewView>())!;
  Assert.HasCount(0,(await visitor.GetFromJsonAsync<ReviewPage>("/api/v1/reviews"))!.Items);
  Version(admin,review);Assert.AreEqual(HttpStatusCode.NoContent,(await admin.DeleteAsync(Root+$"/{review.Id}")).StatusCode);
  await using var db=f.OpenDb();Assert.IsFalse(await db.CustomerReviews.AnyAsync());Assert.IsTrue(await db.AuditLogs.AnyAsync(a=>a.EntityId==review.Id&&a.Action=="Review.Deleted"));
 }

 [TestMethod]
 public async Task Admin_review_endpoints_require_admin_role_https_and_csrf()
 {
  await using var f=await PostgresFixture.CreateAsync();using var anonymous=f.Factory.HttpsClient();Assert.AreEqual(HttpStatusCode.Unauthorized,(await anonymous.GetAsync(Root)).StatusCode);
  using var manager=await AdminCatalogTests.StaffAsync(f,"CatalogManager");Assert.AreEqual(HttpStatusCode.Forbidden,(await manager.GetAsync(Root)).StatusCode);
  using var admin=await AdminCatalogTests.StaffAsync(f);admin.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");Assert.AreEqual(HttpStatusCode.BadRequest,(await admin.PostAsJsonAsync(Root,Input())).StatusCode);
  Assert.AreEqual(HttpStatusCode.OK,(await anonymous.GetAsync("/api/v1/reviews")).StatusCode);
 }

 [TestMethod]
 public async Task Review_validation_and_concurrency_prevent_invalid_or_lost_edits()
 {
  await using var f=await PostgresFixture.CreateAsync();using var admin=await AdminCatalogTests.StaffAsync(f);
  foreach(var input in new[]{Input() with{CustomerName=" "},Input() with{CustomerName=new string('x',101)},Input() with{Title=new string('x',151)},Input() with{Description=new string('x',2001)},Input() with{Rating=0},Input() with{Rating=6},Input() with{DisplayOrder=-1},Input() with{ProductId=Guid.NewGuid()}})
   Assert.AreEqual(HttpStatusCode.BadRequest,(await admin.PostAsJsonAsync(Root,input)).StatusCode);
  var review=await Create(admin);Assert.AreEqual((HttpStatusCode)428,(await admin.PutAsJsonAsync(Root+$"/{review.Id}",Input())).StatusCode);
  Version(admin,review);var response=await admin.PutAsJsonAsync(Root+$"/{review.Id}",Input("TEST ONLY current"));Assert.AreEqual(HttpStatusCode.OK,response.StatusCode);
  Assert.AreEqual(HttpStatusCode.PreconditionFailed,(await admin.PutAsJsonAsync(Root+$"/{review.Id}",Input("TEST ONLY stale"))).StatusCode);
 }

 [TestMethod]
 public async Task Filtering_pagination_and_ordering_are_database_driven()
 {
  await using var f=await PostgresFixture.CreateAsync();using var admin=await AdminCatalogTests.StaffAsync(f);using var visitor=f.Factory.HttpsClient();
  var first=await Create(admin,Input("TEST ONLY first") with{IsPublished=true,DisplayOrder=2});f.Clock.Advance(TimeSpan.FromMinutes(1));
  var latest=await Create(admin,Input("TEST ONLY latest") with{IsPublished=true,DisplayOrder=2});var ordered=await Create(admin,Input("TEST ONLY ordered") with{IsPublished=true,DisplayOrder=0});await Create(admin,Input("TEST ONLY hidden"));
  var page=(await visitor.GetFromJsonAsync<ReviewPage>("/api/v1/reviews?pageSize=2"))!;Assert.AreEqual(3,page.TotalItems);Assert.HasCount(2,page.Items);Assert.AreEqual(ordered.Id,page.Items[0].Id);Assert.AreEqual(latest.Id,page.Items[1].Id);
  Assert.AreEqual(first.Id,(await visitor.GetFromJsonAsync<ReviewPage>("/api/v1/reviews?page=2&pageSize=2"))!.Items.Single().Id);
  Assert.AreEqual(1,(await admin.GetFromJsonAsync<ReviewPage>(Root+"?q=hidden&status=Draft"))!.TotalItems);
  Assert.AreEqual(HttpStatusCode.BadRequest,(await visitor.GetAsync("/api/v1/reviews?page=0")).StatusCode);
 }

 [TestMethod]
 public async Task Review_product_thumbnails_respect_visibility_and_deleted_products_become_unassigned()
 {
  await using var f=await PostgresFixture.CreateAsync();var catalog=await CatalogFixture.SeedAsync(f);using var admin=await AdminCatalogTests.StaffAsync(f);using var visitor=f.Factory.HttpsClient();
  var review=await Create(admin,Input() with{ProductId=catalog.First.Id,IsPublished=true});var result=(await visitor.GetFromJsonAsync<ReviewPage>("/api/v1/reviews"))!.Items.Single();Assert.AreEqual(catalog.First.Title,result.Product!.Name);Assert.IsNotNull(result.Product.ImageUrl);
  Version(admin,review);review=(await(await admin.PutAsJsonAsync(Root+$"/{review.Id}",Input() with{ProductId=catalog.Draft.Id,IsPublished=true})).Content.ReadFromJsonAsync<ReviewView>())!;
  Assert.IsNull((await visitor.GetFromJsonAsync<ReviewPage>("/api/v1/reviews"))!.Items.Single().Product);
  await using(var db=f.OpenDb()){var disposable=new Product{Title="TEST ONLY removable association",Slug="review-product-delete"};db.Products.Add(disposable);await db.SaveChangesAsync();Version(admin,review);review=(await(await admin.PutAsJsonAsync(Root+$"/{review.Id}",Input() with{ProductId=disposable.Id,IsPublished=true})).Content.ReadFromJsonAsync<ReviewView>())!;db.Products.Remove(disposable);await db.SaveChangesAsync();}
  Assert.IsNull((await admin.GetFromJsonAsync<ReviewView>(Root+$"/{review.Id}"))!.ProductId);
 }

 [TestMethod]
 public async Task Public_review_projection_has_a_bounded_query_count_with_many_product_associations()
 {
  await using var f=await PostgresFixture.CreateAsync();var catalog=await CatalogFixture.SeedAsync(f);
  await using(var db=f.OpenDb()){db.CustomerReviews.AddRange(Enumerable.Range(0,20).Select(index=>new CustomerReview{CustomerName="TEST ONLY customer",Title="TEST ONLY review "+index,Description="Isolated review query fixture.",Rating=5,ProductId=catalog.First.Id,IsPublished=true}));await db.SaveChangesAsync();}
  using var visitor=f.Factory.HttpsClient();f.Queries.Reset();var page=(await visitor.GetFromJsonAsync<ReviewPage>("/api/v1/reviews?pageSize=20"))!;
  Assert.HasCount(20,page.Items);Assert.IsTrue(page.Items.All(review=>review.Product?.ImageUrl is not null));Assert.IsLessThanOrEqualTo(5,f.Queries.Count);
 }

 [TestMethod]
 public async Task Review_images_are_validated_reencoded_private_until_published_and_revoked_on_unpublish()
 {
  await using var f=await PostgresFixture.CreateAsync();using var admin=await AdminCatalogTests.StaffAsync(f);using var visitor=f.Factory.HttpsClient();var review=await Create(admin);
  using var bitmap=new SKBitmap(128,128);bitmap.Erase(SKColors.DarkOliveGreen);using var image=SKImage.FromBitmap(bitmap);using var encoded=image.Encode(SKEncodedImageFormat.Png,100);
  Version(admin,review);using(var invalid=new MultipartFormDataContent()){invalid.Add(new ByteArrayContent("<svg onload='alert(1)'/>"u8.ToArray()),"file","unsafe.png");Assert.AreEqual(HttpStatusCode.BadRequest,(await admin.PostAsync(Root+$"/{review.Id}/image",invalid)).StatusCode);}
  Version(admin,review);using(var upload=new MultipartFormDataContent()){upload.Add(new ByteArrayContent(encoded.ToArray()),"file","TEST-review.png");var response=await admin.PostAsync(Root+$"/{review.Id}/image",upload);Assert.AreEqual(HttpStatusCode.OK,response.StatusCode,await response.Content.ReadAsStringAsync());review=(await response.Content.ReadFromJsonAsync<ReviewView>())!;}
  Assert.AreEqual("image/webp",(await admin.GetAsync(review.ImageUrl)).Content.Headers.ContentType!.MediaType);
  var publicImage=review.ImageUrl!.Replace("/admin/reviews/","/reviews/");Assert.AreEqual(HttpStatusCode.NotFound,(await visitor.GetAsync(publicImage)).StatusCode);
  Version(admin,review);review=(await(await admin.PatchAsJsonAsync(Root+$"/{review.Id}/publish",new ReviewPublishInput(true))).Content.ReadFromJsonAsync<ReviewView>())!;
  var publicResponse=await visitor.GetAsync(publicImage);Assert.AreEqual(HttpStatusCode.OK,publicResponse.StatusCode);Assert.IsTrue(publicResponse.Headers.CacheControl!.NoStore);
  Version(admin,review);review=(await(await admin.PatchAsJsonAsync(Root+$"/{review.Id}/publish",new ReviewPublishInput(false))).Content.ReadFromJsonAsync<ReviewView>())!;Assert.AreEqual(HttpStatusCode.NotFound,(await visitor.GetAsync(publicImage)).StatusCode);
  Version(admin,review);review=(await(await admin.DeleteAsync(Root+$"/{review.Id}/image")).Content.ReadFromJsonAsync<ReviewView>())!;Assert.IsNull(review.ImageUrl);
 }
 private static byte[] Photo(){using var bitmap=new SKBitmap(128,160);bitmap.Erase(SKColors.DarkOliveGreen);using var image=SKImage.FromBitmap(bitmap);using var data=image.Encode(SKEncodedImageFormat.Png,100);return data.ToArray();}
 private static MultipartFormDataContent Photos(int count,byte[]? bytes=null){var form=new MultipartFormDataContent();for(var i=0;i<count;i++)form.Add(new ByteArrayContent(bytes??Photo()),"files","TEST-photo.png");return form;}
 [TestMethod]
 public async Task Gallery_supports_zero_to_three_photos_order_replace_remove_and_safe_cleanup()
 {
  await using var f=await PostgresFixture.CreateAsync();using var admin=await AdminCatalogTests.StaffAsync(f);using var visitor=f.Factory.HttpsClient();var review=await Create(admin);
  Assert.HasCount(0,review.Images);
  foreach(var count in new[]{1,2}){Version(admin,review);using var form=Photos(count);var response=await admin.PostAsync(Root+$"/{review.Id}/images",form);Assert.AreEqual(HttpStatusCode.OK,response.StatusCode,await response.Content.ReadAsStringAsync());review=(await response.Content.ReadFromJsonAsync<ReviewView>())!;Assert.HasCount(count==1?1:3,review.Images);}
  var original=review.Images.Select(i=>i.Id).ToArray();Assert.AreEqual(review.Images[0].ImageUrl,review.ImageUrl);
  Version(admin,review);using(var fourth=Photos(1))Assert.AreEqual(HttpStatusCode.BadRequest,(await admin.PostAsync(Root+$"/{review.Id}/images",fourth)).StatusCode);
  Version(admin,review);using(var oversized=Photos(1,new byte[5*1024*1024+1]))Assert.AreEqual(HttpStatusCode.BadRequest,(await admin.PutAsync(Root+$"/{review.Id}/images/{original[0]}",oversized)).StatusCode);
  Version(admin,review);review=(await(await admin.PutAsJsonAsync(Root+$"/{review.Id}/images/order",new ReviewImageOrder(original.Reverse().ToArray()))).Content.ReadFromJsonAsync<ReviewView>())!;Assert.AreEqual(original[2],review.Images[0].Id);
  Version(admin,review);Assert.AreEqual(HttpStatusCode.BadRequest,(await admin.PutAsJsonAsync(Root+$"/{review.Id}/images/order",new ReviewImageOrder([original[0],original[0],original[1]]))).StatusCode);
  var removedUrl=review.Images[1].ImageUrl;Version(admin,review);using(var replacement=Photos(1)){review=(await(await admin.PutAsync(Root+$"/{review.Id}/images/{review.Images[1].Id}",replacement)).Content.ReadFromJsonAsync<ReviewView>())!;}
  Assert.HasCount(3,review.Images);Assert.AreNotEqual(original[1],review.Images[1].Id);Assert.AreEqual(HttpStatusCode.NotFound,(await admin.GetAsync(removedUrl)).StatusCode);
  Version(admin,review);review=(await(await admin.DeleteAsync(Root+$"/{review.Id}/images/{review.Images[0].Id}")).Content.ReadFromJsonAsync<ReviewView>())!;Assert.HasCount(2,review.Images);CollectionAssert.AreEqual(new[]{0,1},review.Images.Select(i=>i.DisplayOrder).ToArray());
  Version(admin,review);review=(await(await admin.PatchAsJsonAsync(Root+$"/{review.Id}/publish",new ReviewPublishInput(true))).Content.ReadFromJsonAsync<ReviewView>())!;
  var publicly=(await visitor.GetFromJsonAsync<ReviewPage>("/api/v1/reviews"))!.Items.Single();Assert.HasCount(2,publicly.Images);foreach(var photo in publicly.Images)Assert.AreEqual(HttpStatusCode.OK,(await visitor.GetAsync(photo.ImageUrl)).StatusCode);
  Version(admin,review);Assert.AreEqual(HttpStatusCode.NoContent,(await admin.DeleteAsync(Root+$"/{review.Id}")).StatusCode);await using var db=f.OpenDb();Assert.IsFalse(await db.CustomerReviewImages.AnyAsync());Assert.IsTrue(await db.OutboxMessages.AnyAsync(o=>o.Type=="Catalog.MediaDelete"));
 }
 [TestMethod]
 public async Task Gallery_batch_failures_and_concurrent_uploads_do_not_exceed_three_or_keep_partial_rows()
 {
  await using var f=await PostgresFixture.CreateAsync();using var admin=await AdminCatalogTests.StaffAsync(f);var review=await Create(admin);
  Version(admin,review);using(var batch=Photos(1)){batch.Add(new ByteArrayContent("invalid bytes"u8.ToArray()),"files","invalid.png");Assert.AreEqual(HttpStatusCode.BadRequest,(await admin.PostAsync(Root+$"/{review.Id}/images",batch)).StatusCode);}
  review=(await admin.GetFromJsonAsync<ReviewView>(Root+$"/{review.Id}"))!;Assert.HasCount(0,review.Images);
  Version(admin,review);using(var two=Photos(2))review=(await(await admin.PostAsync(Root+$"/{review.Id}/images",two)).Content.ReadFromJsonAsync<ReviewView>())!;
  Version(admin,review);using var left=Photos(1);using var right=Photos(1);var results=await Task.WhenAll(admin.PostAsync(Root+$"/{review.Id}/images",left),admin.PostAsync(Root+$"/{review.Id}/images",right));Assert.AreEqual(1,results.Count(r=>r.StatusCode==HttpStatusCode.OK));Assert.AreEqual(1,results.Count(r=>r.StatusCode==HttpStatusCode.PreconditionFailed));
  Assert.HasCount(3,(await admin.GetFromJsonAsync<ReviewView>(Root+$"/{review.Id}"))!.Images);
 }
 [TestMethod]
 public async Task Gallery_migration_preserves_legacy_image_identifiers_and_storage_references()
 {
  await using var f=await PostgresFixture.CreateAsync();using var admin=await AdminCatalogTests.StaffAsync(f);var review=await Create(admin);await using var db=f.OpenDb();
  var migrator=Microsoft.EntityFrameworkCore.Infrastructure.AccessorExtensions.GetService<Microsoft.EntityFrameworkCore.Migrations.IMigrator>(db);
  await migrator.MigrateAsync("20261121182630_CustomerReviews");var imageId=Guid.NewGuid();var key=$"private/catalog/{f.StorageNamespace}/{review.Id:N}/{imageId:N}/master.png";
  await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE ripplers.customer_reviews SET image_id={imageId},original_key={key},sources_json='[]'::jsonb WHERE id={review.Id}");
  await migrator.MigrateAsync();var image=await db.CustomerReviewImages.SingleAsync(i=>i.ReviewId==review.Id);Assert.AreEqual(imageId,image.Id);Assert.AreEqual(key,image.OriginalKey);Assert.AreEqual(0,image.DisplayOrder);Assert.AreEqual("[]",image.SourcesJson);
 }

}
