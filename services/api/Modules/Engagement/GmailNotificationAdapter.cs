using System.Net;
using System.Net.Mail;
using System.Text;

namespace TheRipplers.Api.Modules.Engagement;

public sealed class GmailNotificationAdapter(IConfiguration config) : INotificationAdapter
{
    public string Name => "GmailSmtp";
    public bool Enabled => true;

    public async Task DeliverAsync(NotificationEnvelope envelope, Guid idempotencyKey, CancellationToken ct)
    {
        // No protocol logging, certificate overrides, frontend configuration or credentials in the envelope.
        Validate(config);
        var sender = config["Notifications:Smtp:Username"]!;
        using var message=Compose(envelope,sender,idempotencyKey);
        using var smtp = new SmtpClient("smtp.gmail.com", 587) { EnableSsl = true, UseDefaultCredentials = false,
            Credentials = new NetworkCredential(sender, config["Notifications:Smtp:Password"]!.Replace(" ", "")) };
        await smtp.SendMailAsync(message, ct);
    }

    public static MailMessage Compose(NotificationEnvelope envelope,string sender,Guid idempotencyKey)
    {
        var message = new MailMessage { From = new MailAddress(sender, "The Ripplers"), Subject = envelope.Subject,
            SubjectEncoding = Encoding.UTF8, BodyEncoding = Encoding.UTF8, Body = envelope.Body };
        message.To.Add(new MailAddress(envelope.Recipient));
        if (envelope.HtmlBody is { Length: > 0 } html)
        {
            var view=AlternateView.CreateAlternateViewFromString(html,Encoding.UTF8,"text/html");
            foreach(var photo in envelope.Images??[])
            {
                if(!System.Text.RegularExpressions.Regex.IsMatch(photo.ContentId,"^product-[a-f0-9]{32}$")||photo.Data.Length>64000)
                    throw new InvalidOperationException("Invalid inline product image.");
                view.LinkedResources.Add(new LinkedResource(new MemoryStream(photo.Data,false),"image/jpeg")
                {ContentId=photo.ContentId,TransferEncoding=System.Net.Mime.TransferEncoding.Base64});
            }
            message.AlternateViews.Add(view);
        }
        message.Headers.Add("Message-ID", $"<ripplers-{idempotencyKey:N}@{new MailAddress(sender).Host}>");
        return message;
    }

    public static void Validate(IConfiguration config)
    {
        if (!config.GetValue("Notifications:OrderEmailsEnabled",false) || !config.GetValue("Notifications:TransactionalEnabled",false)
            || config["Notifications:Smtp:Host"] != "smtp.gmail.com" || config.GetValue<int>("Notifications:Smtp:Port") != 587
            || !MailAddress.TryCreate(config["Notifications:Smtp:Username"], out _)
            || !MailAddress.TryCreate(config["Notifications:OrderRecipient"], out _)
            || string.IsNullOrWhiteSpace(config["Notifications:Smtp:Password"])
            || !DateTimeOffset.TryParse(config["Notifications:OrderEmailsFromUtc"], out _))
            throw new InvalidOperationException("Configure Gmail SMTP credentials, order recipient and an order email start time securely on the backend.");
    }
}
