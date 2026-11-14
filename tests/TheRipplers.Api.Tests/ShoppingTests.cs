using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Npgsql;
using TheRipplers.Api.Domain;
using TheRipplers.Api.Modules.Catalog;
using TheRipplers.Api.Modules.Inventory;
using TheRipplers.Api.Modules.Shopping;

namespace TheRipplers.Api.Tests;

[TestClass]
public sealed class ShoppingTests
{
    private const string Root="/api/v1/shopping";
    [TestMethod]
    [DataRow("03000000000")][DataRow("+923000000000")][DataRow("923000000000")][DataRow("00923000000000")][DataRow("0300 000-0000")][DataRow("+92 (300) 0000000")]
    public void Pakistan_phone_formats_normalize_without_changing_the_number(string input)=>Assert.AreEqual("+923000000000",ShoppingValidation.Phone(input));
    [TestMethod]
    [DataRow("+123000000000")][DataRow("03700000000")][DataRow("0300000000")][DataRow("030000000000")][DataRow("03000000000ext1")][DataRow("03000000000<script>")][DataRow("+92+3000000000")][DataRow("٠٣٠٠٠٠٠٠٠٠٠")]
    public void Invalid_or_foreign_phones_are_rejected(string input)=>Assert.ThrowsExactly<InputException>(()=>ShoppingValidation.Phone(input));

