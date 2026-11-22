using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using TheRipplers.Api.Modules.Shopping;

namespace TheRipplers.Api.Modules.Engagement;

public static class OrderEmailTemplate
{
    public static NotificationEnvelope Create(CustomerOrder order, string recipient, bool owner, OrderEmailPhotos? photos=null)
    {
        var snapshot = JsonSerializer.Deserialize<JsonElement>(order.DeliverySnapshot);
        var details = snapshot.GetProperty("Details");
        string Field(JsonElement obj, string key) => obj.TryGetProperty(key, out var v) ? v.GetString() ?? "" : "";
        var name = Field(details, "FullName");
        var address = string.Join(", ", new[] { Field(details,"Address"), Field(details,"Locality"), Field(snapshot,"City"),
            Field(snapshot,"Province"), Field(details,"PostalCode"), "Pakistan" }.Where(s => !string.IsNullOrWhiteSpace(s)));
        var date = order.CreatedAt.ToOffset(TimeSpan.FromHours(5)).ToString("dd MMM yyyy, HH:mm", CultureInfo.InvariantCulture) + " PKT";
        string Money(decimal amount) => "PKR " + amount.ToString("N2", CultureInfo.InvariantCulture);
        string E(string value) => WebUtility.HtmlEncode(value);
        var heading = owner ? "New Cash on Delivery order" : "Your order has been received";
        var plain = new StringBuilder($"THE RIPPLERS\n{heading}\nOrder: {order.Number}\nCustomer: {name}\nDate: {date}\nPayment method: Cash on Delivery\n\n");
        var rows = new StringBuilder();
        foreach (var item in order.Items.OrderBy(i => i.CreatedAt).ThenBy(i => i.Id))
        {
            plain.AppendLine($"{item.Title} / {item.Options} | Qty {item.Quantity} | Unit {Money(item.UnitPrice)} | {Money(item.LineTotal)}");
            var thumbnail=photos?.ByVariant.TryGetValue(item.VariantId,out var cid)==true?$"<img src='cid:{E(cid!)}' width='72' height='96' alt='{E(item.Title)}' style='display:block;width:72px;height:96px;border:0;border-radius:4px'>":"";
            var detail=$"{E(item.Title)}<br><span style='font-size:12px;color:#666'>{E(item.Options)}<br>{E(Money(item.UnitPrice))} each</span>";
            var product=thumbnail.Length==0?detail:$"<table role='presentation' style='border-collapse:collapse'><tr><td style='width:72px;padding-right:12px;vertical-align:top'>{thumbnail}</td><td style='vertical-align:top'>{detail}</td></tr></table>";
            rows.Append($"<tr><td style='padding:16px 0;border-bottom:1px solid #ededed'>{product}</td><td style='padding:16px 8px;border-bottom:1px solid #ededed'>{item.Quantity}</td><td style='text-align:right;padding:16px 0;border-bottom:1px solid #ededed'>{E(Money(item.LineTotal))}</td></tr>");
        }
        var totals = new[] { ("Subtotal",order.Subtotal),("Discount",-order.DiscountAmount),("Shipping",order.ShippingFee),("COD charge",order.CodFee),("Total",order.Total) };
        var summary = new StringBuilder();
        foreach (var (label, amount) in totals) { plain.AppendLine($"{label}: {Money(amount)}"); summary.Append($"<tr><td style='padding:7px 0'>{label}</td><td style='text-align:right;padding:7px 0'>{E(Money(amount))}</td></tr>"); }
        plain.AppendLine($"\nDelivery address: {name}, {address}\nPhone: {Field(details,"Phone")}\nPayment method: Cash on Delivery");
        var html = $"<!doctype html><html lang='en'><head><meta name='viewport' content='width=device-width,initial-scale=1'><meta charset='utf-8'></head><body style='margin:0;background:#f7f7f7;color:#171717;font-family:Arial,sans-serif'><table role='presentation' style='width:100%;border-collapse:collapse'><tr><td align='center' style='padding:24px 12px'><table role='presentation' style='width:100%;max-width:600px;background:#fff;border-collapse:collapse'><tr><td style='padding:28px 24px;background:#111;color:#fff;font-size:24px;font-weight:700;font-style:italic'>THE RIPPLERS</td></tr><tr><td style='padding:32px 24px'><h1 style='font-size:23px;font-weight:500;margin:0 0 20px'>{heading}</h1><p style='line-height:1.8'>Order <strong>{E(order.Number)}</strong><br>{E(date)}<br>{E(name)}</p><table aria-label='Ordered products' style='width:100%;border-collapse:collapse;font-size:14px'><thead><tr><th style='text-align:left'>Product</th><th style='text-align:left'>Qty</th><th style='text-align:right'>Amount</th></tr></thead><tbody>{rows}</tbody></table><table aria-label='Order totals' style='width:100%;margin-top:20px;font-size:14px'>{summary}</table><h2 style='font-size:16px;margin-top:32px'>Delivery address</h2><p style='line-height:1.8;font-size:14px'>{E(name)}<br>{E(address)}<br>{E(Field(details,"Phone"))}</p><p style='font-size:14px;border-top:1px solid #ededed;padding-top:20px'>Payment method: <strong>Cash on Delivery</strong></p></td></tr></table></td></tr></table></body></html>";
        return new(owner ? "OrderOwner" : "OrderCustomer", recipient, $"The Ripplers | Order {order.Number}", plain.ToString(), HtmlBody: html,Images:photos?.Images);
    }
}
