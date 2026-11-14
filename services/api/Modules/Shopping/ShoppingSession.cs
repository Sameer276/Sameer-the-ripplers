using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using TheRipplers.Api.Domain;
using TheRipplers.Api.Infrastructure;
using TheRipplers.Api.Modules.Identity;

namespace TheRipplers.Api.Modules.Shopping;

public sealed class ShoppingSession(RipplersDbContext db, TimeProvider clock, IDataProtectionProvider protection, IWebHostEnvironment environment)
{
    private readonly IDataProtector csrf=protection.CreateProtector("Ripplers.Shopping.Csrf.v1");
    private bool Local=>environment.IsDevelopment()||environment.IsEnvironment("Testing");
    private string CookieName=>Local?"ripplers-cart-dev":"__Host-ripplers-cart";
    public static string Hash(string value)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    private async Task<Guid?> CustomerAsync(HttpContext c)
    {
        var auth=await c.AuthenticateAsync(Access.CustomerScheme);
        if(!auth.Succeeded||auth.Principal?.IsInRole("Customer")!=true||auth.Principal.FindFirstValue("account_kind")!="Customer")return null;
        var user=auth.Principal!.FindFirstValue(ClaimTypes.NameIdentifier);return await db.Customers.Where(customer=>customer.UserId==Guid.Parse(user!)).Select(customer=>(Guid?)customer.Id).SingleOrDefaultAsync(c.RequestAborted);
    }
    public async Task<ShoppingCart> RequireAsync(HttpContext c,bool lockRow=false)
    {
        var token=c.Request.Cookies[CookieName];if(token is null||token.Length!=64||!token.All(char.IsAsciiHexDigit))throw new DomainException(410,"Your cart session expired. Reopen your shopping bag to start again.");
        var hash=Hash(token);var query=lockRow?db.ShoppingCarts.FromSqlInterpolated($"SELECT c.*, c.xmin FROM ripplers.shopping_carts c WHERE token_hash = {hash} FOR UPDATE"):db.ShoppingCarts.AsQueryable();
        var cart=await query.AsNoTracking().SingleOrDefaultAsync(cart=>cart.TokenHash==hash,c.RequestAborted);
        if(cart is null||cart.ExpiresAt<=clock.GetUtcNow())throw new DomainException(410,"Your cart expired. Reopen your shopping bag to start again.");
        if(cart.CustomerId.HasValue&&cart.CustomerId!=await CustomerAsync(c))throw new DomainException(401,"Sign in to the customer account that owns this cart, or start a new guest session.");
        return cart;
    }
    public async Task<object> StartAsync(HttpContext c)
    {
        ShoppingCart? cart=null;var hadCookie=c.Request.Cookies.ContainsKey(CookieName);
        try{cart=await RequireAsync(c);}catch(DomainException e)when(e.Status is 410 or 401){}
        var reset=hadCookie&&cart is null;var customer=await CustomerAsync(c);
        if(cart is null)
        {
            var token=Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            var policyValue=await db.CommerceSettings.AsNoTracking().Where(s=>s.Key==ShoppingService.PolicyKey).Select(s=>s.Value).SingleOrDefaultAsync(c.RequestAborted);
            var days=Math.Clamp(CheckoutPolicy.Read(policyValue).CartDays,1,90);
            cart=new ShoppingCart{TokenHash=Hash(token),CustomerId=customer,ExpiresAt=clock.GetUtcNow().AddDays(days)};
            db.ShoppingCarts.Add(cart);await db.SaveChangesAsync(c.RequestAborted);
            c.Response.Cookies.Append(CookieName,token,new CookieOptions{HttpOnly=true,Secure=!Local,SameSite=SameSiteMode.Strict,Path="/",Expires=cart.ExpiresAt,IsEssential=true});
        }
        else if(!cart.CustomerId.HasValue&&customer.HasValue)
        {
            await db.ShoppingCarts.Where(row=>row.Id==cart.Id&&row.CustomerId==null).ExecuteUpdateAsync(s=>s.SetProperty(row=>row.CustomerId,customer),c.RequestAborted);
            cart=await RequireAsync(c);
        }
        var proof=csrf.Protect(cart.Id.ToString("N")+"|"+cart.TokenHash+"|"+clock.GetUtcNow().AddHours(2).UtcTicks);
        return new{csrfToken=proof,expiresAt=cart.ExpiresAt,cartReset=reset};
    }
    public async Task ValidateCsrfAsync(HttpContext c)
    {
        var cart=await RequireAsync(c);
        try
        {
            var parts=csrf.Unprotect(c.Request.Headers["X-Cart-CSRF"].ToString()).Split('|');
            if(parts.Length!=3||parts[0]!=cart.Id.ToString("N")||parts[1]!=cart.TokenHash||!long.TryParse(parts[2],out var ticks)||ticks<=clock.GetUtcNow().UtcTicks)throw new CryptographicException();
        }
        catch(Exception e)when(e is CryptographicException or FormatException){throw new DomainException(400,"A valid cart CSRF token is required. Reopen your bag and retry.");}
    }
}

public sealed class ShoppingRequestFilter(IWebHostEnvironment environment,IConfiguration configuration,ShoppingSession session):IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext ctx,EndpointFilterDelegate next)
    {
        var c=ctx.HttpContext;var local=environment.IsDevelopment()||environment.IsEnvironment("Testing");
        if(!local&&!c.Request.IsHttps&&c.Items["shopping-proxy"] is not true)throw new DomainException(400,"Shopping requires HTTPS.");
        c.Response.Headers.CacheControl="no-store";
        if(c.Request.Method is not ("GET" or "HEAD"))
        {
            var origin=c.Request.Headers.Origin.ToString();var configured=configuration["Shopping:PublicOrigin"];
            string[] localOrigins=["http://localhost:4200","http://127.0.0.1:4200","http://localhost:4300","http://127.0.0.1:4300","https://localhost:7080","https://localhost:7443","https://localhost"];
            if(c.Request.Headers["X-Ripplers-Client"]!="storefront"||!(origin==configured&&Uri.TryCreate(configured,UriKind.Absolute,out var u)&&u.Scheme=="https"||local&&localOrigins.Contains(origin)))throw new DomainException(403,"Shopping requests must originate from the configured storefront.");
            if(c.Request.ContentLength>16384)throw new DomainException(400,"The shopping request is too large.");
            if(!c.Request.Path.Equals("/api/v1/shopping/session"))await session.ValidateCsrfAsync(c);
        }
        return await next(ctx);
    }
}
