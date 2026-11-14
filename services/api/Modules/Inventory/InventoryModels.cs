using System.ComponentModel.DataAnnotations;
using TheRipplers.Api.Domain;
using TheRipplers.Api.Modules.Catalog;
using TheRipplers.Api.Modules.Identity;

namespace TheRipplers.Api.Modules.Inventory;

public enum ReservationState { Active, Released, Committed, Expired }
public enum MovementKind { Adjustment, Reservation, Release, Commitment, Expiry }
public sealed class InventoryLocation : Entity
{
    [Required, MaxLength(160)] public string Name { get; set; } = "";
    [MaxLength(500)] public string? Address { get; set; }
    public bool Enabled { get; set; } = true;
    public int FulfillmentPriority { get; set; }
}
public sealed class InventoryBalance
{
    public Guid VariantId { get; set; }
    public ProductVariant Variant { get; set; } = null!;
    public Guid LocationId { get; set; }
    public InventoryLocation Location { get; set; } = null!;
    public int OnHand { get; set; }
    public int Reserved { get; set; }
    public uint Version { get; set; }
}
public sealed class InventoryReservation : Entity
{
    // Caller-supplied operation ID is also the idempotency key; no fabricated order FK.
    [Required, MaxLength(64)] public string RequestHash { get; set; } = "";
    public ReservationState State { get; set; } = ReservationState.Active;
    public DateTimeOffset ExpiresAt { get; set; }
    public List<InventoryAllocation> Allocations { get; set; } = [];
}
public sealed class InventoryAllocation
{
    public Guid ReservationId { get; set; }
    public InventoryReservation Reservation { get; set; } = null!;
    public Guid VariantId { get; set; }
    public Guid LocationId { get; set; }
    public InventoryBalance Balance { get; set; } = null!;
    public int Quantity { get; set; }
}
public sealed class InventoryMovement : Entity
{
    public Guid OperationId { get; set; }
    public Guid VariantId { get; set; }
    public Guid LocationId { get; set; }
    public InventoryBalance Balance { get; set; } = null!;
    public Guid? ReservationId { get; set; }
    public InventoryReservation? Reservation { get; set; }
    public MovementKind Kind { get; set; }
    public int OnHandDelta { get; set; }
    public int ReservedDelta { get; set; }
    [Required, MaxLength(500)] public string Reason { get; set; } = "";
    public Guid? ActorId { get; set; }
    public ApplicationUser? Actor { get; set; }
}
