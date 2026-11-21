using TheRipplers.Api.Modules.Shopping;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TheRipplers.Api.Domain;
using TheRipplers.Api.Modules.Catalog;
using TheRipplers.Api.Modules.Identity;
using TheRipplers.Api.Modules.Inventory;

namespace TheRipplers.Api.Infrastructure;

internal static class FoundationMapping
{
    public static void Configure(ModelBuilder b)
    {
        b.Entity<ApplicationUser>().ToTable("users", table => table.HasCheckConstraint("ck_users_kind", "kind IN ('Customer','Staff')"));
        b.Entity<ApplicationUser>().Property(user => user.Kind).HasConversion<string>().HasMaxLength(20);
        b.Entity<ApplicationUser>().HasIndex(user => user.NormalizedEmail).IsUnique();
        b.Entity<IdentityRole<Guid>>().ToTable("roles");
        b.Entity<IdentityUserRole<Guid>>().ToTable("user_roles");
        b.Entity<IdentityUserClaim<Guid>>().ToTable("user_claims");
        b.Entity<IdentityRoleClaim<Guid>>().ToTable("role_claims");
        b.Entity<IdentityUserLogin<Guid>>().ToTable("user_logins");
        b.Entity<IdentityUserToken<Guid>>().ToTable("user_tokens");
        b.Entity<IdentityRole<Guid>>().HasData(Access.Roles.Select((name, index) => new IdentityRole<Guid>
        {
            Id = Guid.Parse($"00000000-0000-4000-8000-{index + 1:D12}"), Name = name,
            NormalizedName = name.ToUpperInvariant(), ConcurrencyStamp = "phase-2-system-role"
        }));

        b.Entity<Customer>().ToTable("customers", table => table.HasCheckConstraint("ck_customer_phone", "phone IS NULL OR phone ~ '^\\+923[0-9]{9}$'"));
        b.Entity<Customer>().HasOne(customer => customer.User).WithOne().HasForeignKey<Customer>(customer => customer.UserId);
        b.Entity<CustomerAddress>().ToTable("customer_addresses", table => table.HasCheckConstraint("ck_address_phone", "phone ~ '^\\+923[0-9]{9}$'"));
        b.Entity<CustomerAddress>().HasOne(address => address.Customer).WithMany(customer => customer.Addresses).HasForeignKey(address => address.CustomerId);
        b.Entity<Province>().ToTable("provinces");
        b.Entity<Province>().HasIndex(province => province.Name).IsUnique();
        b.Entity<City>().ToTable("cities");
        b.Entity<City>().HasAlternateKey(city => new { city.Id, city.ProvinceId });
        b.Entity<City>().HasIndex(city => new { city.ProvinceId, city.Name }).IsUnique();
        b.Entity<CustomerAddress>().HasOne(address => address.City).WithMany().HasForeignKey(address => new { address.CityId, address.ProvinceId })
            .HasPrincipalKey(city => new { city.Id, city.ProvinceId });

        b.Entity<Product>().ToTable("products", table =>
        {
            table.HasCheckConstraint("ck_product_slug", "slug ~ '^[a-z0-9]+(-[a-z0-9]+)*$'");
            table.HasCheckConstraint("ck_product_status", "status IN ('Draft','Active','Archived')");
        });
        b.Entity<Product>().HasIndex(product => product.Slug).IsUnique();
        b.Entity<Product>().Property(product => product.DescriptionDocument).HasColumnType("jsonb");
        b.Entity<Product>().Property(product => product.AttributesJson).HasColumnType("jsonb").HasDefaultValue("[]");
        b.Entity<Product>().HasIndex(product => new { product.Status, product.CreatedAt, product.Id });
        b.Entity<Product>().HasIndex(product => new { product.Status, product.IsFeatured, product.CreatedAt, product.Id });
        b.Entity<Product>().Property<NpgsqlTypes.NpgsqlTsVector>("SearchVector").HasComputedColumnSql("to_tsvector('simple', coalesce(title, '') || ' ' || coalesce(description, ''))", stored: true);
        b.Entity<Product>().HasIndex("SearchVector").HasMethod("GIN");
        b.Entity<Product>().Property(product => product.Status).HasConversion<string>().HasMaxLength(20);
        b.Entity<Vendor>().ToTable("vendors");
        b.Entity<Vendor>().HasIndex(vendor => vendor.Name).IsUnique();
        b.Entity<ProductType>().ToTable("product_types");
        b.Entity<ProductType>().HasIndex(type => type.Name).IsUnique();
        b.Entity<Category>().ToTable("categories", table =>
        {
            table.HasCheckConstraint("ck_category_slug", "slug ~ '^[a-z0-9]+(-[a-z0-9]+)*$'");
            table.HasCheckConstraint("ck_category_not_self", "id <> parent_id");
        });
        b.Entity<Category>().HasIndex(category => category.Slug).IsUnique();
        b.Entity<Category>().HasIndex(category => new { category.ParentId, category.SortOrder, category.Name, category.Id });
        b.Entity<Collection>().ToTable("collections", table =>
        {
            table.HasCheckConstraint("ck_collection_slug", "slug ~ '^[a-z0-9]+(-[a-z0-9]+)*$'");
            table.HasCheckConstraint("ck_collection_status", "status IN ('Draft','Active','Archived')");
        });
        b.Entity<Collection>().HasIndex(collection => collection.Slug).IsUnique();
        b.Entity<Collection>().HasIndex(collection => new { collection.Status, collection.IsFeatured, collection.CreatedAt, collection.Id });
        b.Entity<Collection>().Property(collection => collection.Status).HasConversion<string>().HasMaxLength(20);
        b.Entity<ProductCategory>().ToTable("product_categories").HasKey(link => new { link.ProductId, link.CategoryId });
        b.Entity<ProductCollection>().ToTable("product_collections").HasKey(link => new { link.ProductId, link.CollectionId });
        b.Entity<ProductCollection>().HasIndex(link => new { link.CollectionId, link.SortOrder, link.ProductId });
        b.Entity<ProductVariant>().ToTable("product_variants", table =>
        {
            table.HasCheckConstraint("ck_variant_money", "price >= 0 AND (compare_at_price IS NULL OR compare_at_price >= 0) AND (cost IS NULL OR cost >= 0)");
            table.HasCheckConstraint("ck_variant_currency", "currency = 'PKR'");
            table.HasCheckConstraint("ck_variant_dimensions", "weight_kg >= 0 AND length_cm >= 0 AND width_cm >= 0 AND height_cm >= 0");
            table.HasCheckConstraint("ck_variant_sku", "sku IS NULL OR (length(trim(sku)) > 0 AND sku = upper(sku))");
        });
        b.Entity<ProductVariant>().HasOne(variant => variant.Product).WithMany(product => product.Variants).HasForeignKey(variant => variant.ProductId);
        b.Entity<ProductVariant>().HasAlternateKey(variant => new { variant.Id, variant.ProductId });
        b.Entity<ProductVariant>().HasIndex(variant => variant.Sku).IsUnique();
        b.Entity<ProductVariant>().HasIndex(variant => variant.Barcode);
        b.Entity<ProductVariant>().HasIndex(variant => new { variant.ProductId, variant.OptionSignature }).IsUnique().HasFilter("archived_at IS NULL AND option_signature IS NOT NULL");
        b.Entity<ProductVariant>().ToTable("product_variants", table => table.HasCheckConstraint("ck_variant_threshold", "low_stock_threshold >= 0"));
        b.Entity<ProductMedia>().HasAlternateKey(media => new { media.Id, media.ProductId });
        b.Entity<ProductVariant>().HasOne<ProductMedia>().WithMany().HasForeignKey(variant => new { variant.MediaId, variant.ProductId }).HasPrincipalKey(media => new { media.Id, media.ProductId });
        b.Entity<ProductVariant>().HasIndex(variant => variant.ProductId);
        b.Entity<ProductVariant>().HasIndex(variant => new { variant.ProductId, variant.Price, variant.Id }).HasFilter("archived_at IS NULL");
        b.Entity<ProductOption>().ToTable("product_options");
        b.Entity<ProductOption>().HasOne(option => option.Product).WithMany(product => product.Options).HasForeignKey(option => option.ProductId);
        b.Entity<ProductOption>().HasAlternateKey(option => new { option.Id, option.ProductId });
        b.Entity<ProductOption>().HasIndex(option => new { option.ProductId, option.Name }).IsUnique();
        b.Entity<ProductOptionValue>().ToTable("product_option_values");
        b.Entity<ProductOptionValue>().HasOne(value => value.Option).WithMany(option => option.Values)
            .HasForeignKey(value => new { value.OptionId, value.ProductId }).HasPrincipalKey(option => new { option.Id, option.ProductId });
        b.Entity<ProductOptionValue>().HasAlternateKey(value => new { value.Id, value.OptionId, value.ProductId });
        b.Entity<ProductOptionValue>().HasIndex(value => new { value.OptionId, value.Label }).IsUnique();
        b.Entity<ProductOptionValue>().HasIndex(value => value.Label);
        b.Entity<VariantOptionValue>().ToTable("variant_option_values").HasKey(link => new { link.VariantId, link.OptionId });
        b.Entity<VariantOptionValue>().HasOne(link => link.Variant).WithMany(variant => variant.OptionValues)
            .HasForeignKey(link => new { link.VariantId, link.ProductId }).HasPrincipalKey(variant => new { variant.Id, variant.ProductId });
        b.Entity<VariantOptionValue>().HasOne(link => link.OptionValue).WithMany()
            .HasForeignKey(link => new { link.OptionValueId, link.OptionId, link.ProductId }).HasPrincipalKey(value => new { value.Id, value.OptionId, value.ProductId });
        b.Entity<ProductMedia>().ToTable("product_media", table => table.HasCheckConstraint("ck_media_size", "size_bytes > 0 AND width > 0 AND height > 0"));
        b.Entity<ProductMedia>().HasIndex(media => media.ObjectKey).IsUnique();
        b.Entity<ProductMedia>().HasIndex(media => new { media.ProductId, media.SortOrder });
        b.Entity<ProductMediaSource>().ToTable("product_media_sources", table => table.HasCheckConstraint("ck_media_source_size", "size_bytes > 0 AND width > 0 AND height > 0"));
        b.Entity<ProductMediaSource>().HasOne(source => source.Media).WithMany(media => media.Sources).HasForeignKey(source => source.MediaId);
        b.Entity<ProductMediaSource>().HasIndex(source => new { source.MediaId, source.Width }).IsUnique();
        b.Entity<ProductMediaSource>().HasIndex(source => source.ObjectKey).IsUnique();
        b.Entity<Tag>().ToTable("tags");
        b.Entity<Tag>().HasIndex(tag => tag.Name).IsUnique();
        b.Entity<ProductTag>().ToTable("product_tags").HasKey(link => new { link.ProductId, link.TagId });

        b.Entity<InventoryLocation>().ToTable("inventory_locations");
        b.Entity<InventoryBalance>().ToTable("inventory_balances", table => table.HasCheckConstraint("ck_inventory_available", "on_hand >= 0 AND reserved >= 0 AND reserved <= on_hand"))
            .HasKey(balance => new { balance.VariantId, balance.LocationId });
        b.Entity<InventoryBalance>().Property(balance => balance.Version).IsRowVersion();
        b.Entity<InventoryReservation>().ToTable("inventory_reservations", table =>
        {
            table.HasCheckConstraint("ck_reservation_state", "state IN ('Active','Released','Committed','Expired')");
            table.HasCheckConstraint("ck_reservation_expiry", "expires_at > created_at");
        });
        b.Entity<InventoryReservation>().Property(reservation => reservation.State).HasConversion<string>().HasMaxLength(20);
        b.Entity<InventoryReservation>().HasIndex(reservation => reservation.ExpiresAt).HasFilter("state = 'Active'");
        b.Entity<InventoryAllocation>().ToTable("inventory_allocations", table => table.HasCheckConstraint("ck_allocation_quantity", "quantity > 0"))
            .HasKey(allocation => new { allocation.ReservationId, allocation.VariantId, allocation.LocationId });
        b.Entity<InventoryAllocation>().HasOne(allocation => allocation.Reservation).WithMany(reservation => reservation.Allocations).HasForeignKey(allocation => allocation.ReservationId);
        b.Entity<InventoryAllocation>().HasOne(allocation => allocation.Balance).WithMany().HasForeignKey(allocation => new { allocation.VariantId, allocation.LocationId });
        b.Entity<InventoryMovement>().ToTable("inventory_movements", table =>
            table.HasCheckConstraint("ck_movement_kind", "kind IN ('Adjustment','Reservation','Release','Commitment','Expiry')"));
        b.Entity<InventoryMovement>().Property(movement => movement.Kind).HasConversion<string>().HasMaxLength(20);
        b.Entity<InventoryMovement>().HasOne(movement => movement.Balance).WithMany().HasForeignKey(movement => new { movement.VariantId, movement.LocationId });
        b.Entity<InventoryMovement>().HasIndex(movement => new { movement.OperationId, movement.VariantId, movement.LocationId, movement.Kind }).IsUnique();
        b.Entity<InventoryMovement>().HasIndex(movement => new { movement.VariantId, movement.LocationId, movement.CreatedAt });
        b.Entity<InventoryMovement>().HasIndex(movement => new { movement.VariantId, movement.CreatedAt, movement.Id });
        b.Entity<InventoryMovement>().HasIndex(movement => movement.OperationId).IsUnique().HasFilter("kind = 'Adjustment'");
        b.Entity<AuditLog>().ToTable("audit_logs");
        b.Entity<AuditLog>().HasIndex(log => new { log.EntityType, log.EntityId, log.CreatedAt });
        b.Entity<OutboxMessage>().ToTable("outbox_messages", table => table.HasCheckConstraint("ck_outbox_attempts", "attempts >= 0"));
        b.Entity<OutboxMessage>().Property(message => message.Payload).HasColumnType("jsonb");
        b.Entity<OutboxMessage>().HasIndex(message => message.NextAttemptAt).HasFilter("processed_at IS NULL");
        b.Entity<BrandSetting>().ToTable("brand_settings");
        b.Entity<BrandSetting>().HasIndex(setting => setting.Key).IsUnique();
        b.Entity<CommerceSetting>().ToTable("commerce_settings");
        b.Entity<CommerceSetting>().HasIndex(setting => setting.Key).IsUnique();

        TheRipplers.Api.Modules.Shopping.ShoppingMapping.Configure(b);
        TheRipplers.Api.Modules.Shopping.FulfillmentMapping.Configure(b);
        TheRipplers.Api.Modules.Engagement.EngagementMapping.Configure(b);
        NationalShippingMapping.Configure(b);
        b.Entity<TheRipplers.Api.Modules.Reviews.CustomerReview>().ToTable("customer_reviews", table =>
        {
            table.HasCheckConstraint("ck_review_rating", "rating BETWEEN 1 AND 5");
            table.HasCheckConstraint("ck_review_order", "display_order BETWEEN 0 AND 1000000");
            table.HasCheckConstraint("ck_review_text", "length(btrim(customer_name)) > 0 AND length(btrim(title)) > 0 AND length(btrim(description)) > 0");
        });
        b.Entity<TheRipplers.Api.Modules.Reviews.CustomerReviewImage>().Property(r => r.SourcesJson).HasColumnType("jsonb");
        b.Entity<TheRipplers.Api.Modules.Reviews.CustomerReview>().HasIndex(r => new { r.IsPublished, r.DisplayOrder, r.CreatedAt, r.Id }).IsDescending(false, false, true, true);
        b.Entity<TheRipplers.Api.Modules.Reviews.CustomerReview>().HasOne(r => r.Product).WithMany().HasForeignKey(r => r.ProductId);
        b.Entity<TheRipplers.Api.Modules.Reviews.CustomerReviewImage>().ToTable("customer_review_images", t => t.HasCheckConstraint("ck_review_image_order", "display_order BETWEEN 0 AND 2"));
        b.Entity<TheRipplers.Api.Modules.Reviews.CustomerReviewImage>().HasOne(i => i.Review).WithMany().HasForeignKey(i => i.ReviewId);
        b.Entity<TheRipplers.Api.Modules.Reviews.CustomerReviewImage>().HasIndex(i => new { i.ReviewId, i.DisplayOrder });
        foreach (var entity in b.Model.GetEntityTypes())
        {
            if (typeof(Entity).IsAssignableFrom(entity.ClrType))
            {
                b.Entity(entity.ClrType).HasBaseType((Type?)null);
                b.Entity(entity.ClrType).Property(nameof(Entity.Version)).IsRowVersion();
                b.Entity(entity.ClrType).Property(nameof(Entity.CreatedAt)).HasDefaultValueSql("now()");
                b.Entity(entity.ClrType).Property(nameof(Entity.UpdatedAt)).HasDefaultValueSql("now()");
            }
            foreach (var property in entity.GetProperties())
            {
                property.SetColumnName(property.Name == "Version" && property.ClrType == typeof(uint) ? "xmin" : Snake(property.Name));
                if (property.ClrType == typeof(decimal) || property.ClrType == typeof(decimal?))
                { property.SetPrecision(18); property.SetScale(2); }
            }
            foreach (var foreignKey in entity.GetForeignKeys()) foreignKey.DeleteBehavior =
                entity.ClrType == typeof(TheRipplers.Api.Modules.Reviews.CustomerReview) ? DeleteBehavior.SetNull : DeleteBehavior.Restrict;
        }
    }

    private static string Snake(string name) => System.Text.RegularExpressions.Regex.Replace(name, "([a-z0-9])([A-Z])", "$1_$2").ToLowerInvariant();
}
