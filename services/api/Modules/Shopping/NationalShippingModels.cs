using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using TheRipplers.Api.Domain;
using TheRipplers.Api.Modules.Identity;

namespace TheRipplers.Api.Modules.Shopping;

public sealed class ShippingCourier : Entity
{
    [MaxLength(40)] public string Code { get; set; } = "";
    [MaxLength(100)] public string Name { get; set; } = "";
    public bool Enabled { get; set; }
    public int Priority { get; set; }
    [MaxLength(500)] public string Notes { get; set; } = "";
}
public sealed class DeliveryLocality : Entity
{
    public Guid CityId { get; set; }
    public City City { get; set; } = null!;
    [MaxLength(120)] public string Code { get; set; } = "";
    [MaxLength(160)] public string Name { get; set; } = "";
    [MaxLength(5)] public string? PostalCode { get; set; }
    [MaxLength(500)] public string Source { get; set; } = "";
    public bool Enabled { get; set; }
}
public sealed class CourierCoverage : Entity
{
    public Guid? ZoneId { get; set; }
    public ShippingZone? Zone { get; set; }
    public Guid CourierId { get; set; }
    public ShippingCourier Courier { get; set; } = null!;
    public Guid CityId { get; set; }
    public City City { get; set; } = null!;
    public Guid? LocalityId { get; set; }
    public DeliveryLocality? Locality { get; set; }
    public bool CityWide { get; set; }
    public bool Enabled { get; set; }
    public bool Verified { get; set; }
    [MaxLength(500)] public string Evidence { get; set; } = "";
    public DateTimeOffset? VerifiedAt { get; set; }
    public DateTimeOffset? ValidUntil { get; set; }
}
public sealed record ShippingProfile(string DispatchCity="Lahore",string Country="PK",string Currency="PKR",string Payment="Cash on Delivery",int? PackagingWeightGrams=null);
public sealed record ShippingDecision(Guid RateId,Guid? CourierId,string Courier,string Service,long WeightGrams,decimal ShippingFee,decimal CodFee,int? MinimumDays,int? MaximumDays,string ConfigurationToken);
internal static class NationalShippingMapping
{
    public static void Configure(ModelBuilder b)
    {
        b.Entity<Province>().Property(p=>p.Code).HasMaxLength(12);
        b.Entity<Province>().HasIndex(p=>p.Code).IsUnique();
        b.Entity<City>().Property(c=>c.Code).HasMaxLength(120);
        b.Entity<City>().Property(c=>c.Source).HasMaxLength(500);
        b.Entity<City>().HasIndex(c=>c.Code).IsUnique();
        b.Entity<ShippingZone>().Property(z=>z.Code).HasMaxLength(12);
        b.Entity<ShippingZone>().HasIndex(z=>z.Code).IsUnique();
        b.Entity<ShippingCourier>().ToTable("shipping_couriers",t=>t.HasCheckConstraint("ck_courier_priority","priority BETWEEN 1 AND 100"));
        b.Entity<ShippingCourier>().HasIndex(c=>c.Code).IsUnique();
        b.Entity<DeliveryLocality>().ToTable("delivery_localities");
        b.Entity<DeliveryLocality>().HasIndex(l=>new{l.CityId,l.Code}).IsUnique();
        b.Entity<DeliveryLocality>().HasAlternateKey(l=>new{l.Id,l.CityId});
        b.Entity<CourierCoverage>().HasOne(c=>c.Locality).WithMany().HasForeignKey(c=>new{c.LocalityId,c.CityId}).HasPrincipalKey(l=>new{l.Id,l.CityId});
        b.Entity<CourierCoverage>().ToTable("courier_coverage",t=>t.HasCheckConstraint("ck_coverage_scope","(city_wide AND locality_id IS NULL) OR (NOT city_wide AND locality_id IS NOT NULL)"));
        b.Entity<CourierCoverage>().HasIndex(c=>new{c.CourierId,c.CityId,c.LocalityId}).IsUnique().AreNullsDistinct(false);
        b.Entity<CourierCoverage>().HasIndex(c=>new{c.CityId,c.Enabled});
        b.Entity<ShippingRate>().HasOne(r=>r.Courier).WithMany().HasForeignKey(r=>r.CourierId);
        b.Entity<ShippingRate>().HasIndex(r=>r.ZoneId).IsUnique(false);
        b.Entity<ShippingRate>().HasIndex(r=>new{r.ZoneId,r.CourierId,r.Service}).IsUnique().AreNullsDistinct(false);
        b.Entity<ShippingRate>().ToTable("shipping_rates",t=>t.HasCheckConstraint("ck_courier_tariff","courier_id IS NULL OR (cod_percent BETWEEN 0 AND 100 AND (base_weight_grams IS NULL OR base_weight_grams > 0) AND (step_weight_grams IS NULL OR step_weight_grams > 0) AND (maximum_weight_grams IS NULL OR maximum_weight_grams > 0) AND (additional_weight_fee IS NULL OR additional_weight_fee >= 0))"));
    }
}
