using System.Net;

namespace TheRipplers.Api.Modules.Engagement;

public static class NewsletterEmailTemplate
{
    public static NotificationEnvelope Confirmation(string email, Guid subscriptionId, string origin, string token, string stop)
    {
        var confirm = origin + "/newsletter#confirm=" + token;
        var unsubscribe = origin + "/newsletter#unsubscribe=" + stop;
        var body = confirm + "\nConfirm your newsletter subscription to receive collection news, new arrivals and updates from The Ripplers.\nIf you did not request this, ignore this email. This confirmation link expires in 48 hours.\nUnsubscribe: " + unsubscribe;
        var html = $"""
            <!doctype html><html lang="en"><head><meta name="viewport" content="width=device-width, initial-scale=1"><title>Confirm your subscription</title></head>
            <body style="margin:0;background:#f7f7f7;font-family:Arial,sans-serif;color:#111">
            <table role="presentation" style="width:100%;border-collapse:collapse"><tr><td style="padding:24px 12px">
            <table role="presentation" style="width:100%;max-width:600px;margin:auto;border-collapse:collapse;background:#fff">
            <tr><td style="background:#111;color:#fff;padding:28px;font-size:24px;font-weight:bold;font-style:italic">THE RIPPLERS</td></tr>
            <tr><td style="padding:32px 24px;line-height:1.7"><h1 style="font-size:24px;font-weight:400;margin:0 0 16px">Stay in the loop.</h1>
            <p>Confirm your email to receive collection news, new arrivals and updates from The Ripplers.</p>
            <p style="margin:28px 0"><a href="{WebUtility.HtmlEncode(confirm)}" style="display:inline-block;background:#111;color:#fff;padding:14px 24px;text-decoration:none">Confirm subscription</a></p>
            <p style="font-size:13px;color:#555">This link expires in 48 hours. If you did not request these updates, ignore this email. You will not be subscribed without confirmation.</p>
            <p style="font-size:13px"><a href="{WebUtility.HtmlEncode(unsubscribe)}" style="color:#555">Unsubscribe</a> · <a href="{WebUtility.HtmlEncode(origin)}/pages/privacy-policy" style="color:#555">Privacy policy</a></p>
            </td></tr></table></td></tr></table></body></html>
            """;
        return new("NewsletterConfirmation", email, "Confirm your The Ripplers newsletter subscription", body, subscriptionId, html);
    }
}
