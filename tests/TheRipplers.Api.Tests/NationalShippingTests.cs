using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TheRipplers.Api.Infrastructure;
using TheRipplers.Api.Modules.Identity;
using TheRipplers.Api.Modules.Shopping;

namespace TheRipplers.Api.Tests;

[TestClass]
public sealed class NationalShippingTests
{
    [TestMethod]
    public async Task Pakistan_drafts_are_inactive_idempotent_and_preserve_existing_records()
    {
        await using var f=await PostgresFixture.CreateAsync();await using var db=f.OpenDb();
        await PakistanShippingSetup.InitializeAsync(db);await PakistanShippingSetup.InitializeAsync(db);
        Assert.AreEqual(7,await db.Provinces.CountAsync());Assert.AreEqual(34,await db.Cities.CountAsync());Assert.IsFalse(await db.Cities.AnyAsync(c=>c.Enabled));
        Assert.AreEqual(3,await db.ShippingCouriers.CountAsync());Assert.IsFalse(await db.ShippingCouriers.AnyAsync(c=>c.Enabled));Assert.AreEqual(0,await db.CourierCoverage.CountAsync());
        Assert.AreEqual(3,await db.ShippingZones.CountAsync());Assert.IsFalse(await db.ShippingZones.AnyAsync(c=>c.Enabled));Assert.IsFalse(await db.ShippingRates.AnyAsync(c=>c.Enabled||c.Approved||c.CodConfigured));
        var fees=await db.ShippingRates.Where(r=>r.CourierId==null).OrderBy(r=>r.Zone.Code).Select(r=>r.ShippingFee).ToArrayAsync();CollectionAssert.AreEqual(new[]{200m,250m,350m},fees);
        Assert.IsFalse(CheckoutPolicy.Read((await db.CommerceSettings.SingleAsync(s=>s.Key==ShoppingService.PolicyKey)).Value).Enabled);Assert.AreEqual(0,await db.Users.CountAsync());Assert.AreEqual(0,await db.Customers.CountAsync());Assert.AreEqual(0,await db.Orders.CountAsync());
    }
    [TestMethod]
    public async Task Import_is_atomic_disables_new_destinations_and_never_reassigns_identity()
    {
        await using var f=await PostgresFixture.CreateAsync();await using var db=f.OpenDb();await PakistanShippingSetup.InitializeAsync(db);using var admin=await AdminCatalogTests.StaffAsync(f);
        var input=new DestinationImport("TEST ONLY courier directory",[new("PK-PB","test-import-city","TEST ONLY City","test-sector","TEST ONLY Sector","54000")]);
        var response=await admin.PostAsJsonAsync("/api/v1/admin/shipping/destinations/import",input);Assert.AreEqual(HttpStatusCode.OK,response.StatusCode,await response.Content.ReadAsStringAsync());
        await using var check=f.OpenDb();var city=await check.Cities.SingleAsync(c=>c.Code=="test-import-city");Assert.IsFalse(city.Enabled);var locality=await check.DeliveryLocalities.SingleAsync();Assert.IsFalse(locality.Enabled);
        response=await admin.PostAsJsonAsync("/api/v1/admin/shipping/destinations/import",input);Assert.AreEqual(HttpStatusCode.OK,response.StatusCode);Assert.AreEqual(1,await check.DeliveryLocalities.CountAsync());
        response=await admin.PostAsJsonAsync("/api/v1/admin/shipping/destinations/import",new DestinationImport("TEST ONLY",[new("PK-PB","atomic-new","TEST ONLY Atomic"),new("PK-SD","test-import-city","TEST ONLY Other")]));Assert.AreEqual(HttpStatusCode.Conflict,response.StatusCode);Assert.IsFalse(await check.Cities.AnyAsync(c=>c.Code=="atomic-new"));
        response=await admin.PostAsJsonAsync("/api/v1/admin/shipping/destinations/import",new{source="TEST ONLY",rows=new object?[]{null}});Assert.AreEqual(HttpStatusCode.BadRequest,response.StatusCode);
    }
    [TestMethod]
    public async Task Courier_tariff_approval_requires_weights_cod_evidence_and_effective_dates()
    {
        await using var f=await PostgresFixture.CreateAsync();await using var db=f.OpenDb();await PakistanShippingSetup.InitializeAsync(db);using var admin=await AdminCatalogTests.StaffAsync(f);using var staff=await AdminCatalogTests.StaffAsync(f,"Fulfillment");
        Assert.AreEqual(HttpStatusCode.Forbidden,(await staff.GetAsync("/api/v1/admin/shipping/configuration")).StatusCode);
        var profile=await db.CommerceSettings.SingleAsync(s=>s.Key==NationalShippingService.ProfileKey);
        admin.DefaultRequestHeaders.Add("If-Match",$"\"{profile.Version}\"");
        foreach(var invalid in new[]{new ShippingProfile() with{Country="US"},new ShippingProfile() with{DispatchCity="Karachi"},new ShippingProfile() with{Currency="USD"},new ShippingProfile() with{Payment="Card"}})
            Assert.AreEqual(HttpStatusCode.BadRequest,(await admin.PutAsJsonAsync("/api/v1/admin/shipping/profile",invalid)).StatusCode);
        admin.DefaultRequestHeaders.Remove("If-Match");
        var rate=await db.ShippingRates.FirstAsync(r=>r.CourierId!=null);var input=Input(rate) with{Approved=true,Enabled=true};
        admin.DefaultRequestHeaders.Add("If-Match",$"\"{rate.Version}\"");var response=await admin.PutAsJsonAsync("/api/v1/admin/shipping/rates/"+rate.Id,input);Assert.AreEqual(HttpStatusCode.BadRequest,response.StatusCode);
        admin.DefaultRequestHeaders.Remove("If-Match");response=await admin.PutAsJsonAsync("/api/v1/admin/shipping/rates/"+rate.Id,Input(rate));Assert.AreEqual(HttpStatusCode.PreconditionRequired,response.StatusCode);
    }
    [TestMethod]
    public async Task Weight_steps_cod_percentage_and_discount_totals_are_authoritative()
    {
        await using var f=await PostgresFixture.CreateAsync();ShoppingFixture.Configure(f);var seed=await ShoppingFixture.SeedAsync(f);await Configure(f,seed);using var guest=await ShoppingFixture.GuestAsync(f);
        await ShoppingFixture.ItemAsync(guest,seed.VariantId,1);var quote=await seed.QuoteAsync(guest);Assert.AreEqual(250m,quote.ShippingFee);Assert.AreEqual(35m,quote.CodFee);Assert.AreEqual(1285m,quote.Total);
        await ShoppingFixture.ItemAsync(guest,seed.VariantId,2);quote=await seed.QuoteAsync(guest);Assert.AreEqual(300m,quote.ShippingFee);Assert.AreEqual(55m,quote.CodFee);Assert.AreEqual(2355m,quote.Total);
        var placed=await seed.PlaceAsync(guest,quote,Guid.NewGuid());Assert.AreEqual(HttpStatusCode.OK,placed.StatusCode,await placed.Content.ReadAsStringAsync());
        await using var check=f.OpenDb();var order=await check.Orders.SingleAsync();var snapshot=JsonDocument.Parse(order.DeliverySnapshot).RootElement.GetProperty("Shipping");Assert.AreEqual("Leopards",snapshot.GetProperty("Courier").GetString());Assert.AreEqual(1100,snapshot.GetProperty("WeightGrams").GetInt64());
    }
    [TestMethod]
    public async Task Unsupported_expired_disabled_and_overweight_destinations_cannot_quote_or_place()
    {
        await using var f=await PostgresFixture.CreateAsync();ShoppingFixture.Configure(f);var seed=await ShoppingFixture.SeedAsync(f);await Configure(f,seed);using var guest=await ShoppingFixture.GuestAsync(f);await ShoppingFixture.ItemAsync(guest,seed.VariantId,1);var quote=await seed.QuoteAsync(guest);
        await using(var db=f.OpenDb())await db.Cities.Where(c=>c.Id==seed.CityId).ExecuteUpdateAsync(s=>s.SetProperty(c=>c.Enabled,false));
        Assert.AreEqual(HttpStatusCode.UnprocessableEntity,(await seed.PlaceAsync(guest,quote,Guid.NewGuid())).StatusCode);
        await using(var db=f.OpenDb()){await db.Cities.Where(c=>c.Id==seed.CityId).ExecuteUpdateAsync(s=>s.SetProperty(c=>c.Enabled,true));await db.CourierCoverage.ExecuteUpdateAsync(s=>s.SetProperty(c=>c.ValidUntil,f.Clock.GetUtcNow().AddSeconds(-1)));}
        Assert.AreEqual(HttpStatusCode.UnprocessableEntity,(await guest.PostAsJsonAsync("/api/v1/shopping/checkout/quote",new QuoteInput(seed.Delivery()))).StatusCode);
        await using(var db=f.OpenDb())await db.CourierCoverage.ExecuteUpdateAsync(s=>s.SetProperty(c=>c.ValidUntil,f.Clock.GetUtcNow().AddDays(1)));
        await ShoppingFixture.ItemAsync(guest,seed.VariantId,4);Assert.AreEqual(HttpStatusCode.UnprocessableEntity,(await guest.PostAsJsonAsync("/api/v1/shopping/checkout/quote",new QuoteInput(seed.Delivery()))).StatusCode);
        await using var check=f.OpenDb();Assert.AreEqual(0,await check.Orders.CountAsync());Assert.AreEqual(0,await check.InventoryReservations.CountAsync());
    }
    [TestMethod]
    public async Task Locality_scope_postcode_and_missing_weight_fail_closed_even_with_citywide_coverage()
    {
        await using var f=await PostgresFixture.CreateAsync();ShoppingFixture.Configure(f);var seed=await ShoppingFixture.SeedAsync(f);await Configure(f,seed);Guid locality;
        await using(var db=f.OpenDb()){var l=new DeliveryLocality{CityId=seed.CityId,Name="TEST ONLY Sector",Code="test-sector",PostalCode="54000",Enabled=true,Source="TEST ONLY"};db.DeliveryLocalities.Add(l);await db.SaveChangesAsync();locality=l.Id;}
        using var guest=await ShoppingFixture.GuestAsync(f);await ShoppingFixture.ItemAsync(guest,seed.VariantId,1);
        async Task<HttpResponseMessage> Quote(DeliveryInput d)=>await guest.PostAsJsonAsync("/api/v1/shopping/checkout/quote",new QuoteInput(d));
        Assert.AreEqual(HttpStatusCode.UnprocessableEntity,(await Quote(seed.Delivery())).StatusCode);
        var delivery=seed.Delivery() with{LocalityId=locality,Locality="TEST ONLY Sector",PostalCode="54000"};Assert.AreEqual(HttpStatusCode.OK,(await Quote(delivery)).StatusCode);
        Assert.AreEqual(HttpStatusCode.UnprocessableEntity,(await Quote(delivery with{PostalCode="00000"})).StatusCode);
        await using(var db=f.OpenDb())await db.DeliveryLocalities.Where(l=>l.Id==locality).ExecuteUpdateAsync(s=>s.SetProperty(l=>l.Enabled,false));Assert.AreEqual(HttpStatusCode.UnprocessableEntity,(await Quote(delivery)).StatusCode);
        await using(var db=f.OpenDb()){await db.DeliveryLocalities.Where(l=>l.Id==locality).ExecuteUpdateAsync(s=>s.SetProperty(l=>l.Enabled,true));await db.ProductVariants.Where(v=>v.Id==seed.VariantId).ExecuteUpdateAsync(s=>s.SetProperty(v=>v.WeightKg,0));}Assert.AreEqual(HttpStatusCode.UnprocessableEntity,(await Quote(delivery)).StatusCode);
    }
    [TestMethod]
    public async Task Changed_courier_terms_invalidate_a_quote_without_changing_order_history()
    {
        await using var f=await PostgresFixture.CreateAsync();ShoppingFixture.Configure(f);var seed=await ShoppingFixture.SeedAsync(f);await Configure(f,seed);using var guest=await ShoppingFixture.GuestAsync(f);await ShoppingFixture.ItemAsync(guest,seed.VariantId,1);var quote=await seed.QuoteAsync(guest);
        await using(var db=f.OpenDb())await db.ShippingRates.Where(r=>r.CourierId!=null&&r.Zone.Name=="TEST ONLY Delivery Zone").ExecuteUpdateAsync(s=>s.SetProperty(r=>r.Evidence,"TEST ONLY revised approved terms"));
        Assert.AreEqual(HttpStatusCode.Conflict,(await seed.PlaceAsync(guest,quote,Guid.NewGuid())).StatusCode);await using var check=f.OpenDb();Assert.AreEqual(0,await check.Orders.CountAsync());
    }
    [TestMethod]
    public async Task Remote_locality_zone_override_and_disabled_specific_coverage_cannot_fall_back_to_citywide()
    {
        await using var f=await PostgresFixture.CreateAsync();ShoppingFixture.Configure(f);var seed=await ShoppingFixture.SeedAsync(f);await Configure(f,seed);Guid locality;
        await using(var db=f.OpenDb())
        {
            var courier=await db.ShippingCouriers.SingleAsync(c=>c.Code=="leopards");var remote=await db.ShippingZones.SingleAsync(z=>z.Code=="C");remote.Enabled=true;remote.MinimumDeliveryDays=4;remote.MaximumDeliveryDays=8;
            var l=new DeliveryLocality{CityId=seed.CityId,Name="TEST ONLY Remote",Code="test-remote",Enabled=true,Source="TEST ONLY"};db.DeliveryLocalities.Add(l);locality=l.Id;
            db.CourierCoverage.Add(new CourierCoverage{Courier=courier,CityId=seed.CityId,Locality=l,Zone=remote,CityWide=false,Enabled=true,Verified=true,Evidence="TEST ONLY",ValidUntil=f.Clock.GetUtcNow().AddDays(1)});
            var rate=await db.ShippingRates.SingleAsync(r=>r.ZoneId==remote.Id&&r.CourierId==courier.Id);rate.Enabled=true;rate.Approved=true;rate.CodConfigured=true;rate.BaseWeightGrams=1000;rate.StepWeightGrams=500;rate.MaximumWeightGrams=2000;rate.AdditionalWeightFee=0;rate.EffectiveFrom=f.Clock.GetUtcNow().AddDays(-1);rate.EffectiveUntil=f.Clock.GetUtcNow().AddDays(1);await db.SaveChangesAsync();
        }
        using var guest=await ShoppingFixture.GuestAsync(f);await ShoppingFixture.ItemAsync(guest,seed.VariantId,1);var delivery=seed.Delivery() with{LocalityId=locality,Locality="TEST ONLY Remote"};
        var response=await guest.PostAsJsonAsync("/api/v1/shopping/checkout/quote",new QuoteInput(delivery));Assert.AreEqual(HttpStatusCode.OK,response.StatusCode,await response.Content.ReadAsStringAsync());Assert.AreEqual(350m,(await response.Content.ReadFromJsonAsync<QuoteDto>())!.ShippingFee);
        await using(var db=f.OpenDb())await db.CourierCoverage.Where(c=>c.LocalityId==locality).ExecuteUpdateAsync(s=>s.SetProperty(c=>c.Enabled,false));
        response=await guest.PostAsJsonAsync("/api/v1/shopping/checkout/quote",new QuoteInput(delivery));Assert.AreEqual(HttpStatusCode.UnprocessableEntity,response.StatusCode);
    }
    [TestMethod]
    public async Task Configuration_writes_wait_for_order_configuration_lock_and_stale_versions_are_rejected()
    {
        await using var f=await PostgresFixture.CreateAsync();ShoppingFixture.Configure(f);var seed=await ShoppingFixture.SeedAsync(f);await Configure(f,seed);using var admin=await AdminCatalogTests.StaffAsync(f);uint version;
        await using(var db=f.OpenDb())version=await db.CommerceSettings.Where(s=>s.Key==NationalShippingService.ProfileKey).Select(s=>s.Version).SingleAsync();
        admin.DefaultRequestHeaders.Add("If-Match",$"\"{version}\"");
        await using(var held=f.OpenDb())
        {
            await using var tx=await held.Database.BeginTransactionAsync();await held.CommerceSettings.FromSqlRaw("SELECT s.*,s.xmin FROM ripplers.commerce_settings s WHERE key='Checkout' FOR SHARE").ToArrayAsync();
            var pending=admin.PutAsJsonAsync("/api/v1/admin/shipping/profile",new ShippingProfile(PackagingWeightGrams:200));await Task.Delay(150);Assert.IsFalse(pending.IsCompleted,"Configuration must wait while an order holds the policy row.");await tx.CommitAsync();Assert.AreEqual(HttpStatusCode.OK,(await pending).StatusCode);
        }
        var stale=await admin.PutAsJsonAsync("/api/v1/admin/shipping/profile",new ShippingProfile(PackagingWeightGrams:300));Assert.AreEqual(HttpStatusCode.PreconditionFailed,stale.StatusCode);
    }
    [TestMethod]
    public void Weight_boundaries_round_up_and_do_not_assume_unconfigured_terms()
    {
        var rate=new ShippingRate{ShippingFee=200,BaseWeightGrams=500,StepWeightGrams=500,MaximumWeightGrams=2000,AdditionalWeightFee=50,CodFee=10,CodPercent=2};
        Assert.AreEqual(200m,NationalShippingService.Price(rate,500,1000).Shipping);Assert.AreEqual(250m,NationalShippingService.Price(rate,501,1000).Shipping);Assert.AreEqual(250m,NationalShippingService.Price(rate,1000,1000).Shipping);Assert.AreEqual(300m,NationalShippingService.Price(rate,1001,1000).Shipping);
        rate.CodIncludesShipping=true;Assert.AreEqual(34m,NationalShippingService.Price(rate,500,1000).Cod);rate.FreeShippingThreshold=1000;Assert.AreEqual(0m,NationalShippingService.Price(rate,500,1000).Shipping);
        Assert.ThrowsExactly<TheRipplers.Api.Domain.DomainException>(()=>NationalShippingService.Price(rate,2001,1000));
    }
    internal static async Task Configure(PostgresFixture f,ShoppingFixture seed)
    {
        await using var db=f.OpenDb();(await db.CommerceSettings.SingleAsync(s=>s.Key==ShoppingService.PolicyKey)).Value=JsonSerializer.Serialize(new CheckoutPolicy(false,30));await db.SaveChangesAsync();await PakistanShippingSetup.InitializeAsync(db);var setting=await db.CommerceSettings.SingleAsync(s=>s.Key==NationalShippingService.ProfileKey);setting.Value=JsonSerializer.Serialize(new ShippingProfile(PackagingWeightGrams:100));
        // This policy is enabled only in the isolated test database, never in the store.
        (await db.CommerceSettings.SingleAsync(s=>s.Key==ShoppingService.PolicyKey)).Value=JsonSerializer.Serialize(new CheckoutPolicy(true,30));
        var courier=await db.ShippingCouriers.SingleAsync(c=>c.Code=="leopards");courier.Enabled=true;var city=await db.Cities.SingleAsync(c=>c.Id==seed.CityId);city.Enabled=true;var zone=await db.ShippingZones.SingleAsync(z=>z.Name=="TEST ONLY Delivery Zone");zone.MinimumDeliveryDays=2;zone.MaximumDeliveryDays=4;
        (await db.ProductVariants.SingleAsync(v=>v.Id==seed.VariantId)).WeightKg=.5m;
        db.CourierCoverage.Add(new CourierCoverage{Courier=courier,CityId=seed.CityId,CityWide=true,Enabled=true,Verified=true,Evidence="TEST ONLY written coverage",VerifiedAt=f.Clock.GetUtcNow(),ValidUntil=f.Clock.GetUtcNow().AddDays(1)});
        db.ShippingRates.Add(new ShippingRate{Zone=zone,Courier=courier,Enabled=true,Approved=true,CodConfigured=true,ShippingFee=200,BaseWeightGrams=500,StepWeightGrams=500,MaximumWeightGrams=2000,AdditionalWeightFee=50,CodFee=15,CodPercent=2,Evidence="TEST ONLY tariff",EffectiveFrom=f.Clock.GetUtcNow().AddDays(-1),EffectiveUntil=f.Clock.GetUtcNow().AddDays(1)});await db.SaveChangesAsync();
    }
    private static TariffInput Input(ShippingRate r)=>new(r.ZoneId,r.CourierId!.Value,r.Service,r.ShippingFee,r.BaseWeightGrams,r.StepWeightGrams,r.MaximumWeightGrams,r.AdditionalWeightFee,r.CodFee,r.CodPercent,r.CodIncludesShipping,r.CodConfigured,r.FreeShippingThreshold,r.Approved,r.Enabled,r.Evidence,r.EffectiveFrom,r.EffectiveUntil);
}
