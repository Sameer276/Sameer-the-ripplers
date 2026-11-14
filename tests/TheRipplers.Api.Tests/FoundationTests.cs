using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TheRipplers.Api.Modules.Store;

[assembly: Parallelize(Workers = 4, Scope = ExecutionScope.MethodLevel)]

namespace TheRipplers.Api.Tests;

[TestClass]
public sealed class FoundationTests
{
    [TestMethod]
    public async Task Live_endpoint_does_not_require_external_dependencies()
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();
        var response = await client.GetAsync("/health/live");
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.AreEqual("Healthy", await response.Content.ReadAsStringAsync());
    }

    [TestMethod]
    public async Task Public_bootstrap_exposes_only_Pakistan_COD_configuration()
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();
        var response = await client.GetAsync("/api/v1/store");
        var store = await response.Content.ReadFromJsonAsync<StoreBootstrap>();
        Assert.IsNotNull(store);
        Assert.AreEqual("The Ripplers", store.BrandName);
        Assert.AreEqual("PKR", store.Currency);
        Assert.AreEqual("PK", store.CountryCode);
        CollectionAssert.AreEqual(new[] { "CashOnDelivery" }, store.PaymentMethods);
        Assert.IsFalse(store.CatalogPublished);
        Assert.IsNull(store.LogoUrl);
        Assert.IsTrue(response.Headers.CacheControl?.NoStore);
    }

    [TestMethod]
    public async Task Anonymous_admin_requests_receive_401_without_login_redirect()
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var response = await client.GetAsync("/api/v1/admin/status");
        Assert.AreEqual(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.IsNull(response.Headers.Location);
    }

    [TestMethod]
    public async Task Readiness_fails_when_dependency_configuration_is_missing()
    {
        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.UseSetting("ConnectionStrings:Postgres", "").UseSetting("ConnectionStrings:Redis", "").UseSetting("ObjectStorage:HealthEndpoint", ""));
        using var client = factory.CreateClient();
        Assert.AreEqual(HttpStatusCode.ServiceUnavailable, (await client.GetAsync("/health/ready")).StatusCode);
    }

    [TestMethod]
    public async Task OpenApi_is_available_in_development()
    {
        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder.UseEnvironment("Development"));
        using var client = factory.CreateClient();
        var response = await client.GetAsync("/openapi/v1.json");
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        StringAssert.Contains(await response.Content.ReadAsStringAsync(), "/api/v1/store");
    }
}

