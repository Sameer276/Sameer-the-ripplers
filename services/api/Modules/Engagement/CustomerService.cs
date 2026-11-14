using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TheRipplers.Api.Domain;
using TheRipplers.Api.Infrastructure;
using TheRipplers.Api.Modules.Identity;
using TheRipplers.Api.Modules.Catalog;
using TheRipplers.Api.Modules.Shopping;

namespace TheRipplers.Api.Modules.Engagement;

public sealed record CustomerProfileInput(string Name,string? Phone);
public sealed record RecoveryInput(string Email);
public sealed record ResetInput(string Token,string Password);
public sealed record WishlistInput(string[] Add,string[] Remove);
public sealed record TokenInput(string Token);
public sealed record ReasonInput(string Reason);

public sealed class CustomerService(RipplersDbContext db,UserManager<ApplicationUser> users,ShoppingSession shopping,TimeProvider clock,NotificationService notifications)
{
    public async Task<Customer> RequireAsync(HttpContext c,bool locked=false)
    {
        var auth=await c.AuthenticateAsync(Access.CustomerScheme);if(!auth.Succeeded||auth.Principal?.IsInRole("Customer")!=true)throw new DomainException(401,"Sign in to your customer account.");
        var userId=Guid.Parse(auth.Principal.FindFirstValue(ClaimTypes.NameIdentifier)!);
        return await(locked?db.Customers.FromSqlInterpolated($"SELECT c.*, c.xmin FROM ripplers.customers c WHERE user_id={userId} FOR UPDATE"):db.Customers).SingleOrDefaultAsync(c=>c.UserId==userId,c.RequestAborted)??throw new DomainException(401,"Customer account unavailable.");
    }
    public static string Text(string? value,string name,int max,int min=1,bool multiline=false)
    {var s=value?.Trim();if(s is null||s.Length<min||s.Length>max||s.Any(c=>char.IsControl(c)&&!(multiline&&c is '\n' or '\r' or '\t')))throw new DomainException(400,$"Provide {name}, up to {max} characters.");return s;}
    public static void Audit(RipplersDbContext db,Guid? actor,string action,Guid id,string entity="Customer")=>db.AuditLogs.Add(new AuditLog{ActorId=actor,Action=action,EntityType=entity,EntityId=id,Summary="Authorized action recorded; private payload omitted."});
    public static string Pattern(string? value)=>"%"+(value??"").Replace(@"\",@"\\",StringComparison.Ordinal).Replace("%",@"\%",StringComparison.Ordinal).Replace("_",@"\_",StringComparison.Ordinal)+"%";
    public static string PhonePattern(string? value)
    {if(value is null||!System.Text.RegularExpressions.Regex.IsMatch(value,"^[+0-9 ()-]+$"))return "!not-a-phone!";var digits=new string(value.Where(char.IsAsciiDigit).ToArray());if(digits.StartsWith("0092",StringComparison.Ordinal))digits=digits[4..];else if(digits.StartsWith("92",StringComparison.Ordinal))digits=digits[2..];else if(digits.StartsWith('0'))digits=digits[1..];return digits.Length<3?"!not-a-phone!":Pattern(digits);}
    public async Task<object> ProfileAsync(HttpContext c)
    {var customer=await RequireAsync(c);return new{customer.Id,customer.Name,customer.Email,customer.Phone,version=(long)customer.Version,deletion=await db.AccountDeletionRequests.AsNoTracking().Where(r=>r.CustomerId==customer.Id).OrderByDescending(r=>r.CreatedAt).Select(r=>new{r.Status,r.CreatedAt}).FirstOrDefaultAsync(c.RequestAborted)};}
    public async Task<object> SaveProfileAsync(CustomerProfileInput input,HttpContext c)
    {
        await using var tx=await db.Database.BeginTransactionAsync(c.RequestAborted);var customer=await RequireAsync(c,true);AdminCatalogService.CheckVersion(c.Request,customer.Version);customer.Name=Text(input.Name,"your name",160,2);customer.Phone=string.IsNullOrWhiteSpace(input.Phone)?null:ShoppingValidation.Phone(input.Phone);Audit(db,customer.UserId,"Customer.ProfileUpdated",customer.Id);await db.SaveChangesAsync(c.RequestAborted);await tx.CommitAsync(c.RequestAborted);return await ProfileAsync(c);
    }
    public async Task<object> SaveAddressAsync(Guid id,DeliveryInput input,HttpContext c)
    {
        var d=ShoppingValidation.Delivery(input);var ct=c.RequestAborted;await using var tx=await db.Database.BeginTransactionAsync(ct);var customer=await RequireAsync(c,true);
        if(!await db.Cities.AnyAsync(city=>city.Id==d.CityId&&city.ProvinceId==d.ProvinceId,ct))throw ShoppingValidation.Error("city","Select a city belonging to the chosen province.");
        var address=await db.CustomerAddresses.SingleOrDefaultAsync(a=>a.Id==id,ct);if(address is not null&&address.CustomerId!=customer.Id)throw new DomainException(404,"Address not found.");
        AdminCatalogService.CheckVersion(c.Request,address?.Version??0);
        if(address is null){if(await db.CustomerAddresses.CountAsync(a=>a.CustomerId==customer.Id,ct)>=10)throw new DomainException(400,"You can save up to 10 addresses.");address=new CustomerAddress{Id=id,CustomerId=customer.Id};db.CustomerAddresses.Add(address);}
        address.FullName=d.FullName;address.Phone=d.Phone;address.ProvinceId=d.ProvinceId;address.CityId=d.CityId;address.Locality=d.Locality;address.Street=d.Address;address.PostalCode=d.PostalCode;address.Instructions=d.Instructions;Audit(db,customer.UserId,"Customer.AddressSaved",id);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return new{address.Id,version=(long)address.Version};
    }
    public async Task<object> WishlistAsync(HttpContext c)
    {var customer=await RequireAsync(c);return new{slugs=await db.WishlistEntries.Where(w=>w.CustomerId==customer.Id&&w.Product.Status==PublicationStatus.Active).OrderBy(w=>w.Product.Slug).Select(w=>w.Product.Slug).ToArrayAsync(c.RequestAborted)};}
    public async Task<object> SyncWishlistAsync(WishlistInput input,HttpContext c)
    {
        if(input.Add is null||input.Remove is null||input.Add.Length>48||input.Remove.Length>48||input.Add.Concat(input.Remove).Any(s=>!CatalogQuery.ValidSlug(s)))throw new DomainException(400,"Use up to 48 valid product slugs.");
        var ct=c.RequestAborted;await using var tx=await db.Database.BeginTransactionAsync(ct);var customer=await RequireAsync(c,true);await db.WishlistEntries.Where(w=>w.CustomerId==customer.Id&&input.Remove.Contains(w.Product.Slug)).ExecuteDeleteAsync(ct);
        var have=await db.WishlistEntries.Where(w=>w.CustomerId==customer.Id).Select(w=>w.ProductId).ToArrayAsync(ct);var add=await db.Products.Where(p=>input.Add.Contains(p.Slug)&&p.Status==PublicationStatus.Active&&!have.Contains(p.Id)).Select(p=>p.Id).ToArrayAsync(ct);if(have.Length+add.Length>48)throw new DomainException(400,"A wishlist holds up to 48 products.");db.WishlistEntries.AddRange(add.Select(id=>new WishlistEntry{CustomerId=customer.Id,ProductId=id}));await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return await WishlistAsync(c);
    }
    public IQueryable<CustomerOrder> Owned(Guid customer)=>db.Orders.AsNoTracking().Where(o=>o.CustomerId==customer||db.CustomerOrderLinks.Any(l=>l.OrderId==o.Id&&l.CustomerId==customer));
    public async Task<object> OrdersAsync(HttpContext c,int page)
    {AdminCatalogService.Page(page,20);var customer=await RequireAsync(c);var q=Owned(customer.Id);var count=await q.CountAsync(c.RequestAborted);return new{items=await q.OrderByDescending(o=>o.CreatedAt).ThenBy(o=>o.Id).Skip((page-1)*20).Take(20).Select(o=>new{o.Number,status=o.State.ToString(),paymentStatus=o.PaymentState.ToString(),o.Total,o.CreatedAt}).ToArrayAsync(c.RequestAborted),page,totalItems=count,totalPages=(int)Math.Ceiling(count/20d)};}
    public async Task<object> PublicOrderAsync(CustomerOrder order,CancellationToken ct)
    {
        return new{order.Number,order.CreatedAt,status=order.State.ToString(),paymentStatus=order.PaymentState.ToString(),order.Total,order.Currency,items=await db.OrderItems.AsNoTracking().Where(i=>i.OrderId==order.Id).Select(i=>new{i.Title,i.Options,i.Quantity,i.UnitPrice,i.LineTotal}).ToArrayAsync(ct),shipment=await db.OrderShipments.AsNoTracking().Where(s=>s.OrderId==order.Id).Select(s=>new{s.Courier,s.TrackingNumber,s.ShippedAt}).FirstOrDefaultAsync(ct),timeline=await db.OrderHistory.AsNoTracking().Where(h=>h.OrderId==order.Id).OrderBy(h=>h.CreatedAt).ThenBy(h=>h.Id).Select(h=>new{status=h.State.ToString(),h.CreatedAt}).ToArrayAsync(ct)};
    }
    public async Task<object> ClaimBrowserOrdersAsync(HttpContext c)
    {
        var ct=c.RequestAborted;await using var tx=await db.Database.BeginTransactionAsync(ct);var customer=await RequireAsync(c,true);var cart=await shopping.RequireAsync(c,true);
        if(cart.CustomerId.HasValue&&cart.CustomerId!=customer.Id)throw new DomainException(403,"This cart belongs to another account.");
        if(cart.CustomerId is null)await db.ShoppingCarts.Where(row=>row.Id==cart.Id&&row.CustomerId==null).ExecuteUpdateAsync(s=>s.SetProperty(row=>row.CustomerId,customer.Id),ct);
        var ids=await db.Orders.Where(o=>o.CartId==cart.Id&&o.CustomerId==null&&!db.CustomerOrderLinks.Any(l=>l.OrderId==o.Id)).Select(o=>o.Id).ToArrayAsync(ct);foreach(var id in ids)db.CustomerOrderLinks.Add(new CustomerOrderLink{CustomerId=customer.Id,OrderId=id,CartId=cart.Id});Audit(db,customer.UserId,"Customer.BrowserOrdersClaimed",customer.Id);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return new{linked=ids.Length};
    }
    public async Task RequestRecoveryAsync(RecoveryInput input,HttpContext c)
    {
        var email=Text(input.Email,"an email address",254);if(!new EmailAddressAttribute().IsValid(email))throw new DomainException(400,"Enter a valid email address.");var ct=c.RequestAborted;await using var tx=await db.Database.BeginTransactionAsync(ct);var u=await users.FindByEmailAsync(email);
        if(u is not null&&u.Kind==AccountKind.Customer&&u.IsActive)
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM ripplers.users WHERE id={u.Id} FOR UPDATE",ct);
            if(await db.PasswordRecoveries.CountAsync(r=>r.UserId==u.Id&&r.CreatedAt>clock.GetUtcNow().AddHours(-1),ct)<3)
            {
                var token=Convert.ToHexString(RandomNumberGenerator.GetBytes(32));db.PasswordRecoveries.Add(new PasswordRecovery{UserId=u.Id,TokenHash=ShoppingSession.Hash(token),StampHash=ShoppingSession.Hash(u.SecurityStamp??""),ExpiresAt=clock.GetUtcNow().AddMinutes(30)});
                notifications.Queue(new("PasswordReset",u.Email!,"Reset your The Ripplers password",notifications.PublicOrigin+"/account/reset#token="+token));await db.SaveChangesAsync(ct);
            }
        }
        await tx.CommitAsync(ct);
    }
    public async Task ResetAsync(ResetInput input,HttpContext c)
    {
        var hash=TokenHash(input.Token);if(input.Password is null||input.Password.Length>256)throw new DomainException(400,"Choose a valid password.");var ct=c.RequestAborted;await using var tx=await db.Database.BeginTransactionAsync(ct);
        var request=await db.PasswordRecoveries.FromSqlInterpolated($"SELECT r.*, r.xmin FROM ripplers.password_recovery r WHERE token_hash={hash} FOR UPDATE").SingleOrDefaultAsync(ct);if(request is null||request.UsedAt!=null||request.ExpiresAt<=clock.GetUtcNow())throw new DomainException(400,"This recovery link is invalid or expired.");
        var user=await users.FindByIdAsync(request.UserId.ToString());if(user is null||user.Kind!=AccountKind.Customer||!user.IsActive||ShoppingSession.Hash(user.SecurityStamp??"")!=request.StampHash)throw new DomainException(400,"This recovery link is invalid or expired.");
        var proof=await users.GeneratePasswordResetTokenAsync(user);AuthEndpoints.EnsureIdentity(await users.ResetPasswordAsync(user,proof,input.Password));request.UsedAt=clock.GetUtcNow();Audit(db,user.Id,"Customer.PasswordReset",user.Id);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);await c.SignOutAsync(Access.CustomerScheme);
    }
    public static string TokenHash(string? token){if(token is null||token.Length!=64||!token.All(char.IsAsciiHexDigit))throw new DomainException(400,"This private link is invalid or expired.");return ShoppingSession.Hash(token);}
    public async Task<object> GrantAsync(string number,HttpContext c)
    {
        var ct=c.RequestAborted;await using var tx=await db.Database.BeginTransactionAsync(ct);var cart=await shopping.RequireAsync(c,true);var order=await db.Orders.AsNoTracking().SingleOrDefaultAsync(o=>o.Number==number&&(o.CartId==cart.Id||cart.CustomerId!=null&&(o.CustomerId==cart.CustomerId||db.CustomerOrderLinks.Any(l=>l.OrderId==o.Id&&l.CustomerId==cart.CustomerId))),ct)??throw new DomainException(404,"Order not found in this private session.");
        var token=Convert.ToHexString(RandomNumberGenerator.GetBytes(32));var grant=await db.OrderTrackingGrants.SingleOrDefaultAsync(g=>g.OrderId==order.Id,ct);if(grant is null){grant=new OrderTrackingGrant{OrderId=order.Id};db.OrderTrackingGrants.Add(grant);}grant.TokenHash=ShoppingSession.Hash(token);grant.ExpiresAt=clock.GetUtcNow().AddDays(7);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return new{url=notifications.PublicOrigin+"/track#token="+token,grant.ExpiresAt};
    }
}
