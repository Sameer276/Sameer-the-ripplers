using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TheRipplers.Api.Modules.Shopping;
using TheRipplers.Api.Modules.Inventory;

namespace TheRipplers.Api.Tests;

[TestClass]
public sealed class OrderManagementTests
{
    private const string Root="/api/v1/admin/orders";
    private static async Task<Guid> OrderAsync(PostgresFixture f,ShoppingFixture seed)
    {using var guest=await ShoppingFixture.GuestAsync(f);await ShoppingFixture.ItemAsync(guest,seed.VariantId,1);var r=await seed.PlaceAsync(guest,await seed.QuoteAsync(guest),Guid.NewGuid());Assert.AreEqual(HttpStatusCode.OK,r.StatusCode,await r.Content.ReadAsStringAsync());var number=(await r.Content.ReadFromJsonAsync<OrderDto>())!.Number;await using var db=f.OpenDb();return await db.Orders.Where(o=>o.Number==number).Select(o=>o.Id).SingleAsync();}
    private static async Task<uint> VersionAsync(PostgresFixture f,Guid id){await using var db=f.OpenDb();return await db.Orders.Where(o=>o.Id==id).Select(o=>o.Version).SingleAsync();}
    private static async Task<HttpResponseMessage> ActAsync(PostgresFixture f,HttpClient staff,Guid id,string action,Guid? key=null,uint? version=null,bool ack=true,decimal? amount=null)
    {
        var body=new OrderCommand(action,"TEST ONLY lifecycle verification",Courier:"TEST ONLY Manual Courier",TrackingNumber:"TEST-ONLY-TRACKING",ShippedAt:f.Clock.GetUtcNow(),Amount:amount,OccurredAt:f.Clock.GetUtcNow(),Reference:"TEST ONLY cash receipt",Acknowledged:ack);
        var request=new HttpRequestMessage(HttpMethod.Post,Root+"/"+id+"/actions"){Content=JsonContent.Create(body)};request.Headers.Add("If-Match",$"\"{version??await VersionAsync(f,id)}\"");request.Headers.Add("Idempotency-Key",(key??Guid.NewGuid()).ToString());return await staff.SendAsync(request);
    }
    private static async Task StepAsync(PostgresFixture f,HttpClient staff,Guid id,string action,decimal? amount=null)
    {var response=await ActAsync(f,staff,id,action,amount:amount);Assert.AreEqual(HttpStatusCode.OK,response.StatusCode,await response.Content.ReadAsStringAsync());}
    private static async Task DeliveredAsync(PostgresFixture f,HttpClient staff,Guid id)
    {foreach(var a in new[]{"confirm","process","pack","ship","deliver"})await StepAsync(f,staff,id,a);}

