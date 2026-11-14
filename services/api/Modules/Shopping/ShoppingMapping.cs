using Microsoft.EntityFrameworkCore;

namespace TheRipplers.Api.Modules.Shopping;

internal static class ShoppingMapping
{
    public static void Configure(ModelBuilder b)
    {
        b.Entity<ShoppingCart>().ToTable("shopping_carts");
        b.Entity<ShoppingCart>().HasIndex(c => c.TokenHash).IsUnique();
        b.Entity<ShoppingCart>().HasIndex(c => c.ExpiresAt);
        b.Entity<ShoppingCart>().HasIndex(c => c.CustomerId);
        b.Entity<CartItem>().ToTable("cart_items",t=>t.HasCheckConstraint("ck_cart_quantity","quantity BETWEEN 1 AND 99 AND seen_price >= 0")).HasKey(i=>new{i.CartId,i.VariantId});
        b.Entity<CartItem>().HasOne(i=>i.Cart).WithMany(c=>c.Items).HasForeignKey(i=>i.CartId);
        b.Entity<ShippingZone>().ToTable("shipping_zones");
        b.Entity<ShippingZoneCity>().ToTable("shipping_zone_cities").HasKey(c=>new{c.ZoneId,c.CityId});
        b.Entity<ShippingZoneCity>().HasOne(c=>c.Zone).WithMany(z=>z.Cities).HasForeignKey(c=>c.ZoneId);
        b.Entity<ShippingZoneCity>().HasIndex(c=>c.CityId).IsUnique();
        b.Entity<ShippingRate>().ToTable("shipping_rates",t=>t.HasCheckConstraint("ck_shipping_money","shipping_fee >= 0 AND cod_fee >= 0 AND (free_shipping_threshold IS NULL OR free_shipping_threshold >= 0)"));
        b.Entity<ShippingRate>().HasIndex(r=>r.ZoneId).IsUnique();
        b.Entity<CheckoutDiscount>().ToTable("checkout_discounts",t=>t.HasCheckConstraint("ck_discount_rules","kind IN ('Fixed','Percent') AND value > 0 AND (kind <> 'Percent' OR value <= 100) AND minimum_subtotal >= 0 AND uses >= 0 AND (usage_limit IS NULL OR (usage_limit > 0 AND uses <= usage_limit)) AND (starts_at IS NULL OR ends_at IS NULL OR ends_at > starts_at)"));
        b.Entity<CheckoutDiscount>().Property(d=>d.Kind).HasConversion<string>().HasMaxLength(20);
        b.Entity<CheckoutDiscount>().HasIndex(d=>d.Code).IsUnique();
        b.Entity<CheckoutQuote>().ToTable("checkout_quotes");
        b.Entity<CheckoutQuote>().HasIndex(q=>new{q.CartId,q.ExpiresAt});
        b.HasSequence<long>("order_number_seq","ripplers");
        b.Entity<CustomerOrder>().ToTable("customer_orders",t=>
        {
            t.HasCheckConstraint("ck_order_states","state IN ('PendingConfirmation','Cancelled','Confirmed','Processing','Packed','Shipped','Delivered','DeliveryFailed','Returned') AND payment_state IN ('Uncollected','Collected','FailedCollection','Refunded') AND currency = 'PKR'");
            t.HasCheckConstraint("ck_order_totals","subtotal >= 0 AND discount_amount >= 0 AND discount_amount <= subtotal AND shipping_fee >= 0 AND cod_fee >= 0 AND total = subtotal - discount_amount + shipping_fee + cod_fee");
        });
        b.Entity<CustomerOrder>().Property(o=>o.Number).HasDefaultValueSql("'RP-' || lpad(nextval('ripplers.order_number_seq')::text, 12, '0')");
        b.Entity<CustomerOrder>().Property(o=>o.State).HasConversion<string>().HasMaxLength(30);
        b.Entity<CustomerOrder>().Property(o=>o.PaymentState).HasConversion<string>().HasMaxLength(20);
        b.Entity<CustomerOrder>().Property(o=>o.DeliverySnapshot).HasColumnType("jsonb");
        b.Entity<CustomerOrder>().HasIndex(o=>o.Number).IsUnique();
        b.Entity<CustomerOrder>().HasIndex(o=>new{o.CartId,o.IdempotencyKey}).IsUnique();
        b.Entity<CustomerOrder>().HasIndex(o=>o.ReservationId).IsUnique();
        b.Entity<CustomerOrder>().HasIndex(o=>new{o.PhoneHash,o.CreatedAt});
        b.Entity<CustomerOrder>().HasIndex(o=>new{o.State,o.CreatedAt});
        b.Entity<OrderItem>().ToTable("order_items",t=>t.HasCheckConstraint("ck_order_item","quantity BETWEEN 1 AND 99 AND unit_price > 0 AND line_total = unit_price * quantity"));
        b.Entity<OrderItem>().HasOne(i=>i.Order).WithMany(o=>o.Items).HasForeignKey(i=>i.OrderId);
        b.Entity<OrderItem>().HasIndex(i=>new{i.OrderId,i.VariantId}).IsUnique();
        b.Entity<OrderStatusHistory>().ToTable("order_status_history");
        b.Entity<OrderStatusHistory>().Property(h=>h.State).HasConversion<string>().HasMaxLength(30);
        b.Entity<OrderStatusHistory>().HasIndex(h=>new{h.OrderId,h.CreatedAt,h.Id});
    }
}
