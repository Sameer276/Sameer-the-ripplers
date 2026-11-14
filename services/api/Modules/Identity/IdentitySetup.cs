using System.Security.Claims;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using TheRipplers.Api.Infrastructure;

namespace TheRipplers.Api.Modules.Identity;

public static class IdentitySetup
{
    public static void AddRipplersIdentity(this WebApplicationBuilder builder)
    {
        var services = builder.Services;
        services.AddIdentityCore<ApplicationUser>(options =>
        {
            options.Password.RequiredLength = 14;
            options.Password.RequireDigit = true;
            options.Password.RequireLowercase = true;
            options.Password.RequireUppercase = true;
            options.Password.RequireNonAlphanumeric = true;
            options.User.RequireUniqueEmail = true;
            options.Lockout.AllowedForNewUsers = true;
            options.Lockout.MaxFailedAccessAttempts = 5;
            options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
        }).AddRoles<IdentityRole<Guid>>().AddEntityFrameworkStores<RipplersDbContext>().AddSignInManager().AddDefaultTokenProviders();
        services.Configure<PasswordHasherOptions>(options => options.IterationCount = 600_000);
        services.AddScoped<IUserClaimsPrincipalFactory<ApplicationUser>, AccountPrincipalFactory>();
        services.AddScoped<AdminProvisioner>();
        services.AddSingleton<UnknownPasswordCheck>();
        services.AddAuthentication(options => options.DefaultScheme = Access.AdminScheme)
            .AddCookie(Access.AdminScheme, options => ConfigureCookie(options, "__Host-ripplers-admin", AccountKind.Staff, TimeSpan.FromHours(2)))
            .AddCookie(Access.CustomerScheme, options => ConfigureCookie(options, "__Host-ripplers-customer", AccountKind.Customer, TimeSpan.FromHours(8)));
        services.AddAuthorization(options =>
        {
            options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();
            options.AddPolicy(Access.Admin, policy => policy.AddAuthenticationSchemes(Access.AdminScheme).RequireAuthenticatedUser().RequireRole("Admin").RequireClaim("account_kind", "Staff"));
            options.AddPolicy(Access.StaffPolicy, policy => policy.AddAuthenticationSchemes(Access.AdminScheme).RequireAuthenticatedUser().RequireRole(Access.StaffRoles).RequireClaim("account_kind", "Staff"));
            options.AddPolicy(Access.CustomerPolicy, policy => policy.AddAuthenticationSchemes(Access.CustomerScheme).RequireAuthenticatedUser().RequireRole("Customer").RequireClaim("account_kind", "Customer"));
            options.AddPolicy("CatalogWrite", policy => policy.AddAuthenticationSchemes(Access.AdminScheme).RequireAuthenticatedUser().RequireRole("Admin", "CatalogManager").RequireClaim("account_kind", "Staff"));
            options.AddPolicy("FulfillmentWrite", policy => policy.AddAuthenticationSchemes(Access.AdminScheme).RequireAuthenticatedUser().RequireRole("Admin", "Fulfillment").RequireClaim("account_kind", "Staff"));
            options.AddPolicy("InventoryWrite", policy => policy.AddAuthenticationSchemes(Access.AdminScheme).RequireAuthenticatedUser().RequireRole("Admin", "CatalogManager", "Fulfillment").RequireClaim("account_kind", "Staff"));
            options.AddPolicy("ContentWrite",policy=>policy.AddAuthenticationSchemes(Access.AdminScheme).RequireAuthenticatedUser().RequireRole("Admin","ContentEditor").RequireClaim("account_kind","Staff"));
            options.AddPolicy("CustomerRead",policy=>policy.AddAuthenticationSchemes(Access.AdminScheme).RequireAuthenticatedUser().RequireRole("Admin","CustomerSupport").RequireClaim("account_kind","Staff"));
        });

        var keysPath = builder.Configuration["DataProtection:KeysPath"];
        var local = builder.Environment.IsDevelopment() || builder.Environment.IsEnvironment("Testing");
        if (string.IsNullOrWhiteSpace(keysPath))
        {
            if (!local && !builder.Configuration.GetValue<bool>("OfflineCommand"))
                throw new InvalidOperationException("Configure a durable DataProtection:KeysPath before hosting authenticated sessions.");
            keysPath = Path.Combine(builder.Environment.ContentRootPath, ".local", "data-protection");
        }
        var protection = services.AddDataProtection().SetApplicationName("TheRipplers:" + builder.Environment.EnvironmentName)
            .PersistKeysToFileSystem(new DirectoryInfo(keysPath));
        if (OperatingSystem.IsWindows()) protection.ProtectKeysWithDpapi();
        else if (builder.Configuration["DataProtection:CertificatePath"] is { Length: > 0 } certificatePath)
            protection.ProtectKeysWithCertificate(X509CertificateLoader.LoadPkcs12FromFile(certificatePath, builder.Configuration["DataProtection:CertificatePassword"]));
        else if (!local && !builder.Configuration.GetValue<bool>("OfflineCommand"))
            throw new InvalidOperationException("Configure a key-encryption certificate before hosting authenticated sessions on this platform.");
    }

    private static void ConfigureCookie(CookieAuthenticationOptions options, string name, AccountKind kind, TimeSpan lifetime)
    {
        options.Cookie.Name = name;
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.Cookie.SameSite = SameSiteMode.Strict;
        options.ExpireTimeSpan = lifetime;
        options.SlidingExpiration = false;
        options.Events.OnRedirectToLogin = context => { context.Response.StatusCode = 401; return Task.CompletedTask; };
        options.Events.OnRedirectToAccessDenied = context => { context.Response.StatusCode = 403; return Task.CompletedTask; };
        options.Events.OnValidatePrincipal = async context =>
        {
            var users = context.HttpContext.RequestServices.GetRequiredService<UserManager<ApplicationUser>>();
            var user = await users.GetUserAsync(context.Principal!);
            var stamp = context.Principal?.FindFirstValue("AspNet.Identity.SecurityStamp");
            if (user is null || !user.IsActive || user.Kind != kind || stamp != user.SecurityStamp || await users.IsLockedOutAsync(user))
            {
                context.RejectPrincipal();
                await context.HttpContext.SignOutAsync(context.Scheme.Name);
                return;
            }
            // Re-read current roles so revocation/disablement applies on the next request.
            var factory = context.HttpContext.RequestServices.GetRequiredService<IUserClaimsPrincipalFactory<ApplicationUser>>();
            context.ReplacePrincipal(await factory.CreateAsync(user));
        };
    }
}

internal sealed class AccountPrincipalFactory(UserManager<ApplicationUser> users, RoleManager<IdentityRole<Guid>> roles,
    Microsoft.Extensions.Options.IOptions<IdentityOptions> options) : UserClaimsPrincipalFactory<ApplicationUser, IdentityRole<Guid>>(users, roles, options)
{
    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(ApplicationUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);
        identity.AddClaim(new Claim("account_kind", user.Kind.ToString()));
        return identity;
    }
}

internal sealed class UnknownPasswordCheck
{
    private readonly ApplicationUser user = new();
    private readonly PasswordHasher<ApplicationUser> hasher = new(Microsoft.Extensions.Options.Options.Create(new PasswordHasherOptions { IterationCount = 600_000 }));
    private readonly string hash;
    public UnknownPasswordCheck() => hash = hasher.HashPassword(user, Convert.ToHexString(RandomNumberGenerator.GetBytes(32)));
    public void Verify(string password) => hasher.VerifyHashedPassword(user, hash, password);
}
