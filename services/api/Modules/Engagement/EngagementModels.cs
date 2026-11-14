using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using TheRipplers.Api.Domain;
using TheRipplers.Api.Infrastructure;
using TheRipplers.Api.Modules.Identity;
using TheRipplers.Api.Modules.Catalog;
using TheRipplers.Api.Modules.Shopping;

namespace TheRipplers.Api.Modules.Engagement;

public sealed class WishlistEntry
{
    public Guid CustomerId { get; set; }
    public Customer Customer { get; set; } = null!;
    public Guid ProductId { get; set; }
    public Product Product { get; set; } = null!;
}
public sealed class CustomerOrderLink : Entity
{
    public Guid CustomerId { get; set; }
    public Customer Customer { get; set; } = null!;
    public Guid OrderId { get; set; }
    public CustomerOrder Order { get; set; } = null!;
    public Guid CartId { get; set; }
    public ShoppingCart Cart { get; set; } = null!;
}
public sealed class AccountDeletionRequest : Entity
{
    public Guid CustomerId { get; set; }
    public Customer Customer { get; set; } = null!;
    [MaxLength(20)] public string Status { get; set; } = "Pending";
    [MaxLength(500)] public string Reason { get; set; } = "";
    [MaxLength(500)] public string Review { get; set; } = "";
    public Guid? ReviewedById { get; set; }
    public ApplicationUser? ReviewedBy { get; set; }
}
public sealed class PasswordRecovery : Entity
{
    public Guid UserId { get; set; }
    public ApplicationUser User { get; set; } = null!;
    [MaxLength(64)] public string TokenHash { get; set; } = "";
    [MaxLength(64)] public string StampHash { get; set; } = "";
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? UsedAt { get; set; }
}
public sealed class OrderTrackingGrant : Entity
{
    public Guid OrderId { get; set; }
    public CustomerOrder Order { get; set; } = null!;
    [MaxLength(64)] public string TokenHash { get; set; } = "";
    public DateTimeOffset ExpiresAt { get; set; }
}
public sealed class CouponProduct
{
    public Guid DiscountId { get; set; }
    public CheckoutDiscount Discount { get; set; } = null!;
    public Guid ProductId { get; set; }
    public Product Product { get; set; } = null!;
}
public sealed class CouponCategory
{
    public Guid DiscountId { get; set; }
    public CheckoutDiscount Discount { get; set; } = null!;
    public Guid CategoryId { get; set; }
    public Category Category { get; set; } = null!;
}
public enum ContentKind { Page, Banner, Site }
public sealed class ContentDocument : Entity
{
    public ContentKind Kind { get; set; }
    [MaxLength(200)] public string Slug { get; set; } = "";
    public string DraftJson { get; set; } = "{}";
    public string? PublishedJson { get; set; }
    public DateTimeOffset? PublishedAt { get; set; }
    public bool Archived { get; set; }
}
public sealed class ContentAsset : Entity
{
    public Guid DocumentId { get; set; }
    public ContentDocument Document { get; set; } = null!;
    [MaxLength(500)] public string MasterKey { get; set; } = "";
    public string SourcesJson { get; set; } = "[]";
    public int Width { get; set; }
    public int Height { get; set; }
}
public sealed class NewsletterSubscription : Entity
{
    [EmailAddress,MaxLength(254)] public string Email { get; set; } = "";
    [MaxLength(64)] public string EmailHash { get; set; } = "";
    [MaxLength(20)] public string Status { get; set; } = "Pending";
    public DateTimeOffset ConsentAt { get; set; }
    [MaxLength(160)] public string ConsentText { get; set; } = "";
    [MaxLength(64)] public string ConfirmHash { get; set; } = "";
    [MaxLength(64)] public string UnsubscribeHash { get; set; } = "";
    public string ProtectedUnsubscribeToken { get; set; } = "";
    public DateTimeOffset ConfirmationExpiresAt { get; set; }
    public DateTimeOffset? ConfirmedAt { get; set; }
    public DateTimeOffset? UnsubscribedAt { get; set; }
}
public sealed class NotificationDelivery : Entity
{
    public Guid OutboxId { get; set; }
    public OutboxMessage Outbox { get; set; } = null!;
    [MaxLength(100)] public string Kind { get; set; } = "";
    [MaxLength(20)] public string Status { get; set; } = "Queued";
    [MaxLength(100)] public string Provider { get; set; } = "Disabled";
    // Local test bodies are encrypted; admin delivery screens expose status only.
    public string? ProtectedContent { get; set; }
    public DateTimeOffset? DeliveredAt { get; set; }
}
public sealed class NotificationCampaign : Entity
{
    [MaxLength(160)] public string Subject { get; set; } = "";
    [MaxLength(10000)] public string Body { get; set; } = "";
    [MaxLength(20)] public string Status { get; set; } = "Draft";
}

