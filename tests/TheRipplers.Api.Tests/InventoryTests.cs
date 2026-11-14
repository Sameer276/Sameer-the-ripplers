using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TheRipplers.Api.Domain;
using TheRipplers.Api.Infrastructure;
using TheRipplers.Api.Modules.Inventory;

namespace TheRipplers.Api.Tests;

[TestClass]
public sealed class InventoryTests
{
    [TestMethod]
    public async Task Concurrent_last_unit_reservations_never_oversell()
    {
        await using var fixture = await PostgresFixture.CreateAsync();
        var stock = await fixture.SeedInventoryAsync(1);
        var expires = fixture.Clock.GetUtcNow().AddHours(1);
        var results = await Task.WhenAll(Enumerable.Range(0, 12).Select(async _ =>
        {
            await using var db = fixture.OpenDb();
            try { await new InventoryService(db, fixture.Clock).ReserveAsync(Guid.NewGuid(), [new(stock.VariantId, stock.LocationId, 1)], expires); return true; }
            catch (DomainException exception) when (exception.Status == 409) { return false; }
        }));
        Assert.AreEqual(1, results.Count(value => value));
        await using var check = fixture.OpenDb();
        var balance = await check.InventoryBalances.SingleAsync();
        Assert.AreEqual(1, balance.OnHand);
        Assert.AreEqual(1, balance.Reserved);
        Assert.AreEqual(1, await check.InventoryReservations.CountAsync());
        Assert.AreEqual(1, await check.InventoryMovements.CountAsync());
    }

    [TestMethod]
    public async Task Concurrent_duplicate_keys_reserve_once_and_changed_payload_conflicts()
    {
        await using var fixture = await PostgresFixture.CreateAsync();
        var stock = await fixture.SeedInventoryAsync(10);
        var id = Guid.NewGuid();
        var expiry = fixture.Clock.GetUtcNow().AddHours(1);
        await Task.WhenAll(Enumerable.Range(0, 6).Select(async _ =>
        {
            await using var db = fixture.OpenDb();
            await new InventoryService(db, fixture.Clock).ReserveAsync(id, [new(stock.VariantId, stock.LocationId, 2)], expiry);
        }));
        await using var check = fixture.OpenDb();
        Assert.AreEqual(2, (await check.InventoryBalances.SingleAsync()).Reserved);
        Assert.AreEqual(1, await check.InventoryMovements.CountAsync());
        var error = await Assert.ThrowsExactlyAsync<DomainException>(() => new InventoryService(check, fixture.Clock).ReserveAsync(id, [new(stock.VariantId, stock.LocationId, 3)], expiry));
        Assert.AreEqual(409, error.Status);
    }

    [TestMethod]
    public async Task Failed_multi_line_reservation_rolls_back_every_balance_and_ledger_entry()
    {
        await using var fixture = await PostgresFixture.CreateAsync();
        var first = await fixture.SeedInventoryAsync(1);
        var second = await fixture.SeedInventoryAsync(1);
        var sorted = new[] { first, second }.OrderBy(item => item.VariantId).ToArray();
        await using var db = fixture.OpenDb();
        await db.InventoryBalances.Where(item => item.VariantId == sorted[1].VariantId).ExecuteUpdateAsync(setters => setters.SetProperty(item => item.OnHand, 0));
        var service = new InventoryService(db, fixture.Clock);
        await Assert.ThrowsExactlyAsync<DomainException>(() => service.ReserveAsync(Guid.NewGuid(), sorted.Select(item => new StockRequest(item.VariantId, item.LocationId, 1)).ToArray(), fixture.Clock.GetUtcNow().AddHours(1)));
        Assert.AreEqual(0, await db.InventoryBalances.SumAsync(item => item.Reserved));
        Assert.AreEqual(0, await db.InventoryReservations.CountAsync());
        Assert.AreEqual(0, await db.InventoryMovements.CountAsync());
    }

    [TestMethod]
    public async Task Release_is_idempotent_and_replay_does_not_reactivate_stock()
    {
        await using var fixture = await PostgresFixture.CreateAsync();
        var stock = await fixture.SeedInventoryAsync();
        await using var db = fixture.OpenDb();
        var service = new InventoryService(db, fixture.Clock);
        var id = Guid.NewGuid();
        var expiry = fixture.Clock.GetUtcNow().AddHours(1);
        await service.ReserveAsync(id, [new(stock.VariantId, stock.LocationId, 2)], expiry);
        await service.ReleaseAsync(id);
        await service.ReleaseAsync(id);
        var replay = await service.ReserveAsync(id, [new(stock.VariantId, stock.LocationId, 2)], expiry);
        Assert.AreEqual(ReservationState.Released, replay.State);
        var balance = await db.InventoryBalances.AsNoTracking().SingleAsync();
        Assert.AreEqual(5, balance.OnHand);
        Assert.AreEqual(0, balance.Reserved);
        Assert.AreEqual(2, await db.InventoryMovements.CountAsync());
    }

