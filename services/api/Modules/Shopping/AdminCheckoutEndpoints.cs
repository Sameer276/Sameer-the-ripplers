using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TheRipplers.Api.Domain;
using TheRipplers.Api.Infrastructure;
using TheRipplers.Api.Modules.Catalog;
using TheRipplers.Api.Modules.Identity;
using TheRipplers.Api.Modules.Inventory;

namespace TheRipplers.Api.Modules.Shopping;

public sealed record GeographyInput(string Province,string City);
public sealed record ZoneInput(string Name,Guid[] CityIds,bool Enabled,decimal? ShippingFee,decimal? FreeShippingThreshold,decimal? CodFee,int? MinimumDeliveryDays=null,int? MaximumDeliveryDays=null);
public sealed record DiscountInput(string Code,DiscountKind Kind,decimal Value,decimal MinimumSubtotal,int? UsageLimit,bool Enabled,DateTimeOffset? StartsAt,DateTimeOffset? EndsAt,Guid[]? ProductIds=null,Guid[]? CategoryIds=null);
public sealed record CancelOrderInput(string Reason);

public static class AdminCheckoutEndpoints
{
    private static async Task<CommerceSetting> LockPolicyAsync(RipplersDbContext db,CancellationToken ct)=>await db.CommerceSettings.FromSqlRaw("SELECT s.*, s.xmin FROM ripplers.commerce_settings s WHERE key='Checkout' FOR UPDATE").SingleOrDefaultAsync(ct)??throw new DomainException(409,"Save the checkout policy first; it may remain disabled while delivery is configured.");
    private static void Audit(RipplersDbContext db,HttpContext c,string action,Guid id)=>db.AuditLogs.Add(new AuditLog{ActorId=AdminCatalogService.Actor(c),Action="Checkout."+action,EntityId=id,EntityType="CheckoutConfiguration",Summary="Checkout configuration updated."});
    public static void MapAdminCheckoutEndpoints(this WebApplication app)
    {
        var group=app.MapGroup("/api/v1/admin/checkout").RequireAuthorization(Access.Admin).AddEndpointFilter<HttpsFilter>().AddEndpointFilter<UnsafeCsrfFilter>();
        group.MapGet("/policy",async(RipplersDbContext db,ShoppingService service,CancellationToken ct)=>{var setting=await db.CommerceSettings.AsNoTracking().SingleOrDefaultAsync(s=>s.Key==ShoppingService.PolicyKey,ct);return new{policy=await service.PolicyAsync(ct:ct),version=(long)(setting?.Version??0)};});
        group.MapPut("/policy",async(CheckoutPolicy input,HttpContext c,RipplersDbContext db,CancellationToken ct)=>
        {
            if(input.CartDays is <1 or >90||input.QuoteMinutes is <1 or >30||input.PendingConfirmationMinutes is <1 or >10080||input.Enabled&&input.PendingConfirmationMinutes is null)throw new DomainException(400,"Set a pending confirmation window (1–10080 minutes) before enabling checkout; quote duration 1–30 minutes and cart retention 1–90 days.");
            if(input.Enabled&&!c.RequestServices.GetRequiredService<IConfiguration>().GetValue("Checkout:ActivationApproved",false))throw new DomainException(403,"Live checkout activation requires explicit owner approval in server configuration.");
            await using var tx=await db.Database.BeginTransactionAsync(ct);await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(731807)",ct);
            var setting=await db.CommerceSettings.FromSqlRaw("SELECT s.*, s.xmin FROM ripplers.commerce_settings s WHERE key='Checkout' FOR UPDATE").SingleOrDefaultAsync(ct);
            AdminCatalogService.CheckVersion(c.Request,setting?.Version??0);
            if(input.Enabled){var warnings=await CheckoutReadiness.WarningsAsync(db,ct);if(warnings.Length>0)throw new DomainException(422,string.Join(" ",warnings));}
            if(setting is null){setting=new CommerceSetting{Key=ShoppingService.PolicyKey};db.CommerceSettings.Add(setting);}setting.Value=JsonSerializer.Serialize(input);Audit(db,c,"PolicyChanged",setting.Id);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return new{policy=input,setting.Version};
        });
        group.MapGet("/readiness",async(RipplersDbContext db,IConfiguration config,CancellationToken ct)=>new{activationApproved=config.GetValue("Checkout:ActivationApproved",false),warnings=await CheckoutReadiness.WarningsAsync(db,ct)});
        group.MapGet("/geography",async(RipplersDbContext db,CancellationToken ct)=>new{provinces=await db.Provinces.AsNoTracking().OrderBy(p=>p.Name).Select(p=>new{p.Id,p.Name}).ToArrayAsync(ct),cities=await db.Cities.AsNoTracking().OrderBy(p=>p.Name).Select(p=>new{p.Id,p.Name,p.ProvinceId}).ToArrayAsync(ct)});
        group.MapPost("/geography",async(GeographyInput input,HttpContext c,RipplersDbContext db,CancellationToken ct)=>
        {
            if(string.IsNullOrWhiteSpace(input.Province)||input.Province.Length>100||string.IsNullOrWhiteSpace(input.City)||input.City.Length>100)throw new DomainException(400,"Provide approved province and city names, up to 100 characters each.");
            await using var tx=await db.Database.BeginTransactionAsync(ct);await LockPolicyAsync(db,ct);var provinceName=input.Province.Trim();var cityName=input.City.Trim();
            var province=await db.Provinces.SingleOrDefaultAsync(p=>p.Name.ToLower()==provinceName.ToLower(),ct);if(province is null){province=new Province{Name=provinceName};db.Provinces.Add(province);await db.SaveChangesAsync(ct);}
            var city=await db.Cities.SingleOrDefaultAsync(city=>city.ProvinceId==province.Id&&city.Name.ToLower()==cityName.ToLower(),ct);if(city is null){city=new City{Name=cityName,ProvinceId=province.Id};db.Cities.Add(city);}Audit(db,c,"GeographyConfigured",city.Id);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return new{province.Id,province=province.Name,cityId=city.Id,city=city.Name};
        });
        group.MapGet("/shipping-zones",(RipplersDbContext db,CancellationToken ct)=>db.ShippingZones.AsNoTracking().OrderBy(z=>z.Name).Select(z=>new{z.Id,z.Version,z.Name,z.Enabled,z.MinimumDeliveryDays,z.MaximumDeliveryDays,cityIds=z.Cities.Select(c=>c.CityId).ToArray(),rate=db.ShippingRates.Where(r=>r.ZoneId==z.Id&&r.CourierId==null).Select(r=>new{r.Id,r.ShippingFee,r.FreeShippingThreshold,r.CodFee}).FirstOrDefault()}).AsSplitQuery().ToArrayAsync(ct));
        group.MapPost("/shipping-zones",(ZoneInput input,HttpContext c,RipplersDbContext db,CancellationToken ct)=>SaveZoneAsync(null,input,c,db,ct));
        group.MapPut("/shipping-zones/{id:guid}",(Guid id,ZoneInput input,HttpContext c,RipplersDbContext db,CancellationToken ct)=>SaveZoneAsync(id,input,c,db,ct));
        group.MapGet("/discounts",(RipplersDbContext db,CancellationToken ct)=>db.CheckoutDiscounts.AsNoTracking().OrderBy(d=>d.Code).Take(100).ToArrayAsync(ct));
        group.MapPost("/discounts",(DiscountInput input,HttpContext c,RipplersDbContext db,CancellationToken ct)=>SaveDiscountAsync(null,input,c,db,ct));
        group.MapPut("/discounts/{id:guid}",(Guid id,DiscountInput input,HttpContext c,RipplersDbContext db,CancellationToken ct)=>SaveDiscountAsync(id,input,c,db,ct));
        var orders=app.MapGroup("/api/v1/admin/orders").RequireAuthorization("FulfillmentWrite").AddEndpointFilter<HttpsFilter>().AddEndpointFilter<UnsafeCsrfFilter>();
        orders.AddEndpointFilter(async(context,next)=>{context.HttpContext.Response.Headers.CacheControl="no-store";return await next(context);});
        orders.MapGet("/",(string? q,string? status,string? paymentStatus,DateTimeOffset? from,DateTimeOffset? to,int? page,int? pageSize,OrderAdminService service,CancellationToken ct)=>service.ListAsync(q,status,paymentStatus,from,to,page??1,pageSize??20,ct));
        orders.MapGet("/{id:guid}",(Guid id,OrderAdminService service,CancellationToken ct)=>service.DetailAsync(id,ct));
        orders.MapPost("/{id:guid}/actions",(Guid id,OrderCommand input,HttpContext c,OrderAdminService service,CancellationToken ct)=>service.ActAsync(id,input,c,ct));
        orders.MapGet("/dashboard",(OrderAdminService service,CancellationToken ct)=>service.DashboardAsync(ct));
        orders.MapPost("/{id:guid}/cancel",async(Guid id,CancelOrderInput input,HttpContext c,RipplersDbContext db,InventoryService inventory,ShoppingService service,CancellationToken ct)=>
        {
            if(string.IsNullOrWhiteSpace(input.Reason)||input.Reason.Length>500)throw new DomainException(400,"A cancellation reason of up to 500 characters is required.");
            var order=await db.Orders.AsNoTracking().SingleOrDefaultAsync(o=>o.Id==id,ct)??throw new DomainException(404,"Order not found.");
            if(order.State!=OrderState.Cancelled){try{await inventory.ReleaseAsync(order.ReservationId,ct,AdminCatalogService.Actor(c),input.Reason.Trim());}catch(DomainException e)when(e.Status==409){if(!await db.Orders.AsNoTracking().AnyAsync(o=>o.Id==id&&o.State==OrderState.Cancelled,ct))throw;} }
            return await service.OrderViewAsync(await db.Orders.AsNoTracking().SingleAsync(o=>o.Id==id,ct),ct);
        });
    }
    private static async Task<object> SaveZoneAsync(Guid? id,ZoneInput input,HttpContext c,RipplersDbContext db,CancellationToken ct)
    {
        if((input.MinimumDeliveryDays is null)!=(input.MaximumDeliveryDays is null)||input.MinimumDeliveryDays is <0 or >365||input.MaximumDeliveryDays is <0 or >365||input.MaximumDeliveryDays<input.MinimumDeliveryDays)throw new DomainException(400,"Provide both delivery window bounds, from 0 to 365 days, or leave both blank.");
        if(string.IsNullOrWhiteSpace(input.Name)||input.Name.Length>160||input.CityIds is null||input.CityIds.Length>100||input.CityIds.Distinct().Count()!=input.CityIds.Length||input.ShippingFee is null or <0||input.CodFee is null or <0||input.FreeShippingThreshold<0)throw new DomainException(400,"Provide a zone name, distinct city IDs and explicit nonnegative shipping/COD charges; free-shipping threshold is optional.");
        foreach(var amount in new[]{input.ShippingFee!.Value,input.CodFee!.Value,input.FreeShippingThreshold??0})if(ShoppingValidation.Money(amount)!=amount)throw new DomainException(400,"Charges support two decimal places.");
        await using var tx=await db.Database.BeginTransactionAsync(ct);var policySetting=await LockPolicyAsync(db,ct);
        if(await db.Cities.CountAsync(city=>input.CityIds.Contains(city.Id),ct)!=input.CityIds.Length)throw new DomainException(400,"Select approved geographic city IDs.");
        var zone=id.HasValue?await db.ShippingZones.SingleOrDefaultAsync(z=>z.Id==id,ct)??throw new DomainException(404,"Zone not found."):new ShippingZone();
        if(id.HasValue)AdminCatalogService.CheckVersion(c.Request,zone.Version);else db.ShippingZones.Add(zone);zone.Name=input.Name.Trim();zone.Enabled=input.Enabled;zone.MinimumDeliveryDays=input.MinimumDeliveryDays;zone.MaximumDeliveryDays=input.MaximumDeliveryDays;db.Entry(zone).Property(z=>z.UpdatedAt).IsModified=id.HasValue;
        await db.ShippingZoneCities.Where(link=>link.ZoneId==zone.Id).ExecuteDeleteAsync(ct);db.ShippingZoneCities.AddRange(input.CityIds.Select(city=>new ShippingZoneCity{ZoneId=zone.Id,CityId=city}));
        var rate=await db.ShippingRates.SingleOrDefaultAsync(r=>r.ZoneId==zone.Id&&r.CourierId==null,ct);if(rate is null){rate=new ShippingRate{ZoneId=zone.Id};db.ShippingRates.Add(rate);}rate.Enabled=input.Enabled;rate.ShippingFee=input.ShippingFee.Value;rate.CodFee=input.CodFee.Value;rate.FreeShippingThreshold=input.FreeShippingThreshold;Audit(db,c,"ShippingConfigured",zone.Id);
        await db.SaveChangesAsync(ct);
        if(CheckoutPolicy.Read(policySetting.Value).Enabled&&c.RequestServices.GetRequiredService<IConfiguration>().GetValue("Checkout:ActivationApproved",false))
        {
            var warnings=await CheckoutReadiness.WarningsAsync(db,ct);if(warnings.Length>0)throw new DomainException(422,"Disable checkout before withdrawing required delivery configuration. "+string.Join(" ",warnings));
        }
        await tx.CommitAsync(ct);return new{zone.Id,zone.Version};
    }
    private static async Task<object> SaveDiscountAsync(Guid? id,DiscountInput input,HttpContext c,RipplersDbContext db,CancellationToken ct)
    {
        var code=ShoppingValidation.Code(input.Code)??throw new DomainException(400,"A discount code is required.");
        if(!Enum.IsDefined(input.Kind)||input.Value<=0||input.MinimumSubtotal<0||input.Kind==DiscountKind.Percent&&input.Value>100||input.UsageLimit is <=0||input.StartsAt>=input.EndsAt)throw new DomainException(400,"Check the discount amount, dates, minimum subtotal and usage limit.");
        foreach(var amount in new[]{input.Value,input.MinimumSubtotal})if(ShoppingValidation.Money(amount)!=amount)throw new DomainException(400,"Discount values support two decimal places.");
        await using var tx=await db.Database.BeginTransactionAsync(ct);await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(731807)",ct);await db.CommerceSettings.FromSqlRaw("SELECT s.*, s.xmin FROM ripplers.commerce_settings s WHERE key='Checkout' FOR UPDATE").SingleOrDefaultAsync(ct);
        var discount=id.HasValue?await db.CheckoutDiscounts.FromSqlInterpolated($"SELECT d.*, d.xmin FROM ripplers.checkout_discounts d WHERE id={id.Value} FOR UPDATE").SingleOrDefaultAsync(ct)??throw new DomainException(404,"Discount not found."):new CheckoutDiscount();
        if(id.HasValue)AdminCatalogService.CheckVersion(c.Request,discount.Version);else db.CheckoutDiscounts.Add(discount);
        if(input.UsageLimit<discount.Uses)throw new DomainException(409,"Usage limit cannot be lower than existing redemptions.");
        var products=input.ProductIds??[];var categories=input.CategoryIds??[];
        if(products.Length>100||categories.Length>100||products.Distinct().Count()!=products.Length||categories.Distinct().Count()!=categories.Length||await db.Products.CountAsync(p=>products.Contains(p.Id),ct)!=products.Length||await db.Categories.CountAsync(p=>categories.Contains(p.Id),ct)!=categories.Length)throw new DomainException(400,"Select distinct existing eligible products/categories, up to 100 each.");
        await db.CouponProducts.Where(p=>p.DiscountId==discount.Id).ExecuteDeleteAsync(ct);await db.CouponCategories.Where(p=>p.DiscountId==discount.Id).ExecuteDeleteAsync(ct);
        db.CouponProducts.AddRange(products.Select(id=>new TheRipplers.Api.Modules.Engagement.CouponProduct{Discount=discount,ProductId=id}));db.CouponCategories.AddRange(categories.Select(id=>new TheRipplers.Api.Modules.Engagement.CouponCategory{Discount=discount,CategoryId=id}));
        discount.Code=code;discount.Kind=input.Kind;discount.Value=input.Value;discount.MinimumSubtotal=input.MinimumSubtotal;discount.UsageLimit=input.UsageLimit;discount.Enabled=input.Enabled;discount.StartsAt=input.StartsAt?.ToUniversalTime();discount.EndsAt=input.EndsAt?.ToUniversalTime();Audit(db,c,"DiscountConfigured",discount.Id);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return new{discount.Id,discount.Version};
    }
}
