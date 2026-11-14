using System.Data;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TheRipplers.Api.Domain;
using TheRipplers.Api.Infrastructure;
using TheRipplers.Api.Modules.Catalog;
using TheRipplers.Api.Modules.Inventory;

namespace TheRipplers.Api.Modules.Shopping;

public sealed record OrderCommand(string Action,string Reason,string? Courier=null,string? TrackingNumber=null,DateTimeOffset? ShippedAt=null,string? Notes=null,decimal? Amount=null,DateTimeOffset? OccurredAt=null,string? Reference=null,bool Acknowledged=false);

public sealed class OrderAdminService(RipplersDbContext db,InventoryService inventory,ShoppingService shopping,TimeProvider clock)
{
    public async Task<object> ListAsync(string? q,string? status,string? paymentStatus,DateTimeOffset? from,DateTimeOffset? to,int page=1,int pageSize=20,CancellationToken ct=default)
    {
        AdminCatalogService.Page(page,pageSize);if(pageSize>100||q?.Length>100||from>to)throw new DomainException(400,"Check the search, page size and date range.");
        var text=q?.Trim()??"";var digits=new string(text.Where(char.IsAsciiDigit).ToArray());if(digits.StartsWith("0092",StringComparison.Ordinal))digits=digits[4..];else if(digits.StartsWith("92",StringComparison.Ordinal))digits=digits[2..];else if(digits.StartsWith('0'))digits=digits[1..];
        string Pattern(string value)=>"%"+value.Replace(@"\",@"\\",StringComparison.Ordinal).Replace("%",@"\%",StringComparison.Ordinal).Replace("_",@"\_",StringComparison.Ordinal)+"%";
        var pattern=Pattern(text);var phonePattern=Pattern(digits);
        var query=db.Orders.FromSqlInterpolated($"SELECT o.*, o.xmin FROM ripplers.customer_orders o WHERE {text}='' OR o.number ILIKE {pattern} OR (o.delivery_snapshot->'Details'->>'FullName') ILIKE {pattern} OR ({digits}<>'' AND (o.delivery_snapshot->'Details'->>'Phone') ILIKE {phonePattern})").AsNoTracking();
        if(!string.IsNullOrEmpty(status)){if(!Enum.TryParse<OrderState>(status,out var value)||!Enum.IsDefined(value))throw new DomainException(400,"Unknown order status.");query=query.Where(o=>o.State==value);}
        if(!string.IsNullOrEmpty(paymentStatus)){if(!Enum.TryParse<CodPaymentState>(paymentStatus,out var value)||!Enum.IsDefined(value))throw new DomainException(400,"Unknown COD status.");query=query.Where(o=>o.PaymentState==value);}
        if(from.HasValue)query=query.Where(o=>o.CreatedAt>=from.Value.ToUniversalTime());if(to.HasValue)query=query.Where(o=>o.CreatedAt<to.Value.ToUniversalTime());
        var total=await query.CountAsync(ct);var rows=await query.OrderByDescending(o=>o.CreatedAt).ThenBy(o=>o.Id).Skip((page-1)*pageSize).Take(pageSize).Select(o=>new{o.Id,o.Number,o.State,o.PaymentState,o.Total,o.Currency,o.ReservationId,o.CreatedAt,o.Version,o.DeliverySnapshot}).ToArrayAsync(ct);
        return new{items=rows.Select(o=>new{o.Id,o.Number,status=o.State.ToString(),paymentStatus=o.PaymentState.ToString(),o.Total,o.Currency,o.ReservationId,o.CreatedAt,version=(long)o.Version,customer=JsonSerializer.Deserialize<JsonElement>(o.DeliverySnapshot).GetProperty("Details").GetProperty("FullName").GetString()}).ToArray(),totalItems=total,page,pageSize,totalPages=(int)Math.Ceiling(total/(double)pageSize)};
    }
    public async Task<object> DetailAsync(Guid id,CancellationToken ct)
    {
        var o=await db.Orders.AsNoTracking().SingleOrDefaultAsync(o=>o.Id==id,ct)??throw new DomainException(404,"Order not found.");
        return new{id=o.Id,reservationId=o.ReservationId,version=(long)o.Version,order=await shopping.OrderViewAsync(o,ct),delivery=JsonSerializer.Deserialize<JsonElement>(o.DeliverySnapshot),reservation=await db.InventoryReservations.AsNoTracking().Where(r=>r.Id==o.ReservationId).Select(r=>new{r.Id,status=r.State.ToString(),r.ExpiresAt,allocations=r.Allocations.Select(a=>new{a.VariantId,a.LocationId,a.Quantity}).ToArray()}).AsSplitQuery().SingleAsync(ct),history=await db.OrderHistory.AsNoTracking().Where(h=>h.OrderId==id).OrderBy(h=>h.CreatedAt).ThenBy(h=>h.Id).Select(h=>new{status=h.State.ToString(),h.Reason,h.ActorId,h.CreatedAt}).ToArrayAsync(ct),shipment=await db.OrderShipments.AsNoTracking().SingleOrDefaultAsync(s=>s.OrderId==id,ct),shipmentHistory=await db.ShipmentEvents.AsNoTracking().Where(s=>s.OrderId==id).OrderBy(s=>s.CreatedAt).ThenBy(s=>s.Id).ToArrayAsync(ct),cod=await db.CodEntries.AsNoTracking().Where(e=>e.OrderId==id).OrderBy(e=>e.CreatedAt).Select(e=>new{e.Id,kind=e.Kind.ToString(),e.Expected,e.Amount,e.Reference,e.Notes,e.OccurredAt,e.ActorId}).ToArrayAsync(ct),restock=await db.OrderRestocks.AsNoTracking().Where(r=>r.OrderId==id).Select(r=>new{r.Inspection,r.ActorId,r.CreatedAt}).SingleOrDefaultAsync(ct)};
    }
    private static Guid RestockKey(Guid order,Guid operation)=>new(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes($"order-restock:{order:N}:{operation:N}")).AsSpan(0,16));
    private static string Text(string? text,int max,string name,int min=1)
    {var value=text?.Trim();if(value is null||value.Length<min||value.Length>max||value.Any(char.IsControl))throw new DomainException(400,$"Provide {name} ({min}–{max} characters).");return value;}
    public async Task<object> ActAsync(Guid id,OrderCommand input,HttpContext c,CancellationToken ct)
    {
        if(!Guid.TryParse(c.Request.Headers["Idempotency-Key"],out var key)||key==Guid.Empty)throw new DomainException(400,"A UUID Idempotency-Key is required.");
        var reason=Text(input.Reason,500,"an action reason");var actor=AdminCatalogService.Actor(c);
        var hash=ShoppingSession.Hash(JsonSerializer.Serialize(input));
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        var o=await db.Orders.FromSqlInterpolated($"SELECT o.*, o.xmin FROM ripplers.customer_orders o WHERE id={id} FOR UPDATE").SingleOrDefaultAsync(ct)??throw new DomainException(404,"Order not found.");
        var prior=await db.OrderActions.AsNoTracking().SingleOrDefaultAsync(a=>a.OrderId==id&&a.Key==key,ct);
        if(prior is not null){if(prior.Hash!=hash||prior.ActorId!=actor)throw new DomainException(409,"This action key belongs to a different request.");await tx.CommitAsync(ct);return await DetailAsync(id,ct);}
        AdminCatalogService.CheckVersion(c.Request,o.Version);var before=o.State;var now=clock.GetUtcNow();
        void Require(params OrderState[] states){if(!states.Contains(o.State))throw new DomainException(409,"This action is not valid for the current order status.");}
        async Task ShipmentEventAsync(string kind)
        {
            var s=await db.OrderShipments.SingleOrDefaultAsync(s=>s.OrderId==id,ct);
            db.ShipmentEvents.Add(new ShipmentEvent{OrderId=id,ActorId=actor,Event=kind,Courier=s?.Courier??"",TrackingNumber=s?.TrackingNumber??"",ShippedAt=s?.ShippedAt,Notes=reason});
        }
        switch(input.Action)
        {
            case "confirm":Require(OrderState.PendingConfirmation);await inventory.CommitForOrderAsync(o.ReservationId,ct);o.State=OrderState.Confirmed;break;
            case "process":Require(OrderState.Confirmed);o.State=OrderState.Processing;break;
            case "pack":Require(OrderState.Processing);o.State=OrderState.Packed;break;
            case "cancel":
                Require(OrderState.PendingConfirmation,OrderState.Confirmed,OrderState.Processing,OrderState.Packed);
                if(o.State==OrderState.PendingConfirmation){await inventory.ReleaseAsync(o.ReservationId,ct,actor,reason);db.Entry(o).State=EntityState.Detached;o=await db.Orders.SingleAsync(o=>o.Id==id,ct);}
                else
                {
                    // Discount lock precedes balances, matching expiry/checkout.
                    if(o.DiscountId is Guid discountId){await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM ripplers.checkout_discounts WHERE id={discountId} FOR UPDATE",ct);await db.CheckoutDiscounts.Where(d=>d.Id==discountId&&d.Uses>0).ExecuteUpdateAsync(s=>s.SetProperty(d=>d.Uses,d=>d.Uses-1).SetProperty(d=>d.UpdatedAt,now),ct);}
                    await inventory.RestoreOrderStockAsync(o.ReservationId,RestockKey(id,key),actor,reason,ct);o.State=OrderState.Cancelled;
                }
                break;
            case "ship":
                Require(OrderState.Packed,OrderState.DeliveryFailed);
                var courier=Text(input.Courier,100,"courier name");var tracking=Text(input.TrackingNumber,120,"tracking number");var notes=input.Notes is null?"":Text(input.Notes,500,"shipping notes",0);
                if(input.ShippedAt is null||input.ShippedAt>now||input.ShippedAt<o.CreatedAt)throw new DomainException(400,"Shipment date must be between order creation and now.");
                var shipment=await db.OrderShipments.SingleOrDefaultAsync(s=>s.OrderId==id,ct);if(shipment is null){shipment=new OrderShipment{OrderId=id};db.OrderShipments.Add(shipment);}shipment.Courier=courier;shipment.TrackingNumber=tracking;shipment.Notes=notes;shipment.ShippedAt=input.ShippedAt.Value.ToUniversalTime();
                db.ShipmentEvents.Add(new ShipmentEvent{OrderId=id,ActorId=actor,Event="Shipped",Courier=courier,TrackingNumber=tracking,ShippedAt=shipment.ShippedAt,Notes=notes});o.State=OrderState.Shipped;break;
            case "tracking":
                Require(OrderState.Shipped,OrderState.DeliveryFailed);
                var existing=await db.OrderShipments.SingleAsync(s=>s.OrderId==id,ct);existing.TrackingNumber=Text(input.TrackingNumber,120,"tracking number");existing.Courier=Text(input.Courier,100,"courier name");existing.Notes=reason;
                db.ShipmentEvents.Add(new ShipmentEvent{OrderId=id,ActorId=actor,Event="TrackingUpdated",Courier=existing.Courier,TrackingNumber=existing.TrackingNumber,ShippedAt=existing.ShippedAt,Notes=reason});break;
            case "deliver":Require(OrderState.Shipped);o.State=OrderState.Delivered;await ShipmentEventAsync("Delivered");break;
            case "delivery-failed":Require(OrderState.Shipped);o.State=OrderState.DeliveryFailed;await ShipmentEventAsync("DeliveryFailed");break;
            case "return":Require(OrderState.Shipped,OrderState.DeliveryFailed,OrderState.Delivered);o.State=OrderState.Returned;await ShipmentEventAsync("ReturnedAwaitingInspection");break;
            case "restock":
                Require(OrderState.Returned);if(!input.Acknowledged)throw new DomainException(400,"Confirm inspection and that all returned units are sellable.");
                if(await db.OrderRestocks.AnyAsync(r=>r.OrderId==id,ct))throw new DomainException(409,"This return was already restocked.");
                await inventory.RestoreOrderStockAsync(o.ReservationId,RestockKey(id,key),actor,reason,ct);db.OrderRestocks.Add(new OrderRestock{OrderId=id,ActorId=actor,Inspection=reason});break;
            case "collect":case "collection-failed":case "refund":case "reconcile":
                if(!c.User.IsInRole("Admin"))throw new DomainException(403,"Only an administrator may record or reconcile COD cash.");
                if(!input.Acknowledged)throw new DomainException(400,"Explicit confirmation is required for a COD financial action.");
                var kind=input.Action switch{"collect"=>CodEventKind.Collection,"collection-failed"=>CodEventKind.Failure,"refund"=>CodEventKind.Refund,_=>CodEventKind.Reconciliation};
                if(await db.CodEntries.AnyAsync(e=>e.OrderId==id&&e.Kind==kind,ct))throw new DomainException(409,"This COD event was already recorded.");
                if(kind==CodEventKind.Collection){Require(OrderState.Delivered);if(o.PaymentState is not (CodPaymentState.Uncollected or CodPaymentState.FailedCollection))throw new DomainException(409,"COD is already finalized.");o.PaymentState=CodPaymentState.Collected;}
                if(kind==CodEventKind.Failure){Require(OrderState.Shipped,OrderState.DeliveryFailed,OrderState.Delivered);if(o.PaymentState!=CodPaymentState.Uncollected)throw new DomainException(409,"COD is already finalized.");o.PaymentState=CodPaymentState.FailedCollection;}
                if(kind==CodEventKind.Refund){Require(OrderState.Returned);if(o.PaymentState!=CodPaymentState.Collected)throw new DomainException(409,"Only collected cash can be refunded.");o.PaymentState=CodPaymentState.Refunded;}
                if(kind==CodEventKind.Reconciliation&&!await db.CodEntries.AnyAsync(e=>e.OrderId==id&&e.Kind==CodEventKind.Collection,ct))throw new DomainException(409,"Record collection before reconciliation.");
                var amount=kind is CodEventKind.Collection or CodEventKind.Refund?o.Total:0;
                if(input.Amount!=amount)throw new DomainException(400,"Record the exact expected COD amount; partial payments are not supported.");
                if(input.OccurredAt is null||input.OccurredAt>now||input.OccurredAt<o.CreatedAt)throw new DomainException(400,"The financial event date must be between order creation and now.");
                db.CodEntries.Add(new CodEntry{OrderId=id,ActorId=actor,Kind=kind,Expected=o.Total,Amount=amount,OccurredAt=input.OccurredAt.Value.ToUniversalTime(),Reference=Text(input.Reference,160,"a collection/reconciliation reference"),Notes=reason});break;
            default:throw new DomainException(400,"Unknown order action.");
        }
        if(o.State!=before&&!(before==OrderState.PendingConfirmation&&o.State==OrderState.Cancelled))db.OrderHistory.Add(new OrderStatusHistory{OrderId=id,State=o.State,ActorId=actor,Reason=reason});
        // Even tracking, inspection and financial actions advance the aggregate
        // xmin so stale screens cannot overwrite a concurrent staff decision.
        db.Entry(o).Property(o=>o.UpdatedAt).IsModified=true;
        db.OrderActions.Add(new OrderAction{OrderId=id,Key=key,Hash=hash,ActorId=actor,Action=input.Action});
        db.AuditLogs.Add(new AuditLog{ActorId=actor,Action="Orders."+input.Action,EntityId=id,EntityType="CustomerOrder",Summary="Authorized order action recorded; private details retained in restricted history."});
        db.OutboxMessages.Add(new OutboxMessage{Type=input.Action is "ship" or "tracking" or "deliver" or "delivery-failed" or "return"?"Order.ShippingUpdated":"Order.Updated",Payload=JsonSerializer.Serialize(new{Id=id,State=o.State.ToString(),Payment=o.PaymentState.ToString(),Action=input.Action})});
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return await DetailAsync(id,ct);
    }
    public async Task<object> DashboardAsync(CancellationToken ct)
    {
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead,ct);
        var counts=await db.Orders.AsNoTracking().GroupBy(o=>o.State).Select(g=>new{status=g.Key.ToString(),count=g.Count(),value=g.Sum(o=>o.Total)}).ToArrayAsync(ct);
        var financial=await db.CodEntries.AsNoTracking().GroupBy(e=>e.Kind).Select(g=>new{kind=g.Key.ToString(),amount=g.Sum(e=>e.Amount)}).ToArrayAsync(ct);
        var pending=await db.Orders.Where(o=>o.State!=OrderState.Cancelled&&o.State!=OrderState.Returned&&o.PaymentState!=CodPaymentState.Collected&&o.PaymentState!=CodPaymentState.Refunded).SumAsync(o=>(decimal?)o.Total,ct)??0;
        var recent=await db.Orders.AsNoTracking().OrderByDescending(o=>o.CreatedAt).ThenBy(o=>o.Id).Take(8).Select(o=>new{o.Id,o.Number,status=o.State.ToString(),o.Total,o.CreatedAt}).ToArrayAsync(ct);
        var top=await db.OrderItems.AsNoTracking().Where(i=>i.Order.State==OrderState.Delivered).GroupBy(i=>new{i.Variant.ProductId,i.Variant.Product.Title}).Select(g=>new{g.Key.ProductId,g.Key.Title,quantity=g.Sum(i=>i.Quantity),itemValue=g.Sum(i=>i.LineTotal)}).OrderByDescending(i=>i.quantity).ThenBy(i=>i.ProductId).Take(10).ToArrayAsync(ct);
        var collected=financial.FirstOrDefault(f=>f.kind=="Collection")?.amount??0;var refunded=financial.FirstOrDefault(f=>f.kind=="Refund")?.amount??0;
        await tx.CommitAsync(ct);return new{counts=Enum.GetValues<OrderState>().Select(state=>new{status=state.ToString(),count=counts.FirstOrDefault(c=>c.status==state.ToString())?.count??0}).ToArray(),totalOrders=counts.Sum(c=>c.count),grossOrderValue=counts.Sum(c=>c.value),fulfilledOrderValue=counts.FirstOrDefault(c=>c.status=="Delivered")?.value??0,codPending=pending,codCollected=collected,codRefunded=refunded,netCodCash=collected-refunded,recent,topProducts=top};
    }
}
