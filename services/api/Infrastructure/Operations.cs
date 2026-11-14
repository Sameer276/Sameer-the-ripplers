using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using Microsoft.EntityFrameworkCore;
using TheRipplers.Api.Modules.Identity;

namespace TheRipplers.Api.Infrastructure;

public static class Operations
{
    public const string MeterName = "TheRipplers.Operations";
    private static readonly Meter Meter = new(MeterName);
    private static readonly Histogram<double> Latency = Meter.CreateHistogram<double>("ripplers.request.duration", "s");
    private static readonly Counter<long> WorkerFailures = Meter.CreateCounter<long>("ripplers.worker.failures");
    private static readonly ConcurrentDictionary<string, DateTimeOffset> Heartbeats = new();
    private static readonly ObservableGauge<double> WorkerAge = Meter.CreateObservableGauge("ripplers.worker.last_success_age", () => Heartbeats.Select(p => new Measurement<double>((DateTimeOffset.UtcNow-p.Value).TotalSeconds, new KeyValuePair<string,object?>("worker",p.Key))), "s");
    public static void WorkerSucceeded(string name) => Heartbeats[name] = DateTimeOffset.UtcNow;
    public static void WorkerFailed(string name) => WorkerFailures.Add(1, new KeyValuePair<string, object?>("worker", name));

    public static void UseOperationalBoundary(this WebApplication app)
    {
        app.Use(async (context, next) =>
        {
            var started = Stopwatch.GetTimestamp();
            // Do not accept an arbitrary client string as a trusted log identifier.
            context.TraceIdentifier = Activity.Current?.TraceId.ToString() ?? Guid.NewGuid().ToString("N");
            context.Response.Headers["X-Correlation-ID"] = context.TraceIdentifier;
            context.Response.Headers.XContentTypeOptions = "nosniff";
            context.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
            context.Response.Headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=(), payment=()";
            context.Response.Headers["X-Frame-Options"] = "DENY";
            context.Response.Headers["Cross-Origin-Opener-Policy"] = "same-origin";
            context.Response.Headers["Content-Security-Policy"] = "default-src 'none'; frame-ancestors 'none'; base-uri 'none'; form-action 'none'";
            context.Response.Headers.CacheControl = "no-store";
            try { await next(context); }
            finally
            {
                var route = (context.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText ?? "unmatched";
                var tags = new TagList { { "http.route", route }, { "http.request.method", context.Request.Method }, { "http.response.status_code", context.Response.StatusCode } };
                Latency.Record(Stopwatch.GetElapsedTime(started).TotalSeconds, tags);
                if (context.Response.StatusCode >= 500)
                    app.Logger.LogWarning("Request failed: route {Route}, status {Status}, trace {TraceId}", route, context.Response.StatusCode, context.TraceIdentifier);
            }
        });
    }

    public static void MapOperations(this WebApplication app) => app.MapGet("/api/v1/admin/operations", async (RipplersDbContext db, CancellationToken ct) => new
    {
        workers = Heartbeats.OrderBy(p => p.Key).Select(p => new { name = p.Key, lastSuccess = p.Value }),
        unprocessedOutbox = await db.OutboxMessages.CountAsync(o => o.ProcessedAt == null, ct),
        oldestPendingOutbox = await db.OutboxMessages.Where(o => o.ProcessedAt == null).MinAsync(o => (DateTimeOffset?)o.CreatedAt, ct),
        failedNotifications = await db.NotificationDeliveries.CountAsync(d => d.Status == "Failed", ct),
        blockedNotifications = await db.NotificationDeliveries.CountAsync(d => d.Status == "Blocked", ct),
        expiredActiveReservations = await db.InventoryReservations.CountAsync(r => r.State == Modules.Inventory.ReservationState.Active && r.ExpiresAt < DateTimeOffset.UtcNow, ct)
    }).RequireAuthorization(Access.Admin).AddEndpointFilter<HttpsFilter>();
}
