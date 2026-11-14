using Microsoft.Extensions.Diagnostics.HealthChecks;
using Npgsql;
using StackExchange.Redis;
using Microsoft.EntityFrameworkCore;

namespace TheRipplers.Api.Infrastructure;

public sealed class DependencyHealthCheck(IConfiguration configuration, IHttpClientFactory clients, ILogger<DependencyHealthCheck> logger, IServiceScopeFactory scopes, RedisHealthConnection redisConnection) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var database = configuration.GetConnectionString("Postgres");
        var redis = configuration.GetConnectionString("Redis");
        var storage = configuration["ObjectStorage:HealthEndpoint"];
        if (string.IsNullOrWhiteSpace(database) || string.IsNullOrWhiteSpace(redis) || string.IsNullOrWhiteSpace(storage))
            return HealthCheckResult.Unhealthy("Required dependency configuration is missing.");
        try
        {
            await using var connection = new NpgsqlConnection(database);
            await connection.OpenAsync(cancellationToken);
            await using var command = new NpgsqlCommand("SELECT 1", connection);
            await command.ExecuteScalarAsync(cancellationToken);
            using var scope = scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<RipplersDbContext>();
            if ((await db.Database.GetPendingMigrationsAsync(cancellationToken)).Any())
                return HealthCheckResult.Unhealthy("Required database migrations have not been applied.");
            var multiplexer = await redisConnection.GetAsync(cancellationToken);
            await multiplexer.GetDatabase().PingAsync();
            using var client = clients.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(2);
            using var response = await client.GetAsync(storage, cancellationToken);
            response.EnsureSuccessStatusCode();
            return HealthCheckResult.Healthy();
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning("Dependency readiness check failed: {ExceptionType}", exception.GetType().Name);
            return HealthCheckResult.Unhealthy("A required dependency is unavailable.");
        }
    }
}

// Reuse a recovering connection instead of creating an authenticated TCP connection
// on every readiness probe. Failed initialization is retried on the next probe.
public sealed class RedisHealthConnection(IConfiguration configuration) : IAsyncDisposable
{
    private readonly SemaphoreSlim gate = new(1, 1);
    private ConnectionMultiplexer? connection;
    public async Task<ConnectionMultiplexer> GetAsync(CancellationToken ct)
    {
        await gate.WaitAsync(ct);
        try
        {
            if (connection is not null) return connection;
            var options = ConfigurationOptions.Parse(configuration.GetConnectionString("Redis") ?? "");
            options.ConnectTimeout = 2000; options.AsyncTimeout = 2000; options.ConnectRetry = 0; options.AbortOnConnectFail = false;
            return connection = await ConnectionMultiplexer.ConnectAsync(options);
        }
        finally { gate.Release(); }
    }
    public async ValueTask DisposeAsync() { if (connection is not null) await connection.DisposeAsync(); gate.Dispose(); }
}
