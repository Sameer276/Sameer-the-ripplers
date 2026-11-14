using System.ComponentModel.DataAnnotations;
using TheRipplers.Api.Domain;
using TheRipplers.Api.Modules.Identity;

namespace TheRipplers.Api.Infrastructure;

public sealed class AuditLog : Entity
{
    public Guid? ActorId { get; set; }
    public ApplicationUser? Actor { get; set; }
    [Required, MaxLength(100)] public string Action { get; set; } = "";
    [Required, MaxLength(100)] public string EntityType { get; set; } = "";
    public Guid? EntityId { get; set; }
    [MaxLength(100)] public string? TraceId { get; set; }
    // Intentionally excludes passwords, tokens, raw addresses, and request bodies.
    [MaxLength(1000)] public string Summary { get; set; } = "";
}
public sealed class OutboxMessage : Entity
{
    [Required, MaxLength(100)] public string Type { get; set; } = "";
    [Required] public string Payload { get; set; } = "{}";
    public DateTimeOffset? ProcessedAt { get; set; }
    public DateTimeOffset? NextAttemptAt { get; set; }
    public int Attempts { get; set; }
}
public sealed class BrandSetting : Entity
{
    [Required, MaxLength(100)] public string Key { get; set; } = "";
    [Required, MaxLength(10000)] public string Value { get; set; } = "";
}
public sealed class CommerceSetting : Entity
{
    [Required, MaxLength(100)] public string Key { get; set; } = "";
    [Required, MaxLength(10000)] public string Value { get; set; } = "";
}
