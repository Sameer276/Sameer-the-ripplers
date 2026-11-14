using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using TheRipplers.Api.Domain;

namespace TheRipplers.Api.Modules.Shopping;

public sealed record CheckoutPolicy(bool Enabled=false, int? PendingConfirmationMinutes=null, int QuoteMinutes=10, int CartDays=30)
{
    public static CheckoutPolicy Read(string? value){if(value is null)return new();try{return System.Text.Json.JsonSerializer.Deserialize<CheckoutPolicy>(value)??new();}catch(System.Text.Json.JsonException){throw new DomainException(503,"Checkout configuration requires administrator attention.");}}
}
public sealed record DeliveryInput(string FullName,string Phone,string? Email,Guid ProvinceId,Guid CityId,string Locality,string Address,string? PostalCode,string? Instructions,Guid? LocalityId=null);
public sealed record QuoteInput(DeliveryInput Delivery,string? DiscountCode=null);
public sealed record PlaceOrderInput(Guid QuoteId,DeliveryInput Delivery,string? DiscountCode=null,string? Website=null);
public sealed record QuantityInput(int Quantity);
public sealed record CartLineDto(Guid VariantId,string Title,string Slug,string Options,int Quantity,decimal UnitPrice,decimal LineTotal,bool PriceChanged,long AvailableQuantity,string? Unavailable,string? ImageUrl);
public sealed record CartDto(long Version,DateTimeOffset ExpiresAt,CartLineDto[] Items,int ItemCount,decimal Subtotal,bool CanCheckout);
public sealed record QuoteDto(Guid Id,DateTimeOffset ExpiresAt,CartDto Cart,decimal DiscountAmount,decimal ShippingFee,decimal CodFee,decimal Total,string Currency,string PaymentMethod,int ReviewDelaySeconds=0,object? DeliveryService=null);
public sealed record OrderDto(string Number,string Status,string PaymentStatus,string Currency,decimal Subtotal,decimal DiscountAmount,decimal ShippingFee,decimal CodFee,decimal Total,DateTimeOffset CreatedAt,object[] Items,DateTimeOffset? ReservationExpiresAt=null);

public static partial class ShoppingValidation
{
    public static string Phone(string? input)
    {
        if(input is null||input.Length>32||!Regex.IsMatch(input,@"^[+0-9 ()-]+$"))throw Error("phone","Enter a valid Pakistani mobile number.");
        var number=Regex.Replace(input,"[ ()-]","");
        if(number.StartsWith("0092",StringComparison.Ordinal))number="+92"+number[4..];
        else if(number.StartsWith("92",StringComparison.Ordinal))number="+"+number;
        else if(number.StartsWith('0'))number="+92"+number[1..];
        if(!Regex.IsMatch(number,@"^\+923[0-6][0-9]{8}$"))throw Error("phone","Use 03XXXXXXXXX or +923XXXXXXXXX, with a valid Pakistan mobile prefix.");
        return number;
    }
    public static DeliveryInput Delivery(DeliveryInput? d)
    {
        if(d is null)throw Error("delivery","Delivery details are required.");
        string Required(string? value,string field,int min,int max,bool multiline=false){var text=value?.Trim();if(string.IsNullOrEmpty(text)||text.Length<min||text.Length>max||text.Any(ch=>char.IsControl(ch)&&!(multiline&&ch is '\r' or '\n')))throw Error(field,$"Provide {field} ({min}–{max} characters).");return text;}
        string? Optional(string? value,string field,int max,bool multiline=false){if(string.IsNullOrWhiteSpace(value))return null;return Required(value,field,1,max,multiline);}
        var email=Optional(d.Email,"email",254);if(email is not null&&!new EmailAddressAttribute().IsValid(email))throw Error("email","Enter a valid email or leave it blank.");
        if(d.ProvinceId==Guid.Empty||d.CityId==Guid.Empty)throw Error("city","Choose a province and city.");
        var postal=Optional(d.PostalCode,"postalCode",5);if(postal is not null&&!Regex.IsMatch(postal,"^[0-9]{5}$"))throw Error("postalCode","Use a five-digit postal code or leave it blank.");
        return d with {FullName=Required(d.FullName,"fullName",2,160),Phone=Phone(d.Phone),Email=email,Locality=Required(d.Locality,"locality",2,160),Address=Required(d.Address,"address",8,500,true),PostalCode=postal,Instructions=Optional(d.Instructions,"instructions",500,true)};
    }
    public static InputException Error(string field,string message)=>new(new(){[field]=[message]});
    public static string? Code(string? value){if(string.IsNullOrWhiteSpace(value))return null;var code=value.Trim().ToUpperInvariant();if(!Regex.IsMatch(code,"^[A-Z0-9-]{1,40}$"))throw Error("discountCode","Use a valid discount code.");return code;}
    public static decimal Money(decimal amount){if(amount<0||amount>9999999999999999.99m)throw new DomainException(400,"The total exceeds the supported monetary range.");return decimal.Round(amount,2,MidpointRounding.AwayFromZero);}
}
