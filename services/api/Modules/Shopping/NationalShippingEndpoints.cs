using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TheRipplers.Api.Domain;
using TheRipplers.Api.Infrastructure;
using TheRipplers.Api.Modules.Catalog;
using TheRipplers.Api.Modules.Identity;

namespace TheRipplers.Api.Modules.Shopping;

public sealed record CourierInput(string Name,bool Enabled,int Priority,string Notes);
public sealed record CoverageInput(Guid CourierId,Guid CityId,Guid? LocalityId,bool CityWide,bool Enabled,bool Verified,string Evidence,DateTimeOffset? ValidUntil,Guid? ZoneId=null);
public sealed record TariffInput(Guid ZoneId,Guid CourierId,string Service,decimal ShippingFee,int? BaseWeightGrams,int? StepWeightGrams,int? MaximumWeightGrams,decimal? AdditionalWeightFee,decimal CodFee,decimal CodPercent,bool CodIncludesShipping,bool CodConfigured,decimal? FreeShippingThreshold,bool Approved,bool Enabled,string Evidence,DateTimeOffset? EffectiveFrom,DateTimeOffset? EffectiveUntil);
public sealed record DestinationStatus(bool Enabled);
public sealed record ComparisonInput(Guid CityId,Guid? LocalityId,long WeightGrams,decimal Merchandise);
public static class NationalShippingEndpoints
{
    public static void MapNationalShippingEndpoints(this WebApplication app)
    {
        var group=app.MapGroup("/api/v1/admin/shipping").RequireAuthorization(Access.Admin).AddEndpointFilter<HttpsFilter>().AddEndpointFilter<UnsafeCsrfFilter>();
        group.AddEndpointFilter(async(c,next)=>{c.HttpContext.Response.Headers.CacheControl="no-store";return await next(c);});
        group.MapPost("/prepare-pakistan",(RipplersDbContext db,CancellationToken ct)=>PakistanShippingSetup.InitializeAsync(db,ct));
        group.MapGet("/configuration",async(RipplersDbContext db,NationalShippingService service,CancellationToken ct)=>new{
            profile=await service.ProfileAsync(ct),profileVersion=(long)(await db.CommerceSettings.AsNoTracking().Where(s=>s.Key==NationalShippingService.ProfileKey).Select(s=>(uint?)s.Version).SingleOrDefaultAsync(ct)??0),
            couriers=await db.ShippingCouriers.AsNoTracking().OrderBy(c=>c.Priority).ToArrayAsync(ct),
            provinces=await db.Provinces.AsNoTracking().OrderBy(c=>c.Name).ToArrayAsync(ct),
            zones=await db.ShippingZones.AsNoTracking().OrderBy(z=>z.Code).Select(z=>new{z.Id,z.Code,z.Name,z.Enabled}).ToArrayAsync(ct),
            rates=await db.ShippingRates.AsNoTracking().Where(r=>r.CourierId!=null).OrderBy(r=>r.CourierId).ThenBy(r=>r.ZoneId).Select(r=>new{r.Id,r.Version,r.ZoneId,r.CourierId,r.Service,r.ShippingFee,r.BaseWeightGrams,r.StepWeightGrams,r.MaximumWeightGrams,r.AdditionalWeightFee,r.CodFee,r.CodPercent,r.CodIncludesShipping,r.CodConfigured,r.FreeShippingThreshold,r.Approved,r.Enabled,r.Evidence,r.EffectiveFrom,r.EffectiveUntil}).ToArrayAsync(ct)
        });
        group.MapGet("/destinations",async(Guid? provinceId,string? q,int? page,RipplersDbContext db,CancellationToken ct)=>{
            var p=page??1;if(p<1||p>10000||q?.Length>100)throw new DomainException(400,"Check destination search/page.");var query=db.Cities.AsNoTracking().Where(c=>(provinceId==null||c.ProvinceId==provinceId)&&(q==null||c.Name.ToLower().Contains(q.ToLower())||c.Code!=null&&c.Code.Contains(q.ToLower())));
            return new{page=p,total=await query.CountAsync(ct),items=await query.OrderBy(c=>c.Name).ThenBy(c=>c.Id).Skip((p-1)*50).Take(50).Select(c=>new{c.Id,c.Version,c.Name,c.Code,c.ProvinceId,c.Enabled,c.Source}).ToArrayAsync(ct)};
        });
        group.MapGet("/cities/{id:guid}/localities",(Guid id,RipplersDbContext db,CancellationToken ct)=>db.DeliveryLocalities.AsNoTracking().Where(l=>l.CityId==id).OrderBy(l=>l.Name).Take(500).ToArrayAsync(ct));
        group.MapGet("/cities/{id:guid}/coverage",(Guid id,RipplersDbContext db,CancellationToken ct)=>db.CourierCoverage.AsNoTracking().Where(c=>c.CityId==id).OrderBy(c=>c.CourierId).Take(500).Select(c=>new{c.Id,c.Version,c.CourierId,c.CityId,c.LocalityId,c.ZoneId,c.CityWide,c.Enabled,c.Verified,c.Evidence,c.ValidUntil,c.VerifiedAt}).ToArrayAsync(ct));
        group.MapPost("/destinations/import",async(DestinationImport input,HttpContext c,RipplersDbContext db)=>await Write(db,c,"DestinationsImported",async()=>{await PakistanShippingSetup.ImportRowsAsync(db,input,c.RequestAborted);return new{imported=input.Rows.Length,message="New destinations are disabled; no coverage was inferred."};}));
        group.MapPut("/profile",async(ShippingProfile input,HttpContext c,RipplersDbContext db)=>await Write(db,c,"ProfileChanged",async()=>{
            if(input.DispatchCity!="Lahore"||input.Country!="PK"||input.Currency!="PKR"||input.Payment!="Cash on Delivery"||input.PackagingWeightGrams is <0 or >1000000)throw new DomainException(400,"Keep approved Lahore/PK/PKR/COD settings and use a nonnegative packaging weight in grams.");
            var setting=await db.CommerceSettings.SingleOrDefaultAsync(s=>s.Key==NationalShippingService.ProfileKey,c.RequestAborted)??throw new DomainException(409,"Prepare the Pakistan draft first.");AdminCatalogService.CheckVersion(c.Request,setting.Version);setting.Value=JsonSerializer.Serialize(input);return new{saved=true};
        }));
        group.MapPut("/couriers/{id:guid}",async(Guid id,CourierInput input,HttpContext c,RipplersDbContext db)=>await Write(db,c,"CourierChanged",async()=>{
            if(string.IsNullOrWhiteSpace(input.Name)||input.Name.Length>100||input.Priority is <1 or >100||input.Notes is null||input.Notes.Length>500)throw new DomainException(400,"Provide a courier name, priority 1–100 and notes up to 500 characters.");
            var row=await db.ShippingCouriers.SingleOrDefaultAsync(r=>r.Id==id,c.RequestAborted)??throw new DomainException(404,"Courier not found.");AdminCatalogService.CheckVersion(c.Request,row.Version);row.Name=input.Name.Trim();row.Enabled=input.Enabled;row.Priority=input.Priority;row.Notes=input.Notes;return new{saved=true};
        }));
        group.MapPut("/cities/{id:guid}/status",async(Guid id,DestinationStatus input,HttpContext c,RipplersDbContext db)=>await Write(db,c,"CityStatusChanged",async()=>{var row=await db.Cities.SingleOrDefaultAsync(r=>r.Id==id,c.RequestAborted)??throw new DomainException(404,"City not found.");AdminCatalogService.CheckVersion(c.Request,row.Version);row.Enabled=input.Enabled;return new{saved=true};}));
        group.MapPut("/localities/{id:guid}/status",async(Guid id,DestinationStatus input,HttpContext c,RipplersDbContext db)=>await Write(db,c,"LocalityStatusChanged",async()=>{var row=await db.DeliveryLocalities.SingleOrDefaultAsync(r=>r.Id==id,c.RequestAborted)??throw new DomainException(404,"Locality not found.");AdminCatalogService.CheckVersion(c.Request,row.Version);row.Enabled=input.Enabled;return new{saved=true};}));
        group.MapPut("/coverage/{id:guid}",async(Guid id,CoverageInput input,HttpContext c,RipplersDbContext db,TimeProvider clock)=>await Write(db,c,"CoverageChanged",async()=>{
            if(input.Evidence is null||input.Evidence.Length>500||input.CityWide==input.LocalityId.HasValue||input.Enabled&&(!input.Verified||string.IsNullOrWhiteSpace(input.Evidence)||input.ValidUntil<=clock.GetUtcNow()||input.ValidUntil is null))throw new DomainException(400,"Enabled coverage requires verified evidence, a future expiry, and either explicit city-wide scope or one locality.");
            if(!await db.ShippingCouriers.AnyAsync(r=>r.Id==input.CourierId,c.RequestAborted)||!await db.Cities.AnyAsync(r=>r.Id==input.CityId,c.RequestAborted)||input.LocalityId.HasValue&&!await db.DeliveryLocalities.AnyAsync(l=>l.Id==input.LocalityId&&l.CityId==input.CityId,c.RequestAborted))throw new DomainException(400,"Select an existing courier/city and a locality belonging to that city.");
            if(input.ZoneId.HasValue&&!await db.ShippingZones.AnyAsync(z=>z.Id==input.ZoneId,c.RequestAborted))throw new DomainException(400,"Select an existing shipping zone override.");
            var row=await db.CourierCoverage.SingleOrDefaultAsync(r=>r.Id==id,c.RequestAborted);AdminCatalogService.CheckVersion(c.Request,row?.Version??0);if(row is null){row=new CourierCoverage{Id=id};db.CourierCoverage.Add(row);}row.ZoneId=input.ZoneId;row.CourierId=input.CourierId;row.CityId=input.CityId;row.LocalityId=input.LocalityId;row.CityWide=input.CityWide;row.Enabled=input.Enabled;row.Verified=input.Verified;row.Evidence=input.Evidence;row.ValidUntil=input.ValidUntil?.ToUniversalTime();row.VerifiedAt=input.Verified?clock.GetUtcNow():null;return new{saved=true};
        }));
        group.MapPut("/rates/{id:guid}",async(Guid id,TariffInput input,HttpContext c,RipplersDbContext db)=>await Write(db,c,"TariffChanged",async()=>{
            if(!await db.ShippingZones.AnyAsync(z=>z.Id==input.ZoneId,c.RequestAborted)||!await db.ShippingCouriers.AnyAsync(z=>z.Id==input.CourierId,c.RequestAborted))throw new DomainException(400,"Select an existing zone and courier.");
            var r=await db.ShippingRates.SingleOrDefaultAsync(r=>r.Id==id,c.RequestAborted);AdminCatalogService.CheckVersion(c.Request,r?.Version??0);if(r is null){r=new ShippingRate{Id=id};db.ShippingRates.Add(r);}else if(r.CourierId is null)throw new DomainException(400,"Use the zone editor for legacy/template charges.");
            r.ZoneId=input.ZoneId;r.CourierId=input.CourierId;r.Service=input.Service?.Trim()??"";r.ShippingFee=input.ShippingFee;r.BaseWeightGrams=input.BaseWeightGrams;r.StepWeightGrams=input.StepWeightGrams;r.MaximumWeightGrams=input.MaximumWeightGrams;r.AdditionalWeightFee=input.AdditionalWeightFee;r.CodFee=input.CodFee;r.CodPercent=input.CodPercent;r.CodIncludesShipping=input.CodIncludesShipping;r.CodConfigured=input.CodConfigured;r.FreeShippingThreshold=input.FreeShippingThreshold;r.Approved=input.Approved;r.Enabled=input.Enabled;r.Evidence=input.Evidence??"";r.EffectiveFrom=input.EffectiveFrom?.ToUniversalTime();r.EffectiveUntil=input.EffectiveUntil?.ToUniversalTime();NationalShippingService.ValidateTariff(r);return new{saved=true};
        }));
        group.MapPost("/compare",async(ComparisonInput input,RipplersDbContext db,TimeProvider clock,CancellationToken ct)=>{
            if(input.WeightGrams is <=0 or >100000000||input.Merchandise<0||ShoppingValidation.Money(input.Merchandise)!=input.Merchandise)throw new DomainException(400,"Provide parcel grams and a nonnegative PKR merchandise amount.");
            var city=await db.Cities.AsNoTracking().SingleOrDefaultAsync(c=>c.Id==input.CityId,ct)??throw new DomainException(404,"City not found.");
            if(input.LocalityId.HasValue&&!await db.DeliveryLocalities.AnyAsync(l=>l.Id==input.LocalityId&&l.CityId==city.Id,ct))throw new DomainException(400,"Locality does not belong to this city.");
            var rates=await db.ShippingRates.AsNoTracking().Where(r=>r.CourierId!=null&&(r.Zone.Cities.Any(z=>z.CityId==input.CityId)||db.CourierCoverage.Any(cv=>cv.CityId==input.CityId&&cv.ZoneId==r.ZoneId&&cv.CourierId==r.CourierId&&(cv.CityWide||cv.LocalityId==input.LocalityId)))).Include(r=>r.Zone).Include(r=>r.Courier).OrderBy(r=>r.Courier!.Priority).ThenBy(r=>r.Service).ToArrayAsync(ct);
            var scopes=await db.CourierCoverage.AsNoTracking().Where(c=>c.CityId==input.CityId&&(c.CityWide||c.LocalityId==input.LocalityId&&c.LocalityId!=null)).ToArrayAsync(ct);
            var coverage=scopes.Where(c=>c.Enabled&&c.Verified&&c.ValidUntil>clock.GetUtcNow()&&(!c.CityWide||!input.LocalityId.HasValue||!scopes.Any(s=>!s.CityWide&&s.CourierId==c.CourierId&&s.LocalityId==input.LocalityId))).ToArray();
            var defaultZone=await db.ShippingZoneCities.Where(z=>z.CityId==city.Id).Select(z=>(Guid?)z.ZoneId).SingleOrDefaultAsync(ct);
            var localityAllowed=!input.LocalityId.HasValue? !await db.DeliveryLocalities.AnyAsync(l=>l.CityId==city.Id,ct):await db.DeliveryLocalities.AnyAsync(l=>l.Id==input.LocalityId&&l.Enabled,ct);
            return rates.Select(r=>{decimal? shipping=null,cod=null;string? weightError=null;try{var p=NationalShippingService.Price(r,input.WeightGrams,input.Merchandise);shipping=p.Shipping;cod=p.Cod;}catch(DomainException e){weightError=e.Message;}
                var reasons=new List<string>();if(!city.Enabled||!localityAllowed)reasons.Add("Destination disabled or locality selection required");if(!r.Zone.Enabled)reasons.Add("Zone disabled");if(!r.Courier!.Enabled)reasons.Add("Courier disabled");if(!coverage.Any(c=>c.CourierId==r.CourierId&&(c.ZoneId??defaultZone)==r.ZoneId))reasons.Add("No verified current coverage");if(!r.Enabled||!r.Approved||!r.CodConfigured)reasons.Add("Tariff/COD approval missing or inactive");if(r.EffectiveFrom>clock.GetUtcNow()||r.EffectiveFrom is null||r.EffectiveUntil<=clock.GetUtcNow()||r.EffectiveUntil is null)reasons.Add("Tariff outside effective dates");if(r.Zone.MinimumDeliveryDays is null||r.Zone.MaximumDeliveryDays is null)reasons.Add("Delivery window unapproved");if(weightError!=null)reasons.Add(weightError);
                return new{r.Id,courier=r.Courier.Name,priority=r.Courier.Priority,r.Service,zone=r.Zone.Name,shipping,cod,total=shipping+cod+input.Merchandise,available=reasons.Count==0,reasons,evidence=r.Evidence,minimumDays=r.Zone.MinimumDeliveryDays,maximumDays=r.Zone.MaximumDeliveryDays};}).ToArray();
        });
    }
    private static async Task<object> Write(RipplersDbContext db,HttpContext c,string action,Func<Task<object>> work)
    {
        await using var tx=await db.Database.BeginTransactionAsync(c.RequestAborted);await NationalShippingService.LockConfigurationAsync(db,c.RequestAborted);var result=await work();
        db.AuditLogs.Add(new AuditLog{ActorId=AdminCatalogService.Actor(c),Action="Shipping."+action,EntityType="ShippingConfiguration",Summary="Shipping configuration changed; existing customer/order records were not rewritten."});
        await db.SaveChangesAsync(c.RequestAborted);await tx.CommitAsync(c.RequestAborted);return result;
    }
}
