using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Identity;
using TheRipplers.Api.Modules.Identity;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TheRipplers.Api.Tests;
using TheRipplers.Api.Modules.Catalog;
using TheRipplers.Api.Modules.Inventory;
using Microsoft.Extensions.Configuration;
using TheRipplers.Api.Modules.Engagement;

[assembly: DoNotParallelize]

namespace TheRipplers.Catalog.BrowserTests;

internal static class BrowserFixtureHost
{
    public static async Task Main()
    {
        var emailPreview=Environment.GetEnvironmentVariable("RIPPLERS_ORDER_EMAIL_PREVIEW");
        IConfigurationRoot? smtp=null;
        if(emailPreview=="gmail")
        {
            smtp=new ConfigurationBuilder().AddUserSecrets("the-ripplers-api-development").Build();
            try{GmailNotificationAdapter.Validate(smtp);}catch{Console.Error.WriteLine("Gmail setup is incomplete. Run scripts/configure-order-email.ps1 in your own terminal first. No secret values were logged.");Environment.ExitCode=1;return;}
        }
        // This executable exists only under tests. The application database is
        // never seeded or reset, and no production seeding command is introduced.
        await using var fixture = await PostgresFixture.CreateAsync();
        var engagement=Environment.GetEnvironmentVariable("RIPPLERS_ENGAGEMENT_BROWSER")=="1";
        fixture.Clock.Live = engagement || Environment.GetEnvironmentVariable("RIPPLERS_ORDERS_BROWSER")=="1";
        var adminMode = Environment.GetEnvironmentVariable("RIPPLERS_ADMIN_BROWSER") == "1";
        var shoppingMode=Environment.GetEnvironmentVariable("RIPPLERS_SHOPPING_BROWSER")=="1";
        if(emailPreview is not null&&(!shoppingMode||adminMode||engagement))throw new InvalidOperationException("Email preview requires the dedicated local shopping fixture.");
        if(emailPreview is not null)fixture.Clock.Live=true;
        fixture.MediaBaseUrl = adminMode ? "http://127.0.0.1:5085/api/v1/catalog/assets" : "http://127.0.0.1:5085";
        if (!adminMode && !shoppingMode && Environment.GetEnvironmentVariable("RIPPLERS_EMPTY_BROWSER") != "1")
        {
        var seed = await CatalogFixture.SeedAsync(fixture);
        await using (var db = fixture.OpenDb())
        {
            var count=Environment.GetEnvironmentVariable("RIPPLERS_LARGE_CATALOG_BROWSER")=="1"?498:14;
            db.Products.AddRange(Enumerable.Range(1, count).Select(index => new Product
            {
                Title = $"Test pagination record {index:00}", Slug = $"test-pagination-{index}", Status = PublicationStatus.Active,
                Variants = [new ProductVariant { Price = 3000 + index, TrackInventory = false }]
            }));
            db.ProductMedia.Add(new ProductMedia { ProductId = seed.First.Id, ObjectKey = "public/catalog/second-1024.webp", ContentType = "image/webp", AltText = "Second test image fixture", Width = 1024, Height = 683, SizeBytes = 44922, SortOrder = 2 });
            await db.SaveChangesAsync();
        }
        }
        fixture.ConfigureHost = builder => builder
            .UseSetting("RateLimits:PublicRequestsPerMinute", "10000")
            .UseSetting("RateLimits:LoginRequestsPerMinute", "10000")
            .UseSetting("RateLimits:shoppingRequestsPerMinute", "10000")
            .UseSetting("RateLimits:checkoutRequestsPerMinute", "10000")
            .UseSetting("Shopping:MinimumReviewSeconds", "0")
            .UseSetting("Logging:LogLevel:Microsoft.EntityFrameworkCore.Database.Command", "Warning")
            .ConfigureServices(services => services.AddTransient<IStartupFilter, FixtureImages>());
        if(engagement){fixture.MediaBaseUrl="https://localhost:7443/api/v1/catalog/assets";var prior=fixture.ConfigureHost;fixture.ConfigureHost=b=>{prior(b);b.UseSetting("Storefront:PublicOrigin","https://localhost:7443").UseSetting("Storefront:InternalOrigin","http://127.0.0.1:4300").UseSetting("RateLimits:LoginRequestsPerMinute","10000").UseSetting("Notifications:Mode","Local").UseSetting("Notifications:TransactionalEnabled","true").UseSetting("RateLimits:RegistrationRequestsPerHour","10000").UseSetting("RateLimits:RecoveryRequestsPerHour","10000").ConfigureServices(s=>s.AddTransient<IStartupFilter,EngagementFixtureActions>());};}
        if(emailPreview is not null)
        {
            var prior=fixture.ConfigureHost;
            fixture.ConfigureHost=b=>{
                prior(b);
                // Copy notification keys only. Never load real database configuration into the fixture.
                foreach(var key in new[]{"OrderRecipient","Smtp:Host","Smtp:Port","Smtp:Username","Smtp:Password"})
                    if(smtp?["Notifications:"+key] is {} value)b.UseSetting("Notifications:"+key,value);
                b.UseSetting("Notifications:Mode",emailPreview=="gmail"?"GmailSmtp":"Local")
                    .UseSetting("Notifications:TransactionalEnabled","true").UseSetting("Notifications:OrderEmailsEnabled","true")
                    .UseSetting("Notifications:OrderEmailsFromUtc",DateTimeOffset.UtcNow.ToString("O"))
                    .UseSetting("Notifications:CampaignsApproved","false");
                if(emailPreview!="gmail")b.UseSetting("Notifications:OrderRecipient","owner@example.invalid");
                b.ConfigureServices(s=>s.AddHostedService<NotificationProcessor>());
            };
        }
        if (adminMode) fixture.Factory.UseKestrel(options => { options.ListenLocalhost(5085); options.ListenLocalhost(7443, listen => listen.UseHttps()); });
        else fixture.Factory.UseKestrel(5085);
        using var client = fixture.Factory.CreateClient();
        client.BaseAddress = new Uri("http://localhost:5085");
        if (adminMode)
        {
            var line = await Console.In.ReadLineAsync() ?? throw new InvalidOperationException("Ephemeral fixture credentials required on stdin.");
            var input = JsonSerializer.Deserialize<TestCredentials>(line) ?? throw new InvalidOperationException("Invalid fixture input.");
            await using var scope = fixture.Factory.Services.CreateAsyncScope(); var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var staff = new ApplicationUser { Email = input.Email, UserName = input.Email, Kind = AccountKind.Staff };
            if (!(await users.CreateAsync(staff, input.Password)).Succeeded || !(await users.AddToRoleAsync(staff, "Admin")).Succeeded) throw new InvalidOperationException("Fixture staff setup failed.");
            // Two independent holds for desktop/mobile manual-release journeys.
            // These are seeded only inside this guarded disposable fixture.
            for (var i = 0; i < (shoppingMode?0:2); i++)
            {
                var stock = await fixture.SeedInventoryAsync(2);
                await scope.ServiceProvider.GetRequiredService<InventoryService>().ReserveAsync(Guid.NewGuid(), [new(stock.VariantId, stock.LocationId, 1)], fixture.Clock.GetUtcNow().AddMinutes(10));
            }
        }
        if(shoppingMode)await ShoppingFixture.SeedAsync(fixture);
        if(Environment.GetEnvironmentVariable("RIPPLERS_LOAD_FIXTURE")=="1")
        {
            await using var loadDb=fixture.OpenDb();
            loadDb.Products.AddRange(Enumerable.Range(1,5000).Select(i=>new Product{Title="TEST ONLY Load garment "+i,Slug="test-only-load-"+i,Status=PublicationStatus.Active,Variants=[new ProductVariant{Price=1000+i,TrackInventory=true}]}));
            await loadDb.SaveChangesAsync();
        }
        (await client.GetAsync("/api/v1/catalog/products")).EnsureSuccessStatusCode();
        Console.WriteLine("DISPOSABLE_CATALOG_READY http://127.0.0.1:5085");
        // The orchestration script writes "stop" and waits for database cleanup.
        while (await Console.In.ReadLineAsync() is { } line && line != "stop") { }
        Console.WriteLine("Disposing browser fixture; removing its isolated test database.");
    }

}
internal sealed record TestCredentials(string Email, string Password);

