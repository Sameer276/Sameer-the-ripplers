using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TheRipplers.Api.Modules.Instagram;

namespace TheRipplers.Api.Tests;

[TestClass]
public sealed class InstagramFeedTests
{
    private const string Token = "isolated-test-token-never-a-real-credential";
    private const string Media = """
        {"data":[
          {"id":"11","media_type":"VIDEO","media_product_type":"REELS","caption":"Real-response contract fixture","permalink":"https://www.instagram.com/reel/test/","timestamp":"2026-11-20T12:00:00+0000","media_url":"https://video.cdninstagram.com/reel.mp4","thumbnail_url":"https://photo.fbcdn.net/reel.jpg"},
          {"id":"12","media_type":"CAROUSEL_ALBUM","permalink":"https://www.instagram.com/p/album/","children":{"data":[{"id":"13","media_type":"IMAGE","media_url":"https://photo.cdninstagram.com/image.jpg"},{"id":"14","media_type":"VIDEO","media_url":"https://video.fbcdn.net/clip.mp4"}]}},
          {"id":"15","media_type":"IMAGE","media_url":"https://photo.fbcdn.net/image.jpg","permalink":"javascript:alert(1)"},
          {"id":"16","media_type":"IMAGE","media_url":"https://cdninstagram.com.evil.invalid/image.jpg","permalink":"https://www.instagram.com/p/unsafe/"},
          {"id":"17","media_type":"IMAGE","media_url":"https://photo.fbcdn.net/image.jpg?access_token=must-not-leak","permalink":"https://www.instagram.com/p/token/"},
          {"id":"18","media_type":"VIDEO","thumbnail_url":"https://photo.fbcdn.net/restricted.jpg","permalink":"https://www.instagram.com/reel/restricted/"}
        ],"paging":{"next":"https://graph.facebook.com/media?access_token=must-not-leak"}}
        """;

    [TestMethod]
    public async Task Unified_login_resolves_the_expected_account_and_sanitizes_media()
    {
        var handler = new MetaHandler();
        using var feed = Service(handler);
        var result = await feed.GetAsync();
        Assert.AreEqual("available", result.Status);
        Assert.HasCount(3, result.Posts);
        Assert.AreEqual("REELS", result.Posts.Single(p => p.Id == "11").ProductType);
        Assert.HasCount(2, result.Posts.Single(p => p.Id == "12").Assets);
        Assert.IsNull(result.Posts.Single(p => p.Id == "18").Assets.Single().Url);
        Assert.IsNotNull(result.Posts.Single(p => p.Id == "18").Assets.Single().ThumbnailUrl);
        var serialized = JsonSerializer.Serialize(result);
        Assert.IsFalse(serialized.Contains(Token) || serialized.Contains("access_token") || serialized.Contains("paging"));
        Assert.AreEqual(3, handler.Requests);
    }

