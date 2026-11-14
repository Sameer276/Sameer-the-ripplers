using System.ComponentModel.DataAnnotations;
using TheRipplers.Api.Domain;
using TheRipplers.Api.Modules.Identity;
using Microsoft.EntityFrameworkCore;

namespace TheRipplers.Api.Modules.Shopping;

public sealed class OrderAction : Entity
{
    public Guid OrderId { get; set; }
    public CustomerOrder Order { get; set; } = null!;
    public Guid Key { get; set; }
    [MaxLength(64)] public string Hash { get; set; } = "";
    public Guid ActorId { get; set; }
    public ApplicationUser Actor { get; set; } = null!;
    [MaxLength(40)] public string Action { get; set; } = "";
}
public sealed class OrderShipment : Entity
{
    public Guid OrderId { get; set; }
    public CustomerOrder Order { get; set; } = null!;
    [MaxLength(100)] public string Courier { get; set; } = "";
    [MaxLength(120)] public string TrackingNumber { get; set; } = "";
    [MaxLength(500)] public string Notes { get; set; } = "";
    public DateTimeOffset ShippedAt { get; set; }
}
public sealed class ShipmentEvent : Entity
{
    public Guid OrderId { get; set; }
    public CustomerOrder Order { get; set; } = null!;
    public Guid ActorId { get; set; }
    public ApplicationUser Actor { get; set; } = null!;
    [MaxLength(40)] public string Event { get; set; } = "";
    [MaxLength(100)] public string Courier { get; set; } = "";
    [MaxLength(120)] public string TrackingNumber { get; set; } = "";
    [MaxLength(500)] public string Notes { get; set; } = "";
    public DateTimeOffset? ShippedAt { get; set; }
}
public enum CodEventKind { Collection, Failure, Refund, Reconciliation }
public sealed class CodEntry : Entity
{
    public Guid OrderId { get; set; }
    public CustomerOrder Order { get; set; } = null!;
    public Guid ActorId { get; set; }
    public ApplicationUser Actor { get; set; } = null!;
    public CodEventKind Kind { get; set; }
    public decimal Expected { get; set; }
    public decimal Amount { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
    [MaxLength(160)] public string Reference { get; set; } = "";
    [MaxLength(500)] public string Notes { get; set; } = "";
}
public sealed class OrderRestock : Entity
{
    public Guid OrderId { get; set; }
    public CustomerOrder Order { get; set; } = null!;
    public Guid ActorId { get; set; }
    public ApplicationUser Actor { get; set; } = null!;
    [MaxLength(500)] public string Inspection { get; set; } = "";
}
// A future approved provider can implement this contract. Manual recording makes
// no network call and never manufactures a shipment or a tracking reference.
public interface ICourierProvider
{
    string Code { get; }
    Task<CourierTracking> TrackAsync(string trackingNumber, CancellationToken ct);
}
public sealed record CourierTracking(string Status, DateTimeOffset CheckedAt);

internal static class FulfillmentMapping
{
    public static void Configure(ModelBuilder b)
    {
        b.Entity<OrderAction>().ToTable("order_actions");
        b.Entity<OrderAction>().HasIndex(a=>new{a.OrderId,a.Key}).IsUnique();
        b.Entity<OrderShipment>().ToTable("order_shipments");
        b.Entity<OrderShipment>().HasIndex(a=>a.OrderId).IsUnique();
        b.Entity<ShipmentEvent>().ToTable("shipment_events");
        b.Entity<ShipmentEvent>().HasIndex(a=>new{a.OrderId,a.CreatedAt,a.Id});
        b.Entity<CodEntry>().ToTable("cod_entries",t=>t.HasCheckConstraint("ck_cod_entry","expected >= 0 AND amount >= 0 AND kind IN ('Collection','Failure','Refund','Reconciliation') AND ((kind IN ('Failure','Reconciliation') AND amount = 0) OR (kind IN ('Collection','Refund') AND amount = expected))"));
        b.Entity<CodEntry>().Property(a=>a.Kind).HasConversion<string>().HasMaxLength(30);
        b.Entity<CodEntry>().HasIndex(a=>new{a.OrderId,a.Kind}).IsUnique();
        b.Entity<CodEntry>().HasIndex(a=>new{a.Kind,a.OccurredAt});
        b.Entity<OrderRestock>().ToTable("order_restocks");
        b.Entity<OrderRestock>().HasIndex(a=>a.OrderId).IsUnique();
        b.Entity<CustomerOrder>().HasIndex(a=>new{a.PaymentState,a.CreatedAt});
        b.Entity<CustomerOrder>().HasIndex(a=>new{a.CreatedAt,a.Id});
        b.Entity<ShippingZone>().ToTable("shipping_zones",t=>t.HasCheckConstraint("ck_delivery_window","(minimum_delivery_days IS NULL AND maximum_delivery_days IS NULL) OR (minimum_delivery_days IS NOT NULL AND maximum_delivery_days IS NOT NULL AND minimum_delivery_days BETWEEN 0 AND 365 AND maximum_delivery_days BETWEEN minimum_delivery_days AND 365)"));
    }
}
