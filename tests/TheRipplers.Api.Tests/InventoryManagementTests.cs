using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Hosting;
using Npgsql;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TheRipplers.Api.Domain;
using TheRipplers.Api.Infrastructure;
using TheRipplers.Api.Modules.Catalog;
using TheRipplers.Api.Modules.Inventory;

namespace TheRipplers.Api.Tests;

[TestClass]
public sealed class InventoryManagementTests
{
    private const string Root = "/api/v1/admin/inventory";
    [TestMethod]
    public async Task Draft_archived_retired_and_untracked_variants_cannot_be_reserved_or_committed()
    {
        await using var f = await PostgresFixture.CreateAsync(); var stock = await f.SeedInventoryAsync();
        var id = Guid.NewGuid();
        await using var db = f.OpenDb(); var service = new InventoryService(db, f.Clock);
        await service.ReserveAsync(id, [new(stock.VariantId,stock.LocationId,1)], f.Clock.GetUtcNow().AddMinutes(5));
        foreach (var status in new[] { PublicationStatus.Draft, PublicationStatus.Archived })
        {
            await db.Products.ExecuteUpdateAsync(s => s.SetProperty(p => p.Status, status));
            Assert.AreEqual(409,(await Assert.ThrowsExactlyAsync<DomainException>(() => service.ReserveAsync(Guid.NewGuid(), [new(stock.VariantId,stock.LocationId,1)], f.Clock.GetUtcNow().AddMinutes(5)))).Status);
            Assert.AreEqual(409,(await Assert.ThrowsExactlyAsync<DomainException>(() => service.CommitAsync(id))).Status);
        }
        await db.Products.ExecuteUpdateAsync(s => s.SetProperty(p => p.Status, PublicationStatus.Active));
        await db.ProductVariants.ExecuteUpdateAsync(s => s.SetProperty(v => v.ArchivedAt, (DateTimeOffset?)f.Clock.GetUtcNow()));
        await Assert.ThrowsExactlyAsync<DomainException>(() => service.ReserveAsync(Guid.NewGuid(), [new(stock.VariantId,stock.LocationId,1)], f.Clock.GetUtcNow().AddMinutes(5)));
        await db.ProductVariants.ExecuteUpdateAsync(s => s.SetProperty(v => v.ArchivedAt, (DateTimeOffset?)null).SetProperty(v => v.TrackInventory, false));
        await Assert.ThrowsExactlyAsync<DomainException>(() => service.ReserveAsync(Guid.NewGuid(), [new(stock.VariantId,stock.LocationId,1)], f.Clock.GetUtcNow().AddMinutes(5)));
        await db.InventoryLocations.ExecuteUpdateAsync(s => s.SetProperty(l => l.Enabled, false));
        await service.ReleaseAsync(id); // Cleanup remains possible after archival/disablement.
        Assert.AreEqual(0,(await db.InventoryBalances.AsNoTracking().SingleAsync()).Reserved);
    }

    [TestMethod]
    public async Task Concurrent_adjustments_and_last_unit_reservations_preserve_exact_balances()
    {
        await using var f = await PostgresFixture.CreateAsync(); var stock = await f.SeedInventoryAsync(10);
        var results = await Task.WhenAll(Enumerable.Range(0,20).Select(async i =>
        {
            await using var db=f.OpenDb(); var service=new InventoryService(db,f.Clock);
            try { if(i%2==0) await service.AdjustAsync(Guid.NewGuid(),stock.VariantId,stock.LocationId,-1,"Concurrent count correction"); else await service.ReserveAsync(Guid.NewGuid(),[new(stock.VariantId,stock.LocationId,1)],f.Clock.GetUtcNow().AddMinutes(5)); return true; }
            catch(DomainException e) when(e.Status==409){return false;}
        }));
        await using var check=f.OpenDb();var balance=await check.InventoryBalances.SingleAsync();var movements=await check.InventoryMovements.ToArrayAsync();
        Assert.AreEqual(10,results.Count(r=>r));Assert.AreEqual(10+movements.Sum(m=>m.OnHandDelta),balance.OnHand);Assert.AreEqual(movements.Sum(m=>m.ReservedDelta),balance.Reserved);Assert.AreEqual(0,balance.OnHand-balance.Reserved);
    }

