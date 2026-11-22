using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using TheRipplers.Api.Domain;
using TheRipplers.Api.Infrastructure;

namespace TheRipplers.Api.Modules.Engagement;

public sealed record ServiceSourcePage(string SourceUrl, string? TargetSlug, int HttpStatus, string Body, bool SourceTextVerified, string Sha256);
public sealed record ServiceSourceManifest(string SourceOrigin, ServiceSourcePage[] Pages);

// Operator-only, local-development import. Uses the existing draft-save validation and audit trail.
// No public endpoint or publishing operation is added.
public static class CustomerServiceMigration
{
    private static readonly Dictionary<string, (string Path, string Title)> Targets = new()
    {
        ["privacy-policy"] = ("/pages/private-policy", "Privacy Policy"),
        ["shipping-policy"] = ("/pages/shipping-details", "Shipping Information"),
        ["returns-exchanges"] = ("/pages/return-and-exchange-policy", "Returns & Exchanges"),
        ["about-us"] = ("/pages/about-us", "About The Ripplers")
    };
    public static async Task<object> ImportAsync(RipplersDbContext db, ContentService service, ServiceSourceManifest manifest, bool apply, CancellationToken ct = default)
    {
        if (manifest.SourceOrigin != "https://theripplers.store" || manifest.Pages is null) throw new DomainException(400, "Use the inspected Shopify source manifest.");
        var pages = manifest.Pages.Where(p => p.TargetSlug is not null && Targets.ContainsKey(p.TargetSlug)).ToArray();
        if (pages.Select(p => p.TargetSlug).Distinct().Count() != pages.Length) throw new DomainException(400, "Duplicate target slugs in the migration manifest.");
        // Validate the entire input before making the first write.
        foreach (var page in pages)
        {
            var target = Targets[page.TargetSlug!];
            var digest = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(page.Body ?? "")));
            if (page.SourceUrl != manifest.SourceOrigin + target.Path || page.HttpStatus != 200 || !page.SourceTextVerified ||
                digest != page.Sha256 || string.IsNullOrWhiteSpace(page.Body) || page.Body.Length > 48000)
                throw new DomainException(400, $"Source validation failed for {page.TargetSlug}: URL={page.SourceUrl == manifest.SourceOrigin + target.Path}, HTTP={page.HttpStatus == 200}, text={page.SourceTextVerified}, digest={digest == page.Sha256}, length={page.Body?.Length ?? 0}. No import started.");
        }
        var results = new List<object>();
        foreach (var page in pages)
        {
            var slug = page.TargetSlug!;var target = Targets[slug];
            var doc = await db.ContentDocuments.AsNoTracking().SingleOrDefaultAsync(d => d.Kind == ContentKind.Page && d.Slug == slug, ct);
            var draft = doc is null ? new ContentInput(target.Title, "", SeoTitle: target.Title + " | The Ripplers") : ContentService.Read(doc.DraftJson);
            var body = "DRAFT — NOT APPROVED FOR PUBLICATION\n\n" + page.Body;
            if (doc?.Archived == true) { results.Add(new { slug, action = "blocked-archived", source = page.SourceUrl });continue; }
            if (draft.Body == body) { results.Add(new { slug, action = "unchanged", source = page.SourceUrl });continue; }
            var provenanceKey = "ServiceSource:" + slug;
            var prior = await db.BrandSettings.AsNoTracking().SingleOrDefaultAsync(s => s.Key == provenanceKey, ct);
            // Existing owner edits must be resolved manually, never replaced on a retry.
            var isPlaceholder = draft.Body.StartsWith("DRAFT — NOT APPROVED FOR PUBLICATION", StringComparison.Ordinal) && draft.Body.Contains("[APPROVAL REQUIRED", StringComparison.Ordinal);
            if (doc is not null && !isPlaceholder && (prior is null || Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(draft.Body))) != JsonSerializer.Deserialize<StoredServiceSource>(prior.Value, ContentService.Json)?.ImportedBodySha256))
            { results.Add(new { slug, action = "blocked-owner-edits", source = page.SourceUrl });continue; }
            var action = doc is null ? "create-draft" : "update-draft";
            if (apply)
            {
                var context = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, "Admin")], "LocalContentMigration")) };
                context.Request.Headers.IfMatch = $"\"{doc?.Version ?? 0}\"";
                await service.SaveDraftAsync(doc?.Id ?? Guid.NewGuid(), new(ContentKind.Page, slug, draft with { Body = body }), context, ct, actor: null);
                var setting = await db.BrandSettings.SingleOrDefaultAsync(s => s.Key == provenanceKey, ct);
                if (setting is null) { setting = new BrandSetting { Key = provenanceKey };db.BrandSettings.Add(setting); }
                setting.Value = JsonSerializer.Serialize(new StoredServiceSource(page.SourceUrl, page.Sha256, Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(body)))), ContentService.Json);
                await db.SaveChangesAsync(ct);
            }
            results.Add(new { slug, action, source = page.SourceUrl, applied = apply, published = false });
        }
        return new { apply, results, message = "Draft content only. Existing published snapshots, business settings and unrelated records are unchanged." };
    }
    private sealed record StoredServiceSource(string SourceUrl, string Sha256, string ImportedBodySha256);

    public static async Task<object> PublishSourceAsync(RipplersDbContext db, ContentService service, ServiceSourceManifest manifest, bool approved, CancellationToken ct = default)
    {
        if (!approved) throw new DomainException(400, "Explicit owner approval is required to publish the copied source pages.");
        await ImportAsync(db, service, manifest, false, ct); // Recheck all source URLs and hashes without writes.
        var sources = manifest.Pages.Where(p => p.TargetSlug is not null && Targets.ContainsKey(p.TargetSlug)).ToArray();
        if (sources.Length != Targets.Count) throw new DomainException(400, "Provide all four reviewed source pages.");
        var documents = await db.ContentDocuments.AsNoTracking().Where(d => d.Kind == ContentKind.Page && Targets.Keys.Contains(d.Slug)).ToArrayAsync(ct);
        foreach (var source in sources)
        {
            var doc = documents.SingleOrDefault(d => d.Slug == source.TargetSlug) ?? throw new DomainException(409, "A reviewed draft is missing.");
            var body = ContentService.Read(doc.DraftJson).Body;
            if (doc.Archived || (body != source.Body && body != "DRAFT — NOT APPROVED FOR PUBLICATION\n\n" + source.Body))
                throw new DomainException(409, "A reviewed draft changed. Publication stopped before any writes.");
        }
        var results = new List<object>();
        foreach (var source in sources)
        {
            var doc = documents.Single(d => d.Slug == source.TargetSlug);var draft = ContentService.Read(doc.DraftJson);
            if (doc.PublishedJson is not null && ContentService.Read(doc.PublishedJson).Body == source.Body && draft.Body == source.Body)
            { results.Add(new { slug = doc.Slug, action = "already-published" });continue; }
            var context = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, "Admin")], "ApprovedLocalContentPublication")) };
            context.Request.Headers.IfMatch = $"\"{doc.Version}\"";
            if (draft.Body != source.Body)
            {
                await service.SaveDraftAsync(doc.Id, new(ContentKind.Page, doc.Slug, draft with { Body = source.Body }), context, ct, actor: null);
                doc = await db.ContentDocuments.AsNoTracking().SingleAsync(d => d.Id == doc.Id, ct);
                context.Request.Headers.IfMatch = $"\"{doc.Version}\"";
            }
            await service.PublishApprovedDraftAsync(doc.Id, new PublishInput(true), context, ct, actor: null);
            results.Add(new { slug = doc.Slug, action = "published-exact-source" });
        }
        return new { ownerApproved = true, results, message = "Only the four approved source pages were published. Source wording and commerce settings are unchanged." };
    }

    public static async Task<object> PublishContactAsync(RipplersDbContext db, ContentService service, ServiceSourceManifest manifest, bool approved, CancellationToken ct = default)
    {
        if (!approved) throw new DomainException(400, "Owner approval is required for the Contact page.");
        await ImportAsync(db, service, manifest, false, ct);
        var source = manifest.Pages.Single(p => p.TargetSlug == "returns-exchanges");
        var returns = await db.ContentDocuments.AsNoTracking().SingleOrDefaultAsync(d => d.Kind == ContentKind.Page && d.Slug == "returns-exchanges", ct);
        if (returns?.PublishedJson is null || ContentService.Read(returns.PublishedJson).Body != source.Body)
            throw new DomainException(409, "The source returns policy must already be approved and published unchanged.");
        const string heading = "## 8. Contact Us";
        var offset = source.Body.IndexOf(heading, StringComparison.Ordinal);
        if (offset < 0) throw new DomainException(409, "No verified source contact section is available.");
        var body = source.Body[(offset + heading.Length)..].Trim();
        var phone = System.Text.RegularExpressions.Regex.Match(body, @"WhatsApp:\s*\[([+0-9]+)\]");
        var email = System.Text.RegularExpressions.Regex.Match(body, @"Email:\s*\[([^\s@\]]+@[^\s@\]]+)\]");
        if (!phone.Success || !email.Success) throw new DomainException(409, "Source contact details require manual review.");
        var number = phone.Groups[1].Value;var address = email.Groups[1].Value;
        var international = number.StartsWith('0') && number.Length == 11 ? "92" + number[1..] : number.TrimStart('+');
        if (!international.StartsWith("92", StringComparison.Ordinal) || international.Length != 12)
            throw new DomainException(409, "Review the source WhatsApp number before linking it.");
        body = body.Replace($"[{number}]", $"[{number}](https://wa.me/{international})", StringComparison.Ordinal)
            .Replace($"[{address}]", $"[{address}](mailto:{address})", StringComparison.Ordinal);
        var doc = await db.ContentDocuments.AsNoTracking().SingleOrDefaultAsync(d => d.Kind == ContentKind.Page && d.Slug == "contact", ct);
        var draft = doc is null ? new ContentInput("Contact Us", "", SeoTitle: "Contact Us | The Ripplers") : ContentService.Read(doc.DraftJson);
        if (doc?.Archived == true || (doc is not null && draft.Body != body && !(draft.Body.StartsWith("DRAFT \u2014 NOT APPROVED FOR PUBLICATION", StringComparison.Ordinal) && draft.Body.Contains("[APPROVAL REQUIRED", StringComparison.Ordinal))))
            throw new DomainException(409, "The Contact draft has owner changes; it was preserved.");
        if (doc?.PublishedJson is not null && ContentService.Read(doc.PublishedJson).Body == body && draft.Body == body)
            return new { contactPublished = true, action = "already-published" };
        var context = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, "Admin")], "ApprovedSourceContactPublication")) };
        context.Request.Headers.IfMatch = $"\"{doc?.Version ?? 0}\"";var id = doc?.Id ?? Guid.NewGuid();
        await service.SaveDraftAsync(id, new(ContentKind.Page, "contact", draft with { Body = body }), context, ct, actor: null);
        var saved = await db.ContentDocuments.AsNoTracking().SingleAsync(d => d.Id == id, ct);context.Request.Headers.IfMatch = $"\"{saved.Version}\"";
        await service.PublishApprovedDraftAsync(id, new PublishInput(true), context, ct, actor: null);
        return new { contactPublished = true, source = source.SourceUrl, action = "published-existing-source-contact-section" };
    }

    public static async Task RunAsync(IServiceProvider services, IWebHostEnvironment environment, bool apply, bool publishApproved = false, bool publishContact = false)
    {
        if (!environment.IsDevelopment()) throw new InvalidOperationException("This migration is local-development only.");
        var db = services.GetRequiredService<RipplersDbContext>();var connection = new NpgsqlConnectionStringBuilder(db.Database.GetConnectionString());
        if (connection.Host is not ("127.0.0.1" or "localhost") || connection.Database != "ripplers") throw new InvalidOperationException("Unexpected local development database.");
        Console.InputEncoding = new UTF8Encoding(false);
        var input = await Console.In.ReadToEndAsync();if (input.Length > 300000) throw new InvalidOperationException("Migration manifest is too large.");
        var manifest = JsonSerializer.Deserialize<ServiceSourceManifest>(input, ContentService.Json) ?? throw new InvalidOperationException("Manifest required.");
        var service = services.GetRequiredService<ContentService>();
        var result = publishContact ? await PublishContactAsync(db, service, manifest, true) : publishApproved ? await PublishSourceAsync(db, service, manifest, true) : await ImportAsync(db, service, manifest, apply);
        Console.WriteLine(JsonSerializer.Serialize(result, ContentService.Json));
    }
}
