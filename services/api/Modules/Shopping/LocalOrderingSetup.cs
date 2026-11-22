using System.IO.Compression;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using TheRipplers.Api.Infrastructure;
using TheRipplers.Api.Modules.Catalog;
using TheRipplers.Api.Modules.Inventory;

namespace TheRipplers.Api.Modules.Shopping;

public static class LocalOrderingSetup
{
    public const string Marker="LocalOrderingTestSetup";
    public static async Task RunAsync(IServiceProvider services,IWebHostEnvironment environment)
    {
        var db=services.GetRequiredService<RipplersDbContext>();
        var connection=new NpgsqlConnectionStringBuilder(db.Database.GetConnectionString());
        if(!environment.IsDevelopment()||connection.Database!="ripplers"||connection.Host is not ("127.0.0.1" or "localhost"))
            throw new InvalidOperationException("Temporary ordering setup is restricted to the local Development ripplers database.");
        var backup=Path.GetFullPath(".local/backups/before-local-ordering.dump");
        if(!File.Exists(backup)||new FileInfo(backup).Length<1000)throw new InvalidOperationException("A verified pre-change backup is required.");
        var ids=await db.ProductTags.Where(t=>t.Tag.Name.StartsWith("migration-shopify-")).Select(t=>t.ProductId).Distinct().ToArrayAsync();
        if(ids.Length!=58||await db.ProductVariants.CountAsync(v=>ids.Contains(v.ProductId)&&v.ArchivedAt==null)!=175)
            throw new InvalidOperationException("Expected exactly 58 imported products and 175 variants.");
        Console.WriteLine(JsonSerializer.Serialize(await ApplyAsync(db,services.GetRequiredService<InventoryService>(),ids)));
    }

    private static string Compress(object value){using var stream=new MemoryStream();using(var zip=new GZipStream(stream,CompressionLevel.SmallestSize,true))JsonSerializer.Serialize(zip,value);return Convert.ToBase64String(stream.ToArray());}

    public static async Task<object> ApplyAsync(RipplersDbContext db,InventoryService inventory,Guid[] ids)
    {
        await using var tx=await db.Database.BeginTransactionAsync();
        await NationalShippingService.LockConfigurationAsync(db,default);
        if(await db.CommerceSettings.AnyAsync(s=>s.Key==Marker)){await tx.CommitAsync();return new{applied=false,reason="Existing local-test setup retained; stock is never replenished by a retry."};}
        var variants=await db.ProductVariants.Where(v=>ids.Contains(v.ProductId)&&v.ArchivedAt==null&&v.Product.Status==PublicationStatus.Active).OrderBy(v=>v.Id).ToArrayAsync();
        var zones=await db.ShippingZones.Where(z=>z.Code=="A"||z.Code=="B"||z.Code=="C").Include(z=>z.Cities).ThenInclude(c=>c.City).ToArrayAsync();
        if(zones.Length!=3||variants.Length==0||variants.Any(v=>v.Price<=0))throw new InvalidOperationException("Imported pricing and draft zone preflight failed.");
        var profile=await db.CommerceSettings.SingleAsync(s=>s.Key==NationalShippingService.ProfileKey);
        var checkout=await db.CommerceSettings.SingleAsync(s=>s.Key==ShoppingService.PolicyKey);
        var before=new{variants=variants.Select(v=>new{v.Id,v.WeightKg,v.TrackInventory}).ToArray(),zones=zones.Select(z=>new{z.Id,z.Enabled,z.MinimumDeliveryDays,z.MaximumDeliveryDays}).ToArray(),cities=zones.SelectMany(z=>z.Cities).Select(c=>new{c.City.Id,c.City.Enabled}).ToArray(),profile=profile.Value,checkout=checkout.Value};
        var location=new InventoryLocation{Name="LOCAL TEST ONLY - temporary stock",Address="Not physical stock. Owner-authorized local testing only.",FulfillmentPriority=100};
        var courier=new ShippingCourier{Code="local-test",Name="LOCAL TEST ONLY - no real courier",Enabled=true,Priority=100,Notes="Simulation, not verified courier coverage. Replace before production."};
        db.InventoryLocations.Add(location);db.ShippingCouriers.Add(courier);
        var now=DateTimeOffset.UtcNow;var until=now.AddDays(7);
        foreach(var zone in zones)
        {
            zone.Enabled=true;zone.MinimumDeliveryDays=1;zone.MaximumDeliveryDays=7;
            db.ShippingRates.Add(new(){Zone=zone,Courier=courier,Service="LOCAL TEST ONLY",Enabled=true,Approved=true,CodConfigured=true,ShippingFee=zone.Code=="A"?200:zone.Code=="B"?250:350,CodFee=0,BaseWeightGrams=100000,StepWeightGrams=1000,MaximumWeightGrams=100000,AdditionalWeightFee=0,EffectiveFrom=now,EffectiveUntil=until,Evidence="Owner-approved local simulation only. Not a courier quotation or delivery guarantee."});
            foreach(var mapping in zone.Cities){mapping.City.Enabled=true;db.CourierCoverage.Add(new(){Courier=courier,CityId=mapping.CityId,Zone=zone,CityWide=true,Enabled=true,Verified=true,VerifiedAt=now,ValidUntil=until,Evidence="Validated local simulation route only; not actual courier serviceability."});}
        }
        profile.Value=JsonSerializer.Serialize((JsonSerializer.Deserialize<ShippingProfile>(profile.Value)??new()) with{PackagingWeightGrams=100});
        checkout.Value=JsonSerializer.Serialize(new CheckoutPolicy(true,30));
        foreach(var variant in variants){variant.TrackInventory=true;if(variant.WeightKg is null or <=0)variant.WeightKg=.5m;}
        db.CommerceSettings.Add(new(){Key=Marker,Value=JsonSerializer.Serialize(new{createdAt=now,expiresAt=until,locationId=location.Id,courierId=courier.Id,stockPerVariant=10,temporaryWeightKg=.5m,packagingGrams=100,beforeGzipBase64=Compress(before)})});
        await db.SaveChangesAsync();
        foreach(var variant in variants)
        {
            // Never overwrite existing balances. A dedicated location records auditable test adjustments.
            await inventory.AdjustAsync(Guid.NewGuid(),variant.Id,location.Id,10,"LOCAL TEST ONLY: owner-authorized temporary stock; not a physical stock count.");
        }
        await tx.CommitAsync();return new{applied=true,products=ids.Length,variants=variants.Length,stockPerVariant=10,simulationExpiresAt=until};
    }
}
