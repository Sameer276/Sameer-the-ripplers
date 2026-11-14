using System.Text.Json;
using StackExchange.Redis;

namespace TheRipplers.Api.Modules.Catalog;

// Redis is an optional public taxonomy acceleration, never inventory authority.
// Database revision keys are changed transactionally by database triggers, including
// direct SQL and future administration writers. No process-local data fallback.
public sealed class CatalogCache(IConfiguration configuration, ILogger<CatalogCache> logger) : IAsyncDisposable
{
    private readonly Lazy<Task<ConnectionMultiplexer?>> connection = new(async () =>
    {
        var value = configuration.GetConnectionString("Redis");
        if (string.IsNullOrWhiteSpace(value)) return null;
        try
        {
            var options = ConfigurationOptions.Parse(value);
            options.AbortOnConnectFail = false;
            options.ConnectTimeout = 1000;
            options.AsyncTimeout = 1000;
            options.ConnectRetry = 0;
            return await ConnectionMultiplexer.ConnectAsync(options);
        }
        catch (Exception exception) when (exception is RedisException or ArgumentException)
        { logger.LogWarning("Catalog cache unavailable: {ExceptionType}", exception.GetType().Name); return null; }
    });

    public async Task<T?> ReadAsync<T>(string key, CancellationToken cancellationToken) where T : class
    {
        try
        {
            var redis = await connection.Value.WaitAsync(cancellationToken);
            if (redis is null) return null;
            var value = await redis.GetDatabase().StringGetAsync(key).WaitAsync(cancellationToken);
            return value.IsNullOrEmpty ? null : JsonSerializer.Deserialize<T>((string)value!);
        }
        catch (Exception exception) when (exception is RedisException or JsonException)
        { logger.LogDebug("Catalog cache read bypassed: {ExceptionType}", exception.GetType().Name); return null; }
    }
    public async Task WriteAsync<T>(string key, T value, CancellationToken cancellationToken)
    {
        try
        {
            var redis = await connection.Value.WaitAsync(cancellationToken);
            if (redis is not null) await redis.GetDatabase().StringSetAsync(key, JsonSerializer.Serialize(value), TimeSpan.FromMinutes(2)).WaitAsync(cancellationToken);
        }
        catch (RedisException exception) { logger.LogDebug("Catalog cache write bypassed: {ExceptionType}", exception.GetType().Name); }
    }
    public async ValueTask DisposeAsync() { if (connection.IsValueCreated && await connection.Value is { } redis) await redis.DisposeAsync(); }
}
