using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TheRipplers.Api.Infrastructure;
using TheRipplers.Api.Modules.Identity;
using TheRipplers.Api.Modules.Inventory;
using TheRipplers.Api.Modules.Shopping;

namespace TheRipplers.Api.Tests;

[TestClass]
public sealed class CheckoutConfigurationTests
{
    [TestMethod]
    public async Task Shipping_configuration_requires_admin_explicit_fees_and_valid_geography()
    {
        await using var f=await PostgresFixture.CreateAsync();ShoppingFixture.Configure(f);using var support=await AdminCatalogTests.StaffAsync(f,"Fulfillment");Assert.AreEqual(HttpStatusCode.Forbidden,(await support.GetAsync("/api/v1/admin/checkout/policy")).StatusCode);using var admin=await AdminCatalogTests.StaffAsync(f);
        admin.DefaultRequestHeaders.Add("If-Match","\"0\"");var policy=await admin.PutAsJsonAsync("/api/v1/admin/checkout/policy",new CheckoutPolicy(false,30));Assert.AreEqual(HttpStatusCode.OK,policy.StatusCode,await policy.Content.ReadAsStringAsync());
        var geo=await admin.PostAsJsonAsync("/api/v1/admin/checkout/geography",new GeographyInput("TEST ONLY Province","TEST ONLY City"));Assert.AreEqual(HttpStatusCode.OK,geo.StatusCode);var ids=await geo.Content.ReadFromJsonAsync<JsonElement>();var city=ids.GetProperty("cityId").GetGuid();
        var missing=await admin.PostAsJsonAsync("/api/v1/admin/checkout/shipping-zones",new ZoneInput("TEST ONLY Zone",[city],true,null,null,null));Assert.AreEqual(HttpStatusCode.BadRequest,missing.StatusCode);
        var zone=await admin.PostAsJsonAsync("/api/v1/admin/checkout/shipping-zones",new ZoneInput("TEST ONLY Zone",[city],true,250,3000,50));Assert.AreEqual(HttpStatusCode.OK,zone.StatusCode,await zone.Content.ReadAsStringAsync());
        var zoneId=(await zone.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();var zones=await admin.GetFromJsonAsync<JsonElement>("/api/v1/admin/checkout/shipping-zones");Assert.AreEqual(1,zones.GetArrayLength());Assert.AreEqual(250m,zones[0].GetProperty("rate").GetProperty("shippingFee").GetDecimal());
        admin.DefaultRequestHeaders.Remove("If-Match");Assert.AreEqual(HttpStatusCode.PreconditionRequired,(await admin.PutAsJsonAsync("/api/v1/admin/checkout/shipping-zones/"+zoneId,new ZoneInput("TEST ONLY Zone",[city],true,260,null,0))).StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest,(await admin.PutAsJsonAsync("/api/v1/admin/checkout/policy",new CheckoutPolicy(true,null))).StatusCode);
    }
    [TestMethod]
    public async Task Limited_discount_redemption_and_cancel_expiry_races_are_transaction_safe()
    {
        await using var f=await PostgresFixture.CreateAsync();ShoppingFixture.Configure(f);var seed=await ShoppingFixture.SeedAsync(f);await using var db=f.OpenDb();db.CheckoutDiscounts.Add(new CheckoutDiscount{Code="TESTLIMIT",Kind=DiscountKind.Fixed,Value=100,UsageLimit=1,Enabled=true});await db.SaveChangesAsync();using var a=await ShoppingFixture.GuestAsync(f);using var b=await ShoppingFixture.GuestAsync(f);await ShoppingFixture.ItemAsync(a,seed.VariantId,1);await ShoppingFixture.ItemAsync(b,seed.VariantId,1);var qa=await seed.QuoteAsync(a,"TESTLIMIT","03000000001");var qb=await seed.QuoteAsync(b,"TESTLIMIT","03000000002");
        var results=await Task.WhenAll(seed.PlaceAsync(a,qa,Guid.NewGuid(),"TESTLIMIT","03000000001"),seed.PlaceAsync(b,qb,Guid.NewGuid(),"TESTLIMIT","03000000002"));Assert.AreEqual(1,results.Count(r=>r.IsSuccessStatusCode));Assert.IsTrue(results.Any(r=>r.StatusCode==HttpStatusCode.UnprocessableEntity));var order=await db.Orders.AsNoTracking().SingleAsync();Assert.AreEqual(1,(await db.CheckoutDiscounts.AsNoTracking().SingleAsync()).Uses);f.Clock.Advance(TimeSpan.FromMinutes(31));
        async Task End(bool expire){await using var scope=f.Factory.Services.CreateAsyncScope();var service=scope.ServiceProvider.GetRequiredService<InventoryService>();try{if(expire)await service.ExpireAsync(order.ReservationId);else await service.ReleaseAsync(order.ReservationId);}catch(TheRipplers.Api.Domain.DomainException e)when(e.Status==409){}}
        await Task.WhenAll(End(true),End(false));Assert.AreEqual(OrderState.Cancelled,(await db.Orders.AsNoTracking().SingleAsync()).State);Assert.AreEqual(0,(await db.CheckoutDiscounts.AsNoTracking().SingleAsync()).Uses);Assert.AreEqual(0,await db.InventoryBalances.SumAsync(b=>b.Reserved));Assert.AreEqual(2,await db.OrderHistory.CountAsync());Assert.AreEqual(1,await db.InventoryMovements.CountAsync(m=>m.Kind==MovementKind.Release||m.Kind==MovementKind.Expiry));
    }
    [TestMethod]
    public async Task Existing_customer_identity_binds_cart_orders_and_logout_revokes_access()
    {
        await using var f=await PostgresFixture.CreateAsync();ShoppingFixture.Configure(f);var seed=await ShoppingFixture.SeedAsync(f);var email=Guid.NewGuid().ToString("N")+"@example.invalid";var password="Aa9!"+Convert.ToHexString(RandomNumberGenerator.GetBytes(24));Guid customerId;
        await using(var scope=f.Factory.Services.CreateAsyncScope()){var users=scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();var user=new ApplicationUser{UserName=email,Email=email,Kind=AccountKind.Customer};Assert.IsTrue((await users.CreateAsync(user,password)).Succeeded);Assert.IsTrue((await users.AddToRoleAsync(user,"Customer")).Succeeded);await using var db=f.OpenDb();var customer=new Customer{UserId=user.Id,Name="TEST ONLY Customer"};db.Customers.Add(customer);await db.SaveChangesAsync();customerId=customer.Id;}
        using var c=f.Factory.HttpsClient();var proof=await c.GetFromJsonAsync<JsonElement>("/api/v1/auth/customer/csrf");c.DefaultRequestHeaders.Add("X-CSRF-TOKEN",proof.GetProperty("token").GetString());Assert.AreEqual(HttpStatusCode.OK,(await c.PostAsJsonAsync("/api/v1/auth/customer/login",new LoginRequest(email,password))).StatusCode);c.DefaultRequestHeaders.Add("Origin","https://localhost");c.DefaultRequestHeaders.Add("X-Ripplers-Client","storefront");var session=await c.PostAsJsonAsync("/api/v1/shopping/session",new{});Assert.AreEqual(HttpStatusCode.OK,session.StatusCode);c.DefaultRequestHeaders.Add("X-Cart-CSRF",(await session.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("csrfToken").GetString());await ShoppingFixture.ItemAsync(c,seed.VariantId,1);var orderResponse=await seed.PlaceAsync(c,await seed.QuoteAsync(c),Guid.NewGuid());Assert.AreEqual(HttpStatusCode.OK,orderResponse.StatusCode);var order=(await orderResponse.Content.ReadFromJsonAsync<OrderDto>())!;
        await using(var db=f.OpenDb()){Assert.AreEqual(customerId,(await db.ShoppingCarts.SingleAsync()).CustomerId);Assert.AreEqual(customerId,(await db.Orders.SingleAsync()).CustomerId);}
        await using(var scope=f.Factory.Services.CreateAsyncScope()){var users=scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();var user=(await users.FindByEmailAsync(email))!;Assert.IsTrue((await users.RemoveFromRoleAsync(user,"Customer")).Succeeded);Assert.AreEqual(HttpStatusCode.Unauthorized,(await c.GetAsync("/api/v1/shopping/orders/"+order.Number)).StatusCode);Assert.IsTrue((await users.AddToRoleAsync(user,"Customer")).Succeeded);}
        proof=await c.GetFromJsonAsync<JsonElement>("/api/v1/auth/customer/csrf");c.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");c.DefaultRequestHeaders.Add("X-CSRF-TOKEN",proof.GetProperty("token").GetString());Assert.AreEqual(HttpStatusCode.NoContent,(await c.PostAsJsonAsync("/api/v1/auth/customer/logout",new{})).StatusCode);Assert.AreEqual(HttpStatusCode.Unauthorized,(await c.GetAsync("/api/v1/shopping/orders/"+order.Number)).StatusCode);
    }
    [TestMethod]
    public async Task Minimum_review_honeypot_and_phone_order_limits_block_automated_repeats()
    {
        await using var f=await PostgresFixture.CreateAsync();f.ConfigureHost=builder=>builder.UseSetting("Shopping:MinimumReviewSeconds","2").UseSetting("Shopping:OrdersPerPhoneHour","1");var seed=await ShoppingFixture.SeedAsync(f);using var c=await ShoppingFixture.GuestAsync(f);await ShoppingFixture.ItemAsync(c,seed.VariantId,1);var quote=await seed.QuoteAsync(c);var key=Guid.NewGuid();Assert.AreEqual(HttpStatusCode.TooManyRequests,(await seed.PlaceAsync(c,quote,key)).StatusCode);f.Clock.Advance(TimeSpan.FromSeconds(3));
        Assert.AreEqual(HttpStatusCode.BadRequest,(await c.PostAsJsonAsync("/api/v1/shopping/checkout/orders",new PlaceOrderInput(quote.Id,seed.Delivery(),Website:"bot-filled"))).StatusCode);Assert.AreEqual(HttpStatusCode.OK,(await seed.PlaceAsync(c,quote,key)).StatusCode);
        using var second=await ShoppingFixture.GuestAsync(f);await ShoppingFixture.ItemAsync(second,seed.VariantId,1);var next=await seed.QuoteAsync(second);f.Clock.Advance(TimeSpan.FromSeconds(3));Assert.AreEqual(HttpStatusCode.TooManyRequests,(await seed.PlaceAsync(second,next,Guid.NewGuid())).StatusCode);await using var db=f.OpenDb();Assert.AreEqual(1,await db.Orders.CountAsync());
    }
    [TestMethod]
    public async Task Allocation_spans_enabled_locations_and_ignores_disabled_stock()
    {
        await using var f=await PostgresFixture.CreateAsync();ShoppingFixture.Configure(f);var seed=await ShoppingFixture.SeedAsync(f,1);await using var db=f.OpenDb();var second=new InventoryLocation{Name="TEST ONLY Secondary",FulfillmentPriority=10};var disabled=new InventoryLocation{Name="TEST ONLY Disabled",Enabled=false};db.InventoryBalances.AddRange(new InventoryBalance{VariantId=seed.VariantId,Location=second,LocationId=second.Id,OnHand=1},new InventoryBalance{VariantId=seed.VariantId,Location=disabled,LocationId=disabled.Id,OnHand=99});await db.SaveChangesAsync();using var c=await ShoppingFixture.GuestAsync(f);await ShoppingFixture.ItemAsync(c,seed.VariantId,2);var response=await seed.PlaceAsync(c,await seed.QuoteAsync(c),Guid.NewGuid());Assert.AreEqual(HttpStatusCode.OK,response.StatusCode,await response.Content.ReadAsStringAsync());Assert.AreEqual(2,await db.InventoryAllocations.CountAsync());Assert.AreEqual(2,await db.InventoryBalances.SumAsync(b=>b.Reserved));Assert.AreEqual(0,(await db.InventoryBalances.SingleAsync(b=>b.LocationId==disabled.Id)).Reserved);
    }
}
