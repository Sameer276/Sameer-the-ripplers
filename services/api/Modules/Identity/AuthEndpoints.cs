using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TheRipplers.Api.Domain;
using TheRipplers.Api.Infrastructure;

namespace TheRipplers.Api.Modules.Identity;

public sealed record LoginRequest([property: Required, EmailAddress, MaxLength(254)] string Email,
    [property: Required, MinLength(1), MaxLength(256)] string Password);
public sealed record RegisterRequest([property: Required, MaxLength(160)] string Name,
    [property: Required, EmailAddress, MaxLength(254)] string Email,
    [property: Required, MinLength(14), MaxLength(256)] string Password);

public static class AuthEndpoints
{
    public static void MapIdentityEndpoints(this WebApplication app)
    {
        var auth = app.MapGroup("/api/v1/auth").WithTags("Identity").AddEndpointFilter<HttpsFilter>();
        foreach (var audience in new[] { "admin", "customer" })
        {
            var kind = audience == "admin" ? AccountKind.Staff : AccountKind.Customer;
            var scheme = audience == "admin" ? Access.AdminScheme : Access.CustomerScheme;
            auth.MapGet($"/{audience}/csrf", async (HttpContext context, IAntiforgery antiforgery) =>
            {
                var authentication = await context.AuthenticateAsync(scheme);
                context.User = authentication.Principal ?? new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity());
                return Results.Ok(new { token = antiforgery.GetAndStoreTokens(context).RequestToken });
            }).AllowAnonymous();
            auth.MapPost($"/{audience}/login", (LoginRequest request, HttpContext context, UserManager<ApplicationUser> users,
                SignInManager<ApplicationUser> signIn, IUserClaimsPrincipalFactory<ApplicationUser> principals,
                RipplersDbContext db, UnknownPasswordCheck unknown, TimeProvider clock) =>
                    LoginAsync(request, context, users, signIn, principals, db, unknown, clock, kind, scheme))
                .AllowAnonymous().RequireRateLimiting("login").AddEndpointFilter<CsrfFilter>().AddEndpointFilter<ValidateInputFilter>();
            auth.MapGet($"/{audience}/me", async (HttpContext context, UserManager<ApplicationUser> users) =>
            {
                var user = (await users.GetUserAsync(context.User))!;
                var ticket = await context.AuthenticateAsync(scheme);
                return Results.Ok(new { user.Id, user.Email, roles = await users.GetRolesAsync(user), accountKind = user.Kind.ToString(), expiresAt = ticket.Properties?.ExpiresUtc });
            }).RequireAuthorization(audience == "admin" ? Access.StaffPolicy : Access.CustomerPolicy);
            auth.MapPost($"/{audience}/logout", async (HttpContext context, UserManager<ApplicationUser> users, RipplersDbContext db) =>
            {
                var user = (await users.GetUserAsync(context.User))!;
                await using var transaction = await db.Database.BeginTransactionAsync(context.RequestAborted);
                EnsureIdentity(await users.UpdateSecurityStampAsync(user));
                AddAudit(db, user.Id, "Identity.Logout", context.TraceIdentifier);
                await db.SaveChangesAsync(context.RequestAborted);
                await transaction.CommitAsync(context.RequestAborted);
                await context.SignOutAsync(scheme);
                return Results.NoContent();
            }).RequireAuthorization(audience == "admin" ? Access.StaffPolicy : Access.CustomerPolicy).AddEndpointFilter<CsrfFilter>();
        }
        auth.MapPost("/customer/register", async (RegisterRequest request, RipplersDbContext db, UserManager<ApplicationUser> users, HttpContext context) =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(context.RequestAborted);
            var user = new ApplicationUser { Id = Guid.NewGuid(), UserName = request.Email.Trim(), Email = request.Email.Trim(), Kind = AccountKind.Customer };
            EnsureIdentity(await users.CreateAsync(user, request.Password));
            EnsureIdentity(await users.AddToRoleAsync(user, "Customer"));
            var customer = new Customer { UserId = user.Id, Name = request.Name.Trim(), Email = user.Email };
            db.Customers.Add(customer);
            AddAudit(db, user.Id, "Identity.CustomerRegistered", context.TraceIdentifier);
            await db.SaveChangesAsync(context.RequestAborted);
            await transaction.CommitAsync(context.RequestAborted);
            return Results.Created("/api/v1/auth/customer/me", new { user.Id });
        }).AllowAnonymous().RequireRateLimiting("registration").AddEndpointFilter<CsrfFilter>().AddEndpointFilter<ValidateInputFilter>();
    }

    private static async Task<IResult> LoginAsync(LoginRequest request, HttpContext context, UserManager<ApplicationUser> users,
        SignInManager<ApplicationUser> signIn, IUserClaimsPrincipalFactory<ApplicationUser> principals, RipplersDbContext db,
        UnknownPasswordCheck unknown, TimeProvider clock, AccountKind kind, string scheme)
    {
        var user = await users.FindByEmailAsync(request.Email.Trim());
        if (user is null || !user.IsActive || user.Kind != kind)
        {
            unknown.Verify(request.Password);
            return Results.Problem(statusCode: 401, title: "Invalid credentials or account unavailable.");
        }
        var result = await signIn.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: true);
        var roles = await users.GetRolesAsync(user);
        // Never bypass an enabled second factor. Enrollment/challenge UI is not part of Phase 2.
        if (!result.Succeeded || user.TwoFactorEnabled || (kind == AccountKind.Staff && !roles.Any(Access.StaffRoles.Contains)))
            return Results.Problem(statusCode: 401, title: "Invalid credentials or account unavailable.");
        AddAudit(db, user.Id, "Identity.Login", context.TraceIdentifier);
        await db.SaveChangesAsync(context.RequestAborted);
        await context.SignInAsync(scheme, await principals.CreateAsync(user), new AuthenticationProperties
        {
            IsPersistent = false, AllowRefresh = false, IssuedUtc = clock.GetUtcNow(),
            ExpiresUtc = clock.GetUtcNow().AddHours(kind == AccountKind.Staff ? 2 : 8)
        });
        return Results.Ok(new { user.Id, roles, accountKind = kind.ToString() });
    }

    internal static void EnsureIdentity(IdentityResult result)
    {
        if (!result.Succeeded) throw new InputException(new() { ["account"] = result.Errors.Select(error => error.Code.StartsWith("Duplicate", StringComparison.Ordinal) ? "Account could not be created with these details." : error.Description).ToArray() });
    }
    internal static void AddAudit(RipplersDbContext db, Guid actorId, string action, string? traceId = null) => db.AuditLogs.Add(new AuditLog
    { ActorId = actorId, EntityType = "User", EntityId = actorId, Action = action, TraceId = traceId, Summary = action });
}