    [TestMethod]
    public async Task Concurrent_duplicate_adjustments_apply_once_and_keys_cannot_cross_operation_types()
    {
        await using var f=await PostgresFixture.CreateAsync();var stock=await f.SeedInventoryAsync(5);var key=Guid.NewGuid();
        await Task.WhenAll(Enumerable.Range(0,8).Select(async _=>{await using var db=f.OpenDb();await new InventoryService(db,f.Clock).AdjustAsync(key,stock.VariantId,stock.LocationId,3,"Received test stock");}));
        await using var check=f.OpenDb();var service=new InventoryService(check,f.Clock);
        Assert.AreEqual(8,(await check.InventoryBalances.SingleAsync()).OnHand);Assert.AreEqual(1,await check.InventoryMovements.CountAsync());Assert.AreEqual(1,await check.AuditLogs.CountAsync(a=>a.Action=="Inventory.Adjusted"));
        await Assert.ThrowsExactlyAsync<DomainException>(()=>service.AdjustAsync(key,stock.VariantId,stock.LocationId,4,"Received test stock"));
        await Assert.ThrowsExactlyAsync<DomainException>(()=>service.ReserveAsync(key,[new(stock.VariantId,stock.LocationId,1)],f.Clock.GetUtcNow().AddMinutes(5)));
        var reservation=Guid.NewGuid();await service.ReserveAsync(reservation,[new(stock.VariantId,stock.LocationId,1)],f.Clock.GetUtcNow().AddMinutes(5));
        await Assert.ThrowsExactlyAsync<DomainException>(()=>service.AdjustAsync(reservation,stock.VariantId,stock.LocationId,1,"Different operation"));
    }

    [TestMethod]
    public async Task Expiry_worker_recovers_due_reservations_once_across_parallel_workers()
    {
        await using var f=await PostgresFixture.CreateAsync();var stock=await f.SeedInventoryAsync(4);var id=Guid.NewGuid();
        await using(var db=f.OpenDb())await new InventoryService(db,f.Clock).ReserveAsync(id,[new(stock.VariantId,stock.LocationId,3)],f.Clock.GetUtcNow().AddMinutes(1));
        f.Clock.Advance(TimeSpan.FromMinutes(2));
        InventoryExpiryWorker Worker()=>new(f.Factory.Services.GetRequiredService<IServiceScopeFactory>(),f.Clock,f.Factory.Services.GetRequiredService<IConfiguration>(),NullLogger<InventoryExpiryWorker>.Instance);
        using var first=Worker();using var second=Worker();await Task.WhenAll(first.ProcessBatchAsync(default),second.ProcessBatchAsync(default));
        Assert.AreEqual(0,await first.ProcessBatchAsync(default));
        await using var check=f.OpenDb();var balance=await check.InventoryBalances.SingleAsync();Assert.AreEqual(4,balance.OnHand);Assert.AreEqual(0,balance.Reserved);Assert.AreEqual(ReservationState.Expired,(await check.InventoryReservations.SingleAsync()).State);Assert.AreEqual(1,await check.InventoryMovements.CountAsync(m=>m.Kind==MovementKind.Expiry));
    }

    [TestMethod]
    public async Task Reversed_multi_product_allocations_do_not_deadlock_and_commit_is_idempotent()
    {
        await using var f=await PostgresFixture.CreateAsync();var a=await f.SeedInventoryAsync(6);var b=await f.SeedInventoryAsync(6);
        var ids=await Task.WhenAll(Enumerable.Range(0,6).Select(async i=>{await using var db=f.OpenDb();var service=new InventoryService(db,f.Clock);var id=Guid.NewGuid();StockRequest[] items=[new(a.VariantId,a.LocationId,1),new(b.VariantId,b.LocationId,1)];await service.ReserveAsync(id,i%2==0?items:items.Reverse().ToArray(),f.Clock.GetUtcNow().AddMinutes(5));return id;}));
        await Task.WhenAll(ids.Select(async id=>{await using var db=f.OpenDb();var service=new InventoryService(db,f.Clock);await service.CommitAsync(id);await service.CommitAsync(id);}));
        await using var check=f.OpenDb();Assert.AreEqual(0,await check.InventoryBalances.SumAsync(b=>b.OnHand));Assert.AreEqual(0,await check.InventoryBalances.SumAsync(b=>b.Reserved));Assert.AreEqual(12,await check.InventoryMovements.CountAsync(m=>m.Kind==MovementKind.Commitment));
    }

