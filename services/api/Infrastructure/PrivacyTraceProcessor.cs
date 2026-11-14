using System.Diagnostics;
using OpenTelemetry;

namespace TheRipplers.Api.Infrastructure;

// Keep route templates/status/timings, never full URLs, queries, client addresses
// or SQL text. Apply before any exporter, not only in an optional collector.
public sealed class PrivacyTraceProcessor : BaseProcessor<Activity>
{
    public override void OnEnd(Activity activity)
    {
        foreach (var key in new[] { "url.full", "url.path", "url.query", "http.url", "http.target", "client.address", "network.peer.address", "db.statement", "db.query.text" })
            activity.SetTag(key, null);
    }
}