internal static class EngagementMapping
{
    public static void Configure(ModelBuilder b)
    {
        b.Entity<WishlistEntry>().ToTable("customer_wishlist").HasKey(w=>new{w.CustomerId,w.ProductId});
        b.Entity<CustomerOrderLink>().ToTable("customer_order_links");b.Entity<CustomerOrderLink>().HasIndex(l=>l.OrderId).IsUnique();b.Entity<CustomerOrderLink>().HasIndex(l=>new{l.CustomerId,l.CreatedAt});
        b.Entity<AccountDeletionRequest>().ToTable("account_deletion_requests",t=>t.HasCheckConstraint("ck_deletion_status","status IN ('Pending','Reviewed','Withdrawn')"));b.Entity<AccountDeletionRequest>().HasIndex(r=>r.CustomerId).IsUnique().HasFilter("status = 'Pending'");
        b.Entity<PasswordRecovery>().ToTable("password_recovery");b.Entity<PasswordRecovery>().HasIndex(r=>r.TokenHash).IsUnique();b.Entity<PasswordRecovery>().HasIndex(r=>new{r.UserId,r.CreatedAt});
        b.Entity<OrderTrackingGrant>().ToTable("order_tracking_grants");b.Entity<OrderTrackingGrant>().HasIndex(r=>r.TokenHash).IsUnique();b.Entity<OrderTrackingGrant>().HasIndex(r=>r.OrderId).IsUnique();
        b.Entity<CouponProduct>().ToTable("coupon_products").HasKey(c=>new{c.DiscountId,c.ProductId});
        b.Entity<CouponCategory>().ToTable("coupon_categories").HasKey(c=>new{c.DiscountId,c.CategoryId});
        b.Entity<ContentDocument>().ToTable("content_documents",t=>t.HasCheckConstraint("ck_content_kind","kind IN ('Page','Banner','Site')"));b.Entity<ContentDocument>().Property(c=>c.Kind).HasConversion<string>().HasMaxLength(20);b.Entity<ContentDocument>().Property(c=>c.DraftJson).HasColumnType("jsonb");b.Entity<ContentDocument>().Property(c=>c.PublishedJson).HasColumnType("jsonb");b.Entity<ContentDocument>().HasIndex(c=>new{c.Kind,c.Slug}).IsUnique();b.Entity<ContentDocument>().HasIndex(c=>new{c.Kind,c.PublishedAt}).HasFilter("published_json IS NOT NULL AND NOT archived");
        b.Entity<ContentAsset>().ToTable("content_assets");b.Entity<ContentAsset>().Property(a=>a.SourcesJson).HasColumnType("jsonb");
        b.Entity<NewsletterSubscription>().ToTable("newsletter_subscriptions",t=>t.HasCheckConstraint("ck_newsletter_status","status IN ('Pending','Active','Unsubscribed')"));b.Entity<NewsletterSubscription>().HasIndex(s=>s.EmailHash).IsUnique();b.Entity<NewsletterSubscription>().HasIndex(s=>new{s.Status,s.CreatedAt});
        b.Entity<NotificationDelivery>().ToTable("notification_deliveries",t=>t.HasCheckConstraint("ck_delivery_status","status IN ('Queued','Blocked','Local','Sent','Skipped','Failed')"));b.Entity<NotificationDelivery>().HasIndex(d=>d.OutboxId).IsUnique();b.Entity<NotificationDelivery>().HasIndex(d=>new{d.Status,d.CreatedAt});
        b.Entity<NotificationCampaign>().ToTable("notification_campaigns",t=>t.HasCheckConstraint("ck_campaign_status","status IN ('Draft','Queued')"));
    }
}
