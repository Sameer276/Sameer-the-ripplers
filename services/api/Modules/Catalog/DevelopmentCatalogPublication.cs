using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TheRipplers.Api.Infrastructure;
using TheRipplers.Api.Modules.Identity;

namespace TheRipplers.Api.Modules.Catalog;
public static class DevelopmentCatalogPublication
{
 public static async Task RunAsync(IServiceProvider services,IHostEnvironment environment)
 {
  var db=services.GetRequiredService<RipplersDbContext>();var connection=db.Database.GetDbConnection();
  if(!environment.IsDevelopment()||connection.Database!="ripplers"||!connection.DataSource.Contains("127.0.0.1"))throw new InvalidOperationException("Local Development only.");
  var root=Directory.GetCurrentDirectory();while(!File.Exists(Path.Combine(root,"global.json")))root=Directory.GetParent(root)?.FullName??throw new InvalidOperationException("Workspace not found.");
  var plan=JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(root,"docs/all58-import/plan.json"))).RootElement;
  var users=await services.GetRequiredService<UserManager<ApplicationUser>>().GetUsersInRoleAsync("Admin");if(users.Count!=1)throw new InvalidOperationException("Existing audit administrator required.");
  var service=services.GetRequiredService<AdminCatalogService>();var ids=new List<Guid>();
  // Validate the entire authorized scope before any changes.
  foreach(var p in plan.GetProperty("products").EnumerateArray()){
   var marker="migration-shopify-"+p.GetProperty("sourceId").GetString();var id=await db.ProductTags.Where(t=>t.Tag.Name==marker).Select(t=>t.ProductId).SingleAsync();var view=await service.GetAsync(id,default);
   if(view.Data.Title!=p.GetProperty("title").GetString()||view.Data.Variants.Length!=p.GetProperty("variants").GetArrayLength()||view.Data.Variants.Any(v=>v.Price<=0)||view.Media.Length!=p.GetProperty("images").GetArrayLength()||view.Media.Length==0)throw new InvalidOperationException("Publication preflight failed for "+id);
   ids.Add(id);
  }
  if(ids.Count!=58||await db.ProductVariants.CountAsync(v=>ids.Contains(v.ProductId)&&v.ArchivedAt==null)!=175)throw new InvalidOperationException("Unexpected catalog scope.");
  await using var tx=await db.Database.BeginTransactionAsync();
  var shop=await db.Categories.SingleOrDefaultAsync(c=>c.Slug=="shop-all");if(shop is null){shop=new Category{Name="Shop all",Slug="shop-all",SortOrder=-1};db.Categories.Add(shop);await db.SaveChangesAsync();}
  foreach(var id in ids){var product=await db.Products.SingleAsync(p=>p.Id==id);if(product.Status!=PublicationStatus.Active){product.Status=PublicationStatus.Active;service.Audit(users[0].Id,"PublishedForDisplay",id);}if(!await db.ProductCategories.AnyAsync(c=>c.ProductId==id&&c.CategoryId==shop.Id))db.ProductCategories.Add(new(){ProductId=id,CategoryId=shop.Id});}
  foreach(var c in plan.GetProperty("collections").EnumerateArray()){var slug=c.GetProperty("slug").GetString()!;var collection=await db.Collections.SingleAsync(c=>c.Slug==slug);collection.Status=PublicationStatus.Active;collection.IsFeatured=true;service.Audit(users[0].Id,"CollectionPublished",collection.Id,"Collection");}
  await db.SaveChangesAsync();await tx.CommitAsync();Console.WriteLine("Published 58 products and 14 collections for display; stock, checkout, review flags and shipping data unchanged.");
 }
}
