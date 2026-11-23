using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.EntityFrameworkCore;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using TheRipplers.Api.Infrastructure;
using TheRipplers.Api.Modules.Store;
using TheRipplers.Api.Modules.Identity;
using TheRipplers.Api.Modules.Inventory;
using TheRipplers.Api.Modules.Catalog;
using TheRipplers.Api.Modules.Shopping;
using TheRipplers.Api.Modules.Engagement;
using TheRipplers.Api.Modules.Instagram;
using TheRipplers.Api.Modules.Reviews;

if (args.Contains("--health-probe"))
{
    try { using var probe = new HttpClient { Timeout = TimeSpan.FromSeconds(3) }; using var response = await probe.GetAsync("http://127.0.0.1:8080/health/live"); Environment.ExitCode = response.IsSuccessStatusCode ? 0 : 1; }
    catch { Environment.ExitCode = 1; }
    return;
}
if (args.Contains("--media-probe"))
{
    try
    {
        using var bitmap = new SkiaSharp.SKBitmap(2, 2); bitmap.Erase(SkiaSharp.SKColors.Olive);
        using var image = SkiaSharp.SKImage.FromBitmap(bitmap); using var encoded = image.Encode(SkiaSharp.SKEncodedImageFormat.Webp, 80);
        using var decoded = SkiaSharp.SKBitmap.Decode(encoded); Environment.ExitCode = decoded.Width == 2 ? 0 : 1;
    }
    catch { Console.Error.WriteLine("Native media probe failed."); Environment.ExitCode = 1; }
    return;
}
var offlineCommand = args.Contains("--enable-newsletter") || args.Contains("--configure-local-ordering") || args.Contains("--test-order-email") || args.Contains("--publish-imported") || args.Contains("--import-catalog") || args.Contains("--migrate") || args.Contains("--provision-admin") || args.Contains("--prepare-shipping") || args.Contains("--prepare-business") || args.Contains("--import-service-content") || args.Contains("--publish-service-content") || args.Contains("--publish-contact-source");
var builder = WebApplication.CreateBuilder(args.Where(argument => argument is not "--enable-newsletter" and not "--configure-local-ordering" and not "--test-order-email" and not "--publish-imported" and not "--import-catalog" and not "--migrate" and not "--provision-admin" and not "--prepare-shipping" and not "--prepare-business" and not "--import-service-content" and not "--apply-service-content" and not "--publish-service-content" and not "--publish-contact-source").ToArray());
builder.Configuration["OfflineCommand"] = offlineCommand.ToString();
builder.LoadSecretFiles();
builder.ConfigureProductionBoundary();
builder.Logging.ClearProviders();
builder.Logging.AddJsonConsole();
if(args.Contains("--test-order-email")){try{await OrderEmailSmokeTest.RunAsync(builder.Configuration,builder.Environment);}catch(Exception e){Console.Error.WriteLine("Email smoke test failed ("+e.GetType().Name+"). Check Gmail credentials, account permissions and port 587 connectivity. No exception details or credentials were logged.");Environment.ExitCode=1;}return;}
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddOpenApi();
builder.Services.Configure<Microsoft.AspNetCore.Routing.RouteOptions>(o=>o.ConstraintMap["storefront"]=typeof(PublicStorefrontPathConstraint));
builder.AddRipplersIdentity();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<InventoryService>();
builder.Services.AddScoped<ShoppingSession>();
builder.Services.AddScoped<ShoppingService>();
builder.Services.AddScoped<NationalShippingService>();
builder.Services.AddScoped<OrderAdminService>();
builder.Services.AddScoped<CustomerService>();
builder.Services.AddScoped<ContentService>();
builder.Services.AddScoped<ReviewService>();
builder.Services.AddScoped<NotificationService>();
builder.Services.AddScoped<OrderEmailImages>();
builder.Services.AddScoped<OrderEmailImages>();
builder.Services.AddSingleton<INotificationAdapter>(_=>
{
    var mode=builder.Configuration["Notifications:Mode"]??"Disabled";
    if(mode=="Local"&&(builder.Environment.IsDevelopment()||builder.Environment.IsEnvironment("Testing")))return new LocalNotificationAdapter();
    if(mode=="GmailSmtp"){GmailNotificationAdapter.Validate(builder.Configuration);return new GmailNotificationAdapter(builder.Configuration);}
    if(mode!="Disabled")throw new InvalidOperationException("Register an approved notification adapter; Local is restricted to Development/Testing.");
    return new DisabledNotificationAdapter();
});
if(!offlineCommand&&!builder.Environment.IsEnvironment("Testing"))builder.Services.AddHostedService<NotificationProcessor>();
if (!offlineCommand && !builder.Environment.IsEnvironment("Testing")) builder.Services.AddHostedService<InventoryExpiryWorker>();
builder.Services.AddScoped<CatalogService>();
builder.Services.AddScoped<AdminCatalogService>();
builder.Services.AddSingleton<CatalogObjectStorage>();
if (!offlineCommand && !builder.Environment.IsEnvironment("Testing")) builder.Services.AddHostedService<CatalogMediaCleanup>();
builder.Services.AddSingleton<CatalogMedia>();
builder.Services.AddSingleton<CatalogCache>();
builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow);
builder.Services.Configure<Microsoft.AspNetCore.Routing.RouteHandlerOptions>(options => options.ThrowOnBadRequest = true);
builder.Services.AddOptions<StoreOptions>().BindConfiguration("Store");
builder.Services.AddDbContext<RipplersDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Postgres") ?? "", postgres => postgres.MigrationsHistoryTable("__EFMigrationsHistory", "ripplers")));
builder.Services.AddHttpClient();
builder.Services.AddHttpClient("instagram", client => client.Timeout = TimeSpan.FromSeconds(12))
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
    .RemoveAllLoggers();
