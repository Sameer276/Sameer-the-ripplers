using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using TheRipplers.Api.Domain;
using TheRipplers.Api.Modules.Catalog;
using TheRipplers.Api.Modules.Identity;
using TheRipplers.Api.Modules.Inventory;
using TheRipplers.Api.Modules.Shopping;
using TheRipplers.Api.Modules.Engagement;

namespace TheRipplers.Api.Infrastructure;

public sealed class RipplersDbContext(DbContextOptions<RipplersDbContext> options, TimeProvider? clock = null)
    : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>(options)
{
    public DbSet<TheRipplers.Api.Modules.Reviews.CustomerReviewImage> CustomerReviewImages => Set<TheRipplers.Api.Modules.Reviews.CustomerReviewImage>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<CustomerAddress> CustomerAddresses => Set<CustomerAddress>();
    public DbSet<Province> Provinces => Set<Province>();
    public DbSet<City> Cities => Set<City>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<ProductVariant> ProductVariants => Set<ProductVariant>();
    public DbSet<ProductOption> ProductOptions => Set<ProductOption>();
    public DbSet<ProductOptionValue> ProductOptionValues => Set<ProductOptionValue>();
    public DbSet<VariantOptionValue> VariantOptionValues => Set<VariantOptionValue>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Collection> Collections => Set<Collection>();
    public DbSet<ProductCategory> ProductCategories => Set<ProductCategory>();
    public DbSet<ProductCollection> ProductCollections => Set<ProductCollection>();
    public DbSet<ProductMedia> ProductMedia => Set<ProductMedia>();
    public DbSet<ProductMediaSource> ProductMediaSources => Set<ProductMediaSource>();
    public DbSet<Vendor> Vendors => Set<Vendor>();
    public DbSet<ProductType> ProductTypes => Set<ProductType>();
    public DbSet<Tag> Tags => Set<Tag>();
    public DbSet<ProductTag> ProductTags => Set<ProductTag>();
    public DbSet<InventoryLocation> InventoryLocations => Set<InventoryLocation>();
    public DbSet<InventoryBalance> InventoryBalances => Set<InventoryBalance>();
    public DbSet<InventoryReservation> InventoryReservations => Set<InventoryReservation>();
    public DbSet<InventoryAllocation> InventoryAllocations => Set<InventoryAllocation>();
    public DbSet<InventoryMovement> InventoryMovements => Set<InventoryMovement>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<BrandSetting> BrandSettings => Set<BrandSetting>();
    public DbSet<CommerceSetting> CommerceSettings => Set<CommerceSetting>();
    public DbSet<ShoppingCart> ShoppingCarts => Set<ShoppingCart>();
    public DbSet<CartItem> CartItems => Set<CartItem>();
    public DbSet<ShippingZone> ShippingZones => Set<ShippingZone>();
    public DbSet<ShippingZoneCity> ShippingZoneCities => Set<ShippingZoneCity>();
    public DbSet<ShippingCourier> ShippingCouriers => Set<ShippingCourier>();
    public DbSet<DeliveryLocality> DeliveryLocalities => Set<DeliveryLocality>();
    public DbSet<CourierCoverage> CourierCoverage => Set<CourierCoverage>();
    public DbSet<ShippingRate> ShippingRates => Set<ShippingRate>();
    public DbSet<CheckoutDiscount> CheckoutDiscounts => Set<CheckoutDiscount>();
    public DbSet<CheckoutQuote> CheckoutQuotes => Set<CheckoutQuote>();
    public DbSet<CustomerOrder> Orders => Set<CustomerOrder>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<OrderStatusHistory> OrderHistory => Set<OrderStatusHistory>();
    public DbSet<OrderAction> OrderActions => Set<OrderAction>();
    public DbSet<OrderShipment> OrderShipments => Set<OrderShipment>();
    public DbSet<ShipmentEvent> ShipmentEvents => Set<ShipmentEvent>();
    public DbSet<CodEntry> CodEntries => Set<CodEntry>();
    public DbSet<OrderRestock> OrderRestocks => Set<OrderRestock>();
    public DbSet<WishlistEntry> WishlistEntries => Set<WishlistEntry>();
    public DbSet<CustomerOrderLink> CustomerOrderLinks => Set<CustomerOrderLink>();
    public DbSet<AccountDeletionRequest> AccountDeletionRequests => Set<AccountDeletionRequest>();
    public DbSet<PasswordRecovery> PasswordRecoveries => Set<PasswordRecovery>();
    public DbSet<OrderTrackingGrant> OrderTrackingGrants => Set<OrderTrackingGrant>();
    public DbSet<CouponProduct> CouponProducts => Set<CouponProduct>();
    public DbSet<CouponCategory> CouponCategories => Set<CouponCategory>();
    public DbSet<ContentDocument> ContentDocuments => Set<ContentDocument>();
    public DbSet<ContentAsset> ContentAssets => Set<ContentAsset>();
    public DbSet<NewsletterSubscription> NewsletterSubscriptions => Set<NewsletterSubscription>();
    public DbSet<NotificationDelivery> NotificationDeliveries => Set<NotificationDelivery>();
    public DbSet<NotificationCampaign> NotificationCampaigns => Set<NotificationCampaign>();
    public DbSet<TheRipplers.Api.Modules.Reviews.CustomerReview> CustomerReviews => Set<TheRipplers.Api.Modules.Reviews.CustomerReview>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasDefaultSchema("ripplers");
        FoundationMapping.Configure(modelBuilder);
    }

    private void PrepareChanges()
    {
        var now = (clock ?? TimeProvider.System).GetUtcNow();
        foreach (var entry in ChangeTracker.Entries().Where(entry => entry.State is EntityState.Added or EntityState.Modified))
        {
            InputValidation.Validate(entry.Entity);
            foreach (var property in entry.Properties.Where(property => property.CurrentValue is decimal))
                if (property.CurrentValue is decimal amount && decimal.Round(amount, 2) != amount)
                    throw new InputException(new() { [property.Metadata.Name] = ["Use at most two decimal places."] });
            if (entry.Entity is Entity entity)
            {
                if (entry.State == EntityState.Added) entity.CreatedAt = now;
                else entry.Property(nameof(Entity.CreatedAt)).IsModified = false;
                entity.UpdatedAt = now;
            }
            if (entry.Entity is ApplicationUser user && entry.State == EntityState.Added) user.CreatedAt = now;
        }
    }
    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        PrepareChanges();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }
    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        PrepareChanges();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }
}
