using System.ComponentModel.DataAnnotations;

namespace TheRipplers.Api.Domain;

public abstract class Entity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public uint Version { get; set; }
}

public sealed class DomainException(int status, string message) : Exception(message)
{
    public int Status { get; } = status;
}

public sealed class InputException(Dictionary<string, string[]> errors) : Exception("Validation failed.")
{
    public Dictionary<string, string[]> Errors { get; } = errors;
}

public static class InputValidation
{
    public static void Validate(object value)
    {
        var results = new List<ValidationResult>();
        if (Validator.TryValidateObject(value, new ValidationContext(value), results, true)) return;
        throw new InputException(results.SelectMany(result => result.MemberNames.DefaultIfEmpty("input")
            .Select(member => (member, error: result.ErrorMessage ?? "Invalid value.")))
            .GroupBy(item => item.member).ToDictionary(group => group.Key, group => group.Select(item => item.error).ToArray()));
    }
}