    [TestMethod]
    public async Task Full_cod_lifecycle_commits_once_preserves_snapshots_and_reconciles_cash()
    {
        await using var f=await PostgresFixture.CreateAsync();ShoppingFixture.Configure(f);var seed=await ShoppingFixture.SeedAsync(f,5);var id=await OrderAsync(f,seed);using var staff=await AdminCatalogTests.StaffAsync(f);
        var version=await VersionAsync(f,id);var key=Guid.NewGuid();await StepAsync(f,staff,id,"confirm");
        await using(var db=f.OpenDb()){var b=await db.InventoryBalances.SingleAsync(b=>b.VariantId==seed.VariantId);Assert.AreEqual(4,b.OnHand);Assert.AreEqual(0,b.Reserved);Assert.AreEqual(ReservationState.Committed,(await db.InventoryReservations.SingleAsync()).State);}
        Assert.AreEqual(HttpStatusCode.Conflict,(await ActAsync(f,staff,id,"confirm")).StatusCode);
        f.Clock.Advance(TimeSpan.FromHours(1));await using(var scope=f.Factory.Services.CreateAsyncScope()){var inv=scope.ServiceProvider.GetRequiredService<InventoryService>();await using var db=f.OpenDb();await Assert.ThrowsExactlyAsync<TheRipplers.Api.Domain.DomainException>(()=>inv.ExpireAsync(db.InventoryReservations.Select(r=>r.Id).Single()));}
        foreach(var a in new[]{"process","pack","ship","tracking","deliver"})await StepAsync(f,staff,id,a);
        Assert.AreEqual(HttpStatusCode.Conflict,(await ActAsync(f,staff,id,"cancel")).StatusCode);Assert.AreEqual(HttpStatusCode.BadRequest,(await ActAsync(f,staff,id,"collect",ack:false,amount:1300)).StatusCode);Assert.AreEqual(HttpStatusCode.BadRequest,(await ActAsync(f,staff,id,"collect",amount:1200)).StatusCode);
        key=Guid.NewGuid();version=await VersionAsync(f,id);var first=await ActAsync(f,staff,id,"collect",key,version,amount:1300);Assert.AreEqual(HttpStatusCode.OK,first.StatusCode,await first.Content.ReadAsStringAsync());Assert.AreEqual(HttpStatusCode.OK,(await ActAsync(f,staff,id,"collect",key,version,amount:1300)).StatusCode);Assert.AreEqual(HttpStatusCode.Conflict,(await ActAsync(f,staff,id,"collect",amount:1300)).StatusCode);
        await StepAsync(f,staff,id,"reconcile",0);await using(var db=f.OpenDb()){Assert.AreEqual(1,await db.CodEntries.CountAsync(e=>e.Kind==CodEventKind.Collection));Assert.AreEqual(6,await db.OrderHistory.CountAsync());Assert.AreEqual(1,await db.InventoryMovements.CountAsync(m=>m.Kind==MovementKind.Commitment));Assert.AreEqual(1,await db.OrderShipments.CountAsync());Assert.AreEqual(3,await db.ShipmentEvents.CountAsync());Assert.AreEqual(1000m,(await db.OrderItems.SingleAsync()).UnitPrice);}
        var dashboard=await staff.GetFromJsonAsync<JsonElement>(Root+"/dashboard");Assert.AreEqual(1300m,dashboard.GetProperty("codCollected").GetDecimal());Assert.AreEqual(1300m,dashboard.GetProperty("fulfilledOrderValue").GetDecimal());Assert.AreEqual(0m,dashboard.GetProperty("codPending").GetDecimal());Assert.AreEqual(1,dashboard.GetProperty("topProducts")[0].GetProperty("quantity").GetInt32());
    }
    [TestMethod]
    public async Task Concurrent_staff_decisions_use_xmin_and_idempotency_before_version_checks()
    {
        await using var f=await PostgresFixture.CreateAsync();ShoppingFixture.Configure(f);var seed=await ShoppingFixture.SeedAsync(f);var id=await OrderAsync(f,seed);using var staff=await AdminCatalogTests.StaffAsync(f);var version=await VersionAsync(f,id);
        var results=await Task.WhenAll(ActAsync(f,staff,id,"confirm",version:version),ActAsync(f,staff,id,"cancel",version:version));Assert.AreEqual(1,results.Count(r=>r.StatusCode==HttpStatusCode.OK));Assert.AreEqual(1,results.Count(r=>r.StatusCode==HttpStatusCode.PreconditionFailed));
        await using var db=f.OpenDb();Assert.AreEqual(1,await db.OrderActions.CountAsync());Assert.AreEqual(2,await db.OrderHistory.CountAsync());Assert.AreEqual(0,await db.InventoryBalances.SumAsync(b=>b.Reserved));
    }
    [TestMethod]
    public async Task Pre_shipment_cancellation_reverses_committed_stock_even_when_product_archived()
    {
        await using var f=await PostgresFixture.CreateAsync();ShoppingFixture.Configure(f);var seed=await ShoppingFixture.SeedAsync(f,4);var id=await OrderAsync(f,seed);using var staff=await AdminCatalogTests.StaffAsync(f);await StepAsync(f,staff,id,"confirm");await StepAsync(f,staff,id,"process");
        await using(var db=f.OpenDb()){await db.Products.Where(p=>p.Id==seed.ProductId).ExecuteUpdateAsync(s=>s.SetProperty(p=>p.Status,TheRipplers.Api.Modules.Catalog.PublicationStatus.Archived));}
        var key=Guid.NewGuid();var version=await VersionAsync(f,id);Assert.AreEqual(HttpStatusCode.OK,(await ActAsync(f,staff,id,"cancel",key,version)).StatusCode);Assert.AreEqual(HttpStatusCode.OK,(await ActAsync(f,staff,id,"cancel",key,version)).StatusCode);await using(var db=f.OpenDb()){Assert.AreEqual(4,(await db.InventoryBalances.SingleAsync(b=>b.VariantId==seed.VariantId)).OnHand);Assert.AreEqual(1,await db.InventoryMovements.CountAsync(m=>m.Kind==MovementKind.Adjustment));}
        var dashboard=await staff.GetFromJsonAsync<JsonElement>(Root+"/dashboard");Assert.AreEqual(0m,dashboard.GetProperty("codCollected").GetDecimal());Assert.AreEqual(0m,dashboard.GetProperty("codPending").GetDecimal());
    }
    [TestMethod]
    public async Task Returned_units_require_inspection_and_refund_is_an_explicit_separate_cash_event()
    {
        await using var f=await PostgresFixture.CreateAsync();ShoppingFixture.Configure(f);var seed=await ShoppingFixture.SeedAsync(f,4);var id=await OrderAsync(f,seed);using var staff=await AdminCatalogTests.StaffAsync(f);await DeliveredAsync(f,staff,id);await StepAsync(f,staff,id,"collect",1300);await StepAsync(f,staff,id,"return");
        await using(var db=f.OpenDb()){Assert.AreEqual(3,(await db.InventoryBalances.SingleAsync(b=>b.VariantId==seed.VariantId)).OnHand);Assert.AreEqual(CodPaymentState.Collected,(await db.Orders.SingleAsync()).PaymentState);}
        Assert.AreEqual(HttpStatusCode.BadRequest,(await ActAsync(f,staff,id,"restock",ack:false)).StatusCode);await StepAsync(f,staff,id,"restock");Assert.AreEqual(HttpStatusCode.Conflict,(await ActAsync(f,staff,id,"restock")).StatusCode);await StepAsync(f,staff,id,"refund",1300);Assert.AreEqual(HttpStatusCode.Conflict,(await ActAsync(f,staff,id,"refund",amount:1300)).StatusCode);
        var dashboard=await staff.GetFromJsonAsync<JsonElement>(Root+"/dashboard");Assert.AreEqual(1300m,dashboard.GetProperty("codCollected").GetDecimal());Assert.AreEqual(1300m,dashboard.GetProperty("codRefunded").GetDecimal());Assert.AreEqual(0m,dashboard.GetProperty("netCodCash").GetDecimal());Assert.AreEqual(0m,dashboard.GetProperty("fulfilledOrderValue").GetDecimal());Assert.AreEqual(0,dashboard.GetProperty("topProducts").GetArrayLength());
    }
    [TestMethod]
    public async Task Failed_delivery_can_be_resent_but_never_cancelled_or_collected_before_delivery()
    {
        await using var f=await PostgresFixture.CreateAsync();ShoppingFixture.Configure(f);var seed=await ShoppingFixture.SeedAsync(f);var id=await OrderAsync(f,seed);using var staff=await AdminCatalogTests.StaffAsync(f);foreach(var a in new[]{"confirm","process","pack","ship","delivery-failed"})await StepAsync(f,staff,id,a);Assert.AreEqual(HttpStatusCode.Conflict,(await ActAsync(f,staff,id,"cancel")).StatusCode);Assert.AreEqual(HttpStatusCode.Conflict,(await ActAsync(f,staff,id,"collect",amount:1300)).StatusCode);await StepAsync(f,staff,id,"collection-failed",0);await StepAsync(f,staff,id,"ship");await StepAsync(f,staff,id,"deliver");await StepAsync(f,staff,id,"collect",1300);
    }
    [TestMethod]
    public async Task Authorized_search_filters_pagination_and_financial_roles_are_enforced()
    {
        await using var f=await PostgresFixture.CreateAsync();ShoppingFixture.Configure(f);var seed=await ShoppingFixture.SeedAsync(f);var id=await OrderAsync(f,seed);using var admin=await AdminCatalogTests.StaffAsync(f);using var fulfillment=await AdminCatalogTests.StaffAsync(f,"Fulfillment");using var catalog=await AdminCatalogTests.StaffAsync(f,"CatalogManager");using var guest=f.Factory.HttpsClient();
        Assert.AreEqual(HttpStatusCode.Unauthorized,(await guest.GetAsync(Root+"/")).StatusCode);Assert.AreEqual(HttpStatusCode.Forbidden,(await catalog.GetAsync(Root+"/")).StatusCode);Assert.AreEqual(HttpStatusCode.OK,(await fulfillment.GetAsync(Root+"/"+id)).StatusCode);Assert.AreEqual(HttpStatusCode.Forbidden,(await fulfillment.GetAsync("/api/v1/admin/checkout/geography")).StatusCode);
        foreach(var q in new[]{"TEST ONLY Customer","03000000000","RP-"}){var list=await admin.GetFromJsonAsync<JsonElement>(Root+"/?q="+Uri.EscapeDataString(q)+"&status=PendingConfirmation&paymentStatus=Uncollected&pageSize=1");Assert.AreEqual(1,list.GetProperty("totalItems").GetInt32());}
        var none=await admin.GetFromJsonAsync<JsonElement>(Root+"/?status=Delivered");Assert.AreEqual(0,none.GetProperty("totalItems").GetInt32());var page=await admin.GetFromJsonAsync<JsonElement>(Root+"/?page=2&pageSize=1");Assert.AreEqual(0,page.GetProperty("items").GetArrayLength());Assert.AreEqual(HttpStatusCode.BadRequest,(await admin.GetAsync(Root+"/?status=Invalid")).StatusCode);
        await DeliveredAsync(f,admin,id);Assert.AreEqual(HttpStatusCode.Forbidden,(await ActAsync(f,fulfillment,id,"collect",amount:1300)).StatusCode);
        var missing=new HttpRequestMessage(HttpMethod.Post,Root+"/"+id+"/actions"){Content=JsonContent.Create(new OrderCommand("collect","TEST ONLY",Amount:1300,Acknowledged:true))};Assert.AreEqual(HttpStatusCode.BadRequest,(await admin.SendAsync(missing)).StatusCode);
        admin.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");Assert.AreEqual(HttpStatusCode.BadRequest,(await ActAsync(f,admin,id,"collect",amount:1300)).StatusCode);
    }
    [TestMethod]
    public async Task Activation_requires_owner_approval_and_complete_shipping_windows()
    {
        await using var f=await PostgresFixture.CreateAsync();f.ConfigureHost=b=>b.UseSetting("Checkout:ActivationApproved","false");await ShoppingFixture.SeedAsync(f);using var staff=await AdminCatalogTests.StaffAsync(f);var policy=await staff.GetFromJsonAsync<JsonElement>("/api/v1/admin/checkout/policy");Assert.IsFalse(policy.GetProperty("policy").GetProperty("enabled").GetBoolean());staff.DefaultRequestHeaders.Add("If-Match",$"\"{policy.GetProperty("version").GetInt64()}\"");var enabled=await staff.PutAsJsonAsync("/api/v1/admin/checkout/policy",new CheckoutPolicy(true,30));Assert.AreEqual(HttpStatusCode.Forbidden,enabled.StatusCode);var readiness=await staff.GetFromJsonAsync<JsonElement>("/api/v1/admin/checkout/readiness");Assert.IsFalse(readiness.GetProperty("activationApproved").GetBoolean());Assert.AreEqual(1,readiness.GetProperty("warnings").GetArrayLength());
    }

