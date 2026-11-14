using System.Reflection;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TheRipplers.Api.Domain;
using TheRipplers.Api.Infrastructure;
using TheRipplers.Api.Modules.Identity;

namespace TheRipplers.Api.Modules.Shopping;

public sealed record DestinationRow(string ProvinceCode,string CityCode,string City,string? LocalityCode=null,string? Locality=null,string? PostalCode=null,string? ProposedZone=null);
public sealed record DestinationImport(string Source,DestinationRow[] Rows);
public sealed record PakistanDataset(string Version,string Source,Dictionary<string,string> Provinces,DestinationRow[] Cities);
public static class PakistanShippingSetup
{
    public static async Task<object> InitializeAsync(RipplersDbContext db,CancellationToken ct=default)
    {
        await using var tx=await db.Database.BeginTransactionAsync(ct);await NationalShippingService.LockConfigurationAsync(db,ct);
        var existing=await db.CommerceSettings.SingleOrDefaultAsync(s=>s.Key==NationalShippingService.ProfileKey,ct);
        if(existing is not null){await tx.CommitAsync(ct);return new{initialized=false,message="Existing national shipping retained; use the admin editor to update drafts."};}
        // Never change an existing enabled checkout or an existing rate assignment.
        var policy=await db.CommerceSettings.SingleOrDefaultAsync(s=>s.Key==ShoppingService.PolicyKey,ct);
        if(CheckoutPolicy.Read(policy?.Value).Enabled)throw new DomainException(409,"Disable checkout before preparing national shipping.");
        if(policy is null)db.CommerceSettings.Add(new CommerceSetting{Key=ShoppingService.PolicyKey,Value=JsonSerializer.Serialize(new CheckoutPolicy())});
        db.CommerceSettings.Add(new CommerceSetting{Key=NationalShippingService.ProfileKey,Value=JsonSerializer.Serialize(new ShippingProfile())});
        using var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("TheRipplers.PakistanShipping.json")!;
        var data=(await JsonSerializer.DeserializeAsync<PakistanDataset>(stream,new JsonSerializerOptions{PropertyNameCaseInsensitive=true},ct))!;
        foreach(var(code,name)in data.Provinces){var region=await db.Provinces.SingleOrDefaultAsync(p=>p.Code==code||p.Name.ToLower()==name.ToLower(),ct);if(region is null)db.Provinces.Add(new Province{Code=code,Name=name});else if(region.Code is null)region.Code=code;}
        var zones=new Dictionary<string,ShippingZone>();
        foreach(var(code,name,fee)in new[]{("A","Zone A: Major cities",200m),("B","Zone B: Other serviced cities",250m),("C","Zone C: Remote and extended-service areas",350m)})
        {
            var z=await db.ShippingZones.SingleOrDefaultAsync(z=>z.Code==code,ct)??new ShippingZone{Code=code,Name=name,Enabled=false};if(db.Entry(z).State==EntityState.Detached)db.ShippingZones.Add(z);zones[code]=z;
            if(!await db.ShippingRates.AnyAsync(r=>r.ZoneId==z.Id&&r.CourierId==null,ct))db.ShippingRates.Add(new ShippingRate{Zone=z,ShippingFee=fee,Enabled=false,Evidence="Owner provisional zone template; not a courier quotation."});
            foreach(var(courierCode,courierName,priority)in new[]{("leopards","Leopards",1),("postex","PostEx",2),("tcs","TCS",3)})
            {
                var courier=db.ShippingCouriers.Local.SingleOrDefault(c=>c.Code==courierCode)??await db.ShippingCouriers.SingleOrDefaultAsync(c=>c.Code==courierCode,ct);
                if(courier is null){courier=new ShippingCourier{Code=courierCode,Name=courierName,Priority=priority,Enabled=false,Notes="Candidate only; merchant coverage, COD contract and rates require verification."};db.ShippingCouriers.Add(courier);}
                if(!await db.ShippingRates.AnyAsync(r=>r.ZoneId==z.Id&&r.CourierId==courier.Id,ct))db.ShippingRates.Add(new ShippingRate{Zone=z,Courier=courier,ShippingFee=fee,Enabled=false,Approved=false,CodConfigured=false,Evidence="Owner provisional store charge; NOT a courier quotation."});
            }
        }
        await db.SaveChangesAsync(ct);
        await ImportRowsAsync(db,new(data.Source,data.Cities),ct);
        foreach(var row in data.Cities.Where(r=>r.ProposedZone!=null)){var city=await db.Cities.SingleAsync(c=>c.Code==row.CityCode,ct);if(!await db.ShippingZoneCities.AnyAsync(z=>z.CityId==city.Id,ct))db.ShippingZoneCities.Add(new ShippingZoneCity{ZoneId=zones[row.ProposedZone!].Id,CityId=city.Id});}
        db.AuditLogs.Add(new AuditLog{Action="Shipping.PakistanDraftPrepared",EntityType="ShippingConfiguration",Summary="Prepared inactive Pakistan regions, starter destinations, courier candidates and provisional store charges. Checkout remains disabled."});
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return new{initialized=true,regions=data.Provinces.Count,starterCities=data.Cities.Length,zones=3,couriers=3,verifiedCoverage=0,checkoutEnabled=false};
    }
    public static async Task ImportRowsAsync(RipplersDbContext db,DestinationImport input,CancellationToken ct)
    {
        if(string.IsNullOrWhiteSpace(input.Source)||input.Source.Length>500||input.Source.Any(char.IsControl)||input.Rows is not {Length:>0 and <=500}||input.Rows.Any(r=>r is null))throw new DomainException(400,"Provide a source/reference and 1–500 destination rows per batch.");
        var keys=new HashSet<string>();
        foreach(var row in input.Rows)
        {
            if(string.IsNullOrWhiteSpace(row.ProvinceCode)||row.CityCode is null||!System.Text.RegularExpressions.Regex.IsMatch(row.CityCode,"^[a-z0-9-]{1,120}$")||string.IsNullOrWhiteSpace(row.City)||row.City.Length>100||row.City.Any(char.IsControl)||!keys.Add(row.CityCode+"|"+row.LocalityCode))throw new DomainException(400,"Use unique city/locality codes and valid city names.");
            var province=await db.Provinces.SingleOrDefaultAsync(p=>p.Code==row.ProvinceCode,ct)??throw new DomainException(400,"Unknown province/territory code.");
            var city=db.Cities.Local.SingleOrDefault(c=>c.Code==row.CityCode)??await db.Cities.SingleOrDefaultAsync(c=>c.Code==row.CityCode||c.ProvinceId==province.Id&&c.Name.ToLower()==row.City.Trim().ToLower(),ct);
            if(city is null){city=new City{Code=row.CityCode,Name=row.City.Trim(),Province=province,Enabled=false,Source=input.Source};db.Cities.Add(city);}
            else if(city.ProvinceId!=province.Id||city.Code is not null&&city.Code!=row.CityCode||!string.Equals(city.Name,row.City.Trim(),StringComparison.OrdinalIgnoreCase))throw new DomainException(409,"A destination code/name is already assigned differently. Existing identifiers are never reassigned.");
            else if(city.Code is null){city.Code=row.CityCode;city.Source=input.Source;}
            if(row.LocalityCode is null&&row.Locality is null&&row.PostalCode is null)continue;
            if(row.LocalityCode is null||!System.Text.RegularExpressions.Regex.IsMatch(row.LocalityCode,"^[a-z0-9-]{1,120}$")||string.IsNullOrWhiteSpace(row.Locality)||row.Locality.Length>160||row.Locality.Any(char.IsControl)||row.PostalCode is not null&&!System.Text.RegularExpressions.Regex.IsMatch(row.PostalCode,"^[0-9]{5}$"))throw new DomainException(400,"Use a locality code/name and an optional verified five-digit postal code.");
            var locality=db.DeliveryLocalities.Local.SingleOrDefault(l=>l.CityId==city.Id&&l.Code==row.LocalityCode)??await db.DeliveryLocalities.SingleOrDefaultAsync(l=>l.CityId==city.Id&&l.Code==row.LocalityCode,ct);
            if(locality is null)db.DeliveryLocalities.Add(new DeliveryLocality{City=city,Code=row.LocalityCode,Name=row.Locality.Trim(),PostalCode=row.PostalCode,Source=input.Source,Enabled=false});
            else if(locality.Name!=row.Locality.Trim()||locality.PostalCode!=row.PostalCode)throw new DomainException(409,"Existing locality identity/postal code differs; review instead of overwriting it.");
        }
        await db.SaveChangesAsync(ct);
    }
}
