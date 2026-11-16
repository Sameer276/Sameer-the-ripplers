using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TheRipplers.Api.Domain;
using TheRipplers.Api.Infrastructure;

namespace TheRipplers.Api.Modules.Shopping;

public sealed class NationalShippingService(RipplersDbContext db,TimeProvider clock)
{
    public const string ProfileKey="NationalShipping";
    public async Task<ShippingProfile?> ProfileAsync(CancellationToken ct)
    {
        var json=await db.CommerceSettings.AsNoTracking().Where(s=>s.Key==ProfileKey).Select(s=>s.Value).SingleOrDefaultAsync(ct);
        return json is null?null:JsonSerializer.Deserialize<ShippingProfile>(json)??throw new DomainException(503,"Shipping configuration requires attention.");
    }
    // All configuration mutations share this lock with the legacy editor. Order
    // commit holds the Checkout row FOR SHARE, so configuration cannot change
    // between revalidation and the inventory/order transaction committing.
    public static async Task LockConfigurationAsync(RipplersDbContext db,CancellationToken ct)
    {
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(731807)",ct);
        await db.CommerceSettings.FromSqlRaw("SELECT s.*,s.xmin FROM ripplers.commerce_settings s WHERE key='Checkout' FOR UPDATE").ToArrayAsync(ct);
    }
    public static void ValidateTariff(ShippingRate r)
    {
        if(r.ShippingFee<0||r.CodFee<0||r.CodPercent is <0 or >100||r.FreeShippingThreshold<0||r.AdditionalWeightFee<0||string.IsNullOrWhiteSpace(r.Service)||r.Service.Length>100||r.Service.Any(char.IsControl)||r.Evidence.Length>500||r.Evidence.Any(char.IsControl)||r.EffectiveUntil<=r.EffectiveFrom)
            throw new DomainException(400,"Check nonnegative shipping/COD/weight charges, service name and effective dates.");
        if(r.BaseWeightGrams is <=0 or >100000000||r.StepWeightGrams is <=0 or >100000000||r.MaximumWeightGrams is <=0 or >100000000||r.MaximumWeightGrams<r.BaseWeightGrams)
            throw new DomainException(400,"Use positive weight limits in grams, with maximum at least the base weight.");
        if(r.Approved&&(r.BaseWeightGrams is null||r.StepWeightGrams is null||r.MaximumWeightGrams is null||r.AdditionalWeightFee is null||!r.CodConfigured||string.IsNullOrWhiteSpace(r.Evidence)||r.EffectiveFrom is null||r.EffectiveUntil is null))
            throw new DomainException(400,"Approval requires explicit weight rules, COD charges (including explicit zero), evidence and effective dates.");
        if(r.Enabled&&!r.Approved)throw new DomainException(400,"Only an approved tariff may be enabled.");
        foreach(var amount in new decimal?[]{r.ShippingFee,r.CodFee,r.CodPercent,r.FreeShippingThreshold,r.AdditionalWeightFee})if(amount.HasValue&&ShoppingValidation.Money(amount.Value)!=amount.Value)throw new DomainException(400,"Use at most two decimal places.");
    }
    public static (decimal Shipping,decimal Cod) Price(ShippingRate r,long grams,decimal merchandise)
    {
        if(grams<=0||r.BaseWeightGrams is null or <=0||r.StepWeightGrams is null or <=0||r.MaximumWeightGrams is null||r.AdditionalWeightFee is null||grams>r.MaximumWeightGrams)throw new DomainException(422,"No configured weight service supports this parcel.");
        var extra=Math.Max(0,grams-r.BaseWeightGrams.Value);
        var steps=(extra+r.StepWeightGrams.Value-1)/r.StepWeightGrams.Value;
        var shipping=r.FreeShippingThreshold.HasValue&&merchandise>=r.FreeShippingThreshold?0:ShoppingValidation.Money(r.ShippingFee+steps*r.AdditionalWeightFee.Value);
        var cod=ShoppingValidation.Money(r.CodFee+(merchandise+(r.CodIncludesShipping?shipping:0))*r.CodPercent/100);
        return(shipping,cod);
    }
    public async Task<long> CartWeightAsync(Guid cartId,ShippingProfile profile,CancellationToken ct)
    {
        if(profile.PackagingWeightGrams is null)throw new DomainException(422,"Shipping packaging weight has not been approved.");
        var rows=await db.CartItems.AsNoTracking().Where(i=>i.CartId==cartId).Select(i=>new{i.Quantity,i.Variant.WeightKg,i.Variant.Physical}).ToArrayAsync(ct);
        if(rows.Length==0||rows.Any(i=>!i.Physical||i.WeightKg is null or <=0))throw new DomainException(422,"Every item needs a verified physical shipping weight before checkout.");
        var weight=decimal.Ceiling(rows.Sum(i=>i.WeightKg!.Value*i.Quantity)*1000)+profile.PackagingWeightGrams.Value;
        if(weight<=0||weight>100000000)throw new DomainException(422,"The parcel exceeds the configured weight range.");
        return(long)weight;
    }
    public async Task<ShippingDecision> ResolveAsync(Guid cartId,DeliveryInput d,decimal merchandise,CancellationToken ct)
    {
        var profile=await ProfileAsync(ct)??throw new DomainException(422,"National shipping has not been configured.");
        var grams=await CartWeightAsync(cartId,profile,ct);
        if(!await db.Cities.AnyAsync(c=>c.Id==d.CityId&&c.ProvinceId==d.ProvinceId&&c.Enabled,ct))throw new DomainException(422,"This destination city is disabled or unsupported.");
        var city=await db.Cities.AsNoTracking().SingleAsync(c=>c.Id==d.CityId,ct);
        DeliveryLocality? locality=null;
        if(d.LocalityId.HasValue)
        {
            locality=await db.DeliveryLocalities.AsNoTracking().SingleOrDefaultAsync(l=>l.Id==d.LocalityId&&l.CityId==d.CityId&&l.Enabled,ct)??throw new DomainException(422,"Select an enabled locality belonging to this city.");
            if(locality.PostalCode is not null&&locality.PostalCode!=d.PostalCode)throw new DomainException(422,"Use the verified postal code for this locality.");
            if(!string.Equals(locality.Name,d.Locality,StringComparison.OrdinalIgnoreCase))throw new DomainException(422,"The selected locality does not match the delivery details.");
        }
        if(!d.LocalityId.HasValue&&await db.DeliveryLocalities.AnyAsync(l=>l.CityId==d.CityId,ct))throw new DomainException(422,"Select an enabled locality; free-text entry cannot bypass locality restrictions.");
        var now=clock.GetUtcNow();
        var scopes=await db.CourierCoverage.AsNoTracking().Where(c=>c.CityId==d.CityId&&(c.CityWide||c.LocalityId==d.LocalityId)).Include(c=>c.Courier).ToArrayAsync(ct);
        var coverage=scopes.Where(c=>c.Enabled&&c.Verified&&c.ValidUntil>now&&c.Courier.Enabled&&(!c.CityWide||!d.LocalityId.HasValue||!scopes.Any(s=>!s.CityWide&&s.CourierId==c.CourierId&&s.LocalityId==d.LocalityId))).OrderBy(c=>c.Courier.Priority).ThenBy(c=>c.Courier.Code).ThenBy(c=>c.CityWide).ToArray();
        var defaultZone=await db.ShippingZoneCities.Where(z=>z.CityId==d.CityId).Select(z=>(Guid?)z.ZoneId).SingleOrDefaultAsync(ct);
        var zoneIds=coverage.Select(c=>c.ZoneId??defaultZone).Where(z=>z.HasValue).Select(z=>z!.Value).Distinct().ToArray();
        var rates=await db.ShippingRates.AsNoTracking().Where(r=>r.CourierId!=null&&r.Enabled&&r.Approved&&r.CodConfigured&&r.EffectiveFrom<=now&&r.EffectiveUntil>now&&r.Zone.Enabled&&zoneIds.Contains(r.ZoneId)).Include(r=>r.Zone).ToArrayAsync(ct);
        foreach(var c in coverage)
        foreach(var r in rates.Where(r=>r.CourierId==c.CourierId&&r.ZoneId==(c.ZoneId??defaultZone)&&r.MaximumWeightGrams>=grams).OrderBy(r=>r.Service,StringComparer.Ordinal).ThenBy(r=>r.Id))
        {
            if(r.Zone.MinimumDeliveryDays is null||r.Zone.MaximumDeliveryDays is null)continue;
            var price=Price(r,grams,merchandise);
            var setting=await db.CommerceSettings.AsNoTracking().Where(s=>s.Key==ProfileKey).Select(s=>s.Version).SingleAsync(ct);
            var token=$"{setting}:{city.Version}:{locality?.Version}:{c.Id}:{c.Version}:{c.Courier.Version}:{r.Id}:{r.Version}:{r.Zone.Version}";
            return new(r.Id,c.CourierId,c.Courier.Name,r.Service,grams,price.Shipping,price.Cod,r.Zone.MinimumDeliveryDays,r.Zone.MaximumDeliveryDays,token);
        }
        throw new DomainException(422,"No verified active courier coverage and approved weight/COD rate is available for this destination. No order has been placed.");
    }
}
