using System.Net;
using System.Net.Http.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TheRipplers.Api.Modules.Catalog;
using TheRipplers.Api.Modules.Shopping;
namespace TheRipplers.Api.Tests;
[TestClass]
public sealed class IncompleteDraftImportTests
{
 [TestMethod]
 public async Task Incomplete_shipping_can_publish_for_display_but_not_be_purchased()
 {
  await using var fixture=await PostgresFixture.CreateAsync();using var client=await AdminCatalogTests.StaffAsync(fixture);const string root="/api/v1/admin/catalog";
  var input=AdminCatalogTests.Input("incomplete") with{Tags=["migration-shopify-isolated","migration-needs-review"],Variants=[AdminCatalogTests.Variant() with{WeightKg=null,Sku=null}],DescriptionDocument=null,Description=""};
  var response=await client.PostAsJsonAsync(root+"/products",input);Assert.AreEqual(HttpStatusCode.OK,response.StatusCode);var view=(await response.Content.ReadFromJsonAsync<AdminProductView>())!;
  void Version(){client.DefaultRequestHeaders.Remove("If-Match");client.DefaultRequestHeaders.TryAddWithoutValidation("If-Match","\""+view.Version+"\"");}
  Version();response=await client.PostAsJsonAsync(root+"/products/"+view.Id+"/publish",new{});Assert.AreEqual(HttpStatusCode.OK,response.StatusCode);view=(await response.Content.ReadFromJsonAsync<AdminProductView>())!;
  var publicView=await client.GetFromJsonAsync<CatalogProductDto>("/api/v1/catalog/products/"+input.Slug);Assert.IsNotNull(publicView);Assert.IsFalse(publicView.Variants[0].Available);Assert.IsNull(view.Data.Variants[0].WeightKg);Assert.IsFalse(publicView.Tags.Any(t=>t.StartsWith("migration-")));
  response=await client.PostAsJsonAsync(root+"/locations",new AdminLocationInput("TEST ONLY stock location",null));var location=await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
  Version();response=await client.PutAsJsonAsync(root+"/products/"+view.Id,view.Data with{Variants=[view.Data.Variants[0] with{Stock=[new(location.GetProperty("id").GetGuid(),0,2)]}]});Assert.AreEqual(HttpStatusCode.OK,response.StatusCode);view=(await response.Content.ReadFromJsonAsync<AdminProductView>())!;
  publicView=await client.GetFromJsonAsync<CatalogProductDto>("/api/v1/catalog/products/"+input.Slug);Assert.IsFalse(publicView!.Variants[0].Available);
  using var guest=await ShoppingFixture.GuestAsync(fixture);var cart=await guest.GetFromJsonAsync<CartDto>("/api/v1/shopping/cart");guest.DefaultRequestHeaders.TryAddWithoutValidation("If-Match","\""+cart!.Version+"\"");Assert.AreEqual(HttpStatusCode.Conflict,(await guest.PutAsJsonAsync("/api/v1/shopping/cart/items/"+view.Data.Variants[0].Id,new QuantityInput(1))).StatusCode);
  Version();response=await client.PutAsJsonAsync(root+"/products/"+view.Id,view.Data with{Variants=[view.Data.Variants[0] with{WeightKg=.25m,Stock=[]}]});Assert.AreEqual(HttpStatusCode.OK,response.StatusCode);view=(await response.Content.ReadFromJsonAsync<AdminProductView>())!;
  publicView=await client.GetFromJsonAsync<CatalogProductDto>("/api/v1/catalog/products/"+input.Slug);Assert.IsTrue(publicView!.Variants[0].Available);await ShoppingFixture.ItemAsync(guest,view.Data.Variants[0].Id!.Value,1);
 }
}
