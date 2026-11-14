using Microsoft.Extensions.FileProviders;

namespace TheRipplers.Api.Infrastructure;

public static class AdminPreview
{
    public static void UseAdminPreview(this WebApplication app)
    {
        var local = app.Environment.IsDevelopment() || app.Environment.IsEnvironment("Testing");
        var configuredRoot = app.Configuration["Admin:StaticRoot"];
        if (!local && string.IsNullOrWhiteSpace(configuredRoot)) return;
        var root = Path.GetFullPath(configuredRoot ?? Path.Combine(app.Environment.ContentRootPath, "../../dist/admin/browser"));
        if (!Directory.Exists(root)) { if (configuredRoot is not null) throw new InvalidOperationException("Configured admin static directory is missing."); return; }
        var configuredOrigin = app.Configuration["Admin:HttpsOrigin"] ?? (local ? "https://localhost:7080" : null);
        if (!Uri.TryCreate(configuredOrigin, UriKind.Absolute, out var origin) || origin.Scheme != "https" || origin.UserInfo.Length > 0 || origin.AbsolutePath != "/" || origin.Query.Length > 0 || origin.Fragment.Length > 0) throw new InvalidOperationException("Admin:HttpsOrigin must be a trusted HTTPS origin.");
        app.Use(async (context, next) =>
        {
            if (context.Request.Path.StartsWithSegments("/admin") && !context.Request.IsHttps)
            { context.Response.Redirect(origin.GetLeftPart(UriPartial.Authority) + context.Request.Path + context.Request.QueryString); return; }
            await next(context);
        });
        app.UseStaticFiles(new StaticFileOptions { FileProvider = new PhysicalFileProvider(root), RequestPath = "/admin", OnPrepareResponse = c => { c.Context.Response.Headers.CacheControl = "no-store"; c.Context.Response.Headers["Content-Security-Policy"] = "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' blob: data:; connect-src 'self'; frame-ancestors 'none'; base-uri 'self'; form-action 'self'"; } });
        app.MapGet("/admin/{*path:nonfile}", (HttpContext c) =>
        {
            c.Response.Headers["Content-Security-Policy"] = "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' blob: data:; connect-src 'self'; frame-ancestors 'none'; base-uri 'self'; form-action 'self'";
            return Results.File(Path.Combine(root, "index.html"), "text/html");
        }).AllowAnonymous();
        app.MapGet("/admin", (HttpContext c) =>
        {
            c.Response.Headers["Content-Security-Policy"] = "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' blob: data:; connect-src 'self'; frame-ancestors 'none'; base-uri 'self'; form-action 'self'";
            return Results.File(Path.Combine(root, "index.html"), "text/html");
        }).AllowAnonymous();
    }
}
