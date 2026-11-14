using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using TheRipplers.Api.Domain;
using TheRipplers.Api.Infrastructure;
using TheRipplers.Api.Modules.Catalog;
using TheRipplers.Api.Modules.Shopping;

namespace TheRipplers.Api.Modules.Inventory;

public sealed record StockRequest(Guid VariantId, Guid LocationId, int Quantity);
public sealed record VariantQuantity(Guid VariantId, int Quantity);

// Reservations/commit remain internal foundations; checkout is a later phase.
public sealed class InventoryService(RipplersDbContext db, TimeProvider clock)
{
    public Task LockPurchasableVariantsAsync(Guid[] ids, CancellationToken ct = default)
    {
        if (db.Database.CurrentTransaction is null) throw new InvalidOperationException("A transaction is required for a purchase lock.");
        return LockVariantsAsync(ids.Distinct().Order().ToArray(), [], true, ct);
    }

    public Task<InventoryReservation> ReserveAvailableAsync(Guid operationId, IReadOnlyList<VariantQuantity> items, DateTimeOffset expiresAt, CancellationToken ct = default)
    {
        if (operationId == Guid.Empty || items.Count is < 1 or > 50 || items.Any(i => i.VariantId == Guid.Empty || i.Quantity is < 1 or > 99) || items.Select(i => i.VariantId).Distinct().Count() != items.Count)
            throw new DomainException(400,"Use 1–50 distinct variants and quantities 1–99.");
        return TransactionAsync(async () =>
        {
            await LockOperationAsync(operationId,ct);
            var prior=await db.InventoryReservations.AsNoTracking().Include(r=>r.Allocations).SingleOrDefaultAsync(r=>r.Id==operationId,ct);
            if(prior is not null)
            {
                if(prior.ExpiresAt!=expiresAt || prior.Allocations.GroupBy(a=>a.VariantId).Count()!=items.Count || items.Any(i=>prior.Allocations.Where(a=>a.VariantId==i.VariantId).Sum(a=>a.Quantity)!=i.Quantity))throw new DomainException(409,"The operation key was already used for a different reservation.");
                return prior;
            }
            var ids=items.Select(i=>i.VariantId).Order().ToArray();
            var locations=await db.InventoryBalances.Where(b=>ids.Contains(b.VariantId)&&b.Location.Enabled).Select(b=>b.LocationId).Distinct().OrderBy(id=>id).ToArrayAsync(ct);
            await LockVariantsAsync(ids,locations,true,ct);
            var balances=await db.InventoryBalances.FromSqlInterpolated($"SELECT b.*, b.xmin FROM ripplers.inventory_balances b WHERE variant_id = ANY({ids}) AND location_id = ANY({locations}) ORDER BY variant_id, location_id FOR UPDATE").AsNoTracking().ToArrayAsync(ct);
            var priorities=await db.InventoryLocations.Where(l=>locations.Contains(l.Id)).ToDictionaryAsync(l=>l.Id,l=>l.FulfillmentPriority,ct);
            var allocations=new List<StockRequest>();
            foreach(var item in items.OrderBy(i=>i.VariantId))
            {
                var remaining=item.Quantity;
                foreach(var balance in balances.Where(b=>b.VariantId==item.VariantId).OrderBy(b=>priorities[b.LocationId]).ThenBy(b=>b.LocationId))
                {
                    var amount=Math.Min(remaining,balance.OnHand-balance.Reserved);if(amount<=0)continue;
                    allocations.Add(new(item.VariantId,balance.LocationId,amount));remaining-=amount;if(remaining==0)break;
                }
                if(remaining>0)throw new DomainException(409,"An item no longer has enough stock. Review your cart.");
            }
            // Reuse the original reservation/movement implementation and savepoint.
            return await ReserveAsync(operationId,allocations,expiresAt,ct);
        },ct);
    }