    [TestMethod]
    public async Task Inventory_endpoints_enforce_roles_https_csrf_and_required_idempotency()
    {
        await using var f=await PostgresFixture.CreateAsync();using var anonymous=f.Factory.HttpsClient();Assert.AreEqual(HttpStatusCode.Unauthorized,(await anonymous.GetAsync(Root+"/variants")).StatusCode);
        using var support=await AdminCatalogTests.StaffAsync(f,"CustomerSupport");Assert.AreEqual(HttpStatusCode.Forbidden,(await support.GetAsync(Root+"/variants")).StatusCode);
        using var fulfillment=await AdminCatalogTests.StaffAsync(f,"Fulfillment");Assert.AreEqual(HttpStatusCode.OK,(await fulfillment.GetAsync(Root+"/variants")).StatusCode);
        using var manager=await AdminCatalogTests.StaffAsync(f,"CatalogManager");Assert.AreEqual(HttpStatusCode.OK,(await manager.GetAsync(Root+"/locations")).StatusCode);
        var stock=await f.SeedInventoryAsync();var data=new InventoryAdjustmentInput(stock.LocationId,1,"Received stock",0);
        Assert.AreEqual(HttpStatusCode.BadRequest,(await fulfillment.PostAsJsonAsync(Root+$"/variants/{stock.VariantId}/adjustments",data)).StatusCode);
        fulfillment.DefaultRequestHeaders.Add("Idempotency-Key",Guid.NewGuid().ToString());fulfillment.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        Assert.AreEqual(HttpStatusCode.BadRequest,(await fulfillment.PostAsJsonAsync(Root+$"/variants/{stock.VariantId}/adjustments",data)).StatusCode);
        Assert.AreEqual(HttpStatusCode.Unauthorized,(await fulfillment.GetAsync("http://localhost"+Root+"/variants")).StatusCode);
    }