    [TestMethod]
    public async Task Cart_crud_persistence_price_changes_and_publication_are_server_owned()
    {
        await using var f=await PostgresFixture.CreateAsync();ShoppingFixture.Configure(f);var seed=await ShoppingFixture.SeedAsync(f);using var c=await ShoppingFixture.GuestAsync(f);
        var cart=await ShoppingFixture.ItemAsync(c,seed.VariantId,2);Assert.AreEqual(2,cart.ItemCount);Assert.AreEqual(2000m,cart.Subtotal);
        cart=(await c.GetFromJsonAsync<CartDto>(Root+"/cart"))!;Assert.AreEqual(2,cart.Items[0].Quantity);
        cart=await ShoppingFixture.ItemAsync(c,seed.VariantId,1);Assert.AreEqual(1000m,cart.Subtotal);
        await using var db=f.OpenDb();await db.ProductVariants.Where(v=>v.Id==seed.VariantId).ExecuteUpdateAsync(s=>s.SetProperty(v=>v.Price,1100));
        cart=(await c.GetFromJsonAsync<CartDto>(Root+"/cart"))!;Assert.IsTrue(cart.Items[0].PriceChanged);Assert.AreEqual(1100m,cart.Subtotal);
        c.DefaultRequestHeaders.Remove("If-Match");c.DefaultRequestHeaders.Add("If-Match",$"\"{cart.Version}\"");var bad=await c.PutAsJsonAsync(Root+"/cart/items/"+seed.EmptyVariantId,new QuantityInput(1));Assert.AreEqual(HttpStatusCode.Conflict,bad.StatusCode);
        await db.Products.Where(p=>p.Id==seed.ProductId).ExecuteUpdateAsync(s=>s.SetProperty(p=>p.Status,PublicationStatus.Archived));
        cart=(await c.GetFromJsonAsync<CartDto>(Root+"/cart"))!;Assert.IsFalse(cart.CanCheckout);Assert.IsNotNull(cart.Items[0].Unavailable);
        c.DefaultRequestHeaders.Remove("If-Match");c.DefaultRequestHeaders.Add("If-Match",$"\"{cart.Version}\"");Assert.AreEqual(HttpStatusCode.OK,(await c.DeleteAsync(Root+"/cart/items/"+seed.VariantId)).StatusCode);Assert.AreEqual(0,await db.CartItems.CountAsync());Assert.AreEqual(0,await db.InventoryMovements.CountAsync());
    }
    [TestMethod]
    public async Task Origin_csrf_cookie_scoping_and_untrusted_price_fields_are_enforced()
    {
        await using var f=await PostgresFixture.CreateAsync();ShoppingFixture.Configure(f);var seed=await ShoppingFixture.SeedAsync(f);
        using var anonymous=f.Factory.HttpsClient();Assert.AreEqual(HttpStatusCode.Forbidden,(await anonymous.PostAsJsonAsync(Root+"/session",new{})).StatusCode);
        using var a=await ShoppingFixture.GuestAsync(f);using var b=await ShoppingFixture.GuestAsync(f);
        var cart=(await b.GetFromJsonAsync<CartDto>(Root+"/cart"))!;b.DefaultRequestHeaders.Add("If-Match",$"\"{cart.Version}\"");var proof=a.DefaultRequestHeaders.GetValues("X-Cart-CSRF").Single();b.DefaultRequestHeaders.Remove("X-Cart-CSRF");b.DefaultRequestHeaders.Add("X-Cart-CSRF",proof);
        Assert.AreEqual(HttpStatusCode.BadRequest,(await b.PutAsJsonAsync(Root+"/cart/items/"+seed.VariantId,new QuantityInput(1))).StatusCode);
        var cartA=(await a.GetFromJsonAsync<CartDto>(Root+"/cart"))!;a.DefaultRequestHeaders.Add("If-Match",$"\"{cartA.Version}\"");Assert.AreEqual(HttpStatusCode.BadRequest,(await a.PutAsJsonAsync(Root+"/cart/items/"+seed.VariantId,new{quantity=1,unitPrice=1,total=1})).StatusCode);
        a.DefaultRequestHeaders.Remove("Origin");a.DefaultRequestHeaders.Add("Origin","https://attacker.invalid");Assert.AreEqual(HttpStatusCode.Forbidden,(await a.PutAsJsonAsync(Root+"/cart/items/"+seed.VariantId,new QuantityInput(1))).StatusCode);
        await using var db=f.OpenDb();Assert.AreEqual(0,await db.CartItems.CountAsync());
    }
    [TestMethod]
    public async Task Quotes_use_configured_shipping_free_threshold_cod_and_discount_decimals()
    {
        await using var f=await PostgresFixture.CreateAsync();ShoppingFixture.Configure(f);var seed=await ShoppingFixture.SeedAsync(f);using var c=await ShoppingFixture.GuestAsync(f);
        await ShoppingFixture.ItemAsync(c,seed.VariantId,2);var quote=await seed.QuoteAsync(c);Assert.AreEqual(2000m,quote.Cart.Subtotal);Assert.AreEqual(250m,quote.ShippingFee);Assert.AreEqual(50m,quote.CodFee);Assert.AreEqual(2300m,quote.Total);
        await ShoppingFixture.ItemAsync(c,seed.VariantId,3);quote=await seed.QuoteAsync(c);Assert.AreEqual(0m,quote.ShippingFee);Assert.AreEqual(3050m,quote.Total);
        await using var db=f.OpenDb();db.CheckoutDiscounts.Add(new CheckoutDiscount{Code="TEST10",Enabled=true,Kind=DiscountKind.Percent,Value=10});await db.SaveChangesAsync();quote=await seed.QuoteAsync(c,"test10");Assert.AreEqual(300m,quote.DiscountAmount);Assert.AreEqual(250m,quote.ShippingFee);Assert.AreEqual(3000m,quote.Total);Assert.AreEqual(0,await db.InventoryReservations.CountAsync());
    }
    [TestMethod]
    public async Task Unsupported_destinations_invalid_addresses_and_missing_configuration_fail_closed()
    {
        await using var f=await PostgresFixture.CreateAsync();ShoppingFixture.Configure(f);var seed=await ShoppingFixture.SeedAsync(f);using var c=await ShoppingFixture.GuestAsync(f);await ShoppingFixture.ItemAsync(c,seed.VariantId,1);
        Assert.AreEqual(HttpStatusCode.BadRequest,(await c.PostAsJsonAsync(Root+"/checkout/quote",new QuoteInput(seed.Delivery() with{Address="x"}))).StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest,(await c.PostAsJsonAsync(Root+"/checkout/quote",new QuoteInput(seed.Delivery() with{ProvinceId=Guid.NewGuid()}))).StatusCode);
        await using var db=f.OpenDb();await db.ShippingRates.ExecuteUpdateAsync(s=>s.SetProperty(r=>r.Enabled,false));Assert.AreEqual(HttpStatusCode.UnprocessableEntity,(await c.PostAsJsonAsync(Root+"/checkout/quote",new QuoteInput(seed.Delivery()))).StatusCode);
        await db.CommerceSettings.ExecuteDeleteAsync();Assert.AreEqual(HttpStatusCode.UnprocessableEntity,(await c.PostAsJsonAsync(Root+"/checkout/quote",new QuoteInput(seed.Delivery()))).StatusCode);Assert.AreEqual(0,await db.Orders.CountAsync());
    }
    [TestMethod]
    public async Task Cod_order_snapshots_reservation_confirmation_and_scoped_replay_are_persistent()
    {
        await using var f=await PostgresFixture.CreateAsync();ShoppingFixture.Configure(f);var seed=await ShoppingFixture.SeedAsync(f);using var c=await ShoppingFixture.GuestAsync(f);await ShoppingFixture.ItemAsync(c,seed.VariantId,2);var quote=await seed.QuoteAsync(c);var key=Guid.NewGuid();
        var placed=await seed.PlaceAsync(c,quote,key);Assert.AreEqual(HttpStatusCode.OK,placed.StatusCode,await placed.Content.ReadAsStringAsync());var order=(await placed.Content.ReadFromJsonAsync<OrderDto>())!;Assert.AreEqual("PendingConfirmation",order.Status);Assert.AreEqual("Uncollected",order.PaymentStatus);Assert.AreEqual(2300m,order.Total);
        var replay=await seed.PlaceAsync(c,quote,key);Assert.AreEqual(HttpStatusCode.OK,replay.StatusCode);Assert.AreEqual(order.Number,(await replay.Content.ReadFromJsonAsync<OrderDto>())!.Number);
        var confirmation=(await c.GetFromJsonAsync<OrderDto>(Root+"/orders/"+order.Number))!;Assert.AreEqual(order.Number,confirmation.Number);
        var recovery=await c.GetFromJsonAsync<JsonElement>(Root+"/checkout/attempts/"+key);Assert.AreEqual(order.Number,recovery.GetProperty("order").GetProperty("number").GetString());
        using var other=await ShoppingFixture.GuestAsync(f);Assert.AreEqual(HttpStatusCode.NotFound,(await other.GetAsync(Root+"/orders/"+order.Number)).StatusCode);
        await using var db=f.OpenDb();Assert.AreEqual(1,await db.Orders.CountAsync());Assert.AreEqual(0,await db.CartItems.CountAsync());var saved=await db.Orders.SingleAsync();Assert.AreEqual(2300m,saved.Total);Assert.IsTrue(saved.DeliverySnapshot.Contains("+923000000000",StringComparison.Ordinal));Assert.AreEqual(1,await db.OrderHistory.CountAsync());var balance=await db.InventoryBalances.SingleAsync(b=>b.VariantId==seed.VariantId);Assert.AreEqual(6,balance.OnHand);Assert.AreEqual(2,balance.Reserved);Assert.AreEqual(1,await db.InventoryMovements.CountAsync(m=>m.Kind==MovementKind.Reservation));
    }
    [TestMethod]
    public async Task Concurrent_duplicate_orders_create_one_order_and_one_reservation()
    {
        await using var f=await PostgresFixture.CreateAsync();ShoppingFixture.Configure(f);var seed=await ShoppingFixture.SeedAsync(f);using var c=await ShoppingFixture.GuestAsync(f);await ShoppingFixture.ItemAsync(c,seed.VariantId,2);var quote=await seed.QuoteAsync(c);var key=Guid.NewGuid();c.DefaultRequestHeaders.Add("Idempotency-Key",key.ToString());
        var responses=await Task.WhenAll(Enumerable.Range(0,8).Select(_=>c.PostAsJsonAsync(Root+"/checkout/orders",new PlaceOrderInput(quote.Id,seed.Delivery()))));foreach(var response in responses)Assert.AreEqual(HttpStatusCode.OK,response.StatusCode,await response.Content.ReadAsStringAsync());
        var changed=await c.PostAsJsonAsync(Root+"/checkout/orders",new PlaceOrderInput(quote.Id,seed.Delivery()with{Locality="Different TEST ONLY locality"}));Assert.AreEqual(HttpStatusCode.Conflict,changed.StatusCode);
        await using var db=f.OpenDb();Assert.AreEqual(1,await db.Orders.CountAsync());Assert.AreEqual(2,(await db.InventoryBalances.SingleAsync(b=>b.VariantId==seed.VariantId)).Reserved);Assert.AreEqual(1,await db.InventoryReservations.CountAsync());
    }
    [TestMethod]
    public async Task Last_unit_concurrent_checkouts_from_distinct_carts_and_phones_never_oversell()
    {
        await using var f=await PostgresFixture.CreateAsync();ShoppingFixture.Configure(f);var seed=await ShoppingFixture.SeedAsync(f,1);var clients=new List<HttpClient>();
        try{
            var attempts=new List<(HttpClient Client,QuoteDto Quote,string Phone)>();for(var i=0;i<8;i++){var c=await ShoppingFixture.GuestAsync(f);clients.Add(c);await ShoppingFixture.ItemAsync(c,seed.VariantId,1);var phone="0300000000"+i;attempts.Add((c,await seed.QuoteAsync(c,phone:phone),phone));}
            var responses=await Task.WhenAll(attempts.Select(a=>seed.PlaceAsync(a.Client,a.Quote,Guid.NewGuid(),phone:a.Phone)));Assert.AreEqual(1,responses.Count(r=>r.StatusCode==HttpStatusCode.OK));Assert.IsTrue(responses.All(r=>r.StatusCode is HttpStatusCode.OK or HttpStatusCode.Conflict));
            await using var db=f.OpenDb();Assert.AreEqual(1,await db.Orders.CountAsync());Assert.AreEqual(1,(await db.InventoryBalances.SingleAsync(b=>b.VariantId==seed.VariantId)).Reserved);
        }finally{foreach(var c in clients)c.Dispose();}
    }
    [TestMethod]
    public async Task Quote_price_changes_and_unpublishing_prevent_stale_or_hidden_purchases()
    {
        await using var f=await PostgresFixture.CreateAsync();ShoppingFixture.Configure(f);var seed=await ShoppingFixture.SeedAsync(f);using var c=await ShoppingFixture.GuestAsync(f);await ShoppingFixture.ItemAsync(c,seed.VariantId,1);var quote=await seed.QuoteAsync(c);
        await using var db=f.OpenDb();await db.ProductVariants.Where(v=>v.Id==seed.VariantId).ExecuteUpdateAsync(s=>s.SetProperty(v=>v.Price,1100));Assert.AreEqual(HttpStatusCode.Conflict,(await seed.PlaceAsync(c,quote,Guid.NewGuid())).StatusCode);
        var fresh=await seed.QuoteAsync(c);await db.Products.Where(p=>p.Id==seed.ProductId).ExecuteUpdateAsync(s=>s.SetProperty(p=>p.Status,PublicationStatus.Draft));Assert.AreEqual(HttpStatusCode.Conflict,(await seed.PlaceAsync(c,fresh,Guid.NewGuid())).StatusCode);Assert.AreEqual(0,await db.Orders.CountAsync());Assert.AreEqual(0,await db.InventoryReservations.CountAsync());
    }
    [TestMethod]
    public async Task Insufficient_second_variant_rolls_back_order_stock_discount_and_history()
    {
        await using var f=await PostgresFixture.CreateAsync();ShoppingFixture.Configure(f);var seed=await ShoppingFixture.SeedAsync(f);await using var db=f.OpenDb();await db.InventoryBalances.Where(b=>b.VariantId==seed.EmptyVariantId).ExecuteUpdateAsync(s=>s.SetProperty(b=>b.OnHand,1));db.CheckoutDiscounts.Add(new CheckoutDiscount{Code="TESTFIXED",Kind=DiscountKind.Fixed,Value=100,Enabled=true,UsageLimit=1});await db.SaveChangesAsync();using var c=await ShoppingFixture.GuestAsync(f);await ShoppingFixture.ItemAsync(c,seed.VariantId,1);await ShoppingFixture.ItemAsync(c,seed.EmptyVariantId,1);var quote=await seed.QuoteAsync(c,"TESTFIXED");await db.InventoryBalances.Where(b=>b.VariantId==seed.EmptyVariantId).ExecuteUpdateAsync(s=>s.SetProperty(b=>b.OnHand,0));
        Assert.AreEqual(HttpStatusCode.Conflict,(await seed.PlaceAsync(c,quote,Guid.NewGuid(),"TESTFIXED")).StatusCode);Assert.AreEqual(0,await db.Orders.CountAsync());Assert.AreEqual(0,await db.InventoryBalances.SumAsync(b=>b.Reserved));Assert.AreEqual(0,(await db.CheckoutDiscounts.SingleAsync()).Uses);Assert.AreEqual(0,await db.OrderHistory.CountAsync());Assert.AreEqual(0,await db.InventoryMovements.CountAsync());
    }
    [TestMethod]
    public async Task Pending_expiration_atomically_cancels_order_releases_stock_and_discount_once()
    {
        await using var f=await PostgresFixture.CreateAsync();ShoppingFixture.Configure(f);var seed=await ShoppingFixture.SeedAsync(f);await using var db=f.OpenDb();db.CheckoutDiscounts.Add(new CheckoutDiscount{Code="TESTONCE",Kind=DiscountKind.Fixed,Value=100,Enabled=true,UsageLimit=1});await db.SaveChangesAsync();using var c=await ShoppingFixture.GuestAsync(f);await ShoppingFixture.ItemAsync(c,seed.VariantId,2);var quote=await seed.QuoteAsync(c,"TESTONCE");var placed=await seed.PlaceAsync(c,quote,Guid.NewGuid(),"TESTONCE");Assert.AreEqual(HttpStatusCode.OK,placed.StatusCode,await placed.Content.ReadAsStringAsync());f.Clock.Advance(TimeSpan.FromMinutes(31));
        using var worker=new InventoryExpiryWorker(f.Factory.Services.GetRequiredService<IServiceScopeFactory>(),f.Clock,f.Factory.Services.GetRequiredService<IConfiguration>(),NullLogger<InventoryExpiryWorker>.Instance);Assert.AreEqual(1,await worker.ProcessBatchAsync(default));Assert.AreEqual(0,await worker.ProcessBatchAsync(default));
        Assert.AreEqual(OrderState.Cancelled,(await db.Orders.AsNoTracking().SingleAsync()).State);Assert.AreEqual(0,(await db.CheckoutDiscounts.AsNoTracking().SingleAsync()).Uses);Assert.AreEqual(0,(await db.InventoryBalances.SingleAsync(b=>b.VariantId==seed.VariantId)).Reserved);Assert.AreEqual(2,await db.OrderHistory.CountAsync());Assert.AreEqual(1,await db.InventoryMovements.CountAsync(m=>m.Kind==MovementKind.Expiry));
    }
    [TestMethod]
    public async Task Existing_admin_hold_release_cancels_linked_order_and_preserves_uncollected_status()
    {
        await using var f=await PostgresFixture.CreateAsync();ShoppingFixture.Configure(f);var seed=await ShoppingFixture.SeedAsync(f);using var c=await ShoppingFixture.GuestAsync(f);await ShoppingFixture.ItemAsync(c,seed.VariantId,1);Assert.AreEqual(HttpStatusCode.OK,(await seed.PlaceAsync(c,await seed.QuoteAsync(c),Guid.NewGuid())).StatusCode);await using var db=f.OpenDb();var order=await db.Orders.AsNoTracking().SingleAsync();using var admin=await AdminCatalogTests.StaffAsync(f);
        var response=await admin.PostAsJsonAsync($"/api/v1/admin/inventory/reservations/{order.ReservationId}/release",new InventoryReleaseInput("TEST ONLY release requested"));Assert.AreEqual(HttpStatusCode.OK,response.StatusCode,await response.Content.ReadAsStringAsync());var repeat=await admin.PostAsJsonAsync($"/api/v1/admin/orders/{order.Id}/cancel",new CancelOrderInput("TEST ONLY repeat cancellation"));Assert.AreEqual(HttpStatusCode.OK,repeat.StatusCode);
        order=await db.Orders.AsNoTracking().SingleAsync();Assert.AreEqual(OrderState.Cancelled,order.State);Assert.AreEqual(CodPaymentState.Uncollected,order.PaymentState);Assert.AreEqual(2,await db.OrderHistory.CountAsync());Assert.AreEqual(1,await db.InventoryMovements.CountAsync(m=>m.Kind==MovementKind.Release));
    }
    [TestMethod]
    public async Task Snapshots_and_order_item_history_are_immutable_in_PostgreSQL()
    {
        await using var f=await PostgresFixture.CreateAsync();ShoppingFixture.Configure(f);var seed=await ShoppingFixture.SeedAsync(f);using var c=await ShoppingFixture.GuestAsync(f);await ShoppingFixture.ItemAsync(c,seed.VariantId,1);Assert.AreEqual(HttpStatusCode.OK,(await seed.PlaceAsync(c,await seed.QuoteAsync(c),Guid.NewGuid())).StatusCode);await using var db=f.OpenDb();
        await Assert.ThrowsExactlyAsync<PostgresException>(()=>db.Database.ExecuteSqlRawAsync("UPDATE ripplers.customer_orders SET delivery_snapshot=jsonb_build_object()"));await Assert.ThrowsExactlyAsync<PostgresException>(()=>db.Database.ExecuteSqlRawAsync("DELETE FROM ripplers.order_items"));await Assert.ThrowsExactlyAsync<PostgresException>(()=>db.Database.ExecuteSqlRawAsync("DELETE FROM ripplers.order_status_history"));
    }
    [TestMethod]
    public async Task Expired_quotes_and_carts_cannot_place_an_order()
    {
        await using var f=await PostgresFixture.CreateAsync();ShoppingFixture.Configure(f);var seed=await ShoppingFixture.SeedAsync(f);using var c=await ShoppingFixture.GuestAsync(f);await ShoppingFixture.ItemAsync(c,seed.VariantId,1);var quote=await seed.QuoteAsync(c);f.Clock.Advance(TimeSpan.FromMinutes(11));Assert.AreEqual(HttpStatusCode.Conflict,(await seed.PlaceAsync(c,quote,Guid.NewGuid())).StatusCode);await using var db=f.OpenDb();await db.ShoppingCarts.ExecuteUpdateAsync(s=>s.SetProperty(cart=>cart.ExpiresAt,f.Clock.GetUtcNow().AddSeconds(-1)));Assert.AreEqual(HttpStatusCode.Gone,(await c.GetAsync(Root+"/cart")).StatusCode);Assert.AreEqual(0,await db.Orders.CountAsync());
        var restarted=await c.PostAsJsonAsync(Root+"/session",new{});Assert.AreEqual(HttpStatusCode.OK,restarted.StatusCode);Assert.IsTrue((await restarted.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("cartReset").GetBoolean());Assert.IsEmpty((await c.GetFromJsonAsync<CartDto>(Root+"/cart"))!.Items);
    }
}
