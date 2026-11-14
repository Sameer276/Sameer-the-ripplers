using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TheRipplers.Api.Infrastructure;
using TheRipplers.Api.Modules.Engagement;

namespace TheRipplers.Api.Tests;

[TestClass]
public sealed class ReadinessTests
{
    private static WebApplicationBuilder Production()
    {
        var b = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
        foreach (var (key,value) in new Dictionary<string,string> {
            ["Storefront:PublicOrigin"]="https://store.example.invalid", ["Admin:HttpsOrigin"]="https://store.example.invalid", ["Shopping:PublicOrigin"]="https://store.example.invalid",
            ["AllowedHosts"]="store.example.invalid", ["ConnectionStrings:Postgres"]="test-only", ["ConnectionStrings:Redis"]="test-only",
            ["ObjectStorage:ServiceUrl"]="http://storage:3900", ["ObjectStorage:HealthEndpoint"]="http://storage:3903/health", ["ObjectStorage:AccessKey"]="test-only", ["ObjectStorage:SecretKey"]="test-only",
            ["Shopping:ProxyKey"]=new string('x',32), ["Storefront:InternalOrigin"]="http://storefront:4000", ["Notifications:Mode"]="Disabled", ["Notifications:TransactionalEnabled"]="false", ["Notifications:CampaignsApproved"]="false", ["Checkout:ActivationApproved"]="false", ["ForwardedHeaders_Enabled"]="false"
        }) b.Configuration[key]=value;
        return b;
    }
    [TestMethod]
    public void Exported_traces_remove_private_urls_queries_and_client_addresses()
    {
        using var activity=new System.Diagnostics.Activity("TEST ONLY trace").Start();activity.SetTag("url.full","https://example.invalid/track?secret=TEST-ONLY");activity.SetTag("client.address","192.0.2.1");activity.SetTag("http.route","/api/v1/catalog/products/{slug}");
        new PrivacyTraceProcessor().OnEnd(activity);Assert.IsNull(activity.GetTagItem("url.full"));Assert.IsNull(activity.GetTagItem("client.address"));Assert.AreEqual("/api/v1/catalog/products/{slug}",activity.GetTagItem("http.route"));
    }
    [TestMethod]
    [DataRow("AllowedHosts", "*")]
    [DataRow("Checkout:ActivationApproved", "true")]
    [DataRow("Notifications:Mode", "Local")]
    [DataRow("Notifications:TransactionalEnabled", "true")]
    [DataRow("Storefront:PublicOrigin", "http://store.example.invalid")]
    [DataRow("Shopping:PublicOrigin", "https://other.example.invalid")]
    [DataRow("Shopping:ProxyKey", "short")]
    [DataRow("ForwardedHeaders_Enabled", "true")]
    [DataRow("ReverseProxy:KnownProxies", "0.0.0.0/0")]
    public void Unsafe_production_configuration_fails_closed(string key,string value)
    {
        var b=Production(); b.Configuration[key]=value;
        Assert.Throws<InvalidOperationException>(()=>b.ConfigureProductionBoundary());
    }
    [TestMethod]
    public void Explicit_safe_production_configuration_is_accepted()
    {
        var b=Production();b.Configuration["ReverseProxy:KnownProxies"]="172.30.10.10";b.ConfigureProductionBoundary();
    }
    [TestMethod]
    [DataRow("198.51.100.9", false)]
    [DataRow("127.0.0.1", true)]
    public async Task Only_explicit_trusted_proxy_can_assert_https(string peer,bool accepted)
    {
        await using var f=new WebApplicationFactory<Program>().WithWebHostBuilder(b=>b.UseEnvironment("Testing").UseSetting("ReverseProxy:KnownProxies","127.0.0.1").ConfigureServices(s=>s.AddSingleton<IStartupFilter>(new Peer(peer))));
        using var c=f.CreateClient(new WebApplicationFactoryClientOptions{BaseAddress=new Uri("http://localhost"),AllowAutoRedirect=false});
        c.DefaultRequestHeaders.Add("X-Forwarded-Proto","https");c.DefaultRequestHeaders.Add("X-Forwarded-For","203.0.113.10");
        var result=await c.GetAsync("/api/v1/auth/customer/csrf");
        Assert.AreEqual(accepted?HttpStatusCode.OK:HttpStatusCode.BadRequest,result.StatusCode);
    }
    private sealed class Peer(string ip):IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next)=>app=>{app.Use((c,n)=>{c.Connection.RemoteIpAddress=IPAddress.Parse(ip);return n(c);});next(app);};
    }
    [TestMethod]
    public async Task Operational_headers_are_safe_and_administration_is_private()
    {
        await using var f=new WebApplicationFactory<Program>().WithWebHostBuilder(b=>b.UseEnvironment("Testing"));using var c=f.CreateClient();
        c.DefaultRequestHeaders.Add("X-Correlation-ID","untrusted-customer-string");var r=await c.GetAsync("/health/live");
        Assert.AreEqual("DENY",r.Headers.GetValues("X-Frame-Options").Single());
        Assert.AreEqual(32,r.Headers.GetValues("X-Correlation-ID").Single().Length);
        StringAssert.Contains(r.Headers.GetValues("Content-Security-Policy").Single(),"default-src 'none'");
        foreach(var path in new[]{"/api/v1/admin/operations","/api/v1/admin/customers","/api/v1/admin/content","/api/v1/admin/marketing/notifications","/api/v1/admin/orders","/api/v1/admin/catalog/products","/api/v1/admin/inventory"})
            Assert.AreNotEqual(HttpStatusCode.OK,(await c.GetAsync(path)).StatusCode,path);
    }
    [TestMethod]
    public async Task Every_administration_route_has_an_explicit_policy_and_no_anonymous_override()
    {
        await using var f=new WebApplicationFactory<Program>().WithWebHostBuilder(b=>b.UseEnvironment("Testing"));using var c=f.CreateClient();await c.GetAsync("/health/live");
        var routes=f.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>().Where(e=>(e.RoutePattern.RawText??"").StartsWith("/api/v1/admin",StringComparison.Ordinal)).ToArray();Assert.IsNotEmpty(routes);
        foreach(var route in routes){Assert.IsNull(route.Metadata.GetMetadata<IAllowAnonymous>(),route.RoutePattern.RawText);Assert.IsTrue(route.Metadata.GetOrderedMetadata<IAuthorizeData>().Any(a=>!string.IsNullOrEmpty(a.Policy)),route.RoutePattern.RawText);}
    }
    [TestMethod]
    public async Task Failed_outbox_delivery_retries_without_duplicate_success()
    {
        await using var f=await PostgresFixture.CreateAsync();var adapter=new TransientAdapter();f.ConfigureHost=b=>b.UseSetting("Notifications:Mode","Local").ConfigureServices(s=>{s.RemoveAll<INotificationAdapter>();s.AddSingleton<INotificationAdapter>(adapter);});
        await using(var scope=f.Factory.Services.CreateAsyncScope())
        {
            var messages=scope.ServiceProvider.GetRequiredService<NotificationService>();var db=scope.ServiceProvider.GetRequiredService<RipplersDbContext>();
            messages.Queue(new("PasswordReset","test-only@example.invalid","TEST ONLY","TEST ONLY encrypted body"));await db.SaveChangesAsync();
        }
        var processor=new NotificationProcessor(f.Factory.Services.GetRequiredService<IServiceScopeFactory>(),f.Clock,Microsoft.Extensions.Logging.Abstractions.NullLogger<NotificationProcessor>.Instance);
        Assert.AreEqual(1,await processor.ProcessBatchAsync(default));Assert.AreEqual(0,await processor.ProcessBatchAsync(default));f.Clock.Advance(TimeSpan.FromMinutes(3));Assert.AreEqual(1,await processor.ProcessBatchAsync(default));Assert.AreEqual(0,await processor.ProcessBatchAsync(default));
        await using var read=f.OpenDb();var delivery=await read.NotificationDeliveries.SingleAsync();Assert.AreEqual("Local",delivery.Status);Assert.AreEqual(2,adapter.Attempts);Assert.AreEqual(1,(await read.OutboxMessages.SingleAsync()).Attempts);
        Assert.AreEqual(0,await read.NotificationDeliveries.CountAsync(d=>d.Status=="Sent"));
    }
    private sealed class TransientAdapter:INotificationAdapter
    {
        public string Name=>"Local";public bool Enabled=>true;public int Attempts{get;private set;}
        public Task DeliverAsync(NotificationEnvelope e,Guid id,CancellationToken ct){Attempts++;if(Attempts==1)throw new HttpRequestException("TEST ONLY transient failure");return Task.CompletedTask;}
    }
    [TestMethod]
    public async Task Notification_provider_timeout_is_recorded_for_retry_and_does_not_hold_a_batch_lock()
    {
        await using var f=await PostgresFixture.CreateAsync();f.ConfigureHost=b=>b.UseSetting("Notifications:DeliveryTimeoutSeconds","1").ConfigureServices(s=>{s.RemoveAll<INotificationAdapter>();s.AddSingleton<INotificationAdapter,SlowAdapter>();});
        await using(var scope=f.Factory.Services.CreateAsyncScope())
        {var messages=scope.ServiceProvider.GetRequiredService<NotificationService>();messages.Queue(new("PasswordReset","test-only@example.invalid","TEST ONLY","TEST ONLY"));await scope.ServiceProvider.GetRequiredService<RipplersDbContext>().SaveChangesAsync();}
        var processor=new NotificationProcessor(f.Factory.Services.GetRequiredService<IServiceScopeFactory>(),f.Clock,Microsoft.Extensions.Logging.Abstractions.NullLogger<NotificationProcessor>.Instance);
        using var deadline=new CancellationTokenSource(TimeSpan.FromSeconds(10));Assert.AreEqual(1,await processor.ProcessBatchAsync(deadline.Token));
        await using var db=f.OpenDb();Assert.AreEqual("Failed",(await db.NotificationDeliveries.SingleAsync()).Status);var job=await db.OutboxMessages.SingleAsync();Assert.AreEqual(1,job.Attempts);Assert.IsNotNull(job.NextAttemptAt);Assert.IsNull(job.ProcessedAt);
    }
    private sealed class SlowAdapter:INotificationAdapter
    {
        public string Name=>"Local";public bool Enabled=>true;
        public Task DeliverAsync(NotificationEnvelope e,Guid id,CancellationToken ct)=>Task.Delay(Timeout.InfiniteTimeSpan,ct);
    }
}