internal sealed class HttpsFilter : IEndpointFilter
{
    public ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next) =>
        context.HttpContext.Request.IsHttps ? next(context) : ValueTask.FromResult<object?>(Results.Problem(statusCode: 400, title: "Identity endpoints require HTTPS."));
}
internal sealed class CsrfFilter(IAntiforgery antiforgery) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        if (context.HttpContext.GetEndpoint()?.Metadata.GetMetadata<Microsoft.AspNetCore.Authorization.IAllowAnonymous>() is not null)
        {
            var scheme = context.HttpContext.Request.Path.StartsWithSegments("/api/v1/auth/customer") ? Access.CustomerScheme : Access.AdminScheme;
            var authentication = await context.HttpContext.AuthenticateAsync(scheme);
            context.HttpContext.User = authentication.Principal ?? new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity());
        }
        await antiforgery.ValidateRequestAsync(context.HttpContext);
        return await next(context);
    }
}
internal sealed class ValidateInputFilter : IEndpointFilter
{
    public ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        foreach (var argument in context.Arguments.Where(argument => argument is LoginRequest or RegisterRequest)) InputValidation.Validate(argument!);
        return next(context);
    }
}

internal sealed class UnsafeCsrfFilter(IAntiforgery antiforgery) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var method = context.HttpContext.Request.Method;
        if (!HttpMethods.IsGet(method) && !HttpMethods.IsHead(method) && !HttpMethods.IsOptions(method))
            await antiforgery.ValidateRequestAsync(context.HttpContext);
        return await next(context);
    }
}
