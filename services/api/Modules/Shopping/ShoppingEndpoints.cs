using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using TheRipplers.Api.Domain;
using TheRipplers.Api.Infrastructure;

namespace TheRipplers.Api.Modules.Shopping;

public static class ShoppingEndpoints
{
    public static void MapShoppingEndpoints(this WebApplication app)
    {
        var group=app.MapGroup("/api/v1/shopping").AllowAnonymous().WithTags("Shopping").AddEndpointFilter<ShoppingRequestFilter>().RequireRateLimiting("shopping");
        group.MapPost("/session",(HttpContext c,ShoppingSession session)=>session.StartAsync(c));
        group.MapGet("/cart",(HttpContext c,ShoppingService service)=>service.CartAsync(c));
        group.MapGet("/cart/summary",(HttpContext c,ShoppingService service)=>service.SummaryAsync(c));
        group.MapPut("/cart/items/{id:guid}",(Guid id,QuantityInput input,HttpContext c,ShoppingService service)=>service.SetItemAsync(c,id,input.Quantity));
        group.MapDelete("/cart/items/{id:guid}",(Guid id,HttpContext c,ShoppingService service)=>service.SetItemAsync(c,id,0));
        group.MapGet("/checkout/options",async(ShoppingService service,RipplersDbContext db,CancellationToken ct)=>new
        {
            policy=await service.PolicyAsync(ct:ct),
            provinces=await db.Provinces.AsNoTracking().OrderBy(p=>p.Name).Select(p=>new{p.Id,p.Name}).ToArrayAsync(ct),
            cities=await db.Cities.AsNoTracking().Where(c=>c.Enabled).OrderBy(c=>c.Name).Select(c=>new{c.Id,c.Name,c.ProvinceId,requiresLocality=db.DeliveryLocalities.Any(l=>l.CityId==c.Id)}).ToArrayAsync(ct),
            localities=await db.DeliveryLocalities.AsNoTracking().Where(l=>l.Enabled&&l.City.Enabled).OrderBy(l=>l.Name).Select(l=>new{l.Id,l.CityId,l.Name,l.PostalCode}).ToArrayAsync(ct),
            currency="PKR",country="PK",paymentMethod="Cash on Delivery"
        });
        group.MapPost("/checkout/quote",(QuoteInput input,HttpContext c,ShoppingService service)=>service.QuoteAsync(c,input)).RequireRateLimiting("checkout");
        group.MapPost("/checkout/orders",(PlaceOrderInput input,HttpContext c,ShoppingService service)=>service.PlaceAsync(c,input)).RequireRateLimiting("checkout");
        group.MapGet("/orders/{number}",(string number,HttpContext c,ShoppingService service)=>service.OrderAsync(c,number));
        group.MapGet("/checkout/attempts/{key:guid}",async(Guid key,HttpContext c,ShoppingService service)=>new{order=await service.AttemptAsync(c,key)});
    }

    public static void ResolveShoppingProxy(HttpContext c,IConfiguration config)
    {
        if(!c.Request.Path.StartsWithSegments("/api/v1/shopping"))return;
        var expected=config["Shopping:ProxyKey"];var actual=c.Request.Headers["X-Ripplers-Proxy-Key"].ToString();
        if(expected is not {Length:>=32}||actual.Length!=expected.Length||!CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(actual),Encoding.UTF8.GetBytes(expected)))return;
        c.Items["shopping-proxy"]=true;
        if(IPAddress.TryParse(c.Request.Headers["X-Ripplers-Client-IP"].ToString(),out var ip))c.Items["shopping-ip"]=ip.ToString();
    }
}