    [TestMethod]
    public async Task Shared_action_key_on_distinct_orders_cannot_skip_a_stock_reversal()
    {
        await using var f=await PostgresFixture.CreateAsync();ShoppingFixture.Configure(f);var seed=await ShoppingFixture.SeedAsync(f,5);var one=await OrderAsync(f,seed);var two=await OrderAsync(f,seed);using var staff=await AdminCatalogTests.StaffAsync(f);await StepAsync(f,staff,one,"confirm");await StepAsync(f,staff,two,"confirm");var shared=Guid.NewGuid();Assert.AreEqual(HttpStatusCode.OK,(await ActAsync(f,staff,one,"cancel",shared)).StatusCode);Assert.AreEqual(HttpStatusCode.OK,(await ActAsync(f,staff,two,"cancel",shared)).StatusCode);await using var db=f.OpenDb();Assert.AreEqual(5,(await db.InventoryBalances.SingleAsync(b=>b.VariantId==seed.VariantId)).OnHand);Assert.AreEqual(2,await db.InventoryMovements.CountAsync(m=>m.Kind==MovementKind.Adjustment));
    }
    [TestMethod]
    public async Task Expired_pending_orders_cannot_be_confirmed_and_expiry_cancels_atomically()
    {
        await using var f=await PostgresFixture.CreateAsync();ShoppingFixture.Configure(f);var seed=await ShoppingFixture.SeedAsync(f);var id=await OrderAsync(f,seed);using var staff=await AdminCatalogTests.StaffAsync(f);f.Clock.Advance(TimeSpan.FromMinutes(31));Assert.AreEqual(HttpStatusCode.Conflict,(await ActAsync(f,staff,id,"confirm")).StatusCode);await using var db=f.OpenDb();var reservation=await db.InventoryReservations.SingleAsync();await using var scope=f.Factory.Services.CreateAsyncScope();await scope.ServiceProvider.GetRequiredService<InventoryService>().ExpireAsync(reservation.Id);Assert.AreEqual(OrderState.Cancelled,(await db.Orders.AsNoTracking().SingleAsync()).State);Assert.AreEqual(0,await db.InventoryBalances.SumAsync(b=>b.Reserved));Assert.AreEqual(HttpStatusCode.Conflict,(await ActAsync(f,staff,id,"confirm")).StatusCode);
    }
    [TestMethod]
    [DataRow("process")][DataRow("pack")][DataRow("ship")][DataRow("deliver")][DataRow("return")][DataRow("collect")]
    public async Task Pending_order_rejects_out_of_sequence_actions_without_side_effects(string action)
    {
        await using var f=await PostgresFixture.CreateAsync();ShoppingFixture.Configure(f);var seed=await ShoppingFixture.SeedAsync(f);var id=await OrderAsync(f,seed);using var staff=await AdminCatalogTests.StaffAsync(f);Assert.AreEqual(HttpStatusCode.Conflict,(await ActAsync(f,staff,id,action,amount:1300)).StatusCode);await using var db=f.OpenDb();Assert.AreEqual(0,await db.OrderActions.CountAsync());Assert.AreEqual(1,await db.InventoryBalances.SumAsync(b=>b.Reserved));Assert.AreEqual(0,await db.CodEntries.CountAsync());
    }
    [TestMethod]
    public async Task Complete_shipping_is_required_even_after_server_activation_approval()
    {
        await using var f=await PostgresFixture.CreateAsync();ShoppingFixture.Configure(f);var seed=await ShoppingFixture.SeedAsync(f);using var staff=await AdminCatalogTests.StaffAsync(f);var root="/api/v1/admin/checkout";var policy=await staff.GetFromJsonAsync<JsonElement>(root+"/policy");staff.DefaultRequestHeaders.Add("If-Match",$"\"{policy.GetProperty("version").GetInt64()}\"");Assert.AreEqual(HttpStatusCode.UnprocessableEntity,(await staff.PutAsJsonAsync(root+"/policy",new CheckoutPolicy(true,30))).StatusCode);var zones=await staff.GetFromJsonAsync<JsonElement>(root+"/shipping-zones");var zone=zones[0];staff.DefaultRequestHeaders.Remove("If-Match");staff.DefaultRequestHeaders.Add("If-Match",$"\"{zone.GetProperty("version").GetInt64()}\"");var bad=await staff.PutAsJsonAsync(root+"/shipping-zones/"+zone.GetProperty("id").GetGuid(),new ZoneInput("TEST ONLY Zone",[seed.CityId],true,250,3000,50,4,2));Assert.AreEqual(HttpStatusCode.BadRequest,bad.StatusCode);var valid=await staff.PutAsJsonAsync(root+"/shipping-zones/"+zone.GetProperty("id").GetGuid(),new ZoneInput("TEST ONLY Zone",[seed.CityId],true,250,3000,50,2,4));Assert.AreEqual(HttpStatusCode.OK,valid.StatusCode);staff.DefaultRequestHeaders.Remove("If-Match");staff.DefaultRequestHeaders.Add("If-Match",$"\"{policy.GetProperty("version").GetInt64()}\"");Assert.AreEqual(HttpStatusCode.OK,(await staff.PutAsJsonAsync(root+"/policy",new CheckoutPolicy(true,30))).StatusCode);
    }
    [TestMethod]
    public async Task Active_checkout_cannot_lose_its_last_shipping_zone_without_being_disabled_first()
    {
        await using var f=await PostgresFixture.CreateAsync();ShoppingFixture.Configure(f);var seed=await ShoppingFixture.SeedAsync(f);await using(var db=f.OpenDb()){await db.ShippingZones.ExecuteUpdateAsync(s=>s.SetProperty(z=>z.MinimumDeliveryDays,2).SetProperty(z=>z.MaximumDeliveryDays,4));}
        using var staff=await AdminCatalogTests.StaffAsync(f);var zones=await staff.GetFromJsonAsync<JsonElement>("/api/v1/admin/checkout/shipping-zones");var zone=zones[0];staff.DefaultRequestHeaders.Add("If-Match",$"\"{zone.GetProperty("version").GetInt64()}\"");var response=await staff.PutAsJsonAsync("/api/v1/admin/checkout/shipping-zones/"+zone.GetProperty("id").GetGuid(),new ZoneInput("TEST ONLY Zone",[seed.CityId],false,250,3000,50,2,4));Assert.AreEqual(HttpStatusCode.UnprocessableEntity,response.StatusCode);await using var check=f.OpenDb();Assert.IsTrue((await check.ShippingZones.SingleAsync()).Enabled);Assert.IsTrue((await check.ShippingRates.SingleAsync()).Enabled);
    }
}
