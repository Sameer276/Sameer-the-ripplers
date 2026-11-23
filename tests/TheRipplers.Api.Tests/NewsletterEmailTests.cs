using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TheRipplers.Api.Modules.Engagement;

namespace TheRipplers.Api.Tests;

[TestClass]
public sealed class NewsletterEmailTests
{
    [TestMethod]
    public async Task Gmail_confirmation_requires_activation_sends_once_and_unsubscribe_suppresses_pending_delivery()
    {
        await using var f=await PostgresFixture.CreateAsync();var capture=new CaptureSmtp();
        f.ConfigureHost=b=>{b.UseSetting("Notifications:Mode","Local").UseSetting("Notifications:NewsletterEnabled","true").UseSetting("RateLimits:RegistrationRequestsPerHour","100");
            b.ConfigureServices(s=>{s.RemoveAll<INotificationAdapter>();s.AddSingleton<INotificationAdapter>(capture);});};
        using var admin=await AdminCatalogTests.StaffAsync(f);
        await EngagementTests.ContentAsync(admin,ContentKind.Page,"privacy-policy",new("TEST ONLY privacy","TEST ONLY approved fixture."));
        await EngagementTests.ContentAsync(admin,ContentKind.Site,"main",new("TEST ONLY site","",NewsletterEnabled:true));
        using var guest=f.Factory.HttpsClient();await EngagementTests.CsrfAsync(guest);
        for(var i=0;i<2;i++)Assert.AreEqual(HttpStatusCode.Accepted,(await guest.PostAsJsonAsync("/api/v1/customer/newsletter/subscribe",new NewsletterInput("test@example.invalid",true))).StatusCode);
        var worker=new NotificationProcessor(f.Factory.Services.GetRequiredService<IServiceScopeFactory>(),f.Clock,NullLogger<NotificationProcessor>.Instance);
        await worker.ProcessBatchAsync(default);await worker.ProcessBatchAsync(default);Assert.HasCount(1,capture.Sent);
        var mail=capture.Sent.Single();Assert.AreEqual("NewsletterConfirmation",mail.Kind);StringAssert.Contains(mail.HtmlBody!,"Confirm subscription");Assert.IsNotNull(mail.SubscriptionId);
        var confirm=mail.Body.Split("#confirm=")[1].Split('\n')[0];var stop=mail.Body.Split("#unsubscribe=")[1];
        Assert.AreEqual(HttpStatusCode.OK,(await guest.PostAsJsonAsync("/api/v1/customer/newsletter/token",new NewsletterToken(confirm,"confirm"))).StatusCode);
        Assert.AreEqual(HttpStatusCode.OK,(await guest.PostAsJsonAsync("/api/v1/customer/newsletter/token",new NewsletterToken(stop,"unsubscribe"))).StatusCode);
        await using var scope=f.Factory.Services.CreateAsyncScope();var queue=scope.ServiceProvider.GetRequiredService<NotificationService>();
        queue.Queue(mail);queue.Queue(new("Newsletter","test@example.invalid","TEST ONLY marketing","TEST ONLY",mail.SubscriptionId));
        await scope.ServiceProvider.GetRequiredService<TheRipplers.Api.Infrastructure.RipplersDbContext>().SaveChangesAsync();
        await worker.ProcessBatchAsync(default);Assert.HasCount(1,capture.Sent);
        await using var db=f.OpenDb();Assert.AreEqual("Unsubscribed",(await db.NewsletterSubscriptions.SingleAsync()).Status);
        Assert.AreEqual(1,await db.NotificationDeliveries.CountAsync(d=>d.Status=="Sent"));
        Assert.AreEqual(1,await db.NotificationDeliveries.CountAsync(d=>d.Status=="Skipped"));
        Assert.AreEqual(1,await db.NotificationDeliveries.CountAsync(d=>d.Status=="Blocked"));
    }

    [TestMethod]
    public async Task Gmail_confirmation_remains_blocked_without_the_separate_newsletter_switch()
    {
        await using var f=await PostgresFixture.CreateAsync();var capture=new CaptureSmtp();
        f.ConfigureHost=b=>{b.UseSetting("Notifications:Mode","Local").UseSetting("Notifications:NewsletterEnabled","false");
            b.ConfigureServices(s=>{s.RemoveAll<INotificationAdapter>();s.AddSingleton<INotificationAdapter>(capture);});};
        await using(var scope=f.Factory.Services.CreateAsyncScope()){
            scope.ServiceProvider.GetRequiredService<NotificationService>().Queue(new("NewsletterConfirmation","test@example.invalid","TEST ONLY","TEST ONLY"));
            await scope.ServiceProvider.GetRequiredService<TheRipplers.Api.Infrastructure.RipplersDbContext>().SaveChangesAsync();}
        await new NotificationProcessor(f.Factory.Services.GetRequiredService<IServiceScopeFactory>(),f.Clock,NullLogger<NotificationProcessor>.Instance).ProcessBatchAsync(default);
        Assert.HasCount(0,capture.Sent);await using var db=f.OpenDb();Assert.AreEqual("Blocked",(await db.NotificationDeliveries.SingleAsync()).Status);
    }

    private sealed class CaptureSmtp:INotificationAdapter
    {
        public string Name=>"GmailSmtp";public bool Enabled=>true;public List<NotificationEnvelope> Sent{get;}=[];
        public Task DeliverAsync(NotificationEnvelope e,Guid id,CancellationToken ct){Sent.Add(e);return Task.CompletedTask;}
    }
}
