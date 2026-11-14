using System.Net;
using Microsoft.AspNetCore.HttpOverrides;

namespace TheRipplers.Api.Infrastructure;

public static class ProductionConfiguration
{
    // Explicit allowlist: never ingest arbitrary files or log secret values.
    public static void LoadSecretFiles(this WebApplicationBuilder builder)
    {
        foreach (var (name, key) in new[] {
            ("PostgresConnection", "ConnectionStrings:Postgres"), ("RedisConnection", "ConnectionStrings:Redis"),
            ("StorageAccessKey", "ObjectStorage:AccessKey"), ("StorageSecretKey", "ObjectStorage:SecretKey"),
            ("ShoppingProxyKey", "Shopping:ProxyKey"), ("KeyCertificatePassword", "DataProtection:CertificatePassword") })
        {
            if (builder.Configuration["Secrets:" + name] is not { Length: > 0 } path) continue;
            if (!Path.IsPathFullyQualified(path)) throw new InvalidOperationException("Secret file paths must be absolute.");
            var value = File.ReadAllText(path).TrimEnd('\r', '\n');
            if (value.Length is < 1 or > 8192) throw new InvalidOperationException("A configured secret file is empty or too large.");
            builder.Configuration[key] = value;
        }
    }

    public static void ConfigureProductionBoundary(this WebApplicationBuilder builder)
    {
        var config = builder.Configuration;
        var production = !builder.Environment.IsDevelopment() && !builder.Environment.IsEnvironment("Testing");
        if (production && !config.GetValue<bool>("OfflineCommand"))
        {
            var origin = HttpsOrigin(config["Storefront:PublicOrigin"]);
            if (config["Admin:HttpsOrigin"] != origin || config["Shopping:PublicOrigin"] != origin)
                throw new InvalidOperationException("Configure matching, explicit HTTPS storefront, admin and shopping origins.");
            var hosts = (config["AllowedHosts"] ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (hosts.Length == 0 || hosts.Any(h => h.Contains('*') || h.Contains('/') || h.Contains(':')) || !hosts.Contains(new Uri(origin).Host, StringComparer.OrdinalIgnoreCase))
                throw new InvalidOperationException("Configure explicit AllowedHosts; wildcards are forbidden in production.");
            foreach (var key in new[] { "ConnectionStrings:Postgres", "ConnectionStrings:Redis", "ObjectStorage:ServiceUrl", "ObjectStorage:HealthEndpoint", "ObjectStorage:AccessKey", "ObjectStorage:SecretKey", "Storefront:InternalOrigin" })
                if (string.IsNullOrWhiteSpace(config[key])) throw new InvalidOperationException("Required production service configuration is missing.");
            if (config["Shopping:ProxyKey"] is not { Length: >= 32 }) throw new InvalidOperationException("Configure a strong server-only shopping proxy key.");
            if (config.GetValue("Checkout:ActivationApproved", false)) throw new InvalidOperationException("Phase 10 preparation must keep live checkout disabled.");
            if (config["Notifications:Mode"] != "Disabled" || config.GetValue("Notifications:TransactionalEnabled", false) || config.GetValue("Notifications:CampaignsApproved", false))
                throw new InvalidOperationException("Phase 10 preparation must keep real notification delivery disabled.");
            if (config.GetValue("ForwardedHeaders_Enabled", false)) throw new InvalidOperationException("Use explicit trusted proxies, never automatic unrestricted forwarded headers.");
        }
        var proxies = (config["ReverseProxy:KnownProxies"] ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var addresses = proxies.Select(p => IPAddress.TryParse(p, out var address) ? address : throw new InvalidOperationException("Trusted proxy entries must be explicit IP addresses.")).ToArray();
        builder.Services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = addresses.Length == 0 ? ForwardedHeaders.None : ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            options.ForwardLimit = 1;
            options.RequireHeaderSymmetry = true;
            options.KnownIPNetworks.Clear(); options.KnownProxies.Clear();
            foreach (var address in addresses) options.KnownProxies.Add(address);
        });
        builder.WebHost.ConfigureKestrel(options => { options.AddServerHeader = false; options.Limits.MaxRequestBodySize = 9 * 1024 * 1024; options.Limits.RequestHeadersTimeout = TimeSpan.FromSeconds(15); });
    }

    private static string HttpsOrigin(string? value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || uri.Scheme != "https" || uri.UserInfo.Length != 0 || uri.AbsolutePath != "/" || uri.Query.Length != 0 || uri.Fragment.Length != 0)
            throw new InvalidOperationException("An explicit HTTPS public origin is required.");
        return uri.GetLeftPart(UriPartial.Authority);
    }
}
