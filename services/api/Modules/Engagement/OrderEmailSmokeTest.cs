using System.Net.Mail;
using System.Text.Json;
using TheRipplers.Api.Modules.Shopping;

namespace TheRipplers.Api.Modules.Engagement;

// Explicit operator-only smoke test. Does not create an order or touch the database.
public static class OrderEmailSmokeTest
{
    public static async Task RunAsync(IConfiguration config, IWebHostEnvironment environment)
    {
        if (!environment.IsDevelopment()) throw new InvalidOperationException("Email smoke tests are restricted to Development.");
        GmailNotificationAdapter.Validate(config);
        Console.Write("Test customer email (your own inbox only): ");
        var customer = Console.ReadLine()?.Trim();
        if (!MailAddress.TryCreate(customer, out _)) throw new InvalidOperationException("A valid test inbox is required.");
        var order = new CustomerOrder { CreatedAt = DateTimeOffset.UtcNow, Number = "TEST-EMAIL-" + DateTimeOffset.UtcNow.ToString("yyyyMMddHHmmss"),
            DeliverySnapshot = JsonSerializer.Serialize(new { Details = new { FullName = "TEST ONLY Customer", Phone = "TEST ONLY - no delivery", Address = "TEST ONLY address - do not fulfill", Locality = "", PostalCode = "" }, City = "Lahore", Province = "Punjab" }),
            Subtotal = 1000, ShippingFee = 200, CodFee = 0, Total = 1200,
            Items = [new() { Title = "TEST ONLY email sample - not a real product", Options = "TEST ONLY Size / Color", Quantity = 1, UnitPrice = 1000, LineTotal = 1000 }] };
        var adapter = new GmailNotificationAdapter(config);
        foreach (var (recipient, owner) in new[] { (config["Notifications:OrderRecipient"]!, true), (customer!, false) })
        {
            using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            await adapter.DeliverAsync(OrderEmailTemplate.Create(order, recipient, owner), Guid.NewGuid(), deadline.Token);
            Console.WriteLine(owner ? "TEST owner email accepted by Gmail SMTP." : "TEST customer email accepted by Gmail SMTP.");
        }
        Console.WriteLine("No database order, stock, checkout, or shipping settings were changed. Check both inboxes and spam folders.");
    }
}
