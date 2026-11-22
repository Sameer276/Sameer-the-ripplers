using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TheRipplers.Api.Modules.Inventory;
using TheRipplers.Api.Modules.Shopping;

namespace TheRipplers.Api.Tests;

[TestClass]
public sealed class LocalOrderingSetupTests
{
    [TestMethod]
    public async Task Temporary_local_setup_preserves_existing_stock_and_courier_drafts_and_is_not_replenished_by_retry()
    {
        await using var f=await PostgresFixture.CreateAsync();var seed=await f.SeedInventoryAsync(5);
        await using var db=f.OpenDb();await PakistanShippingSetup.InitializeAsync(db);
        var productId=await db.ProductVariants.Where(v=>v.Id==seed.VariantId).Select(v=>v.ProductId).SingleAsync();
        var inventory=new InventoryService(db,f.Clock);
        await LocalOrderingSetup.ApplyAsync(db,inventory,[productId]);
        await LocalOrderingSetup.ApplyAsync(db,inventory,[productId]);
        db.ChangeTracker.Clear();
        Assert.AreEqual(5,(await db.InventoryBalances.SingleAsync(b=>b.LocationId==seed.LocationId)).OnHand);
        Assert.AreEqual(10,await db.InventoryBalances.Where(b=>b.LocationId!=seed.LocationId).SumAsync(b=>b.OnHand));
        Assert.AreEqual(1,await db.InventoryMovements.CountAsync(m=>m.Kind==MovementKind.Adjustment));
        Assert.IsFalse(await db.ShippingCouriers.AnyAsync(c=>c.Code!="local-test"&&c.Enabled));
        Assert.IsFalse(await db.ShippingRates.AnyAsync(r=>r.Courier!.Code!="local-test"&&r.Enabled));
        Assert.AreEqual(3,await db.ShippingRates.CountAsync(r=>r.Courier!.Code=="local-test"&&r.Enabled));
        Assert.AreEqual(.5m,(await db.ProductVariants.SingleAsync(v=>v.Id==seed.VariantId)).WeightKg);
        Assert.IsTrue(CheckoutPolicy.Read((await db.CommerceSettings.SingleAsync(s=>s.Key==ShoppingService.PolicyKey)).Value).Enabled);
    }
}
