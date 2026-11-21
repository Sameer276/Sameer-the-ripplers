using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using System.Data.Common;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using TheRipplers.Api.Infrastructure;
using TheRipplers.Api.Modules.Catalog;
using TheRipplers.Api.Modules.Inventory;

namespace TheRipplers.Api.Tests;

// Every test owns a uniquely named real PostgreSQL database. No production database is reset.
internal sealed class PostgresFixture : IAsyncDisposable
{
    private readonly string databaseName = "ripplers_test_" + Guid.NewGuid().ToString("N");
    private readonly string administrationConnection;
    public string ConnectionString { get; }
    public TestClock Clock { get; } = new();
    public QueryCounter Queries { get; } = new();
    public string? CacheConnection { get; set; }
    public string MediaBaseUrl { get; set; } = "https://media.example.test/";
    public string StorageNamespace { get; } = "test-" + Guid.NewGuid().ToString("N");
    public Dictionary<string,string> StorageSettings()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "global.json"))) root = root.Parent;
        var path = Path.Combine(root?.FullName ?? "", ".env");
        var env = File.Exists(path) ? File.ReadAllLines(path).Where(l => !l.StartsWith('#') && l.Contains('=')).Select(l => l.Split('=',2)).ToDictionary(p=>p[0],p=>p[1]) : [];
        return new() { ["ObjectStorage:ServiceUrl"] = Environment.GetEnvironmentVariable("ObjectStorage__ServiceUrl") ?? "http://127.0.0.1:3900", ["ObjectStorage:AccessKey"] = Environment.GetEnvironmentVariable("ObjectStorage__AccessKey") ?? env.GetValueOrDefault("GARAGE_DEFAULT_ACCESS_KEY", ""), ["ObjectStorage:SecretKey"] = Environment.GetEnvironmentVariable("ObjectStorage__SecretKey") ?? env.GetValueOrDefault("GARAGE_DEFAULT_SECRET_KEY", ""), ["ObjectStorage:Bucket"] = "ripplers-media", ["ObjectStorage:Region"] = "garage", ["ObjectStorage:Namespace"] = StorageNamespace };
    }
    public Action<IWebHostBuilder>? ConfigureHost { get; set; }
    public DatabaseApiFactory Factory { get; }

    private PostgresFixture(string connection)
    {
        var options = new NpgsqlConnectionStringBuilder(connection) { Database = "postgres", IncludeErrorDetail = false };
        administrationConnection = options.ConnectionString;
        options.Database = databaseName;
        ConnectionString = options.ConnectionString;
        Factory = new DatabaseApiFactory(this);
    }
    public static async Task<PostgresFixture> CreateAsync()
    {
        var connection = Environment.GetEnvironmentVariable("RIPPLERS_TEST_POSTGRES");
        if (string.IsNullOrWhiteSpace(connection))
        {
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "global.json"))) directory = directory.Parent;
            var envPath = Path.Combine(directory?.FullName ?? "", ".env");
            if (!File.Exists(envPath)) throw new InvalidOperationException("Configure RIPPLERS_TEST_POSTGRES or initialize local .env. Database tests never skip or use an in-memory fallback.");
            var settings = File.ReadAllLines(envPath).Where(line => line.Length > 0 && !line.StartsWith('#') && line.Contains('='))
                .Select(line => line.Split('=', 2)).ToDictionary(pair => pair[0], pair => pair[1]);
            connection = new NpgsqlConnectionStringBuilder { Host = "127.0.0.1", Username = settings["POSTGRES_USER"], Password = settings["POSTGRES_PASSWORD"], Database = "postgres", Timeout = 5 }.ConnectionString;
        }
        var fixture = new PostgresFixture(connection);
        await using var admin = new NpgsqlConnection(fixture.administrationConnection);
        await admin.OpenAsync();
        await using var command = new NpgsqlCommand($"CREATE DATABASE \"{fixture.databaseName}\"", admin);
        await command.ExecuteNonQueryAsync();
        try
        {
            await using var db = fixture.OpenDb();
            await db.Database.MigrateAsync();
            return fixture;
        }
        catch { await fixture.DisposeAsync(); throw; }
    }
    public RipplersDbContext OpenDb() => new(new DbContextOptionsBuilder<RipplersDbContext>().UseNpgsql(ConnectionString, postgres => postgres.MigrationsHistoryTable("__EFMigrationsHistory", "ripplers")).AddInterceptors(Queries).Options, Clock);
    public async Task<(Guid VariantId, Guid LocationId)> SeedInventoryAsync(int onHand = 5)
    {
        await using var db = OpenDb();
        var product = new Product { Title = "Integration test fixture", Slug = "fixture-" + Guid.NewGuid().ToString("N"), Status = PublicationStatus.Active };
        var variant = new ProductVariant { Product = product, ProductId = product.Id, Price = 1999.95m, Sku = Guid.NewGuid().ToString("N").ToUpperInvariant() };
        var location = new InventoryLocation { Name = "Integration test location" };
        db.InventoryBalances.Add(new InventoryBalance { Variant = variant, VariantId = variant.Id, Location = location, LocationId = location.Id, OnHand = onHand });
        await db.SaveChangesAsync();
        return (variant.Id, location.Id);
    }
    public async ValueTask DisposeAsync()
    {
        // Remove only objects owned by this disposable fixture, never bucket-wide cleanup.
        await using (var db = OpenDb())
        {
            var keys = await db.ProductMedia.Select(m=>m.ObjectKey).Concat(db.ProductMediaSources.Select(s=>s.ObjectKey)).ToListAsync();
            foreach (var payload in await db.OutboxMessages.Where(o=>o.Type=="Catalog.MediaDelete").Select(o=>o.Payload).ToArrayAsync()) keys.AddRange(System.Text.Json.JsonSerializer.Deserialize<string[]>(payload) ?? []);
            foreach(var asset in await db.ContentAssets.AsNoTracking().ToArrayAsync()){keys.Add(asset.MasterKey);keys.AddRange((System.Text.Json.JsonSerializer.Deserialize<TheRipplers.Api.Modules.Catalog.MediaSourceRow[]>(asset.SourcesJson,TheRipplers.Api.Modules.Engagement.ContentService.Json)??[]).Select(s=>s.Key));}
            foreach(var review in await db.CustomerReviewImages.AsNoTracking().ToArrayAsync())
            {
                if(review.OriginalKey is not null)keys.Add(review.OriginalKey);
                keys.AddRange((System.Text.Json.JsonSerializer.Deserialize<TheRipplers.Api.Modules.Catalog.MediaSourceRow[]>(review.SourcesJson,TheRipplers.Api.Modules.Engagement.ContentService.Json)??[]).Select(s=>s.Key));
            }
            var owned = keys.Where(k=>k.StartsWith($"private/catalog/{StorageNamespace}/",StringComparison.Ordinal)||k.StartsWith($"public/catalog/{StorageNamespace}/",StringComparison.Ordinal)).Distinct().ToArray();
            if (owned.Length > 0) foreach(var key in owned) await Factory.Services.GetRequiredService<CatalogObjectStorage>().DeleteAsync(key, CancellationToken.None);
        }
        await Factory.DisposeAsync();
        await using var admin = new NpgsqlConnection(administrationConnection);
        await admin.OpenAsync();
        // Identifier is generated internally, and guarded again before database removal.
        if (!System.Text.RegularExpressions.Regex.IsMatch(databaseName, "^ripplers_test_[a-f0-9]{32}$")) throw new InvalidOperationException("Invalid test database name.");
        await using var command = new NpgsqlCommand($"DROP DATABASE IF EXISTS \"{databaseName}\" WITH (FORCE)", admin);
        await command.ExecuteNonQueryAsync();
    }
}
internal sealed class TestClock : TimeProvider
{
    private DateTimeOffset now = DateTimeOffset.UtcNow;
    public bool Live { get; set; }
    public override DateTimeOffset GetUtcNow() => Live ? DateTimeOffset.UtcNow : now;
    public void Advance(TimeSpan duration) => now += duration;
}
internal sealed class DatabaseApiFactory(PostgresFixture fixture) : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "global.json"))) root = root.Parent;
        builder.UseContentRoot(Path.Combine(root?.FullName ?? throw new InvalidOperationException("Test workspace not found."), "services/api"));
        builder.UseEnvironment("Testing");
        builder.UseSetting("Checkout:ActivationApproved", "true");
        builder.UseSetting("Catalog:MediaBaseUrl", fixture.MediaBaseUrl);
        builder.UseSetting("ConnectionStrings:Redis", fixture.CacheConnection ?? "");
        foreach (var pair in fixture.StorageSettings()) builder.UseSetting(pair.Key, pair.Value);
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<RipplersDbContext>();
            services.AddScoped(_ => fixture.OpenDb());
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(fixture.Clock);
        });
        fixture.ConfigureHost?.Invoke(builder);
    }
    public HttpClient HttpsClient() => CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false, HandleCookies = true });
}

internal sealed class QueryCounter : DbCommandInterceptor
{
    private int count;
    public int Count => Volatile.Read(ref count);
    public void Reset() => Interlocked.Exchange(ref count, 0);
    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    { Interlocked.Increment(ref count); return ValueTask.FromResult(result); }
}
