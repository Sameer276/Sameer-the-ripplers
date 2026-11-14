using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;
using TheRipplers.Api.Domain;

namespace TheRipplers.Api.Modules.Identity;

public enum AccountKind { Customer, Staff }

public sealed class ApplicationUser : IdentityUser<Guid>
{
    public AccountKind Kind { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; }
}

public static class Access
{
    public const string AdminScheme = "AdminSession";
    public const string CustomerScheme = "CustomerSession";
    public const string Admin = "Admin";
    public const string StaffPolicy = "Staff";
    public const string CustomerPolicy = "Customer";
    public static readonly string[] StaffRoles = ["Admin", "CatalogManager", "Fulfillment", "CustomerSupport", "ContentEditor"];
    public static readonly string[] Roles = [.. StaffRoles, "Customer"];
}

public sealed class Customer : Entity
{
    public Guid? UserId { get; set; }
    public ApplicationUser? User { get; set; }
    [Required, MaxLength(160)] public string Name { get; set; } = "";
    [MaxLength(254), EmailAddress] public string? Email { get; set; }
    [MaxLength(13), RegularExpression(@"^\+923\d{9}$")] public string? Phone { get; set; }
    public List<CustomerAddress> Addresses { get; set; } = [];
}

public sealed class Province : Entity
{
    public string? Code { get; set; }
    [Required, MaxLength(100)] public string Name { get; set; } = "";
}

public sealed class City : Entity
{
    public string? Code { get; set; }
    public string Source { get; set; } = "";
    public bool Enabled { get; set; } = true;
    public Guid ProvinceId { get; set; }
    public Province Province { get; set; } = null!;
    [Required, MaxLength(100)] public string Name { get; set; } = "";
}

public sealed class CustomerAddress : Entity
{
    public Guid CustomerId { get; set; }
    public Customer Customer { get; set; } = null!;
    [Required, MaxLength(160)] public string FullName { get; set; } = "";
    [Required, MaxLength(13), RegularExpression(@"^\+923\d{9}$")] public string Phone { get; set; } = "";
    public Guid ProvinceId { get; set; }
    public Province Province { get; set; } = null!;
    public Guid CityId { get; set; }
    public City City { get; set; } = null!;
    [Required, MaxLength(160)] public string Locality { get; set; } = "";
    [Required, MaxLength(500)] public string Street { get; set; } = "";
    [MaxLength(20)] public string? PostalCode { get; set; }
    [MaxLength(500)] public string? Instructions { get; set; }
}
