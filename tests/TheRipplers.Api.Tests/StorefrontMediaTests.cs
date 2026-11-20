using System.Net;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace TheRipplers.Api.Tests;

[TestClass]
public sealed class StorefrontMediaTests
{
    [TestMethod]
    public async Task Public_video_proxy_preserves_ranges_and_head_without_forwarding_identity()
    {
        await using var fixture=await PostgresFixture.CreateAsync();
        var upstream=new MediaHandler();
        fixture.ConfigureHost=builder=>builder.UseSetting("Storefront:InternalOrigin","http://127.0.0.1:4200").ConfigureServices(services=>services.AddHttpClient("storefront-ssr").ConfigurePrimaryHttpMessageHandler(()=>upstream));
        using var client=fixture.Factory.HttpsClient();
        using var request=new HttpRequestMessage(HttpMethod.Get,"/media/test-only.mp4");
        request.Headers.Range=new RangeHeaderValue(0,3);request.Headers.TryAddWithoutValidation("Cookie","test-only-private-cookie=must-not-forward");request.Headers.Authorization=new AuthenticationHeaderValue("Bearer","test-only-private-token");
        using var response=await client.SendAsync(request);
        Assert.AreEqual(HttpStatusCode.PartialContent,response.StatusCode);
        CollectionAssert.AreEqual(new byte[]{1,2,3,4},await response.Content.ReadAsByteArrayAsync());
        Assert.AreEqual("bytes 0-3/1000",response.Content.Headers.ContentRange?.ToString());
        Assert.AreEqual(4L,response.Content.Headers.ContentLength);Assert.Contains("bytes",response.Headers.AcceptRanges.ToArray());
        Assert.AreEqual("bytes=0-3",upstream.Range);Assert.IsFalse(upstream.IdentityForwarded);
        Assert.AreEqual("\"test-only-v1\"",response.Headers.ETag?.ToString());
        using var head=await client.SendAsync(new(HttpMethod.Head,"/media/test-only.mp4"));
        Assert.AreEqual(HttpStatusCode.OK,head.StatusCode);Assert.AreEqual(1000L,head.Content.Headers.ContentLength);Assert.IsEmpty(await head.Content.ReadAsByteArrayAsync());
        var count=upstream.Count;
        Assert.AreEqual(HttpStatusCode.NotFound,(await client.PostAsync("/media/test-only.mp4",null)).StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound,(await client.SendAsync(new(HttpMethod.Head,"/account"))).StatusCode);
        Assert.AreEqual(count,upstream.Count);
    }

    private sealed class MediaHandler:HttpMessageHandler
    {
        public string? Range;public bool IdentityForwarded;public int Count;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct)
        {
            Count++;Range=request.Headers.Range?.ToString();IdentityForwarded|=request.Headers.Contains("Cookie")||request.Headers.Contains("Authorization");
            var head=request.Method==HttpMethod.Head;
            var response=new HttpResponseMessage(head?HttpStatusCode.OK:HttpStatusCode.PartialContent){Content=new ByteArrayContent(head?[]:[1,2,3,4])};
            response.Content.Headers.ContentType=new("video/mp4");response.Content.Headers.ContentLength=head?1000:4;
            if(!head)response.Content.Headers.ContentRange=new(0,3,1000);
            response.Headers.AcceptRanges.Add("bytes");response.Headers.ETag=new("\"test-only-v1\"");response.Headers.CacheControl=new(){Public=true,MaxAge=TimeSpan.FromHours(24)};
            return Task.FromResult(response);
        }
    }
}
