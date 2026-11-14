using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TheRipplers.Api.Domain;
using TheRipplers.Api.Infrastructure;

namespace TheRipplers.Api.Modules.Engagement;

public sealed record BusinessConfiguration(
    string BrandName="The Ripplers", string DispatchCity="Lahore",
    string? ContactEmail=null, string? SupportPhone=null, string? WhatsApp=null,
    string? Address=null, string? Hours=null, ContentLink[]? SocialLinks=null,
    Guid? LogoId=null, string? LogoAlt=null, Guid? FaviconId=null);

public static class BusinessDrafts
{
    public static readonly (string Slug,string Title,string Body)[] Policies=[
        ("shipping-policy","Shipping and Delivery Policy","Dispatch origin: Lahore, Pakistan. Destination market: Pakistan only. Currency: PKR. Shipping uses configurable zones.\n[APPROVAL REQUIRED: verified courier coverage and exclusions, approved shipping/COD charges, weight rules, dispatch handling time, delivery windows and definition of days, delays, tracking and failed-delivery procedures. Do not promise nationwide locality coverage or guaranteed delivery. Provisional rates remain inactive.]"),
        ("returns-exchanges","Returns and Exchanges Policy","[APPROVAL REQUIRED: eligible products and condition, request process and deadlines, size exchanges, wrong/damaged items, exclusions, inspection, refund method and timing, who pays each delivery leg, and approved return address. No return/refund deadline or commitment is approved by this draft.]"),
        ("privacy-policy","Privacy Policy","[APPROVAL REQUIRED: legal business/controller identity and contact, data collected and purposes, account/order/support processing, courier and provider sharing, cookies, marketing consent, retention/deletion and backup handling, customer rights and complaint procedures. Obtain legal review; this outline is not a statement of compliance.]"),
        ("terms-and-conditions","Terms and Conditions","The Ripplers is preparing a Pakistan-only store with prices in PKR and Cash on Delivery payment.\n[APPROVAL REQUIRED: legal seller identity, order acceptance and confirmation, pricing/tax treatment, stock and price corrections, customer obligations, cancellation, delivery and returns cross-references, complaints and applicable legal terms. No additional legal commitment is approved by this draft.]"),
        ("cash-on-delivery","Cash on Delivery Policy","Payment method: Cash on Delivery only. An order submission is subject to the existing confirmation workflow.\n[APPROVAL REQUIRED: order verification process, amount payable, courier cash handling, applicable COD fee, payment/receipt procedures, failed delivery or refusal handling and customer support. Do not promise payment methods or parcel-opening privileges not agreed with the courier.]"),
        ("cancellation-policy","Cancellation Policy","[APPROVAL REQUIRED: how to request cancellation, when requests can be accepted, handling of confirmed or dispatched orders, stock-release process, any charges and customer notification. Technical order states alone do not establish a customer cancellation entitlement or deadline.]"),
        ("contact","Contact Us","The Ripplers\nDispatch city: Lahore, Pakistan.\n[APPROVAL REQUIRED: monitored contact email, support phone, WhatsApp if offered, public business address, separate return instructions, business hours/timezone and approved social media links. No contact details have been invented.]"),
        ("faq","Frequently Asked Questions","Where does The Ripplers intend to deliver? Pakistan only, subject to verified destination coverage.\nHow are prices shown? In PKR.\nWhat payment method is planned? Cash on Delivery only.\n[APPROVAL REQUIRED: confirm customer wording for delivery charges/windows, COD fees and verification, size guidance, cancellation, returns/exchanges, order tracking and contact/support. Do not quote unapproved times, charges or guarantees.] about current shipping, payment and support arrangements.")
    ];

    public static async Task<object> PrepareAsync(RipplersDbContext db,Guid? actor=null,CancellationToken ct=default)
    {
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(731809)",ct);
        var created=new List<string>();
        foreach(var(slug,title,body)in Policies)
        {
            if(await db.ContentDocuments.AnyAsync(d=>d.Kind==ContentKind.Page&&d.Slug==slug,ct))continue;
            var doc=new ContentDocument{Kind=ContentKind.Page,Slug=slug,DraftJson=JsonSerializer.Serialize(new ContentInput(title,"DRAFT — NOT APPROVED FOR PUBLICATION\n\n"+body,SeoTitle:title+" | The Ripplers"),ContentService.Json)};
            db.ContentDocuments.Add(doc);CustomerService.Audit(db,actor,"Content.DraftPrepared",doc.Id,"ContentDocument");created.Add(slug);
        }
        if(!await db.ContentDocuments.AnyAsync(d=>d.Kind==ContentKind.Site&&d.Slug=="main",ct))
        {
            var doc=new ContentDocument{Kind=ContentKind.Site,Slug="main",DraftJson=JsonSerializer.Serialize(new ContentInput("The Ripplers business configuration","",Business:new()),ContentService.Json)};
            db.ContentDocuments.Add(doc);CustomerService.Audit(db,actor,"Content.DraftPrepared",doc.Id,"ContentDocument");created.Add("site/main");
        }
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
        return new{created,unpublished=true,message="Missing drafts prepared. Existing content and publication states were retained."};
    }

    public static void Validate(BusinessConfiguration b)
    {
        if(b.BrandName!="The Ripplers"||b.DispatchCity!="Lahore")throw new DomainException(400,"Keep the approved The Ripplers brand and Lahore dispatch city.");
        foreach(var(value,max)in new[]{(b.ContactEmail,254),(b.SupportPhone,32),(b.WhatsApp,32),(b.Address,1000),(b.Hours,500),(b.LogoAlt,300)})
            if(value?.Length>max||value?.Any(c=>char.IsControl(c)&&c is not ('\r' or '\n'))==true)throw new DomainException(400,"Check business field lengths and plain text.");
        if(!string.IsNullOrWhiteSpace(b.ContactEmail)&&(!new EmailAddressAttribute().IsValid(b.ContactEmail)||b.ContactEmail.Any(char.IsControl)))throw new DomainException(400,"Enter a valid contact email or leave it blank.");
        foreach(var phone in new[]{b.SupportPhone,b.WhatsApp})if(!string.IsNullOrWhiteSpace(phone)&&!System.Text.RegularExpressions.Regex.IsMatch(phone,"^\\+92[0-9]{10}$"))throw new DomainException(400,"Use a verified Pakistan contact number in +92 format (10 national digits), or leave it blank.");
        if(b.SocialLinks is {Length:>8}||b.SocialLinks?.Any(l=>l is null||string.IsNullOrWhiteSpace(l.Label)||l.Label.Length>80||!SafeSocial(l.Href))==true)throw new DomainException(400,"Use up to eight labeled HTTPS social links without credentials, query strings or fragments.");
    }
    private static bool SafeSocial(string? href)=>href is not null&&href.Length<=500&&!href.Any(c=>char.IsControl(c)||char.IsWhiteSpace(c)||c=='\\')&&Uri.TryCreate(href,UriKind.Absolute,out var u)&&u.Scheme=="https"&&u.UserInfo==""&&u.Query==""&&u.Fragment==""&&u.IsDefaultPort&&new[]{"instagram.com","www.instagram.com","facebook.com","www.facebook.com","tiktok.com","www.tiktok.com","youtube.com","www.youtube.com","youtu.be","x.com","www.x.com","linkedin.com","www.linkedin.com","pinterest.com","www.pinterest.com"}.Contains(u.Host.ToLowerInvariant());
}
