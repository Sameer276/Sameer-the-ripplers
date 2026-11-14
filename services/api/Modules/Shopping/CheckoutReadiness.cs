using Microsoft.EntityFrameworkCore;
using TheRipplers.Api.Infrastructure;
using TheRipplers.Api.Modules.Inventory;

namespace TheRipplers.Api.Modules.Shopping;

public static class CheckoutReadiness
{
    public static async Task<string[]> WarningsAsync(RipplersDbContext db,CancellationToken ct)
    {
        var warnings=new List<string>();
        if(!await db.ShippingRates.AnyAsync(r=>r.Enabled&&r.Zone.Enabled&&r.Zone.Cities.Any(),ct))warnings.Add("Configure an enabled shipping zone, supported cities and explicit shipping/COD charges.");
        if(await db.ShippingZones.AnyAsync(z=>z.Enabled&&(z.MinimumDeliveryDays==null||z.MaximumDeliveryDays==null),ct))warnings.Add("Set an approved estimated delivery window for every enabled zone.");
        if(await db.Orders.AnyAsync(o=>o.State!=OrderState.Cancelled&&o.State!=OrderState.Returned&&((o.State==OrderState.PendingConfirmation&&o.Reservation.State!=ReservationState.Active)||(o.State!=OrderState.PendingConfirmation&&o.Reservation.State!=ReservationState.Committed)),ct))warnings.Add("Reconcile inconsistent order stock allocation before enabling checkout.");
        if(await db.CommerceSettings.AnyAsync(s=>s.Key==NationalShippingService.ProfileKey,ct))
        {
            var json=await db.CommerceSettings.Where(s=>s.Key==NationalShippingService.ProfileKey).Select(s=>s.Value).SingleAsync(ct);
            if(System.Text.Json.JsonSerializer.Deserialize<ShippingProfile>(json)?.PackagingWeightGrams is null)warnings.Add("Approve packaging weight before national shipping.");
            var now=DateTimeOffset.UtcNow;
            if(!await db.CourierCoverage.AnyAsync(c=>c.Enabled&&c.Verified&&c.ValidUntil>now&&c.City.Enabled&&c.Courier.Enabled,ct))warnings.Add("No verified active courier destination coverage is configured.");
            if(!await db.ShippingRates.AnyAsync(r=>r.CourierId!=null&&r.Courier!.Enabled&&r.Enabled&&r.Approved&&r.CodConfigured&&r.Zone.Enabled&&r.EffectiveFrom<=now&&r.EffectiveUntil>now,ct))warnings.Add("Approve and enable courier weight/COD tariffs and effective dates.");
        }
        return warnings.ToArray();
    }
}