    [TestMethod]
    public async Task Commit_release_race_has_one_terminal_state_and_no_double_stock_movement()
    {
        await using var fixture = await PostgresFixture.CreateAsync();
        var stock = await fixture.SeedInventoryAsync(1);
        var id = Guid.NewGuid();
        await using (var db = fixture.OpenDb()) await new InventoryService(db, fixture.Clock).ReserveAsync(id, [new(stock.VariantId, stock.LocationId, 1)], fixture.Clock.GetUtcNow().AddHours(1));
        async Task<bool> Finish(bool commit)
        {
            await using var db = fixture.OpenDb();
            var service = new InventoryService(db, fixture.Clock);
            try { if (commit) await service.CommitAsync(id); else await service.ReleaseAsync(id); return true; }
            catch (DomainException exception) when (exception.Status == 409) { return false; }
        }
        var results = await Task.WhenAll(Finish(true), Finish(false));
        Assert.AreEqual(1, results.Count(value => value));
        await using var check = fixture.OpenDb();
        var reservation = await check.InventoryReservations.SingleAsync();
        var balance = await check.InventoryBalances.SingleAsync();
        Assert.AreEqual(0, balance.Reserved);
        Assert.AreEqual(reservation.State == ReservationState.Committed ? 0 : 1, balance.OnHand);
        Assert.AreEqual(2, await check.InventoryMovements.CountAsync());
    }

    [TestMethod]
    public async Task Expiry_releases_once_and_prevents_commit_after_expiry()
    {
        await using var fixture = await PostgresFixture.CreateAsync();
        var stock = await fixture.SeedInventoryAsync();
        var id = Guid.NewGuid();
        await using var db = fixture.OpenDb();
        var service = new InventoryService(db, fixture.Clock);
        await service.ReserveAsync(id, [new(stock.VariantId, stock.LocationId, 3)], fixture.Clock.GetUtcNow().AddMinutes(1));
        fixture.Clock.Advance(TimeSpan.FromMinutes(2));
        await Assert.ThrowsExactlyAsync<DomainException>(() => service.CommitAsync(id));
        await service.ExpireAsync(id);
        await service.ExpireAsync(id);
        Assert.AreEqual(0, (await db.InventoryBalances.SingleAsync()).Reserved);
        Assert.AreEqual(2, await db.InventoryMovements.CountAsync());
    }

    [TestMethod]
    public async Task Inventory_joins_outer_transaction_and_rolls_back_with_outbox()
    {
        await using var fixture = await PostgresFixture.CreateAsync();
        var stock = await fixture.SeedInventoryAsync();
        await using (var db = fixture.OpenDb())
        {
            await using var transaction = await db.Database.BeginTransactionAsync();
            db.OutboxMessages.Add(new OutboxMessage { Type = "FixtureEvent" });
            await new InventoryService(db, fixture.Clock).ReserveAsync(Guid.NewGuid(), [new(stock.VariantId, stock.LocationId, 1)], fixture.Clock.GetUtcNow().AddHours(1));
            await transaction.RollbackAsync();
        }
        await using var check = fixture.OpenDb();
        Assert.AreEqual(0, await check.OutboxMessages.CountAsync());
        Assert.AreEqual(0, await check.InventoryReservations.CountAsync());
        Assert.AreEqual(0, (await check.InventoryBalances.SingleAsync()).Reserved);
    }

    [TestMethod]
    public async Task Adjustments_are_idempotent_and_cannot_consume_reserved_units()
    {
        await using var fixture = await PostgresFixture.CreateAsync();
        var stock = await fixture.SeedInventoryAsync(5);
        await using var db = fixture.OpenDb();
        var service = new InventoryService(db, fixture.Clock);
        await service.ReserveAsync(Guid.NewGuid(), [new(stock.VariantId, stock.LocationId, 4)], fixture.Clock.GetUtcNow().AddHours(1));
        await Assert.ThrowsExactlyAsync<DomainException>(() => service.AdjustAsync(Guid.NewGuid(), stock.VariantId, stock.LocationId, -2, "Test adjustment"));
        var id = Guid.NewGuid();
        await service.AdjustAsync(id, stock.VariantId, stock.LocationId, 3, "Test delivery");
        await service.AdjustAsync(id, stock.VariantId, stock.LocationId, 3, "Test delivery");
        Assert.AreEqual(8, (await db.InventoryBalances.SingleAsync()).OnHand);
        Assert.AreEqual(2, await db.InventoryMovements.CountAsync());
    }
}
