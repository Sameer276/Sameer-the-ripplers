using System.Net;
using System.Xml.Linq;
using Microsoft.EntityFrameworkCore;
using TheRipplers.Api.Infrastructure;
using TheRipplers.Api.Modules.Catalog;

namespace TheRipplers.Api.Modules.Engagement;

public static class StorefrontHosting
{
    public static bool StaticAsset(HttpContext c)=>c.Request.Method is "GET" or "HEAD"&&(c.Request.Path.StartsWithSegments("/images")||c.Request.Path.StartsWithSegments("/media")||System.Text.RegularExpressions.Regex.IsMatch(c.Request.Path.Value??"",@"^/(?:admin/)?(?:main|chunk|styles|polyfills)-[A-Z0-9]{8}\.(?:js|css)$",System.Text.RegularExpressions.RegexOptions.IgnoreCase|System.Text.RegularExpressions.RegexOptions.CultureInvariant));
    public static void MapSecureStorefront(this WebApplication app)
    {
        app.MapGet("/robots.txt",(NotificationService messages)=>Results.Text("User-agent: *\nDisallow: /admin\nDisallow: /api/\nAllow: /api/v1/catalog/assets/\nAllow: /api/v1/content/assets/\nDisallow: /account\nDisallow: /track\nDisallow: /cart\nDisallow: /checkout\nDisallow: /order-confirmation\nDisallow: /newsletter\nSitemap: "+messages.PublicOrigin+"/sitemap.xml\n","text/plain")).AllowAnonymous();
        app.MapGet("/sitemap.xml",async(HttpContext c,RipplersDbContext db,NotificationService messages,CancellationToken ct)=>
        {
            var products=await db.Products.AsNoTracking().Where(p=>p.Status==PublicationStatus.Active&&p.Variants.Any(v=>v.ArchivedAt==null)).OrderBy(p=>p.Slug).Select(p=>new{Path="/products/"+p.Slug,p.UpdatedAt}).Take(10001).ToArrayAsync(ct);
            var categories=await db.Categories.AsNoTracking().OrderBy(p=>p.Slug).Select(p=>new{Path="/categories/"+p.Slug,p.UpdatedAt}).Take(10001).ToArrayAsync(ct);
            var collections=await db.Collections.AsNoTracking().Where(p=>p.Status==PublicationStatus.Active).OrderBy(p=>p.Slug).Select(p=>new{Path="/collections/"+p.Slug,p.UpdatedAt}).Take(10001).ToArrayAsync(ct);
            var pages=await db.ContentDocuments.AsNoTracking().Where(p=>p.Kind==ContentKind.Page&&p.PublishedJson!=null&&!p.Archived).OrderBy(p=>p.Slug).Select(p=>new{Path="/pages/"+p.Slug,p.UpdatedAt}).Take(10001).ToArrayAsync(ct);
            if(products.Length>10000||categories.Length>10000||collections.Length>10000||pages.Length>10000)
            {
                XNamespace schema="http://www.sitemaps.org/schemas/sitemap/0.9";var index=new XElement(schema+"sitemapindex",new XElement(schema+"sitemap",new XElement(schema+"loc",messages.PublicOrigin+"/sitemaps/static/1.xml")));
                foreach(var section in new[]{"products","categories","collections","pages"}){var total=await Section(db,section).CountAsync(ct);for(var i=1;i<=Math.Ceiling(total/10000d);i++)index.Add(new XElement(schema+"sitemap",new XElement(schema+"loc",messages.PublicOrigin+"/sitemaps/"+section+"/"+i+".xml")));}
                return Results.Text(new XDocument(index).ToString(),"application/xml");
            }
            XNamespace ns="http://www.sitemaps.org/schemas/sitemap/0.9";var root=new XElement(ns+"urlset",new[]{"/","/products","/categories","/collections"}.Select(path=>new XElement(ns+"url",new XElement(ns+"loc",messages.PublicOrigin+path))));foreach(var row in products.Concat(categories).Concat(collections).Concat(pages))root.Add(new XElement(ns+"url",new XElement(ns+"loc",messages.PublicOrigin+row.Path),new XElement(ns+"lastmod",row.UpdatedAt.UtcDateTime.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture))));c.Response.Headers.CacheControl="public,max-age=0,must-revalidate";return Results.Text(new XDocument(root).ToString(),"application/xml");
        }).AllowAnonymous();
        app.MapGet("/sitemaps/{section}/{page:int}.xml",async(string section,int page,RipplersDbContext db,NotificationService messages,CancellationToken ct)=>
        {
            if(page is <1 or >10000)throw new Domain.DomainException(400,"Invalid sitemap page.");
            XNamespace ns="http://www.sitemaps.org/schemas/sitemap/0.9";var root=new XElement(ns+"urlset");
            if(section=="static"&&page==1){foreach(var path in new[]{"/","/products","/categories","/collections"})root.Add(new XElement(ns+"url",new XElement(ns+"loc",messages.PublicOrigin+path)));}
            else foreach(var row in await Section(db,section).OrderBy(r=>r.Path).Skip((page-1)*10000).Take(10000).ToArrayAsync(ct))root.Add(new XElement(ns+"url",new XElement(ns+"loc",messages.PublicOrigin+row.Path),new XElement(ns+"lastmod",row.UpdatedAt.UtcDateTime.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture))));
            return Results.Text(new XDocument(root).ToString(),"application/xml");
        }).AllowAnonymous();
        // The existing ASP.NET HTTPS listener gives customer cookies a secure
        // same-origin storefront. Public SSR forwarding NEVER receives cookies,
        // Authorization headers, form bodies or private account API responses.
        app.MapFallback("/{**path:storefront}",async(HttpContext c,IHttpClientFactory factory,IConfiguration config,NotificationService messages)=>
        {
            if(!c.Request.IsHttps||c.Request.Path.StartsWithSegments("/api")||c.Request.Path.StartsWithSegments("/admin")||c.Request.Path.StartsWithSegments("/health")||(c.Request.Method!="GET"&&!(c.Request.Method=="HEAD"&&StaticAsset(c)))){c.Response.StatusCode=404;return;}
            var targetOrigin=config["Storefront:InternalOrigin"]??(app.Environment.IsDevelopment()?"http://127.0.0.1:4200":null);
            if(!Uri.TryCreate(targetOrigin,UriKind.Absolute,out var origin)||origin.UserInfo.Length>0||origin.AbsolutePath!="/"||origin.Scheme is not("http" or "https")){c.Response.StatusCode=503;return;}
            var client=factory.CreateClient("storefront-ssr");using var request=new HttpRequestMessage(new HttpMethod(c.Request.Method),new Uri(origin.GetLeftPart(UriPartial.Authority)+c.Request.Path+c.Request.QueryString));
            request.Headers.TryAddWithoutValidation("Accept-Encoding",c.Request.Headers.AcceptEncoding.ToString());
            if(StaticAsset(c))foreach(var header in new[]{"Range","If-Range","If-None-Match","If-Modified-Since"})if(c.Request.Headers.TryGetValue(header,out var value))request.Headers.TryAddWithoutValidation(header,value.ToArray());
            var proxyKey=config["Shopping:ProxyKey"];if(!string.IsNullOrWhiteSpace(proxyKey)){request.Headers.Add("X-Ripplers-Proxy-Key",proxyKey);request.Headers.Add("X-Ripplers-Render-Origin",messages.PublicOrigin);}
            if(c.Request.Path.StartsWithSegments("/account")||c.Request.Path.StartsWithSegments("/track")||c.Request.Path.StartsWithSegments("/newsletter")||c.Request.Path.StartsWithSegments("/order-confirmation"))c.Response.Headers["X-Robots-Tag"]="noindex, nofollow";
            try{using var response=await client.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,c.RequestAborted);c.Response.StatusCode=(int)response.StatusCode;c.Response.ContentType=response.Content.Headers.ContentType?.ToString()??"text/html";if(response.Content.Headers.ContentEncoding.Count>0)c.Response.Headers.ContentEncoding=string.Join(",",response.Content.Headers.ContentEncoding);if(response.Headers.CacheControl is not null)c.Response.Headers.CacheControl=response.Headers.CacheControl.ToString();if(response.Headers.TryGetValues("Content-Security-Policy",out var csp))c.Response.Headers["Content-Security-Policy"]=csp.ToArray();foreach(var header in new[]{"Accept-Ranges","ETag"})if(response.Headers.TryGetValues(header,out var values))c.Response.Headers[header]=values.ToArray();foreach(var header in new[]{"Content-Range","Last-Modified"})if(response.Content.Headers.TryGetValues(header,out var values))c.Response.Headers[header]=values.ToArray();if(StaticAsset(c)&&response.Content.Headers.ContentLength is long length)c.Response.ContentLength=length;c.Response.Headers.Vary="Accept-Encoding";if(c.Request.Method!="HEAD")await response.Content.CopyToAsync(c.Response.Body,c.RequestAborted);}catch(Exception error)when(error is HttpRequestException||error is TaskCanceledException&&!c.RequestAborted.IsCancellationRequested){c.Response.StatusCode=503;await c.Response.WriteAsync("The storefront is starting. Please retry shortly.",c.RequestAborted);}
        }).AllowAnonymous();
    }
    private sealed class SitemapEntry{public string Path{get;init;}="";public DateTimeOffset UpdatedAt{get;init;}}
    private static IQueryable<SitemapEntry> Section(RipplersDbContext db,string section)=>section switch
    {
        "products"=>db.Products.AsNoTracking().Where(p=>p.Status==PublicationStatus.Active&&p.Variants.Any(v=>v.ArchivedAt==null)).Select(p=>new SitemapEntry{Path="/products/"+p.Slug,UpdatedAt=p.UpdatedAt}),
        "categories"=>db.Categories.AsNoTracking().Select(p=>new SitemapEntry{Path="/categories/"+p.Slug,UpdatedAt=p.UpdatedAt}),
        "collections"=>db.Collections.AsNoTracking().Where(p=>p.Status==PublicationStatus.Active).Select(p=>new SitemapEntry{Path="/collections/"+p.Slug,UpdatedAt=p.UpdatedAt}),
        "pages"=>db.ContentDocuments.AsNoTracking().Where(p=>p.Kind==ContentKind.Page&&p.PublishedJson!=null&&!p.Archived).Select(p=>new SitemapEntry{Path="/pages/"+p.Slug,UpdatedAt=p.UpdatedAt}),
        _=>throw new Domain.DomainException(404,"Sitemap not found.")
    };
}

public sealed class PublicStorefrontPathConstraint:Microsoft.AspNetCore.Routing.IRouteConstraint
{
    public bool Match(HttpContext? context,Microsoft.AspNetCore.Routing.IRouter? route,string routeKey,Microsoft.AspNetCore.Routing.RouteValueDictionary values,Microsoft.AspNetCore.Routing.RouteDirection direction)
        =>context is not null&&!context.Request.Path.StartsWithSegments("/admin")&&!context.Request.Path.StartsWithSegments("/api")&&!context.Request.Path.StartsWithSegments("/health")&&!context.Request.Path.StartsWithSegments("/openapi");
}