    [TestMethod]
    public async Task Concurrent_readers_share_a_single_fetch_and_refresh_after_fifteen_minutes()
    {
        var clock = new FeedClock();var handler = new MetaHandler();
        using var feed = Service(handler, clock: clock);
        await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => feed.GetAsync()));
        Assert.AreEqual(3, handler.Requests);
        clock.Now += TimeSpan.FromMinutes(14);await feed.GetAsync();Assert.AreEqual(3, handler.Requests);
        clock.Now += TimeSpan.FromMinutes(1);await feed.GetAsync();Assert.AreEqual(6, handler.Requests);
    }

    [TestMethod]
    public async Task Missing_token_never_calls_Meta()
    {
        var handler = new MetaHandler();using var feed = Service(handler, token: "");
        Assert.AreEqual("not_configured", (await feed.GetAsync()).Status);Assert.AreEqual(0, handler.Requests);
    }

    [TestMethod]
    public async Task Expired_token_is_cached_as_an_unavailable_feed_without_exposing_Meta_errors()
    {
        var handler = new MetaHandler { Reject = true };using var feed = Service(handler);
        var result = await feed.GetAsync();await feed.GetAsync();
        Assert.AreEqual("unavailable", result.Status);Assert.IsEmpty(result.Posts);Assert.AreEqual(1, handler.Requests);
        Assert.DoesNotContain(Token, JsonSerializer.Serialize(result));
    }

    [TestMethod]
    public async Task Wrong_account_cannot_supply_another_brands_posts()
    {
        var handler = new MetaHandler { Username = "anotherbrand" };using var feed = Service(handler);
        Assert.AreEqual("unavailable", (await feed.GetAsync()).Status);Assert.AreEqual(1, handler.Requests);
    }

    [TestMethod]
    public async Task Token_rotation_invalidates_the_cache()
    {
        var config = Configuration(Token);var handler = new MetaHandler();using var feed = Service(handler, config: config);
        await feed.GetAsync();config["Instagram:AccessToken"] = "rotated-isolated-test-token";
        await feed.GetAsync();Assert.AreEqual(6, handler.Requests);
    }

    [TestMethod]
    public async Task Invalid_account_configuration_and_network_errors_fail_closed()
    {
        var handler = new MetaHandler();var config = Configuration(Token);config["Instagram:ApiVersion"] = "https://attacker.invalid";
        using var invalid = Service(handler, config: config);
        Assert.AreEqual("not_configured", (await invalid.GetAsync()).Status);Assert.AreEqual(0, handler.Requests);
        handler.NetworkError = true;using var unavailable = Service(handler);
        Assert.AreEqual("unavailable", (await unavailable.GetAsync()).Status);
    }

    [TestMethod]
    public async Task Feed_endpoint_is_public_but_never_returns_credentials_or_cacheable_signed_urls()
    {
        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureAppConfiguration((_, cfg) => cfg.AddInMemoryCollection(new Dictionary<string,string?> { ["Instagram:AccessToken"] = Token }));
            builder.ConfigureServices(services => services.AddSingleton<IHttpClientFactory>(new MetaFactory(new MetaHandler())));
        });
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        var response = await client.GetAsync("/api/v1/instagram/feed");
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.IsTrue(response.Headers.CacheControl!.NoStore);
        Assert.AreEqual("available", (await response.Content.ReadFromJsonAsync<InstagramFeed>())!.Status);
        Assert.DoesNotContain(Token, await response.Content.ReadAsStringAsync());
    }

    private static IConfigurationRoot Configuration(string token) => new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?> { ["Instagram:AccessToken"] = token }).Build();
    private static InstagramFeedService Service(MetaHandler handler, string token = Token, TimeProvider? clock = null, IConfiguration? config = null) =>
        new(config ?? Configuration(token), new MetaFactory(handler), clock ?? TimeProvider.System, NullLogger<InstagramFeedService>.Instance);
    private sealed class MetaFactory(MetaHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler:false);
    }
    private sealed class FeedClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => Now;
    }
    private sealed class MetaHandler : HttpMessageHandler
    {
        public int Requests;public bool Reject;public bool NetworkError;public string Username = "theripplersclothing";
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Interlocked.Increment(ref Requests);
            Assert.AreEqual("graph.facebook.com", request.RequestUri!.Host);
            Assert.DoesNotContain("access_token", request.RequestUri.Query);
            Assert.AreEqual("Bearer", request.Headers.Authorization!.Scheme);
            if (NetworkError) throw new HttpRequestException("upstream unavailable");
            if (Reject) return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized) { Content = new StringContent("sensitive upstream error " + Token) });
            var body = request.RequestUri.AbsolutePath.EndsWith("assigned_instagram_accounts", StringComparison.Ordinal)
                ? JsonSerializer.Serialize(new { data = new[] { new { id = "12345", username = Username } } })
                : request.RequestUri.AbsolutePath.EndsWith("/media", StringComparison.Ordinal) ? Media : JsonSerializer.Serialize(new { username = Username });
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) });
        }
    }
}