    [TestMethod]
    public async Task Inventory_api_projects_balances_history_alerts_and_retries_without_stale_stock()
    {
        await using var f=await PostgresFixture.CreateAsync();using var c=await AdminCatalogTests.StaffAsync(f);var stock=await f.SeedInventoryAsync(3);
        var view=await c.GetFromJsonAsync<JsonElement>(Root+$"/variants/{stock.VariantId}");var version=view.GetProperty("balances")[0].GetProperty("version").GetUInt32();var variantVersion=view.GetProperty("variant").GetProperty("version").GetUInt32();
        c.DefaultRequestHeaders.Add("Idempotency-Key",Guid.NewGuid().ToString());var body=new InventoryAdjustmentInput(stock.LocationId,2,"Received stock: test delivery",version);
        var first=await c.PostAsJsonAsync(Root+$"/variants/{stock.VariantId}/adjustments",body);Assert.AreEqual(HttpStatusCode.OK,first.StatusCode,await first.Content.ReadAsStringAsync());
        var replay=await c.PostAsJsonAsync(Root+$"/variants/{stock.VariantId}/adjustments",body);Assert.AreEqual(HttpStatusCode.OK,replay.StatusCode);Assert.AreEqual(await first.Content.ReadAsStringAsync(),await replay.Content.ReadAsStringAsync());
        c.DefaultRequestHeaders.Remove("Idempotency-Key");c.DefaultRequestHeaders.Add("Idempotency-Key",Guid.NewGuid().ToString());Assert.AreEqual(HttpStatusCode.PreconditionFailed,(await c.PostAsJsonAsync(Root+$"/variants/{stock.VariantId}/adjustments",body)).StatusCode);
        c.DefaultRequestHeaders.Add("If-Match",$"\"{variantVersion}\"");var threshold=await c.PutAsJsonAsync(Root+$"/variants/{stock.VariantId}/threshold",new InventoryThresholdInput(5));Assert.AreEqual(HttpStatusCode.OK,threshold.StatusCode,await threshold.Content.ReadAsStringAsync());
        var alerts=await c.GetFromJsonAsync<JsonElement>(Root+"/variants?stock=low&pageSize=1");Assert.AreEqual(1,alerts.GetProperty("totalItems").GetInt32());Assert.AreEqual(5,alerts.GetProperty("items")[0].GetProperty("onHand").GetInt64());
        var history=await c.GetFromJsonAsync<JsonElement>(Root+$"/movements?variantId={stock.VariantId}&pageSize=1");Assert.AreEqual(1,history.GetProperty("totalItems").GetInt32());Assert.IsNotNull(history.GetProperty("items")[0].GetProperty("actorId").GetString());
        await using var db=f.OpenDb();var slug=await db.Products.Select(p=>p.Slug).SingleAsync();
        var detail=await c.GetFromJsonAsync<CatalogProductDto>("/api/v1/catalog/products/"+slug);Assert.AreEqual(5,detail!.Variants[0].AvailableQuantity);
        var service=new InventoryService(db,f.Clock);var id=Guid.NewGuid();await service.ReserveAsync(id,[new(stock.VariantId,stock.LocationId,2)],f.Clock.GetUtcNow().AddMinutes(5));
        detail=await c.GetFromJsonAsync<CatalogProductDto>("/api/v1/catalog/products/"+slug);Assert.AreEqual(3,detail!.Variants[0].AvailableQuantity);
        var release=await c.PostAsJsonAsync(Root+$"/reservations/{id}/release",new InventoryReleaseInput("TEST manual release"));Assert.AreEqual(HttpStatusCode.OK,release.StatusCode);Assert.AreEqual(HttpStatusCode.OK,(await c.PostAsJsonAsync(Root+$"/reservations/{id}/release",new InventoryReleaseInput("TEST manual release"))).StatusCode);
        detail=await c.GetFromJsonAsync<CatalogProductDto>("/api/v1/catalog/products/"+slug);Assert.AreEqual(5,detail!.Variants[0].AvailableQuantity);
        Assert.AreEqual(1,await db.AuditLogs.CountAsync(a=>a.Action=="Inventory.ReservationReleased"));
        var releaseMovement=await db.InventoryMovements.SingleAsync(m=>m.Kind==MovementKind.Release);Assert.IsNotNull(releaseMovement.ActorId);Assert.AreEqual("TEST manual release",releaseMovement.Reason);
        var reservations=await c.GetFromJsonAsync<JsonElement>(Root+"/reservations?state=Released");Assert.AreEqual(1,reservations.GetProperty("totalItems").GetInt32());
    }

    [TestMethod]
    public async Task New_location_adjustment_is_atomic_and_invalid_queries_do_not_mutate_history()
    {
        await using var f=await PostgresFixture.CreateAsync();using var c=await AdminCatalogTests.StaffAsync(f);var stock=await f.SeedInventoryAsync();
        await using var db=f.OpenDb();var location=new InventoryLocation{Name="Isolated new location"};db.InventoryLocations.Add(location);await db.SaveChangesAsync();
        c.DefaultRequestHeaders.Add("Idempotency-Key",Guid.NewGuid().ToString());var endpoint=Root+$"/variants/{stock.VariantId}/adjustments";
        Assert.AreEqual(HttpStatusCode.Conflict,(await c.PostAsJsonAsync(endpoint,new InventoryAdjustmentInput(location.Id,-1,"Invalid removal",0))).StatusCode);Assert.AreEqual(1,await db.InventoryBalances.CountAsync());
        Assert.AreEqual(HttpStatusCode.OK,(await c.PostAsJsonAsync(endpoint,new InventoryAdjustmentInput(location.Id,4,"Test opening count",0))).StatusCode);Assert.AreEqual(2,await db.InventoryBalances.CountAsync());
        foreach(var path in new[]{"/variants?page=0","/variants?pageSize=49","/variants?stock=invalid","/reservations?state=invalid"})Assert.AreEqual(HttpStatusCode.BadRequest,(await c.GetAsync(Root+path)).StatusCode);
        Assert.AreEqual(1,await db.InventoryMovements.CountAsync());
    }

    private static async Task WaitForRowLockAsync(RipplersDbContext check, int pid)
    {
        await check.Database.OpenConnectionAsync();
        await using var command=check.Database.GetDbConnection().CreateCommand();
        command.CommandText="SELECT wait_event_type FROM pg_stat_activity WHERE pid = "+pid;
        var deadline=DateTime.UtcNow.AddSeconds(5);
        while(DateTime.UtcNow<deadline){if(await command.ExecuteScalarAsync() is string value&&value=="Lock")return;await Task.Delay(20);}
        Assert.Fail("The competing PostgreSQL operation never reached its row lock.");
    }

