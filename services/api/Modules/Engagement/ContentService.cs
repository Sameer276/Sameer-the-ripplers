using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TheRipplers.Api.Domain;
using TheRipplers.Api.Infrastructure;
using TheRipplers.Api.Modules.Catalog;

namespace TheRipplers.Api.Modules.Engagement;

public sealed record ContentLink(string Label,string Href);
public sealed record ContentInput(string Title,string Body,string? SeoTitle=null,string? SeoDescription=null,Guid? ImageId=null,string? ImageAlt=null,string? Link=null,string? LinkLabel=null,string Placement="Promotion",int SortOrder=0,ContentLink[]? Navigation=null,string? FooterText=null,Guid[]? FeaturedCategoryIds=null,Guid[]? FeaturedCollectionIds=null,bool NewsletterEnabled=false,BusinessConfiguration? Business=null,Guid[]? FeaturedProductIds=null);
public sealed record ContentSaveInput(ContentKind Kind,string Slug,ContentInput Content);
public sealed record PublishInput(bool Approved);
public sealed record ContentImage(string Url,int Width,int Height,object[] Sources);
public sealed record PublishedContent(Guid Id,string Slug,ContentInput Content,ContentImage? Image,DateTimeOffset? PublishedAt,string? Canonical=null,ContentImage? Logo=null,ContentImage? Favicon=null);
public sealed record SiteContent(string SecureOrigin,PublishedContent? Site,PublishedContent[] Banners,bool PrivacyPublished,string[] Pages,bool LocalTestMode=false);

