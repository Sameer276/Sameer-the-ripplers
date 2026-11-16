using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TheRipplers.Api.Domain;
using TheRipplers.Api.Infrastructure;
using TheRipplers.Api.Modules.Catalog;
using TheRipplers.Api.Modules.Inventory;

namespace TheRipplers.Api.Modules.Shopping;

public sealed class ShoppingService(RipplersDbContext db,ShoppingSession sessions,InventoryService inventory,CatalogMedia media,TimeProvider clock,IConfiguration configuration,NationalShippingService nationalShipping)
{
    public const string PolicyKey="Checkout";
    public async Task<CheckoutPolicy> PolicyAsync(bool locked=false,CancellationToken ct=default)
    {
        var setting=locked?await db.CommerceSettings.FromSqlRaw("SELECT s.*, s.xmin FROM ripplers.commerce_settings s WHERE key = 'Checkout' FOR SHARE").AsNoTracking().SingleOrDefaultAsync(ct):await db.CommerceSettings.AsNoTracking().SingleOrDefaultAsync(s=>s.Key==PolicyKey,ct);
        var policy=CheckoutPolicy.Read(setting?.Value);return configuration.GetValue("Checkout:ActivationApproved",false)?policy:policy with{Enabled=false};
    }
    private static void Enabled(CheckoutPolicy policy)
    {
        if(!policy.Enabled||policy.PendingConfirmationMinutes is null or <1 or >10080)throw new DomainException(422,"Checkout is not configured yet. Delivery rates and a pending-confirmation window must be approved by the store owner.");
    }
    public async Task<CartDto> CartAsync(HttpContext c)=>await ReadCartAsync(await sessions.RequireAsync(c),c.RequestAborted);
    public async Task<object> SummaryAsync(HttpContext c)
    {
        try{var cart=await sessions.RequireAsync(c);return new{itemCount=await db.CartItems.Where(i=>i.CartId==cart.Id).SumAsync(i=>(int?)i.Quantity,c.RequestAborted)??0,hasSession=true};}
        catch(DomainException e)when(e.Status is 410 or 401){return new{itemCount=0,hasSession=false};}
    }
    private async Task<CartDto> ReadCartAsync(ShoppingCart cart,CancellationToken ct)
    {
        var lines=await db.CartItems.AsNoTracking().Where(i=>i.CartId==cart.Id).Include(i=>i.Variant).ThenInclude(v=>v.Product)
            .Include(i=>i.Variant).ThenInclude(v=>v.OptionValues).ThenInclude(l=>l.OptionValue).ThenInclude(v=>v.Option).AsSplitQuery().OrderBy(i=>i.VariantId).ToArrayAsync(ct);
        var ids=lines.Select(i=>i.VariantId).ToArray();var productIds=lines.Select(i=>i.Variant.ProductId).ToArray();
        var available=await db.InventoryBalances.Where(b=>ids.Contains(b.VariantId)&&b.Location.Enabled).GroupBy(b=>b.VariantId).Select(g=>new{Id=g.Key,Available=g.Sum(b=>(long)b.OnHand-b.Reserved)}).ToDictionaryAsync(b=>b.Id,b=>b.Available,ct);
        var images=await CatalogMedia.Candidates(db.ProductMedia.AsNoTracking().Where(m=>productIds.Contains(m.ProductId)&&m.Product.Status==PublicationStatus.Active)).OrderBy(m=>m.SortOrder).ThenBy(m=>m.Id).Select(m=>new{m.ProductId,Image=new MediaRow{Id=m.Id,Key=m.ObjectKey,Type=m.ContentType,Alt=m.AltText,Width=m.Width,Height=m.Height,Sources=m.Sources.Select(s=>new MediaSourceRow(s.ObjectKey,s.ContentType,s.Width,s.Height)).ToList()}}).AsSplitQuery().ToArrayAsync(ct);
        var imageMap=images.GroupBy(i=>i.ProductId).ToDictionary(g=>g.Key,g=>g.Select(i=>media.Public(i.Image)).OfType<CatalogMediaDto>().FirstOrDefault());
        var items=lines.Select(i=>
        {
            var v=i.Variant;var stock=available.GetValueOrDefault(v.Id);var unavailable=v.Product.Status!=PublicationStatus.Active||v.ArchivedAt!=null?"This product is no longer available.":!v.TrackInventory?"Stock tracking must be configured before this item can be ordered.":v.Price<=0?"This item has no valid selling price.":v.Physical&&v.WeightKg==null?"Shipping weight is not configured for this item.":stock<i.Quantity?"Not enough stock for the requested quantity.":null;
            var image=imageMap.GetValueOrDefault(v.ProductId);var thumbnail=image?.Sources.OrderBy(s=>Math.Abs(s.Width-320)).FirstOrDefault()?.Url;
            var options=string.Join(" / ",v.OptionValues.OrderBy(l=>l.OptionValue.Option.SortOrder).Select(l=>l.OptionValue.Option.Name+": "+l.OptionValue.Label));if(options.Length==0)options="Default variant";
            return new CartLineDto(v.Id,v.Product.Title,v.Product.Slug,options,i.Quantity,v.Price,ShoppingValidation.Money(v.Price*i.Quantity),i.SeenPrice!=v.Price,stock,unavailable,thumbnail);
        }).ToArray();
        return new(cart.Version,cart.ExpiresAt,items,items.Sum(i=>i.Quantity),ShoppingValidation.Money(items.Sum(i=>i.LineTotal)),items.Length>0&&items.All(i=>i.Unavailable==null));
    }
    public async Task<CartDto> SetItemAsync(HttpContext c,Guid variantId,int quantity)
    {
        if(quantity is <0 or >99)throw new DomainException(400,"Use a quantity from 1 to 99, or remove the item.");
        var ct=c.RequestAborted;await using var tx=await db.Database.BeginTransactionAsync(ct);var cart=await sessions.RequireAsync(c,true);
        AdminCatalogService.CheckVersion(c.Request,(uint)cart.Version);
        var item=await db.CartItems.SingleOrDefaultAsync(i=>i.CartId==cart.Id&&i.VariantId==variantId,ct);
        if(quantity==0){if(item is not null)db.CartItems.Remove(item);}
        else
        {
            var variant=await db.ProductVariants.AsNoTracking().Where(v=>v.Id==variantId&&v.ArchivedAt==null&&v.Product.Status==PublicationStatus.Active&&v.TrackInventory&&v.Price>0&&(!v.Physical||v.WeightKg!=null)).SingleOrDefaultAsync(ct)??throw new DomainException(409,"This variant is not available for purchase.");
            var stock=await db.InventoryBalances.Where(b=>b.VariantId==variantId&&b.Location.Enabled).SumAsync(b=>(long?)(b.OnHand-b.Reserved),ct)??0;
            if(stock<quantity)throw new DomainException(409,"Not enough stock for that quantity. Review current availability.");
            if(item is null){if(await db.CartItems.CountAsync(i=>i.CartId==cart.Id,ct)>=50)throw new DomainException(400,"A cart supports up to 50 different variants.");item=new CartItem{CartId=cart.Id,VariantId=variantId,SeenPrice=variant.Price};db.CartItems.Add(item);}item.Quantity=quantity;
        }
        await db.SaveChangesAsync(ct);await TouchCartAsync(cart.Id,ct);await tx.CommitAsync(ct);
        return await CartAsync(c);
    }
    private Task<int> TouchCartAsync(Guid id,CancellationToken ct)=>db.ShoppingCarts.Where(c=>c.Id==id).ExecuteUpdateAsync(s=>s.SetProperty(c=>c.UpdatedAt,clock.GetUtcNow()),ct);
    private async Task<ShippingRate> RateAsync(DeliveryInput d,CancellationToken ct)
    {
        if(!await db.Cities.AnyAsync(city=>city.Id==d.CityId&&city.ProvinceId==d.ProvinceId&&city.Enabled,ct))throw ShoppingValidation.Error("city","Choose a city belonging to the selected province.");
        return await db.ShippingRates.AsNoTracking().SingleOrDefaultAsync(r=>r.CourierId==null&&r.Enabled&&r.Zone.Enabled&&r.Zone.Cities.Any(c=>c.CityId==d.CityId),ct)??throw new DomainException(422,"Delivery is not configured for this city. No order has been placed and no shipping fee has been assumed.");
    }
    private async Task<CheckoutDiscount?> DiscountAsync(string? code,bool locked,CancellationToken ct)
    {
        if(code is null)return null;
        var discount=locked?await db.CheckoutDiscounts.FromSqlInterpolated($"SELECT d.*, d.xmin FROM ripplers.checkout_discounts d WHERE code = {code} FOR UPDATE").AsNoTracking().SingleOrDefaultAsync(ct):await db.CheckoutDiscounts.AsNoTracking().SingleOrDefaultAsync(d=>d.Code==code,ct);
        if(discount is null||!discount.Enabled||discount.StartsAt>clock.GetUtcNow()||discount.EndsAt<=clock.GetUtcNow()||discount.UsageLimit.HasValue&&discount.Uses>=discount.UsageLimit)throw new DomainException(422,"This discount code is not currently eligible.");
        return discount;
    }
    private sealed record Calculation(CartDto Cart,ShippingRate Rate,CheckoutDiscount? Discount,decimal DiscountAmount,decimal Shipping,decimal Cod,decimal Total,string Fingerprint,ShippingDecision? ShippingDecision=null);
    private async Task<Calculation> CalculateAsync(ShoppingCart cart,DeliveryInput d,string? code,CheckoutPolicy policy,bool locked,CancellationToken ct)
    {
        Enabled(policy);var discount=await DiscountAsync(code,locked,ct);var profile=await nationalShipping.ProfileAsync(ct);var view=await ReadCartAsync(cart,ct);
        if(!view.CanCheckout)throw new DomainException(409,"Your cart is empty or contains unavailable quantities. Review it before checkout.");
        var eligible=view.Subtotal;
        if(discount is not null)
        {
            var products=await db.CouponProducts.Where(p=>p.DiscountId==discount.Id).Select(p=>p.ProductId).ToArrayAsync(ct);var categories=await db.CouponCategories.Where(p=>p.DiscountId==discount.Id).Select(p=>p.CategoryId).ToArrayAsync(ct);
            if(products.Length>0||categories.Length>0){var ids=view.Items.Select(i=>i.VariantId).ToArray();var allowed=await db.ProductVariants.Where(v=>ids.Contains(v.Id)&&(products.Contains(v.ProductId)||db.ProductCategories.Any(pc=>pc.ProductId==v.ProductId&&categories.Contains(pc.CategoryId)))).Select(v=>v.Id).ToArrayAsync(ct);eligible=view.Items.Where(i=>allowed.Contains(i.VariantId)).Sum(i=>i.LineTotal);}
            if(eligible<=0||eligible<discount.MinimumSubtotal)throw new DomainException(422,"Eligible items do not meet this coupon's scope or minimum subtotal.");
        }
        var reduction=discount is null?0:Math.Min(eligible,ShoppingValidation.Money(discount.Kind==DiscountKind.Percent?eligible*discount.Value/100:discount.Value));
        var afterDiscount=view.Subtotal-reduction;
        var decision=profile is null?null:await nationalShipping.ResolveAsync(cart.Id,d,afterDiscount,ct);
        var rate=decision is null?await RateAsync(d,ct):await db.ShippingRates.AsNoTracking().SingleAsync(r=>r.Id==decision.RateId,ct);
        var shipping=decision?.ShippingFee??(rate.FreeShippingThreshold.HasValue&&afterDiscount>=rate.FreeShippingThreshold?0:rate.ShippingFee);
        var cod=decision?.CodFee??rate.CodFee;
        var total=ShoppingValidation.Money(afterDiscount+shipping+cod);
        var fingerprint=ShoppingSession.Hash(JsonSerializer.Serialize(new{cart.Id,cart.Version,Delivery=d,Code=code,Items=view.Items.Select(i=>new{i.VariantId,i.Title,i.Options,i.Quantity,i.UnitPrice}),Subtotal=view.Subtotal,Discount=reduction,Rate=rate.Id,Shipping=shipping,Cod=cod,ShippingConfiguration=decision?.ConfigurationToken,Weight=decision?.WeightGrams,Total=total,policy.PendingConfirmationMinutes}));
        return new(view,rate,discount,reduction,shipping,cod,total,fingerprint,decision);
    }
    public async Task<QuoteDto> QuoteAsync(HttpContext c,QuoteInput input)
    {
        var d=ShoppingValidation.Delivery(input.Delivery);var code=ShoppingValidation.Code(input.DiscountCode);var ct=c.RequestAborted;var cart=await sessions.RequireAsync(c);var policy=await PolicyAsync(ct:ct);
        var calculation=await CalculateAsync(cart,d,code,policy,false,ct);var quote=new CheckoutQuote{CartId=cart.Id,Fingerprint=calculation.Fingerprint,ExpiresAt=clock.GetUtcNow().AddMinutes(Math.Clamp(policy.QuoteMinutes,1,30))};db.CheckoutQuotes.Add(quote);await db.SaveChangesAsync(ct);
        return new(quote.Id,quote.ExpiresAt,calculation.Cart,calculation.DiscountAmount,calculation.Shipping,calculation.Cod,calculation.Total,"PKR","Cash on Delivery",Math.Clamp(configuration.GetValue("Shopping:MinimumReviewSeconds",2),0,30),calculation.ShippingDecision is {} sd?new{sd.Courier,sd.Service,sd.WeightGrams,sd.MinimumDays,sd.MaximumDays}:null);
    }
    public async Task<OrderDto> PlaceAsync(HttpContext c,PlaceOrderInput input)
    {
        if(!string.IsNullOrEmpty(input.Website))throw new DomainException(400,"The order request could not be accepted.");
        if(!Guid.TryParse(c.Request.Headers["Idempotency-Key"],out var key)||key==Guid.Empty)throw new DomainException(400,"A UUID Idempotency-Key is required for order placement.");
        var d=ShoppingValidation.Delivery(input.Delivery);var code=ShoppingValidation.Code(input.DiscountCode);var ct=c.RequestAborted;
        var hash=ShoppingSession.Hash(JsonSerializer.Serialize(new{input.QuoteId,Delivery=d,Code=code}));
        await using var tx=await db.Database.BeginTransactionAsync(ct);var cart=await sessions.RequireAsync(c,true);
        var prior=await db.Orders.AsNoTracking().SingleOrDefaultAsync(o=>o.CartId==cart.Id&&o.IdempotencyKey==key,ct);
        if(prior is not null){if(prior.RequestHash!=hash)throw new DomainException(409,"This order key was already used for a different request.");return await OrderViewAsync(prior,ct);}
        var quote=await db.CheckoutQuotes.AsNoTracking().SingleOrDefaultAsync(q=>q.Id==input.QuoteId&&q.CartId==cart.Id,ct)??throw new DomainException(409,"Review a delivery quote before placing the order.");
        if(quote.ExpiresAt<=clock.GetUtcNow())throw new DomainException(409,"Your quote expired. Review current prices and delivery charges again.");
        if((clock.GetUtcNow()-quote.CreatedAt).TotalSeconds<Math.Clamp(configuration.GetValue("Shopping:MinimumReviewSeconds",2),0,30))throw new DomainException(429,"Review your final amount before confirming Cash on Delivery.");
        var phoneHash=ShoppingSession.Hash(d.Phone);var phoneLock=BinaryPrimitives.ReadInt64BigEndian(SHA256.HashData(Encoding.UTF8.GetBytes("checkout-phone|"+phoneHash)));
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({phoneLock})",ct);
        var since=clock.GetUtcNow().AddHours(-1);var limit=Math.Clamp(configuration.GetValue("Shopping:OrdersPerPhoneHour",3),1,100);
        if(await db.Orders.CountAsync(o=>o.PhoneHash==phoneHash&&o.CreatedAt>since,ct)>=limit||await db.Orders.CountAsync(o=>o.CartId==cart.Id&&o.CreatedAt>since,ct)>=limit)throw new DomainException(429,"Too many recent order attempts. Please try again later.");
        var policy=await PolicyAsync(true,ct);Enabled(policy);
        // Configuration writers lock the same settings row; discount redemption is
        // serialized before taking product/stock locks, as on cancellation.
        var discount=await DiscountAsync(code,true,ct);
        var variantIds=await db.CartItems.Where(i=>i.CartId==cart.Id).Select(i=>i.VariantId).ToArrayAsync(ct);
        await inventory.LockPurchasableVariantsAsync(variantIds,ct);
        var calculation=await CalculateAsync(cart,d,code,policy,true,ct);
        if(calculation.Fingerprint!=quote.Fingerprint)throw new DomainException(409,"Prices, cart contents or delivery charges changed. Review a new quote before confirming.");
        var reservationId=Guid.NewGuid();
        await inventory.ReserveAvailableAsync(reservationId,calculation.Cart.Items.Select(i=>new VariantQuantity(i.VariantId,i.Quantity)).ToArray(),clock.GetUtcNow().AddMinutes(policy.PendingConfirmationMinutes!.Value),ct);
        if(discount is not null)await db.CheckoutDiscounts.Where(row=>row.Id==discount.Id).ExecuteUpdateAsync(s=>s.SetProperty(row=>row.Uses,row=>row.Uses+1).SetProperty(row=>row.UpdatedAt,clock.GetUtcNow()),ct);
        var city=await db.Cities.AsNoTracking().Include(city=>city.Province).SingleAsync(city=>city.Id==d.CityId,ct);
        var order=new CustomerOrder{CartId=cart.Id,CustomerId=cart.CustomerId,ReservationId=reservationId,ShippingRateId=calculation.Rate.Id,DiscountId=discount?.Id,IdempotencyKey=key,RequestHash=hash,PhoneHash=phoneHash,DeliverySnapshot=JsonSerializer.Serialize(new{Details=d,Province=city.Province.Name,City=city.Name,Shipping=calculation.ShippingDecision}),Subtotal=calculation.Cart.Subtotal,DiscountAmount=calculation.DiscountAmount,ShippingFee=calculation.Shipping,CodFee=calculation.Cod,Total=calculation.Total};
        order.Items.AddRange(calculation.Cart.Items.Select(i=>new OrderItem{VariantId=i.VariantId,Title=i.Title,Options=i.Options,Quantity=i.Quantity,UnitPrice=i.UnitPrice,LineTotal=i.LineTotal}));
        db.Orders.Add(order);db.OrderHistory.Add(new OrderStatusHistory{OrderId=order.Id,State=OrderState.PendingConfirmation,Reason="Customer confirmed Cash on Delivery; payment remains uncollected."});
        db.OutboxMessages.Add(new OutboxMessage{Type="Order.Placed",Payload=JsonSerializer.Serialize(new{order.Id})});
        await db.CartItems.Where(i=>i.CartId==cart.Id).ExecuteDeleteAsync(ct);await TouchCartAsync(cart.Id,ct);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
        return await OrderViewAsync(await db.Orders.AsNoTracking().SingleAsync(o=>o.Id==order.Id,ct),ct);
    }
    public async Task<OrderDto> OrderAsync(HttpContext c,string number)
    {
        var cart=await sessions.RequireAsync(c);var order=await db.Orders.AsNoTracking().SingleOrDefaultAsync(o=>o.Number==number&&(o.CartId==cart.Id||cart.CustomerId!=null&&(o.CustomerId==cart.CustomerId||db.CustomerOrderLinks.Any(l=>l.OrderId==o.Id&&l.CustomerId==cart.CustomerId))),c.RequestAborted)??throw new DomainException(404,"Order not found in this customer session.");
        return await OrderViewAsync(order,c.RequestAborted);
    }
    public async Task<OrderDto?> AttemptAsync(HttpContext c,Guid key)
    {
        await using var tx=await db.Database.BeginTransactionAsync(c.RequestAborted);var cart=await sessions.RequireAsync(c,true);
        var order=await db.Orders.AsNoTracking().SingleOrDefaultAsync(o=>o.CartId==cart.Id&&o.IdempotencyKey==key,c.RequestAborted);
        return order is null?null:await OrderViewAsync(order,c.RequestAborted);
    }
    public async Task<OrderDto> OrderViewAsync(CustomerOrder order,CancellationToken ct)
    {
        var items=await db.OrderItems.AsNoTracking().Where(i=>i.OrderId==order.Id).OrderBy(i=>i.Id).Select(i=>new{i.Title,i.Options,i.Quantity,i.UnitPrice,i.LineTotal}).ToArrayAsync(ct);
        var expires=await db.InventoryReservations.Where(r=>r.Id==order.ReservationId).Select(r=>r.State==ReservationState.Active?(DateTimeOffset?)r.ExpiresAt:null).SingleAsync(ct);
        return new(order.Number,order.State.ToString(),order.PaymentState.ToString(),order.Currency,order.Subtotal,order.DiscountAmount,order.ShippingFee,order.CodFee,order.Total,order.CreatedAt,items.Cast<object>().ToArray(),expires);
    }
}