builder.Services.AddSingleton<InstagramFeedService>();
builder.Services.AddSingleton<RedisHealthConnection>();
builder.Services.AddHttpClient("storefront-ssr",client=>client.Timeout=TimeSpan.FromSeconds(20)).ConfigurePrimaryHttpMessageHandler(()=>new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false});
builder.Services.AddHealthChecks()
    .AddCheck("self", () => Microsoft.Extensions.Diagnostics.HealthChecks.HealthCheckResult.Healthy(), ["live"])
    .AddCheck<DependencyHealthCheck>("dependencies", tags: ["ready"]);

builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "X-CSRF-TOKEN";
    options.Cookie.Name = "__Host-ripplers-xsrf";
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    options.Cookie.SameSite = SameSiteMode.Strict;
});
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
    {
        var ip=context.Items["shopping-ip"] as string??context.Connection.RemoteIpAddress?.ToString()??"unknown";
        var asset=StorefrontHosting.StaticAsset(context);
        return RateLimitPartition.GetFixedWindowLimiter((asset?"static:":"api:")+ip,
            _=>new FixedWindowRateLimiterOptions{PermitLimit=Math.Clamp(builder.Configuration.GetValue(asset?"RateLimits:StaticRequestsPerMinute":"RateLimits:PublicRequestsPerMinute",asset?600:120),1,10000),Window=TimeSpan.FromMinutes(1),QueueLimit=0});
    });
    options.AddPolicy("login", context => RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = Math.Clamp(builder.Configuration.GetValue("RateLimits:LoginRequestsPerMinute",5),1,10000), Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("registration", context => RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = Math.Clamp(builder.Configuration.GetValue("RateLimits:RegistrationRequestsPerHour",3),1,10000), Window = TimeSpan.FromHours(1), QueueLimit = 0 }));
    options.AddPolicy("recovery", context => RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = Math.Clamp(builder.Configuration.GetValue("RateLimits:RecoveryRequestsPerHour",6),1,10000), Window = TimeSpan.FromHours(1), QueueLimit = 0 }));
    foreach(var (name,limit) in new[]{("shopping",60),("checkout",10)})
        options.AddPolicy(name,context=>RateLimitPartition.GetFixedWindowLimiter(context.Items["shopping-ip"] as string ?? context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _=>new FixedWindowRateLimiterOptions{PermitLimit=Math.Clamp(builder.Configuration.GetValue("RateLimits:"+name+"RequestsPerMinute",limit),1,10000),Window=TimeSpan.FromMinutes(1),QueueLimit=0}));
    options.OnRejected = async (context, cancellationToken) =>
    {
        await Results.Problem(statusCode: 429, title: "Too many requests. Try again later.").ExecuteAsync(context.HttpContext);
    };
});
var telemetry = builder.Services.AddOpenTelemetry().ConfigureResource(resource => resource.AddService("TheRipplers.Api"));
telemetry.WithTracing(traces =>
{
    traces.AddAspNetCoreInstrumentation(options => options.Filter = context => !context.Request.Path.StartsWithSegments("/health")&&!context.Request.Path.StartsWithSegments("/api/v1/auth")&&!context.Request.Path.StartsWithSegments("/api/v1/customer")&&!context.Request.Path.StartsWithSegments("/api/v1/admin"))
        .AddHttpClientInstrumentation().AddProcessor(new PrivacyTraceProcessor());
    if (!string.IsNullOrWhiteSpace(builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"])) traces.AddOtlpExporter();
});
telemetry.WithMetrics(metrics =>
{
    metrics.AddMeter(Operations.MeterName).AddAspNetCoreInstrumentation().AddHttpClientInstrumentation().AddRuntimeInstrumentation();
    if (!string.IsNullOrWhiteSpace(builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"])) metrics.AddOtlpExporter();
});

var app = builder.Build();
if (offlineCommand)
{
    try
    {
        await using var scope = app.Services.CreateAsyncScope();
        if(args.Contains("--enable-newsletter"))
        {
            var db=scope.ServiceProvider.GetRequiredService<RipplersDbContext>();
            var target=new Npgsql.NpgsqlConnectionStringBuilder(db.Database.GetConnectionString());
            if(!app.Environment.IsDevelopment()||target.Database!="ripplers"||target.Host is not ("127.0.0.1" or "localhost"))throw new InvalidOperationException("Newsletter activation command is restricted to the existing local development database.");
            GmailNotificationAdapter.Validate(app.Configuration);
            if(!app.Configuration.GetValue("Notifications:NewsletterEnabled",false))throw new InvalidOperationException("Enable newsletter confirmation delivery securely before activation.");
            await scope.ServiceProvider.GetRequiredService<ContentService>().EnableNewsletterAsync();
            Console.WriteLine("Newsletter signup activated locally; unrelated drafts and campaign approvals preserved.");
        }
        else if(args.Contains("--configure-local-ordering")){await LocalOrderingSetup.RunAsync(scope.ServiceProvider,app.Environment);}
        else if(args.Contains("--publish-imported"))
        {
            await DevelopmentCatalogPublication.RunAsync(scope.ServiceProvider,app.Environment);
        }
        else if(args.Contains("--import-catalog"))
        {
            await DevelopmentCatalogImport.RunAsync(scope.ServiceProvider,app.Environment);
        }
        else if (args.Contains("--import-service-content") || args.Contains("--publish-service-content") || args.Contains("--publish-contact-source"))
        {
            await CustomerServiceMigration.RunAsync(scope.ServiceProvider,app.Environment,args.Contains("--apply-service-content"),args.Contains("--publish-service-content"),args.Contains("--publish-contact-source"));
        }
        else if (args.Contains("--migrate"))
        {
            await scope.ServiceProvider.GetRequiredService<RipplersDbContext>().Database.MigrateAsync();
            Console.WriteLine("The Ripplers database migrations applied.");
        }
        else if (args.Contains("--prepare-shipping"))
        {
            Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(await PakistanShippingSetup.InitializeAsync(scope.ServiceProvider.GetRequiredService<RipplersDbContext>())));
        }
        else if (args.Contains("--prepare-business"))
        {
            Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(await BusinessDrafts.PrepareAsync(scope.ServiceProvider.GetRequiredService<RipplersDbContext>())));
        }
        else
        {
            var input = await Console.In.ReadLineAsync() ?? throw new InvalidOperationException("Provisioning input is required on stdin.");
            var credentials = System.Text.Json.JsonSerializer.Deserialize<ProvisionInput>(input, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web))
                ?? throw new InvalidOperationException("Provisioning input is invalid.");
            await scope.ServiceProvider.GetRequiredService<AdminProvisioner>().ProvisionFirstAsync(credentials.Email, credentials.Password);
            Console.WriteLine("First administrator provisioned. Credentials were not printed or saved in configuration.");
        }
    }
    catch (Exception exception)
    {
        Console.Error.WriteLine(exception switch
        {
            TheRipplers.Api.Domain.InputException input => "Validation failed: " + string.Join(" ", input.Errors.Values.SelectMany(errors => errors)),
            TheRipplers.Api.Domain.DomainException domain => domain.Message,
            _ => "Offline command failed. Verify database configuration, migrations and supplied input."
        });
        Environment.ExitCode = 1;
    }
    await app.DisposeAsync();
    return;
}
app.UseForwardedHeaders();
app.UseOperationalBoundary();
app.UseExceptionHandler();
app.UseStatusCodePages();
if (!app.Environment.IsDevelopment() && !app.Environment.IsEnvironment("Testing")) app.UseHsts();
app.Use((context,next)=>{ShoppingEndpoints.ResolveShoppingProxy(context,app.Configuration);return next(context);});
app.UseRateLimiter();
app.UseAdminPreview();
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

if (app.Environment.IsDevelopment()) app.MapOpenApi().AllowAnonymous();
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = check => check.Tags.Contains("live") }).AllowAnonymous();
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") }).AllowAnonymous();
app.MapStoreEndpoints();
app.MapCatalogEndpoints();
app.MapAdminCatalogEndpoints();
app.MapAdminInventoryEndpoints();
app.MapShoppingEndpoints();
app.MapAdminCheckoutEndpoints();
app.MapNationalShippingEndpoints();
app.MapIdentityEndpoints();
app.MapEngagementEndpoints();
app.MapReviewEndpoints();
app.MapGet("/api/v1/instagram/feed", async (HttpContext context, InstagramFeedService feed, CancellationToken ct) =>
{
    // Cache lives on the server; browsers must revalidate expiring Meta CDN URLs.
    context.Response.Headers.CacheControl = "no-store";
    return await feed.GetAsync(ct);
}).AllowAnonymous().WithTags("Instagram");
app.MapOperations();
app.MapSecureStorefront();
app.MapGroup("/api/v1/admin").RequireAuthorization(Access.Admin).AddEndpointFilter<HttpsFilter>().AddEndpointFilter<UnsafeCsrfFilter>()
    .MapGet("/status", async(ShoppingService service,RipplersDbContext db,CancellationToken ct) => {var policy=await service.PolicyAsync(ct:ct);return Results.Ok(new { brandName = "The Ripplers", phase = 10, commerceEnabled = policy.Enabled&&policy.PendingConfirmationMinutes.HasValue&&await db.ShippingRates.AnyAsync(r=>r.Enabled&&r.Zone.Enabled&&r.Zone.Cities.Any(),ct) });})
    .WithName("GetAdminStatus");
app.Run();

public partial class Program;
internal sealed record ProvisionInput(string Email, string Password);
