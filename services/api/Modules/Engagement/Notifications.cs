using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using TheRipplers.Api.Infrastructure;
using TheRipplers.Api.Modules.Shopping;

namespace TheRipplers.Api.Modules.Engagement;

public sealed record NotificationEnvelope(string Kind,string Recipient,string Subject,string Body,Guid? SubscriptionId=null,string? HtmlBody=null,NotificationImage[]? Images=null);
public interface INotificationAdapter
{
    string Name { get; }
    bool Enabled { get; }
    // Durable key for each recipient delivery. SMTP uses a persisted send claim because it has no idempotency API.
    Task DeliverAsync(NotificationEnvelope envelope,Guid idempotencyKey,CancellationToken ct);
}
public sealed class DisabledNotificationAdapter : INotificationAdapter
{
    public string Name=>"Disabled";public bool Enabled=>false;
    public Task DeliverAsync(NotificationEnvelope envelope,Guid idempotencyKey,CancellationToken ct)=>throw new InvalidOperationException("No notification provider is approved.");
}
public sealed class LocalNotificationAdapter : INotificationAdapter
{
    public string Name=>"Local";public bool Enabled=>true;
    public Task DeliverAsync(NotificationEnvelope envelope,Guid idempotencyKey,CancellationToken ct)=>Task.CompletedTask;
}
public sealed class NotificationService(RipplersDbContext db,IDataProtectionProvider protection,IConfiguration config,IWebHostEnvironment environment)
{
    public const string Purpose="Ripplers.Notifications.v1";
    private readonly IDataProtector protector=protection.CreateProtector(Purpose);
    public static readonly JsonSerializerOptions Json=new(JsonSerializerDefaults.Web);
    public string Protect(NotificationEnvelope envelope)=>protector.Protect(JsonSerializer.Serialize(envelope,Json));
    public NotificationEnvelope Read(string body)=>JsonSerializer.Deserialize<NotificationEnvelope>(protector.Unprotect(body),Json)!;
    public void Queue(NotificationEnvelope envelope)=>db.OutboxMessages.Add(new OutboxMessage{Type="Notification."+envelope.Kind,Payload=JsonSerializer.Serialize(new{Protected=Protect(envelope)})});
    public string PublicOrigin
    {
        get
        {
            var origin=config["Storefront:PublicOrigin"]??(environment.IsDevelopment()?"https://localhost:7080":environment.IsEnvironment("Testing")?"https://localhost":null);
            if(!Uri.TryCreate(origin,UriKind.Absolute,out var uri)||uri.Scheme!="https"||uri.UserInfo.Length>0||uri.AbsolutePath!="/"||uri.Query.Length>0||uri.Fragment.Length>0)throw new Domain.DomainException(503,"Configure an approved HTTPS storefront origin.");
            return uri.GetLeftPart(UriPartial.Authority);
        }
    }
}
public sealed class NotificationProcessor(IServiceScopeFactory scopes,TimeProvider clock,ILogger<NotificationProcessor> logger):BackgroundService
{
    public async Task<int> ProcessBatchAsync(CancellationToken ct)
    {
        var processed=0;for(var i=0;i<20;i++){var count=await ProcessOneAsync(ct);processed+=count;if(count==0)break;}
        await using var scope=scopes.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<RipplersDbContext>();var threshold=clock.GetUtcNow().AddDays(-2);
        await db.NotificationDeliveries.Where(d=>d.Status=="Local"&&d.DeliveredAt<threshold&&d.ProtectedContent!=null).ExecuteUpdateAsync(s=>s.SetProperty(d=>d.ProtectedContent,(string?)null),ct);return processed;
    }
    private async Task<int> ProcessOneAsync(CancellationToken ct)
    {
        await using var scope=scopes.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<RipplersDbContext>();var adapter=scope.ServiceProvider.GetRequiredService<INotificationAdapter>();var messages=scope.ServiceProvider.GetRequiredService<NotificationService>();var config=scope.ServiceProvider.GetRequiredService<IConfiguration>();
        var committed=false;var now=clock.GetUtcNow();await using var tx=await db.Database.BeginTransactionAsync(ct);
        var jobs=await db.OutboxMessages.FromSqlInterpolated($"SELECT o.*, o.xmin FROM ripplers.outbox_messages o WHERE (type LIKE 'Notification.%' OR type IN ('Order.Placed','Order.Updated','Order.Cancelled','Order.ShippingUpdated')) AND processed_at IS NULL AND (next_attempt_at IS NULL OR next_attempt_at <= {now}) ORDER BY created_at,id LIMIT 1 FOR UPDATE SKIP LOCKED").ToArrayAsync(ct);
        foreach(var job in jobs)
        {
            var delivery=await db.NotificationDeliveries.SingleOrDefaultAsync(d=>d.OutboxId==job.Id,ct);if(delivery is null){delivery=new NotificationDelivery{OutboxId=job.Id,Kind=job.Type};db.NotificationDeliveries.Add(delivery);}
            if(delivery.Status is "Local" or "Sent" or "Skipped"){job.ProcessedAt=now;continue;}
            if(adapter.Name=="GmailSmtp"&&delivery.Provider=="GmailSmtp"&&delivery.Status=="Queued")
            {
                delivery.Status="Failed";job.ProcessedAt=now;
                logger.LogWarning("Notification job {JobId} has an uncertain SMTP outcome; manual reconciliation is required.",job.Id);continue;
            }
            var isOrderEmail=job.Type is "Notification.OrderOwner" or "Notification.OrderCustomer";
            var isNewsletterConfirmation=job.Type=="Notification.NewsletterConfirmation"&&config.GetValue("Notifications:NewsletterEnabled",false);
            if(adapter.Name=="GmailSmtp"&&job.Type!="Order.Placed"&&!isOrderEmail&&!isNewsletterConfirmation){delivery.Status="Blocked";delivery.Provider=adapter.Name;job.NextAttemptAt=now.AddHours(1);continue;}
            if(isOrderEmail&&!config.GetValue("Notifications:TransactionalEnabled",false)){delivery.Status="Blocked";job.NextAttemptAt=now.AddHours(1);continue;}
            if(!adapter.Enabled||!job.Type.StartsWith("Notification.",StringComparison.Ordinal)&&!config.GetValue("Notifications:TransactionalEnabled",false)){delivery.Status="Blocked";delivery.Provider=adapter.Name;job.NextAttemptAt=now.AddHours(1);continue;}
            try
            {
                if(job.Type=="Order.Placed"&&config.GetValue("Notifications:OrderEmailsEnabled",false))
                {
                    var payload=JsonSerializer.Deserialize<JsonElement>(job.Payload);
                    var orderId=(payload.TryGetProperty("Id",out var upper)?upper:payload.GetProperty("id")).GetGuid();
                    var order=await db.Orders.AsNoTracking().Include(o=>o.Items).SingleOrDefaultAsync(o=>o.Id==orderId,ct);
                    if(order is not null&&(!DateTimeOffset.TryParse(config["Notifications:OrderEmailsFromUtc"],out var start)||order.CreatedAt>=start))
                    {
                        var owner=config["Notifications:OrderRecipient"];
                        if(!System.Net.Mail.MailAddress.TryCreate(owner,out _))throw new InvalidOperationException("Configure an order notification recipient.");
                        var photos=await scope.ServiceProvider.GetRequiredService<OrderEmailImages>().PrepareAsync(order,ct);
                        messages.Queue(OrderEmailTemplate.Create(order,owner!,true,photos));
                        var details=JsonSerializer.Deserialize<JsonElement>(order.DeliverySnapshot).GetProperty("Details");
                        var customer=details.TryGetProperty("Email",out var email)?email.GetString():null;
                        if(System.Net.Mail.MailAddress.TryCreate(customer,out _))messages.Queue(OrderEmailTemplate.Create(order,customer!,false,photos));
                    }
                    delivery.Status="Skipped";job.ProcessedAt=now;continue;
                }
                NotificationEnvelope? envelope;
                if(job.Type.StartsWith("Notification.",StringComparison.Ordinal))envelope=messages.Read(JsonSerializer.Deserialize<JsonElement>(job.Payload).GetProperty("Protected").GetString()!);
                else
                {
                    var payload=JsonSerializer.Deserialize<JsonElement>(job.Payload);var id=(payload.TryGetProperty("Id",out var upper)?upper:payload.GetProperty("id")).GetGuid();var o=await db.Orders.AsNoTracking().SingleOrDefaultAsync(o=>o.Id==id,ct);envelope=null;
                    if(o is not null){var details=JsonSerializer.Deserialize<JsonElement>(o.DeliverySnapshot).GetProperty("Details");var email=details.TryGetProperty("Email",out var e)?e.GetString():null;if(!string.IsNullOrWhiteSpace(email)){var state=payload.TryGetProperty("State",out var s)?s.GetString():job.Type=="Order.Cancelled"?"Cancelled":job.Type=="Order.Placed"?"PendingConfirmation":o.State.ToString();envelope=new(job.Type,email,"The Ripplers order "+o.Number,$"Order {o.Number}: {state}. COD status: {(payload.TryGetProperty("Payment",out var paid)?paid.GetString():job.Type is "Order.Placed" or "Order.Cancelled"?"Uncollected":o.PaymentState.ToString())}. Amount: PKR {o.Total:0.00}. Check your private account or tracking link for current details.");}}
                }
                if(envelope?.Kind=="NewsletterConfirmation"&&envelope.SubscriptionId is null)envelope=null;
                if(envelope?.SubscriptionId is Guid subscription)
                {
                    var consent=await db.NewsletterSubscriptions.FromSqlInterpolated($"SELECT s.*,s.xmin FROM ripplers.newsletter_subscriptions s WHERE id={subscription} FOR SHARE").AsNoTracking().SingleOrDefaultAsync(ct);
                    if(envelope.Kind=="NewsletterConfirmation")
                    {
                        if(consent?.Status!="Pending"||consent.ConfirmationExpiresAt<=now||!envelope.Body.Contains("#confirm=",StringComparison.Ordinal)||ShoppingSession.Hash(envelope.Body.Split("#confirm=")[1].Split('\n')[0])!=consent.ConfirmHash)envelope=null;
                    }
                    else if(consent?.Status!="Active")envelope=null;
                }
                if(envelope is null){delivery.Status="Skipped";job.ProcessedAt=now;continue;}
                if(adapter.Name=="GmailSmtp")
                {
                    // Commit the claim before SMTP. On restart, a stale claim is failed for manual review.
                    delivery.Status="Queued";delivery.Provider=adapter.Name;job.NextAttemptAt=now.AddMinutes(5);
                    await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);committed=true;
                }
                using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);timeout.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(config.GetValue("Notifications:DeliveryTimeoutSeconds",10),1,30)));await adapter.DeliverAsync(envelope,job.Id,timeout.Token).WaitAsync(timeout.Token);delivery.Provider=adapter.Name;delivery.Status=adapter.Name=="Local"?"Local":"Sent";delivery.ProtectedContent=adapter.Name=="Local"?messages.Protect(envelope):null;delivery.DeliveredAt=now;job.ProcessedAt=now;
            }
            catch(Exception e)when(e is not OperationCanceledException||!ct.IsCancellationRequested)
            {
                Operations.WorkerFailed("notifications");job.Attempts++;job.NextAttemptAt=now.AddMinutes(Math.Min(1440,Math.Pow(2,Math.Min(job.Attempts,10))));delivery.Status="Failed";delivery.Provider=adapter.Name;if(committed)job.ProcessedAt=now;logger.LogWarning("Notification job {JobId}: {Disposition} ({ExceptionType}).",job.Id,committed?"SMTP outcome requires manual review; automatic resend suppressed":"deferred",e.GetType().Name);
            }
        }
        await db.SaveChangesAsync(ct);if(!committed)await tx.CommitAsync(ct);return jobs.Length;
    }
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        using var timer=new PeriodicTimer(TimeSpan.FromSeconds(15));do{try{await ProcessBatchAsync(ct); Operations.WorkerSucceeded("notifications");}catch(OperationCanceledException)when(ct.IsCancellationRequested){break;}catch(Exception e){Operations.WorkerFailed("notifications");logger.LogWarning("Notification processing deferred ({ExceptionType}).",e.GetType().Name);}}while(await timer.WaitForNextTickAsync(ct));
    }
}
