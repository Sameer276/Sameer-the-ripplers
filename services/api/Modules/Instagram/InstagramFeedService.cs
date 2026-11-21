using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace TheRipplers.Api.Modules.Instagram;

public sealed record InstagramAsset(string Id, string Type, string? Url, string? ThumbnailUrl);
public sealed record InstagramPost(string Id, string Type, string? ProductType, string Caption,
    string Permalink, DateTimeOffset? Timestamp, InstagramAsset[] Assets);
public sealed record InstagramFeed(string Username, string ProfileUrl, string Status,
    DateTimeOffset? UpdatedAt, InstagramPost[] Posts);

// Unified Login uses graph.facebook.com and a shared Instagram ID, NOT /me/media.
// Nothing from Meta's raw response (paging URLs, errors or tokens) reaches clients.
public sealed class InstagramFeedService(IConfiguration configuration, IHttpClientFactory clients,
    TimeProvider clock, ILogger<InstagramFeedService> logger) : IDisposable
{
    private readonly SemaphoreSlim gate = new(1, 1);
    private InstagramFeed? cached;
    private DateTimeOffset expires;
    private string? cachedToken;
    private string? cachedIdentity;
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(15);

    public async Task<InstagramFeed> GetAsync(CancellationToken ct = default)
    {
        await gate.WaitAsync(ct);
        try
        {
            var token = configuration["Instagram:AccessToken"]?.Trim();
            var username = configuration["Instagram:Username"] ?? "theripplersclothing";
            var version = configuration["Instagram:ApiVersion"] ?? "v27.0";
            var accountId = configuration["Instagram:AccountId"];
            var identity = username + "|" + version + "|" + accountId;
            if (cached is not null && clock.GetUtcNow() < expires && cachedToken == token && cachedIdentity == identity)
                return cached;
            var result = Empty(username, "unavailable");
            if (!Regex.IsMatch(username, "^[a-zA-Z0-9_.]{1,30}$") || !Regex.IsMatch(version, "^v[0-9]{2}\\.0$"))
                result = Empty("theripplersclothing", "not_configured");
            else if (string.IsNullOrWhiteSpace(token)) result = Empty(username, "not_configured");
            else
            {
                try
                {
                    var client = clients.CreateClient("instagram");
                    if (string.IsNullOrWhiteSpace(accountId)) accountId = await ResolveAccountAsync(client, token, username, version, ct);
                    if (string.IsNullOrWhiteSpace(accountId) || !accountId.All(char.IsAsciiDigit))
                        throw new InstagramUnavailableException();
                    // Verify the account even when an operator configures its ID explicitly.
                    using var account = await ReadAsync(client, token, version, accountId + "?fields=username", ct);
                    if (!string.Equals(Text(account.RootElement, "username"), username, StringComparison.OrdinalIgnoreCase))
                        throw new InstagramUnavailableException();
                    const string fields = "id,caption,media_type,media_product_type,media_url,thumbnail_url,permalink,timestamp,children.limit(20){id,media_type,media_url,thumbnail_url}";
                    using var media = await ReadAsync(client, token, version, accountId + "/media?fields=" + Uri.EscapeDataString(fields) + "&limit=12", ct);
                    var posts = media.RootElement.GetProperty("data").EnumerateArray().Select(ParsePost)
                        .OfType<InstagramPost>().DistinctBy(post => post.Id).OrderByDescending(post => post.Timestamp).Take(12).ToArray();
                    result = new(username, Profile(username), posts.Length > 0 ? "available" : "empty", clock.GetUtcNow(), posts);
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
                catch (Exception error) when (error is HttpRequestException or OperationCanceledException or JsonException or
                    InvalidOperationException or KeyNotFoundException or InstagramUnavailableException)
                {
                    // Never log exception messages, response bodies, request headers or signed URLs.
                    logger.LogWarning("Instagram feed unavailable. Check Unified Login token, assigned account and instagram_basic permission.");
                }
            }
            cached = result;
            cachedToken = token;
            cachedIdentity = identity;
            expires = clock.GetUtcNow().Add(CacheDuration);
            return result;
        }
        finally { gate.Release(); }
    }

    private static async Task<string?> ResolveAccountAsync(HttpClient client, string token, string username, string version, CancellationToken ct)
    {
        string? after = null;
        // Bounded traversal; never follow paging.next URLs containing access tokens.
        for (var page = 0; page < 5; page++)
        {
            using var accounts = await ReadAsync(client, token, version,
                "me/assigned_instagram_accounts?fields=id,username&limit=100" + (after is null ? "" : "&after=" + Uri.EscapeDataString(after)), ct);
            foreach (var account in accounts.RootElement.GetProperty("data").EnumerateArray())
                if (string.Equals(Text(account, "username"), username, StringComparison.OrdinalIgnoreCase)) return Text(account, "id");
            after = accounts.RootElement.TryGetProperty("paging", out var paging) && paging.TryGetProperty("cursors", out var cursors)
                && paging.TryGetProperty("next", out _) ? Text(cursors, "after") : null;
            if (after is null) break;
        }
        return null;
    }

    private static async Task<JsonDocument> ReadAsync(HttpClient client, string token, string version, string path, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(12));
        ct = timeout.Token;
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://graph.facebook.com/" + version + "/" + path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        if (!response.IsSuccessStatusCode) throw new InstagramUnavailableException();
        // Small, bounded feed; do not accept an unbounded or non-JSON upstream body.
        if (response.Content.Headers.ContentLength > 2_000_000) throw new InstagramUnavailableException();
        using var buffer = new MemoryStream();
        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        var block = new byte[8192];
        int count;
        while ((count = await stream.ReadAsync(block, ct)) > 0)
        {
            if (buffer.Length + count > 2_000_000) throw new InstagramUnavailableException();
            buffer.Write(block, 0, count);
        }
        return JsonDocument.Parse(buffer.ToArray());
    }

    private static InstagramPost? ParsePost(JsonElement item)
    {
        var id = Text(item, "id");
        var type = Text(item, "media_type");
        var permalink = Text(item, "permalink");
        if (string.IsNullOrEmpty(id) || !id.All(char.IsAsciiDigit) || !Permalink(permalink) || type is not ("IMAGE" or "VIDEO" or "CAROUSEL_ALBUM")) return null;
        var assets = type == "CAROUSEL_ALBUM" && item.TryGetProperty("children", out var children) && children.TryGetProperty("data", out var data)
            ? data.EnumerateArray().Select(ParseAsset).OfType<InstagramAsset>().Take(20).ToArray()
            : new[] { ParseAsset(item) }.OfType<InstagramAsset>().ToArray();
        if (assets.Length == 0) return null;
        var caption = Text(item, "caption") ?? "";
        return new(id, type, Text(item, "media_product_type"), caption[..Math.Min(caption.Length, 1500)], permalink!,
            DateTimeOffset.TryParse(Text(item, "timestamp"), out var timestamp) ? timestamp : null, assets);
    }

    private static InstagramAsset? ParseAsset(JsonElement item)
    {
        var id = Text(item, "id");
        var type = Text(item, "media_type");
        var url = Text(item, "media_url");
        var thumbnail = Text(item, "thumbnail_url");
        // Some licensed/copyright-restricted Reels expose a thumbnail but no playable URL.
        // Keep the real post visible; the UI links to Instagram rather than inventing playback.
        return !string.IsNullOrEmpty(id) && id.All(char.IsAsciiDigit) && (type is "IMAGE" or "VIDEO") &&
            (MediaUrl(url) || type == "VIDEO" && MediaUrl(thumbnail))
            ? new(id, type, MediaUrl(url) ? url : null, MediaUrl(thumbnail) ? thumbnail : null) : null;
    }

    private static bool MediaUrl(string? value) => SafeUrl(value, out var uri) &&
        (uri.Host.EndsWith(".cdninstagram.com", StringComparison.OrdinalIgnoreCase) || uri.Host.EndsWith(".fbcdn.net", StringComparison.OrdinalIgnoreCase)) &&
        !uri.Query.Contains("access_token", StringComparison.OrdinalIgnoreCase);
    private static bool Permalink(string? value) => SafeUrl(value, out var uri) && uri.Host is "www.instagram.com" or "instagram.com" &&
        (uri.AbsolutePath.StartsWith("/p/", StringComparison.Ordinal) || uri.AbsolutePath.StartsWith("/reel/", StringComparison.Ordinal) || uri.AbsolutePath.StartsWith("/tv/", StringComparison.Ordinal));
    private static bool SafeUrl(string? value, out Uri uri) => Uri.TryCreate(value, UriKind.Absolute, out uri!) && uri.Scheme == "https" &&
        uri.UserInfo.Length == 0 && uri.IsDefaultPort;
    private static string? Text(JsonElement value, string name) => value.TryGetProperty(name, out var field) && field.ValueKind == JsonValueKind.String ? field.GetString() : null;
    private static string Profile(string username) => "https://www.instagram.com/" + Uri.EscapeDataString(username) + "/";
    private static InstagramFeed Empty(string username, string status) => new(username, Profile(username), status, null, []);
    public void Dispose() => gate.Dispose();
    private sealed class InstagramUnavailableException : Exception;
}
