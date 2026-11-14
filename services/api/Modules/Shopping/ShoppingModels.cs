using System.ComponentModel.DataAnnotations;
using TheRipplers.Api.Domain;
using TheRipplers.Api.Modules.Catalog;
using TheRipplers.Api.Modules.Identity;
using TheRipplers.Api.Modules.Inventory;

namespace TheRipplers.Api.Modules.Shopping;

public sealed class ShoppingCart : Entity
{
    [Required, MaxLength(64)] public string TokenHash { get; set; } = "";
    public Guid? CustomerId { get; set; }
    public Customer? Customer { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public List<CartItem> Items { get; set; } = [];
}
public sealed class CartItem
{
    public Guid CartId { get; set; }
    public ShoppingCart Cart { get; set; } = null!;
    public Guid VariantId { get; set; }
    public ProductVariant Variant { get; set; } = null!;
    public int Quantity { get; set; }
    public decimal SeenPrice { get; set; }
}
public sealed class ShippingZone : Entity
{
    public string? Code { get; set; }
    [Required, MaxLength(160)] public string Name { get; set; } = "";
    public bool Enabled { get; set; }
    public int? MinimumDeliveryDays { get; set; }
    public int? MaximumDeliveryDays { get; set; }
    public List<ShippingZoneCity> Cities { get; set; } = [];
}
public sealed class ShippingZoneCity
{
    public Guid ZoneId { get; set; }
    public ShippingZone Zone { get; set; } = null!;
    public Guid CityId { get; set; }
    public City City { get; set; } = null!;
}
public sealed class ShippingRate : Entity
{
    public Guid? CourierId { get; set; }
    public ShippingCourier? Courier { get; set; }
    [MaxLength(100)] public string Service { get; set; } = "Standard";
    public bool Approved { get; set; }
    public bool CodConfigured { get; set; }
    public int? BaseWeightGrams { get; set; }
    public int? StepWeightGrams { get; set; }
    public int? MaximumWeightGrams { get; set; }
    public decimal? AdditionalWeightFee { get; set; }
    public decimal CodPercent { get; set; }
    public bool CodIncludesShipping { get; set; }
    [MaxLength(500)] public string Evidence { get; set; } = "";
    public DateTimeOffset? EffectiveFrom { get; set; }
    public DateTimeOffset? EffectiveUntil { get; set; }
    public Guid ZoneId { get; set; }
    public ShippingZone Zone { get; set; } = null!;
    public bool Enabled { get; set; }
    public decimal ShippingFee { get; set; }
    public decimal? FreeShippingThreshold { get; set; }
    public decimal CodFee { get; set; }
}
public enum DiscountKind { Fixed, Percent }
public sealed class CheckoutDiscount : Entity
{
    [Required, MaxLength(40)] public string Code { get; set; } = "";
    public DiscountKind Kind { get; set; }
    public decimal Value { get; set; }
    public decimal MinimumSubtotal { get; set; }
    public int? UsageLimit { get; set; }
    public int Uses { get; set; }
    public bool Enabled { get; set; }
    public DateTimeOffset? StartsAt { get; set; }
    public DateTimeOffset? EndsAt { get; set; }
}
public sealed class CheckoutQuote : Entity
{
    public Guid CartId { get; set; }
    public ShoppingCart Cart { get; set; } = null!;
    [Required, MaxLength(64)] public string Fingerprint { get; set; } = "";
    public DateTimeOffset ExpiresAt { get; set; }
}
public enum OrderState { PendingConfirmation, Cancelled, Confirmed, Processing, Packed, Shipped, Delivered, DeliveryFailed, Returned }
public enum CodPaymentState { Uncollected, Collected, FailedCollection, Refunded }
public sealed class CustomerOrder : Entity
{
    [MaxLength(40)] public string Number { get; set; } = null!;
    public Guid CartId { get; set; }
    public ShoppingCart Cart { get; set; } = null!;
    public Guid? CustomerId { get; set; }
    public Customer? Customer { get; set; }
    public Guid ReservationId { get; set; }
    public InventoryReservation Reservation { get; set; } = null!;
    public Guid ShippingRateId { get; set; }
    public ShippingRate ShippingRate { get; set; } = null!;
    public Guid? DiscountId { get; set; }
    public CheckoutDiscount? Discount { get; set; }
    public Guid IdempotencyKey { get; set; }
    [Required, MaxLength(64)] public string RequestHash { get; set; } = "";
    [Required, MaxLength(64)] public string PhoneHash { get; set; } = "";
    [Required] public string DeliverySnapshot { get; set; } = "{}";
    public OrderState State { get; set; } = OrderState.PendingConfirmation;
    public CodPaymentState PaymentState { get; set; } = CodPaymentState.Uncollected;
    [Required, MaxLength(3)] public string Currency { get; set; } = "PKR";
    public decimal Subtotal { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal ShippingFee { get; set; }
    public decimal CodFee { get; set; }
    public decimal Total { get; set; }
    public List<OrderItem> Items { get; set; } = [];
}
public sealed class OrderItem : Entity
{
    public Guid OrderId { get; set; }
    public CustomerOrder Order { get; set; } = null!;
    public Guid VariantId { get; set; }
    public ProductVariant Variant { get; set; } = null!;
    [Required, MaxLength(200)] public string Title { get; set; } = "";
    [Required, MaxLength(1000)] public string Options { get; set; } = "";
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal LineTotal { get; set; }
}
public sealed class OrderStatusHistory : Entity
{
    public Guid OrderId { get; set; }
    public CustomerOrder Order { get; set; } = null!;
    public OrderState State { get; set; }
    [Required, MaxLength(500)] public string Reason { get; set; } = "";
    public Guid? ActorId { get; set; }
    public ApplicationUser? Actor { get; set; }
}
