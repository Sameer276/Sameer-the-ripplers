using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TheRipplers.Api.Infrastructure;
using TheRipplers.Api.Modules.Engagement;
using TheRipplers.Api.Modules.Shopping;

namespace TheRipplers.Api.Tests;

[TestClass]
public sealed class OrderEmailTests
{
    [TestMethod]
    public async Task Product_photos_prefer_variant_then_primary_and_are_small_embedded_jpegs()
    {
        await using var f=await PostgresFixture.CreateAsync();Configure(f);var seed=await ShoppingFixture.SeedAsync(f);
        await using var scope=f.Factory.Services.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<RipplersDbContext>();
        var storage=scope.ServiceProvider.GetRequiredService<TheRipplers.Api.Modules.Catalog.CatalogObjectStorage>();
        async Task<TheRipplers.Api.Modules.Catalog.ProductMedia> Upload(SkiaSharp.SKColor color,int order)
        {
            using var bitmap=new SkiaSharp.SKBitmap(256,340);using(var canvas=new SkiaSharp.SKCanvas(bitmap))canvas.Clear(color);
            using var image=SkiaSharp.SKImage.FromBitmap(bitmap);using var data=image.Encode(SkiaSharp.SKEncodedImageFormat.Png,100);
            using var stream=new MemoryStream(data.ToArray());var media=await storage.UploadAsync(seed.ProductId,stream,stream.Length,default);media.SortOrder=order;db.ProductMedia.Add(media);return media;
        }
        var primary=await Upload(SkiaSharp.SKColors.Red,0);var selected=await Upload(SkiaSharp.SKColors.Blue,1);
        (await db.ProductVariants.SingleAsync(v=>v.Id==seed.VariantId)).MediaId=selected.Id;await db.SaveChangesAsync();
        var order=new CustomerOrder{Number="TEST ONLY image email",CreatedAt=DateTimeOffset.UtcNow,DeliverySnapshot="{\"Details\":{\"FullName\":\"TEST ONLY\"},\"City\":\"TEST ONLY\",\"Province\":\"TEST ONLY\"}",Items=[new(){VariantId=seed.VariantId,Title="TEST ONLY variant image",Quantity=1},new(){VariantId=seed.EmptyVariantId,Title="TEST ONLY primary image",Quantity=1}]};
        var photos=await scope.ServiceProvider.GetRequiredService<OrderEmailImages>().PrepareAsync(order,default);
        Assert.HasCount(2,photos.Images);Assert.AreEqual("product-"+selected.Id.ToString("N"),photos.ByVariant[seed.VariantId]);Assert.AreEqual("product-"+primary.Id.ToString("N"),photos.ByVariant[seed.EmptyVariantId]);
        foreach(var photo in photos.Images){using var bitmap=SkiaSharp.SKBitmap.Decode(photo.Data);Assert.AreEqual(160,bitmap.Width);Assert.AreEqual(212,bitmap.Height);Assert.IsLessThan(64000,photo.Data.Length);Assert.AreEqual((byte)0xff,photo.Data[0]);Assert.AreEqual((byte)0xd8,photo.Data[1]);}
        var envelope=OrderEmailTemplate.Create(order,"test@example.invalid",false,photos);StringAssert.Contains(envelope.HtmlBody!,"src='cid:product-");Assert.HasCount(2,envelope.Images!);Assert.DoesNotContain("https://localhost",envelope.HtmlBody!);
        using(var mime=GmailNotificationAdapter.Compose(envelope,"test@example.invalid",Guid.NewGuid())){Assert.HasCount(1,mime.AlternateViews);Assert.HasCount(2,mime.AlternateViews[0].LinkedResources);Assert.AreEqual("image/jpeg",mime.AlternateViews[0].LinkedResources[0].ContentType.MediaType);StringAssert.Contains(mime.AlternateViews[0].LinkedResources[0].ContentId,"product-");}
        var preview=envelope.HtmlBody!;foreach(var photo in photos.Images)preview=preview.Replace("cid:"+photo.ContentId,"data:image/jpeg;base64,"+Convert.ToBase64String(photo.Data));
        var root=new DirectoryInfo(AppContext.BaseDirectory);while(root is not null&&!File.Exists(Path.Combine(root.FullName,"global.json")))root=root.Parent;
        if(root is not null){Directory.CreateDirectory(Path.Combine(root.FullName,".local"));await File.WriteAllTextAsync(Path.Combine(root.FullName,".local/email-images-preview.html"),preview);}
        var broken=new TheRipplers.Api.Modules.Catalog.ProductMedia{ProductId=seed.ProductId,ObjectKey="public/catalog/"+f.StorageNamespace+"/missing.webp",ContentType="image/webp",Width=160,Height=212,SizeBytes=100,SortOrder=100};db.ProductMedia.Add(broken);
        (await db.ProductVariants.SingleAsync(v=>v.Id==seed.VariantId)).MediaId=broken.Id;await db.SaveChangesAsync();
        var missing=await scope.ServiceProvider.GetRequiredService<OrderEmailImages>().PrepareAsync(order,default);
        Assert.IsFalse(missing.ByVariant.ContainsKey(seed.VariantId));Assert.IsTrue(missing.ByVariant.ContainsKey(seed.EmptyVariantId));
    }
    [TestMethod]
    public async Task Saved_order_fans_out_two_encrypted_messages_once_with_full_html_details()
    {
        await using var f=await PostgresFixture.CreateAsync();
        Configure(f);var seed=await ShoppingFixture.SeedAsync(f);using var guest=await ShoppingFixture.GuestAsync(f);
        await ShoppingFixture.ItemAsync(guest,seed.VariantId,2);
        var delivery=seed.Delivery() with { Email="customer@example.invalid",FullName="TEST <script>alert(1)</script>" };
        var quoteResponse=await guest.PostAsJsonAsync("/api/v1/shopping/checkout/quote",new QuoteInput(delivery));quoteResponse.EnsureSuccessStatusCode();
        var quote=(await quoteResponse.Content.ReadFromJsonAsync<QuoteDto>())!;
        guest.DefaultRequestHeaders.Add("Idempotency-Key",Guid.NewGuid().ToString());
        var input=new PlaceOrderInput(quote.Id,delivery);
        var placed=await guest.PostAsJsonAsync("/api/v1/shopping/checkout/orders",input);Assert.AreEqual(HttpStatusCode.OK,placed.StatusCode);
        Assert.AreEqual(HttpStatusCode.OK,(await guest.PostAsJsonAsync("/api/v1/shopping/checkout/orders",input)).StatusCode);
        var processor=Processor(f);await processor.ProcessBatchAsync(default);await processor.ProcessBatchAsync(default);
        await using var scope=f.Factory.Services.CreateAsyncScope();var service=scope.ServiceProvider.GetRequiredService<NotificationService>();
        await using var db=f.OpenDb();Assert.AreEqual(1,await db.Orders.CountAsync());
        var delivered=await db.NotificationDeliveries.Where(d=>d.Status=="Local").ToArrayAsync();Assert.HasCount(2,delivered);
        var messages=delivered.Select(d=>service.Read(d.ProtectedContent!)).ToArray();
        Assert.HasCount(2,messages);
        CollectionAssert.AreEquivalent(new[]{"owner@example.invalid","customer@example.invalid"},messages.Select(m=>m.Recipient).ToArray());
        foreach(var m in messages){StringAssert.Contains(m.Body,"TEST ONLY Checkout T-Shirt");StringAssert.Contains(m.Body,"Qty 2");StringAssert.Contains(m.Body,"PKR 2,000.00");StringAssert.Contains(m.Body,"Shipping: PKR 250.00");StringAssert.Contains(m.Body,"Total: PKR 2,300.00");StringAssert.Contains(m.Body,"TEST ONLY Address");StringAssert.Contains(m.Body,"Cash on Delivery");StringAssert.Contains(m.Body,"PKT");StringAssert.Contains(m.HtmlBody!,"&lt;script&gt;");Assert.DoesNotContain("<script>",m.HtmlBody!);}
        Assert.IsFalse((await db.OutboxMessages.ToArrayAsync()).Any(o=>o.Payload.Contains("customer@example.invalid")));
    }

