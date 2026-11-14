using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using TheRipplers.Api.Infrastructure;
using TheRipplers.Api.Modules.Catalog;
using TheRipplers.Api.Modules.Identity;
using TheRipplers.Api.Modules.Inventory;
using TheRipplers.Api.Modules.Shopping;

namespace TheRipplers.Api.Tests;

internal sealed record ShoppingFixture(Guid VariantId,Guid EmptyVariantId,Guid LocationId,Guid ProvinceId,Guid CityId,Guid ProductId)
{
    // Synthetic fees, geography and stock are confined to a disposable database.
    public static async Task<ShoppingFixture> SeedAsync(PostgresFixture f,int onHand=6)
    {
        await using var db=f.OpenDb();
        var province=new Province{Name="TEST ONLY Province"};var city=new City{Name="TEST ONLY City",Province=province};
        var zone=new ShippingZone{Name="TEST ONLY Delivery Zone",Enabled=true};zone.Cities.Add(new ShippingZoneCity{City=city});
        var rate=new ShippingRate{Zone=zone,Enabled=true,ShippingFee=250,CodFee=50,FreeShippingThreshold=3000};
        var product=new Product{Title="TEST ONLY Checkout T-Shirt",Slug="test-checkout-shirt",Status=PublicationStatus.Active};
        var category=new Category{Name="TEST ONLY Clothing",Slug="test-only-clothing"};db.Add(new ProductCategory{Product=product,Category=category});
        var size=new ProductOption{Product=product,Name="Size"};var color=new ProductOption{Product=product,Name="Color",SortOrder=1};
        var small=new ProductOptionValue{ProductId=product.Id,Option=size,Label="S"};var medium=new ProductOptionValue{ProductId=product.Id,Option=size,Label="M"};var black=new ProductOptionValue{ProductId=product.Id,Option=color,Label="Black"};
        var variant=new ProductVariant{Product=product,Price=1000,CompareAtPrice=1500,Sku="TEST-CHECKOUT-S-BLACK"};var empty=new ProductVariant{Product=product,Price=1200,Sku="TEST-CHECKOUT-M-BLACK"};
        var location=new InventoryLocation{Name="TEST ONLY Checkout Location"};
        db.AddRange(province,city,zone,rate,product,size,color,small,medium,black,variant,empty,location,new CommerceSetting{Key=ShoppingService.PolicyKey,Value=JsonSerializer.Serialize(new CheckoutPolicy(true,30))});
        foreach(var(v,value)in new[]{(variant,small),(variant,black),(empty,medium),(empty,black)})db.VariantOptionValues.Add(new VariantOptionValue{ProductId=product.Id,Variant=v,OptionId=value.Option.Id,OptionValue=value});
        db.InventoryBalances.AddRange(new InventoryBalance{Variant=variant,Location=location,OnHand=onHand},new InventoryBalance{Variant=empty,Location=location});
        await db.SaveChangesAsync();return new(variant.Id,empty.Id,location.Id,province.Id,city.Id,product.Id);
    }
    public DeliveryInput Delivery(string phone="03000000000")=>new("TEST ONLY Customer",phone,null,ProvinceId,CityId,"TEST ONLY Locality","TEST ONLY Address, not for delivery",null,"TEST ONLY. Do not fulfill.");
    public static void Configure(PostgresFixture f)=>f.ConfigureHost=builder=>builder.UseSetting("Shopping:MinimumReviewSeconds","0").UseSetting("RateLimits:shoppingRequestsPerMinute","10000").UseSetting("RateLimits:checkoutRequestsPerMinute","10000").UseSetting("RateLimits:PublicRequestsPerMinute","10000");
    public static async Task<HttpClient> GuestAsync(PostgresFixture f)
    {
        var c=f.Factory.HttpsClient();c.DefaultRequestHeaders.Add("Origin","https://localhost");c.DefaultRequestHeaders.Add("X-Ripplers-Client","storefront");
        var response=await c.PostAsJsonAsync("/api/v1/shopping/session",new{});response.EnsureSuccessStatusCode();var session=await response.Content.ReadFromJsonAsync<JsonElement>();c.DefaultRequestHeaders.Add("X-Cart-CSRF",session.GetProperty("csrfToken").GetString());return c;
    }
    public static async Task<CartDto> ItemAsync(HttpClient c,Guid variant,int quantity)
    {
        var cart=(await c.GetFromJsonAsync<CartDto>("/api/v1/shopping/cart"))!;c.DefaultRequestHeaders.Remove("If-Match");c.DefaultRequestHeaders.Add("If-Match",$"\"{cart.Version}\"");
        var response=await c.PutAsJsonAsync("/api/v1/shopping/cart/items/"+variant,new QuantityInput(quantity));response.EnsureSuccessStatusCode();return(await response.Content.ReadFromJsonAsync<CartDto>())!;
    }
    public async Task<QuoteDto> QuoteAsync(HttpClient c,string? code=null,string phone="03000000000")
    {
        var response=await c.PostAsJsonAsync("/api/v1/shopping/checkout/quote",new QuoteInput(Delivery(phone),code));response.EnsureSuccessStatusCode();return(await response.Content.ReadFromJsonAsync<QuoteDto>())!;
    }
    public async Task<HttpResponseMessage> PlaceAsync(HttpClient c,QuoteDto quote,Guid key,string? code=null,string phone="03000000000")
    {c.DefaultRequestHeaders.Remove("Idempotency-Key");c.DefaultRequestHeaders.Add("Idempotency-Key",key.ToString());return await c.PostAsJsonAsync("/api/v1/shopping/checkout/orders",new PlaceOrderInput(quote.Id,Delivery(phone),code));}
}