    [TestMethod]
    public async Task Reservation_waiting_for_publication_lock_rechecks_archival_after_commit()
    {
        await using var f=await PostgresFixture.CreateAsync();var stock=await f.SeedInventoryAsync(2);
        await using var owner=f.OpenDb();await using var tx=await owner.Database.BeginTransactionAsync();
        await owner.Products.ExecuteUpdateAsync(s=>s.SetProperty(p=>p.Status,PublicationStatus.Archived));
        await using var contender=f.OpenDb();await contender.Database.OpenConnectionAsync();
        var pending=new InventoryService(contender,f.Clock).ReserveAsync(Guid.NewGuid(),[new(stock.VariantId,stock.LocationId,1)],f.Clock.GetUtcNow().AddMinutes(5));
        await using var check=f.OpenDb();await WaitForRowLockAsync(check,((NpgsqlConnection)contender.Database.GetDbConnection()).ProcessID);
        await tx.CommitAsync();Assert.AreEqual(409,(await Assert.ThrowsExactlyAsync<DomainException>(async()=>await pending)).Status);
        Assert.AreEqual(0,(await check.InventoryBalances.SingleAsync()).Reserved);Assert.AreEqual(0,await check.InventoryReservations.CountAsync());
    }

    [TestMethod]
    public async Task Commitment_waiting_for_product_lock_rechecks_expiration_before_deducting_stock()
    {
        await using var f=await PostgresFixture.CreateAsync();var stock=await f.SeedInventoryAsync(2);var id=Guid.NewGuid();
        await using(var initial=f.OpenDb())await new InventoryService(initial,f.Clock).ReserveAsync(id,[new(stock.VariantId,stock.LocationId,1)],f.Clock.GetUtcNow().AddMinutes(1));
        await using var owner=f.OpenDb();await using var tx=await owner.Database.BeginTransactionAsync();await owner.Database.ExecuteSqlRawAsync("SELECT id FROM ripplers.products FOR UPDATE");
        await using var contender=f.OpenDb();await contender.Database.OpenConnectionAsync();var pending=new InventoryService(contender,f.Clock).CommitAsync(id);
        await using var check=f.OpenDb();await WaitForRowLockAsync(check,((NpgsqlConnection)contender.Database.GetDbConnection()).ProcessID);
        f.Clock.Advance(TimeSpan.FromMinutes(2));await tx.CommitAsync();Assert.AreEqual(409,(await Assert.ThrowsExactlyAsync<DomainException>(async()=>await pending)).Status);
        await new InventoryService(check,f.Clock).ExpireAsync(id);var balance=await check.InventoryBalances.SingleAsync();Assert.AreEqual(2,balance.OnHand);Assert.AreEqual(0,balance.Reserved);
    }

    [TestMethod]
    public async Task Disabled_alert_configuration_and_locations_do_not_publish_misleading_stock()
    {
        await using var f=await PostgresFixture.CreateAsync();f.ConfigureHost=builder=>builder.UseSetting("Inventory:LowStockAlertsEnabled","false");var stock=await f.SeedInventoryAsync(0);
        await using var db=f.OpenDb();var disabled=new InventoryLocation{Name="Disabled isolated location",Enabled=false};db.InventoryBalances.Add(new InventoryBalance{VariantId=stock.VariantId,Location=disabled,LocationId=disabled.Id,OnHand=20});await db.SaveChangesAsync();
        using var c=await AdminCatalogTests.StaffAsync(f);var all=await c.GetFromJsonAsync<JsonElement>(Root+"/variants");Assert.IsFalse(all.GetProperty("alertsEnabled").GetBoolean());Assert.AreEqual(0,all.GetProperty("items")[0].GetProperty("onHand").GetInt64());
        var alerts=await c.GetFromJsonAsync<JsonElement>(Root+"/variants?stock=low");Assert.AreEqual(0,alerts.GetProperty("totalItems").GetInt32());
        var outOfStock=await c.GetFromJsonAsync<JsonElement>(Root+"/variants?stock=out");Assert.AreEqual(1,outOfStock.GetProperty("totalItems").GetInt32());
    }
}