    [TestMethod]
    public async Task Smtp_failure_preserves_saved_order_and_does_not_resend_an_uncertain_message()
    {
        await using var f=await PostgresFixture.CreateAsync();var adapter=new FailedSmtp();Configure(f,adapter);
        var seed=await ShoppingFixture.SeedAsync(f);using var guest=await ShoppingFixture.GuestAsync(f);await ShoppingFixture.ItemAsync(guest,seed.VariantId,1);
        Assert.AreEqual(HttpStatusCode.OK,(await seed.PlaceAsync(guest,await seed.QuoteAsync(guest),Guid.NewGuid())).StatusCode);
        var processor=Processor(f);await processor.ProcessBatchAsync(default);f.Clock.Advance(TimeSpan.FromDays(1));await processor.ProcessBatchAsync(default);
        await using var db=f.OpenDb();Assert.AreEqual(1,await db.Orders.CountAsync());Assert.AreEqual(1,adapter.Attempts);
        Assert.AreEqual(1,await db.NotificationDeliveries.CountAsync(d=>d.Status=="Failed"));Assert.AreEqual(0,await db.NotificationDeliveries.CountAsync(d=>d.Status=="Sent"));
    }

    [TestMethod]
    public async Task Abandoned_smtp_claim_is_not_sent_again_after_restart()
    {
        await using var f=await PostgresFixture.CreateAsync();var adapter=new FailedSmtp();Configure(f,adapter);
        await using(var scope=f.Factory.Services.CreateAsyncScope()){
            var service=scope.ServiceProvider.GetRequiredService<NotificationService>();var db=scope.ServiceProvider.GetRequiredService<RipplersDbContext>();
            service.Queue(new("OrderOwner","owner@example.invalid","TEST ONLY","TEST ONLY"));await db.SaveChangesAsync();
            var job=await db.OutboxMessages.SingleAsync();db.NotificationDeliveries.Add(new(){OutboxId=job.Id,Kind=job.Type,Status="Queued",Provider="GmailSmtp"});await db.SaveChangesAsync();
        }
        await Processor(f).ProcessBatchAsync(default);Assert.AreEqual(0,adapter.Attempts);
        await using var read=f.OpenDb();Assert.AreEqual("Failed",(await read.NotificationDeliveries.SingleAsync()).Status);Assert.IsNotNull((await read.OutboxMessages.SingleAsync()).ProcessedAt);
        using var admin=await AdminCatalogTests.StaffAsync(f);
        var deliveryId=(await read.NotificationDeliveries.SingleAsync()).Id;
        Assert.AreEqual(HttpStatusCode.Conflict,(await admin.PostAsJsonAsync($"/api/v1/admin/marketing/notifications/{deliveryId}/retry",new{})).StatusCode);
    }

    private static NotificationProcessor Processor(PostgresFixture f)=>new(f.Factory.Services.GetRequiredService<IServiceScopeFactory>(),f.Clock,NullLogger<NotificationProcessor>.Instance);
    private static void Configure(PostgresFixture f,INotificationAdapter? adapter=null)=>f.ConfigureHost=b=>{
        b.UseSetting("Notifications:Mode","Local").UseSetting("Notifications:TransactionalEnabled","true").UseSetting("Notifications:OrderEmailsEnabled","true").UseSetting("Notifications:OrderRecipient","owner@example.invalid").UseSetting("Shopping:MinimumReviewSeconds","0");
        if(adapter!=null)b.ConfigureServices(s=>{s.RemoveAll<INotificationAdapter>();s.AddSingleton(adapter);});
    };
    private sealed class FailedSmtp:INotificationAdapter
    {
        public string Name=>"GmailSmtp";public bool Enabled=>true;public int Attempts{get;private set;}
        public Task DeliverAsync(NotificationEnvelope e,Guid id,CancellationToken ct){Attempts++;throw new IOException("TEST ONLY uncertain SMTP result");}
    }
}