    public Task<InventoryReservation> ReserveAsync(Guid operationId, IReadOnlyList<StockRequest> items,
        DateTimeOffset expiresAt, CancellationToken cancellationToken = default)
    {
        if (operationId == Guid.Empty || items.Count is < 1 or > 100 ||
            items.Any(item => item.VariantId == Guid.Empty || item.LocationId == Guid.Empty || item.Quantity <= 0) ||
            items.Select(item => (item.VariantId, item.LocationId)).Distinct().Count() != items.Count)
            throw new DomainException(400, "Provide a unique operation and 1–100 distinct positive stock allocations.");
        var sorted = items.OrderBy(item => item.VariantId).ThenBy(item => item.LocationId).ToArray();
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
            expiresAt.UtcDateTime.ToString("O", CultureInfo.InvariantCulture) + "|" +
            string.Join("|", sorted.Select(item => $"{item.VariantId:N}:{item.LocationId:N}:{item.Quantity.ToString(CultureInfo.InvariantCulture)}")))));
        return TransactionAsync(async () =>
        {
            await LockOperationAsync(operationId, cancellationToken);
            var previous = await db.InventoryReservations.AsNoTracking().Include(reservation => reservation.Allocations)
                .SingleOrDefaultAsync(reservation => reservation.Id == operationId, cancellationToken);
            if (previous is not null)
            {
                if (previous.RequestHash != hash) throw new DomainException(409, "The operation key was already used for a different reservation.");
                return previous;
            }
            if (await db.InventoryMovements.AnyAsync(m => m.OperationId == operationId && m.Kind == MovementKind.Adjustment, cancellationToken))
                throw new DomainException(409, "The operation key was already used for an adjustment.");
            await LockStockAsync(sorted, true, cancellationToken);
            if (expiresAt <= clock.GetUtcNow()) throw new DomainException(400, "Reservation expiry must be in the future.");
            var reservation = new InventoryReservation { Id = operationId, RequestHash = hash, ExpiresAt = expiresAt.ToUniversalTime() };
            foreach (var item in sorted)
            {
                var changed = await db.Database.ExecuteSqlInterpolatedAsync($"""
                    UPDATE ripplers.inventory_balances AS b SET reserved = reserved + {item.Quantity}
                    WHERE b.variant_id = {item.VariantId} AND b.location_id = {item.LocationId}
                      AND b.on_hand - b.reserved >= {item.Quantity}
                      AND EXISTS (SELECT 1 FROM ripplers.inventory_locations l WHERE l.id = b.location_id AND l.enabled)
                      AND EXISTS (SELECT 1 FROM ripplers.product_variants v WHERE v.id = b.variant_id AND v.track_inventory AND v.archived_at IS NULL)
                    """, cancellationToken);
                if (changed != 1) throw new DomainException(409, "Requested stock is unavailable.");
                reservation.Allocations.Add(new InventoryAllocation { ReservationId = operationId, VariantId = item.VariantId, LocationId = item.LocationId, Quantity = item.Quantity });
                db.InventoryMovements.Add(new InventoryMovement
                {
                    OperationId = operationId, ReservationId = operationId, VariantId = item.VariantId, LocationId = item.LocationId,
                    Kind = MovementKind.Reservation, ReservedDelta = item.Quantity, Reason = "Inventory reserved."
                });
            }
            db.InventoryReservations.Add(reservation);
            return reservation;
        }, cancellationToken);
    }

    public Task<InventoryReservation> ReleaseAsync(Guid id, CancellationToken cancellationToken = default, Guid? actorId = null, string? reason = null) => TransitionAsync(id, ReservationState.Released, cancellationToken, actorId, reason);
    public Task<InventoryReservation> CommitAsync(Guid id, CancellationToken cancellationToken = default) => TransitionAsync(id, ReservationState.Committed, cancellationToken);
    public Task<InventoryReservation> CommitForOrderAsync(Guid id, CancellationToken ct = default)
    {
        if (db.Database.CurrentTransaction is null) throw new InvalidOperationException("Order commitment requires an outer order transaction.");
        return TransitionAsync(id,ReservationState.Committed,ct,orderWorkflow:true);
    }
    public Task<InventoryReservation> ExpireAsync(Guid id, CancellationToken cancellationToken = default) => TransitionAsync(id, ReservationState.Expired, cancellationToken);

    private Task<InventoryReservation> TransitionAsync(Guid id, ReservationState target, CancellationToken cancellationToken, Guid? actorId = null, string? reason = null, bool orderWorkflow = false) => TransactionAsync(async () =>
    {
        // Order first, then discount, operation and balances: all cancellation paths
        // (including the Phase 6 worker/manual release) preserve this lock order.
        var order=await db.Orders.FromSqlInterpolated($"SELECT o.*, o.xmin FROM ripplers.customer_orders o WHERE reservation_id = {id} FOR UPDATE").AsNoTracking().SingleOrDefaultAsync(cancellationToken);
        if(order is not null && target==ReservationState.Committed && (!orderWorkflow || order.State!=OrderState.PendingConfirmation))throw new DomainException(409,"Order-linked commitment requires the pending-order confirmation workflow.");
        CheckoutDiscount? discount=null;
        if(order?.DiscountId is Guid discountId)discount=await db.CheckoutDiscounts.FromSqlInterpolated($"SELECT d.*, d.xmin FROM ripplers.checkout_discounts d WHERE id = {discountId} FOR UPDATE").AsNoTracking().SingleAsync(cancellationToken);
        await LockOperationAsync(id, cancellationToken);
        var reservation = await db.InventoryReservations.AsNoTracking().Include(value => value.Allocations).SingleOrDefaultAsync(value => value.Id == id, cancellationToken)
            ?? throw new DomainException(404, "Reservation not found.");
        if (reservation.State == target) return reservation;
        if (reservation.State != ReservationState.Active) throw new DomainException(409, "The reservation is already finalized.");
        if (target == ReservationState.Committed) await LockStockAsync(reservation.Allocations.Select(a => new StockRequest(a.VariantId, a.LocationId, a.Quantity)).ToArray(), true, cancellationToken);
        if (target == ReservationState.Expired && reservation.ExpiresAt > clock.GetUtcNow()) throw new DomainException(409, "The reservation has not expired.");
        if (target == ReservationState.Committed && reservation.ExpiresAt <= clock.GetUtcNow()) throw new DomainException(409, "An expired reservation cannot be committed.");
        foreach (var item in reservation.Allocations.OrderBy(item => item.VariantId).ThenBy(item => item.LocationId))
        {
            var onHandDelta = target == ReservationState.Committed ? -item.Quantity : 0;
            var changed = await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE ripplers.inventory_balances SET reserved = reserved - {item.Quantity}, on_hand = on_hand + {onHandDelta}
                WHERE variant_id = {item.VariantId} AND location_id = {item.LocationId} AND reserved >= {item.Quantity}
                """, cancellationToken);
            if (changed != 1) throw new DomainException(409, "Inventory requires reconciliation.");
            db.InventoryMovements.Add(new InventoryMovement
            {
                OperationId = id, ReservationId = id, VariantId = item.VariantId, LocationId = item.LocationId,
                Kind = target switch { ReservationState.Committed => MovementKind.Commitment, ReservationState.Expired => MovementKind.Expiry, _ => MovementKind.Release },
                OnHandDelta = onHandDelta, ReservedDelta = -item.Quantity, Reason = reason ?? $"Reservation {target.ToString().ToLowerInvariant()}.", ActorId = actorId
            });
        }
        await db.InventoryReservations.Where(value => value.Id == id).ExecuteUpdateAsync(setters => setters
            .SetProperty(value => value.State, target).SetProperty(value => value.UpdatedAt, clock.GetUtcNow()), cancellationToken);
        reservation.State = target;
        if(order is not null && target!=ReservationState.Committed)
        {
            if(order.State!=OrderState.PendingConfirmation)throw new DomainException(409,"This order is already finalized.");
            await db.Orders.Where(o=>o.Id==order.Id).ExecuteUpdateAsync(s=>s.SetProperty(o=>o.State,OrderState.Cancelled).SetProperty(o=>o.UpdatedAt,clock.GetUtcNow()),cancellationToken);
            if(discount is not null){if(discount.Uses<=0)throw new DomainException(409,"Discount usage requires reconciliation.");await db.CheckoutDiscounts.Where(d=>d.Id==discount.Id).ExecuteUpdateAsync(s=>s.SetProperty(d=>d.Uses,d=>d.Uses-1).SetProperty(d=>d.UpdatedAt,clock.GetUtcNow()),cancellationToken);}
            db.OrderHistory.Add(new OrderStatusHistory{OrderId=order.Id,State=OrderState.Cancelled,Reason=reason??(target==ReservationState.Expired?"Pending confirmation window expired; stock released.":"Stock hold released; pending order cancelled."),ActorId=actorId});
            db.OutboxMessages.Add(new OutboxMessage{Type="Order.Cancelled",Payload=System.Text.Json.JsonSerializer.Serialize(new{order.Id})});
        }
        if (actorId.HasValue) db.AuditLogs.Add(new AuditLog { ActorId = actorId, Action = "Inventory.ReservationReleased", EntityId = id, EntityType = "InventoryReservation", Summary = "Stock hold released; reason retained in the movement ledger." });
        return reservation;
    }, cancellationToken);

    // Reverses committed allocations only through the locked order workflow.
    // Unlike a fresh purchase, reconciliation must still work for archived stock
    // and disabled locations; it returns units to their original locations.
    public Task<int> RestoreOrderStockAsync(Guid reservationId, Guid operationId, Guid actorId, string reason, CancellationToken ct = default)
    {
        if(db.Database.CurrentTransaction is null)throw new InvalidOperationException("An order transaction is required.");
        return TransactionAsync(async()=>
        {
            await LockOperationAsync(operationId,ct);
            var reservation=await db.InventoryReservations.AsNoTracking().Include(r=>r.Allocations).SingleAsync(r=>r.Id==reservationId,ct);
            if(reservation.State!=ReservationState.Committed)throw new DomainException(409,"Only committed stock can be reversed.");
            var rows=reservation.Allocations.OrderBy(a=>a.VariantId).ThenBy(a=>a.LocationId).ToArray();
            foreach(var a in rows)
            {
                // Distinct deterministic adjustment keys satisfy the existing
                // one-adjustment-per-operation ledger constraint.
                var bytes=SHA256.HashData(Encoding.UTF8.GetBytes($"{operationId:N}:{a.VariantId:N}:{a.LocationId:N}"));var key=new Guid(bytes.AsSpan(0,16));
                if(await db.InventoryMovements.AnyAsync(m=>m.OperationId==key,ct))continue;
                var changed=await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE ripplers.inventory_balances SET on_hand=on_hand+{a.Quantity} WHERE variant_id={a.VariantId} AND location_id={a.LocationId} AND on_hand::bigint+{a.Quantity}<=2147483647",ct);
                if(changed!=1)throw new DomainException(409,"Stock reversal requires reconciliation.");
                db.InventoryMovements.Add(new InventoryMovement{OperationId=key,ReservationId=reservationId,VariantId=a.VariantId,LocationId=a.LocationId,Kind=MovementKind.Adjustment,OnHandDelta=a.Quantity,Reason=reason,ActorId=actorId});
            }
            return rows.Sum(a=>a.Quantity);
        },ct);
    }

    public Task<InventoryMovement> AdjustAsync(Guid operationId, Guid variantId, Guid locationId, int delta, string reason,
        Guid? actorId = null, CancellationToken cancellationToken = default, uint? expectedVersion = null)
    {
        if (operationId == Guid.Empty || variantId == Guid.Empty || locationId == Guid.Empty || delta == 0 || string.IsNullOrWhiteSpace(reason) || reason.Length > 500)
            throw new DomainException(400, "An adjustment requires identifiers, a nonzero quantity, and a reason up to 500 characters.");
        return TransactionAsync(async () =>
        {
            await LockOperationAsync(operationId, cancellationToken);
            var previous = await db.InventoryMovements.AsNoTracking().SingleOrDefaultAsync(value => value.OperationId == operationId && value.Kind == MovementKind.Adjustment, cancellationToken);
            if (previous is not null)
            {
                if (previous.VariantId != variantId || previous.LocationId != locationId || previous.OnHandDelta != delta || previous.Reason != reason || previous.ActorId != actorId)
                    throw new DomainException(409, "The operation key was already used for another adjustment.");
                return previous;
            }
            if (await db.InventoryReservations.AnyAsync(r => r.Id == operationId, cancellationToken))
                throw new DomainException(409, "The operation key was already used for a reservation.");
            await LockStockAsync([new(variantId, locationId, 1)], false, cancellationToken);
            // A missing balance represents zero stock, not an unrecorded delivery.
            var inserted = await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO ripplers.inventory_balances (variant_id, location_id, on_hand, reserved) VALUES ({variantId}, {locationId}, 0, 0) ON CONFLICT DO NOTHING", cancellationToken);
            var balance = await db.InventoryBalances.FromSqlInterpolated($"SELECT b.*, b.xmin FROM ripplers.inventory_balances b WHERE variant_id = {variantId} AND location_id = {locationId} FOR UPDATE").AsNoTracking().SingleAsync(cancellationToken);
            if (expectedVersion.HasValue && expectedVersion != (inserted == 1 ? 0 : balance.Version))
                throw new DomainException(412, "Stock changed. Reload before adjusting inventory.");
            var changed = await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE ripplers.inventory_balances SET on_hand = on_hand + {delta}
                WHERE variant_id = {variantId} AND location_id = {locationId}
                  AND on_hand::bigint + {delta} >= reserved AND on_hand::bigint + {delta} <= 2147483647
                """, cancellationToken);
            if (changed != 1) throw new DomainException(409, "The adjustment would violate available inventory, or the balance does not exist.");
            var movement = new InventoryMovement { OperationId = operationId, VariantId = variantId, LocationId = locationId, Kind = MovementKind.Adjustment, OnHandDelta = delta, Reason = reason, ActorId = actorId };
            db.InventoryMovements.Add(movement);
            db.AuditLogs.Add(new AuditLog { ActorId = actorId, Action = "Inventory.Adjusted", EntityId = variantId, EntityType = "ProductVariant", Summary = "Inventory adjustment recorded with its reason in the movement ledger." });
            return movement;
        }, cancellationToken);
    }

    // Same hierarchy as catalog editing: products, variants, locations, balances.
    // Publication/tracking changes cannot slip between validation and commitment.
    private async Task LockStockAsync(IReadOnlyList<StockRequest> items, bool requirePublished, CancellationToken ct)
    {
        var ids = items.Select(i => i.VariantId).Distinct().Order().ToArray();
        await LockVariantsAsync(ids,items.Select(i=>i.LocationId).Distinct().Order().ToArray(),requirePublished,ct);
    }
    private async Task LockVariantsAsync(Guid[] ids, Guid[] locations, bool requirePublished, CancellationToken ct)
    {
        var products = await db.ProductVariants.AsNoTracking().Where(v => ids.Contains(v.Id)).Select(v => v.ProductId).Distinct().OrderBy(id => id).ToArrayAsync(ct);
        foreach (var id in products) await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM ripplers.products WHERE id = {id} FOR SHARE", ct);
        foreach (var id in ids) await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM ripplers.product_variants WHERE id = {id} FOR SHARE", ct);
        foreach (var id in locations) await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM ripplers.inventory_locations WHERE id = {id} FOR SHARE", ct);
        if (await db.ProductVariants.CountAsync(v => ids.Contains(v.Id) && v.TrackInventory && v.ArchivedAt == null && (!requirePublished || v.Product.Status == PublicationStatus.Active && v.Price > 0), ct) != ids.Length ||
            await db.InventoryLocations.CountAsync(l => locations.Contains(l.Id) && l.Enabled, ct) != locations.Length)
            throw new DomainException(409, "Stock requires an enabled location and tracked, active variant; reservations and commitment also require a published product with a positive price.");
    }

    private Task LockOperationAsync(Guid id, CancellationToken cancellationToken)
    {
        var key = BinaryPrimitives.ReadInt64BigEndian(SHA256.HashData(id.ToByteArray()));
        return db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({key})", cancellationToken);
    }

    private async Task<T> TransactionAsync<T>(Func<Task<T>> action, CancellationToken cancellationToken)
    {
        var originalEntries = db.ChangeTracker.Entries().Select(entry => entry.Entity).ToHashSet(ReferenceEqualityComparer.Instance);
        var existing = db.Database.CurrentTransaction;
        await using var owned = existing is null ? await db.Database.BeginTransactionAsync(cancellationToken) : null;
        var transaction = existing ?? owned!;
        var savepoint = "inventory_" + Guid.NewGuid().ToString("N");
        if (existing is not null) await transaction.CreateSavepointAsync(savepoint, cancellationToken);
        try
        {
            var result = await action();
            await db.SaveChangesAsync(cancellationToken);
            if (owned is not null) await transaction.CommitAsync(cancellationToken);
            else await transaction.ReleaseSavepointAsync(savepoint, cancellationToken);
            return result;
        }
        catch
        {
            if (owned is not null) await transaction.RollbackAsync(CancellationToken.None);
            else await transaction.RollbackToSavepointAsync(savepoint, CancellationToken.None);
            foreach (var entry in db.ChangeTracker.Entries().Where(entry => !originalEntries.Contains(entry.Entity)).ToArray()) entry.State = EntityState.Detached;
            throw;
        }
    }
}