internal sealed class FixtureImages : IStartupFilter
{
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Use(async (context, continuation) =>
        {
            var asset = context.Request.Path.Value switch
            {
                "/public/catalog/fixture-640.webp" => "material-study-640.webp",
                "/public/catalog/fixture-1024.webp" or "/public/catalog/second-1024.webp" => "material-study-1024.webp",
                "/public/catalog/fixture-1536.webp" => "material-study-1536.webp",
                _ => null
            };
            if (asset is null) { await continuation(); return; }
            var root = new DirectoryInfo(AppContext.BaseDirectory);
            while (root is not null && !File.Exists(Path.Combine(root.FullName, "global.json"))) root = root.Parent;
            context.Response.ContentType = "image/webp";
            context.Response.Headers.CacheControl = "public,max-age=86400";
            await context.Response.Body.WriteAsync(await File.ReadAllBytesAsync(Path.Combine(root!.FullName, "apps/storefront/public/images", asset)), context.RequestAborted);
        });
        next(app);
    };
}

// Test executable only: process a local encrypted inbox, never return its tokens.
internal sealed class EngagementFixtureActions(IServiceScopeFactory scopes,TimeProvider clock,Microsoft.Extensions.Logging.ILogger<TheRipplers.Api.Modules.Engagement.NotificationProcessor> logger):IStartupFilter
{
 public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next)=>app=>{app.Use(async(c,continueRequest)=>{if(c.Request.Path=="/__test/process-notifications"&&c.Request.Method=="POST"){
 var key=Environment.GetEnvironmentVariable("RIPPLERS_TEST_OPS");if(string.IsNullOrEmpty(key)||c.Request.Headers["X-Test-Operations-Key"]!=key){c.Response.StatusCode=404;return;}
 await using var scope=scopes.CreateAsyncScope();if(scope.ServiceProvider.GetRequiredService<TheRipplers.Api.Modules.Engagement.INotificationAdapter>().Name!="Local")throw new InvalidOperationException("Test messaging must use Local.");
 var processor=new TheRipplers.Api.Modules.Engagement.NotificationProcessor(scopes,clock,logger);var processed=await processor.ProcessBatchAsync(c.RequestAborted);var db=scope.ServiceProvider.GetRequiredService<TheRipplers.Api.Infrastructure.RipplersDbContext>();await c.Response.WriteAsJsonAsync(new{processed,localDeliveries=await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.CountAsync(db.NotificationDeliveries.Where(d=>d.Status=="Local")),realDeliveries=await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.CountAsync(db.NotificationDeliveries.Where(d=>d.Status=="Sent"))});return;
 }await continueRequest();});next(app);};
}