public sealed class ContentService(RipplersDbContext db,CatalogCache cache,CatalogObjectStorage storage,NotificationService notifications,TimeProvider clock,IConfiguration configuration)
{
    public static readonly JsonSerializerOptions Json=new(JsonSerializerDefaults.Web);
    public static ContentInput Read(string json)=>JsonSerializer.Deserialize<ContentInput>(json,Json)!;
    public static bool Legal(string slug)=>slug is "shipping-policy" or "returns-exchanges" or "privacy-policy" or "terms-and-conditions" or "cash-on-delivery" or "cancellation-policy";
    public static string? Link(string? value)
    {
        if(string.IsNullOrWhiteSpace(value))return null;
        if(value.Length>500||!value.StartsWith('/')||value.StartsWith("//",StringComparison.Ordinal)||value.Any(c=>char.IsControl(c)||c is '\\' or '<' or '>')||value.Contains("://",StringComparison.Ordinal))throw new DomainException(400,"Use a local storefront path for links.");return value;
    }
    private async Task ValidateAsync(ContentInput c,Guid owner,CancellationToken ct,bool publishing=false)
    {
        if(c is null)throw new DomainException(400,"Content is required.");CustomerService.Text(c.Title,"a title",200,2);if(c.Body is null||c.Body.Length>50000||c.Body.Any(ch=>char.IsControl(ch)&&ch is not ('\n' or '\r' or '\t')))throw new DomainException(400,"Use plain text content up to 50,000 characters.");
        if(c.SeoTitle?.Length>70||c.SeoDescription?.Length>320||c.ImageAlt?.Length>300||c.LinkLabel?.Length>80||c.FooterText?.Length>5000||c.SortOrder is <0 or >100||c.Placement is not ("Hero" or "Promotion"))throw new DomainException(400,"Check SEO, image, link and banner fields.");Link(c.Link);
        if(c.ImageId.HasValue&&!await db.ContentAssets.AnyAsync(a=>a.Id==c.ImageId&&a.DocumentId==owner,ct))throw new DomainException(400,"Select an image uploaded to this content record.");
        if(c.Business is {} business){BusinessDrafts.Validate(business);foreach(var imageId in new[]{business.LogoId,business.FaviconId}.OfType<Guid>())if(!await db.ContentAssets.AnyAsync(a=>a.Id==imageId&&a.DocumentId==owner,ct))throw new DomainException(400,"Select a business image uploaded to this site record.");}
        if(c.Navigation is {Length:>24}||c.Navigation?.Any(l=>l is null||string.IsNullOrWhiteSpace(l.Label)||l.Label.Length>80||string.IsNullOrWhiteSpace(l.Href))==true||c.FeaturedCategoryIds is {Length:>12}||c.FeaturedCollectionIds is {Length:>12})throw new DomainException(400,"Use at most 24 navigation links and 12 featured entries of each type.");
        foreach(var l in c.Navigation??[])Link(l.Href);
        var categories=c.FeaturedCategoryIds??[];var collections=c.FeaturedCollectionIds??[];
        var products=c.FeaturedProductIds??[];if(products.Length>12||products.Distinct().Count()!=products.Length||await db.Products.CountAsync(p=>products.Contains(p.Id),ct)!=products.Length)throw new DomainException(400,"Choose up to 12 distinct existing products for homepage merchandising.");
        if(publishing&&await db.Products.CountAsync(p=>products.Contains(p.Id)&&p.Status==PublicationStatus.Active&&p.Variants.Any(v=>v.ArchivedAt==null),ct)!=products.Length)throw new DomainException(422,"Remove unpublished products from homepage curation before publishing the site.");
        if(categories.Distinct().Count()!=categories.Length||collections.Distinct().Count()!=collections.Length||await db.Categories.CountAsync(t=>categories.Contains(t.Id),ct)!=categories.Length||await db.Collections.CountAsync(t=>collections.Contains(t.Id)&&t.Status==PublicationStatus.Active,ct)!=collections.Length)throw new DomainException(400,"Select distinct existing categories and published collections.");
    }
    private async Task LockAsync(CancellationToken ct)=>await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(731809)",ct);
    private static bool HasBusiness(ContentDocument d)=>d.Kind==ContentKind.Site&&(Read(d.DraftJson).Business is not null||d.PublishedJson is not null&&Read(d.PublishedJson).Business is not null);
    private async Task RevisionAsync(CancellationToken ct)
    {var setting=await db.BrandSettings.SingleOrDefaultAsync(s=>s.Key=="CmsRevision",ct);if(setting is null){setting=new BrandSetting{Key="CmsRevision"};db.BrandSettings.Add(setting);}setting.Value=Guid.NewGuid().ToString("N");}
    // Operator-only activation: change this flag without publishing unrelated pending CMS edits.
    internal async Task EnableNewsletterAsync(CancellationToken ct = default)
    {
        await using var tx=await db.Database.BeginTransactionAsync(ct);await LockAsync(ct);
        if(!await db.ContentDocuments.AnyAsync(d=>d.Kind==ContentKind.Page&&d.Slug=="privacy-policy"&&d.PublishedJson!=null&&!d.Archived,ct))
            throw new DomainException(422,"Publish the approved privacy policy before enabling newsletter collection.");
        var doc=await db.ContentDocuments.SingleOrDefaultAsync(d=>d.Kind==ContentKind.Site&&d.Slug=="main",ct);
        if(doc?.Archived==true)throw new DomainException(409,"Review archived site settings before activation.");
        if(doc is null){doc=new ContentDocument{Kind=ContentKind.Site,Slug="main",DraftJson=JsonSerializer.Serialize(new ContentInput("The Ripplers",""),Json)};db.ContentDocuments.Add(doc);}
        var published=doc.PublishedJson is null?new ContentInput("The Ripplers",""):Read(doc.PublishedJson);
        if(published.NewsletterEnabled){await tx.CommitAsync(ct);return;}
        doc.PublishedJson=JsonSerializer.Serialize(published with{NewsletterEnabled=true},Json);
        doc.DraftJson=JsonSerializer.Serialize(Read(doc.DraftJson) with{NewsletterEnabled=true},Json);
        doc.PublishedAt=clock.GetUtcNow();await RevisionAsync(ct);
        CustomerService.Audit(db,null,"Newsletter.OwnerActivated",doc.Id,"ContentDocument");
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
    }
    public Task<object> SaveAsync(Guid id,ContentSaveInput input,HttpContext c,CancellationToken ct) => SaveDraftAsync(id,input,c,ct,AdminCatalogService.Actor(c));
    internal async Task<object> SaveDraftAsync(Guid id,ContentSaveInput input,HttpContext c,CancellationToken ct,Guid? actor)
    {
        if(input.Content is null)throw new DomainException(400,"Content is required.");
        if(!Enum.IsDefined(input.Kind)||!CatalogQuery.ValidSlug(input.Slug)||input.Kind==ContentKind.Site&&input.Slug!="main")throw new DomainException(400,"Use a valid content kind/slug; site settings use main.");
        await using var tx=await db.Database.BeginTransactionAsync(ct);await LockAsync(ct);var doc=await db.ContentDocuments.SingleOrDefaultAsync(d=>d.Id==id,ct);AdminCatalogService.CheckVersion(c.Request,doc?.Version??0);
        if(input.Content.Business is not null&&input.Kind!=ContentKind.Site)throw new DomainException(400,"Business settings belong to the main site document.");
        if(!c.User.IsInRole("Admin")&&JsonSerializer.Serialize(input.Content.Business,Json)!=JsonSerializer.Serialize(doc is null?null:Read(doc.DraftJson).Business,Json))throw new DomainException(403,"Only administrators may change business settings.");
        if(doc is null){if(input.Kind==ContentKind.Banner&&await db.ContentDocuments.CountAsync(d=>d.Kind==ContentKind.Banner&&!d.Archived,ct)>=100)throw new DomainException(400,"Archive an old banner before adding more than 100 active banner records.");doc=new ContentDocument{Id=id,Kind=input.Kind,Slug=input.Slug};db.ContentDocuments.Add(doc);}else if(doc.Kind!=input.Kind||doc.Slug!=input.Slug)throw new DomainException(409,"The content kind and URL cannot change after creation.");
        await ValidateAsync(input.Content,id,ct);doc.DraftJson=JsonSerializer.Serialize(input.Content,Json);CustomerService.Audit(db,actor,"Content.DraftSaved",id,"ContentDocument");await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return await ViewAsync(id,ct);
    }
    public Task<object> PublishAsync(Guid id,PublishInput input,HttpContext c,CancellationToken ct) => PublishApprovedDraftAsync(id,input,c,ct,AdminCatalogService.Actor(c));
    internal async Task<object> PublishApprovedDraftAsync(Guid id,PublishInput input,HttpContext c,CancellationToken ct,Guid? actor)
    {
        if(!input.Approved)throw new DomainException(400,"Explicitly confirm owner approval before publishing content or legal policy.");
        await using var tx=await db.Database.BeginTransactionAsync(ct);await LockAsync(ct);var doc=await db.ContentDocuments.SingleOrDefaultAsync(d=>d.Id==id,ct)??throw new DomainException(404,"Content not found.");AdminCatalogService.CheckVersion(c.Request,doc.Version);var draft=Read(doc.DraftJson);await ValidateAsync(draft,id,ct,true);
        if(doc.Kind==ContentKind.Banner&&draft.Placement=="Hero"&&draft.ImageId is null)throw new DomainException(400,"A hero banner requires an uploaded image.");
        if(doc.Kind==ContentKind.Page&&string.IsNullOrWhiteSpace(draft.Body))throw new DomainException(400,"A published page requires approved body content.");
        if(doc.Kind==ContentKind.Page&&(draft.Body.Contains("[APPROVAL REQUIRED",StringComparison.OrdinalIgnoreCase)||draft.Body.Contains("DRAFT — NOT APPROVED",StringComparison.OrdinalIgnoreCase)))throw new DomainException(422,"Resolve and remove all draft approval placeholders before publishing this page.");
        if(HasBusiness(doc)&&!c.User.IsInRole("Admin"))throw new DomainException(403,"Only administrators may publish business settings.");
        if(draft.Business is {LogoId:not null} business&&string.IsNullOrWhiteSpace(business.LogoAlt))throw new DomainException(400,"Provide meaningful business logo alt text.");
        if(draft.ImageId.HasValue&&string.IsNullOrWhiteSpace(draft.ImageAlt))throw new DomainException(400,"Provide meaningful image alt text before publication.");
        if(doc.Kind==ContentKind.Site&&draft.NewsletterEnabled&&!await db.ContentDocuments.AnyAsync(d=>d.Kind==ContentKind.Page&&d.Slug=="privacy-policy"&&d.PublishedJson!=null&&!d.Archived,ct))throw new DomainException(422,"Publish the approved privacy policy before enabling newsletter collection.");
        doc.PublishedJson=doc.DraftJson;doc.PublishedAt=clock.GetUtcNow();doc.Archived=false;await RevisionAsync(ct);CustomerService.Audit(db,actor,"Content.Published",id,"ContentDocument");await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return await ViewAsync(id,ct);
    }
    public async Task<object> ArchiveAsync(Guid id,HttpContext c,CancellationToken ct)
    {
        await using var tx=await db.Database.BeginTransactionAsync(ct);await LockAsync(ct);var doc=await db.ContentDocuments.SingleOrDefaultAsync(d=>d.Id==id,ct)??throw new DomainException(404,"Content not found.");AdminCatalogService.CheckVersion(c.Request,doc.Version);if(HasBusiness(doc)&&!c.User.IsInRole("Admin"))throw new DomainException(403,"Only administrators may archive business settings.");doc.Archived=true;await RevisionAsync(ct);CustomerService.Audit(db,AdminCatalogService.Actor(c),"Content.Archived",id,"ContentDocument");await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return await ViewAsync(id,ct);
    }
    public async Task<object> UnpublishAsync(Guid id,HttpContext c,CancellationToken ct)
    {
        await using var tx=await db.Database.BeginTransactionAsync(ct);await LockAsync(ct);var doc=await db.ContentDocuments.SingleOrDefaultAsync(d=>d.Id==id,ct)??throw new DomainException(404,"Content not found.");AdminCatalogService.CheckVersion(c.Request,doc.Version);
        if(HasBusiness(doc)&&!c.User.IsInRole("Admin"))throw new DomainException(403,"Only administrators may unpublish business settings.");
        doc.PublishedJson=null;doc.PublishedAt=null;doc.Archived=false;await RevisionAsync(ct);CustomerService.Audit(db,AdminCatalogService.Actor(c),"Content.Unpublished",id,"ContentDocument");await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return await ViewAsync(id,ct);
    }
    public async Task<object> ViewAsync(Guid id,CancellationToken ct)
    {var d=await db.ContentDocuments.AsNoTracking().SingleOrDefaultAsync(d=>d.Id==id,ct)??throw new DomainException(404,"Content not found.");return new{d.Id,version=(long)d.Version,kind=d.Kind.ToString(),d.Slug,status=d.Archived?"Archived":d.PublishedJson is null?"Draft":"Published",draft=Read(d.DraftJson),published=d.PublishedJson is null?null:Read(d.PublishedJson),d.PublishedAt,assets=await db.ContentAssets.AsNoTracking().Where(a=>a.DocumentId==id).Select(a=>new{a.Id,a.Width,a.Height,preview="/api/v1/admin/content/assets/"+a.Id}).ToArrayAsync(ct)};}
    private async Task<PublishedContent> ProjectAsync(ContentDocument d,CancellationToken ct,IReadOnlyDictionary<Guid,ContentAsset>? loaded=null)
    {
        var data=Read(d.PublishedJson!);
        async Task<ContentImage?> Image(Guid? id,bool small=false){if(id is null)return null;var a=loaded is not null?loaded.GetValueOrDefault(id.Value):await db.ContentAssets.AsNoTracking().SingleOrDefaultAsync(a=>a.Id==id&&a.DocumentId==d.Id,ct);if(a is null||a.DocumentId!=d.Id)return null;var sources=JsonSerializer.Deserialize<MediaSourceRow[]>(a.SourcesJson,Json)!;var main=small?sources.MinBy(s=>s.Width)!:sources.MaxBy(s=>s.Width)!;return new("/api/v1/content/assets/"+a.Id+"/"+main.Width,main.Width,main.Height,sources.Select(s=>(object)new{url="/api/v1/content/assets/"+a.Id+"/"+s.Width,s.Width,s.Height}).ToArray());}
        return new(d.Id,d.Slug,data,await Image(data.ImageId),d.PublishedAt,d.Kind==ContentKind.Page?notifications.PublicOrigin+"/pages/"+d.Slug:null,await Image(data.Business?.LogoId),await Image(data.Business?.FaviconId,true));
    }
    public async Task<SiteContent> SiteAsync(CancellationToken ct)
    {
        var revision=await db.BrandSettings.AsNoTracking().Where(s=>s.Key=="CmsRevision").Select(s=>s.Value).FirstOrDefaultAsync(ct)??"empty";var localTest=configuration.GetValue("Checkout:LocalTestMode",false);var key="cms:site:v4:"+revision+":"+notifications.PublicOrigin+":"+localTest;var saved=await cache.ReadAsync<SiteContent>(key,ct);if(saved is not null)return saved;
        var docs=await db.ContentDocuments.AsNoTracking().Where(d=>!d.Archived&&d.PublishedJson!=null&&(d.Kind==ContentKind.Banner||d.Kind==ContentKind.Site)).OrderBy(d=>d.Id).Take(101).ToArrayAsync(ct);
        var ids=docs.SelectMany(d=>{var c=Read(d.PublishedJson!);return new[]{c.ImageId,c.Business?.LogoId,c.Business?.FaviconId};}).OfType<Guid>().ToArray();var assets=await db.ContentAssets.AsNoTracking().Where(a=>ids.Contains(a.Id)).ToDictionaryAsync(a=>a.Id,ct);
        var banners=new List<PublishedContent>();PublishedContent? site=null;foreach(var doc in docs){if(doc.Kind==ContentKind.Site)site=await ProjectAsync(doc,ct,assets);else banners.Add(await ProjectAsync(doc,ct,assets));}
        var pages=await db.ContentDocuments.AsNoTracking().Where(d=>d.Kind==ContentKind.Page&&d.PublishedJson!=null&&!d.Archived).Select(d=>d.Slug).ToArrayAsync(ct);var result=new SiteContent(notifications.PublicOrigin,site,banners.OrderBy(b=>b.Content.SortOrder).ThenBy(b=>b.Id).ToArray(),pages.Contains("privacy-policy"),pages,localTest);await cache.WriteAsync(key,result,ct);return result;
    }
    public async Task<PublishedContent> PageAsync(string slug,CancellationToken ct)
    {var doc=await db.ContentDocuments.AsNoTracking().SingleOrDefaultAsync(d=>d.Kind==ContentKind.Page&&d.Slug==slug&&d.PublishedJson!=null&&!d.Archived,ct)??throw new DomainException(404,"This page has not been published.");return await ProjectAsync(doc,ct);}
    public async Task<object> UploadAsync(Guid id,HttpContext c,CancellationToken ct)
    {
        if(!c.Request.HasFormContentType||c.Request.ContentLength>8*1024*1024+65536)throw new DomainException(400,"Upload one image up to 8 MiB.");var form=await c.Request.ReadFormAsync(ct);if(form.Files.Count!=1)throw new DomainException(400,"Upload one JPEG, PNG or WebP image.");
        await using var tx=await db.Database.BeginTransactionAsync(ct);await LockAsync(ct);var doc=await db.ContentDocuments.SingleOrDefaultAsync(d=>d.Id==id,ct)??throw new DomainException(404,"Content not found.");AdminCatalogService.CheckVersion(c.Request,doc.Version);if(await db.ContentAssets.CountAsync(a=>a.DocumentId==id,ct)>=10)throw new DomainException(400,"A content record supports up to ten images.");
        await using var stream=form.Files[0].OpenReadStream();var media=await storage.UploadAsync(id,stream,form.Files[0].Length,ct);
        try{db.ContentAssets.Add(new ContentAsset{Id=media.Id,DocumentId=id,MasterKey=media.ObjectKey,Width=media.Width,Height=media.Height,SourcesJson=JsonSerializer.Serialize(media.Sources.Select(s=>new MediaSourceRow(s.ObjectKey,s.ContentType,s.Width,s.Height)),Json)});db.Entry(doc).Property(d=>d.UpdatedAt).IsModified=true;CustomerService.Audit(db,AdminCatalogService.Actor(c),"Content.ImageUploaded",id,"ContentDocument");await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return await ViewAsync(id,ct);}
        catch{await tx.RollbackAsync(CancellationToken.None);db.ChangeTracker.Clear();db.OutboxMessages.Add(new OutboxMessage{Type="Catalog.MediaDelete",Payload=JsonSerializer.Serialize(media.Sources.Select(s=>s.ObjectKey).Append(media.ObjectKey))});await db.SaveChangesAsync(CancellationToken.None);throw;}
    }
    public async Task<IResult> ImageAsync(Guid id,int? width,bool authorized,CancellationToken ct)
    {
        var asset=await db.ContentAssets.AsNoTracking().Include(a=>a.Document).SingleOrDefaultAsync(a=>a.Id==id,ct)??throw new DomainException(404,"Image not found.");if(!authorized){if(asset.Document.Archived||asset.Document.PublishedJson is null)throw new DomainException(404,"Image not found.");var published=Read(asset.Document.PublishedJson);if(published.ImageId!=id&&published.Business?.LogoId!=id&&published.Business?.FaviconId!=id)throw new DomainException(404,"Image not found.");}
        var sources=JsonSerializer.Deserialize<MediaSourceRow[]>(asset.SourcesJson,Json)!;var source=width.HasValue?sources.SingleOrDefault(s=>s.Width==width):sources.MinBy(s=>Math.Abs(s.Width-640));if(source is null)throw new DomainException(404,"Image size not found.");return await storage.ImageAsync(source.Key,ct);
    }
}
