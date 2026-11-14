using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TheRipplers.Api.Domain;
using TheRipplers.Api.Modules.Identity;

namespace TheRipplers.Api.Tests;

[TestClass]
public sealed class AuthenticationTests
{
    private static string Password() => "T9!a" + Convert.ToHexString(RandomNumberGenerator.GetBytes(20));
    private static string Email() => Guid.NewGuid().ToString("N") + "@example.invalid";

    private static async Task CsrfAsync(HttpClient client, string audience)
    {
        var response = await client.GetAsync($"/api/v1/auth/{audience}/csrf");
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, await response.Content.ReadAsStringAsync());
        var body = await response.Content.ReadFromJsonAsync<CsrfToken>();
        Assert.IsNotNull(body?.Token);
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", body.Token);
    }
    private static async Task<HttpResponseMessage> LoginAsync(HttpClient client, string audience, string email, string password)
    {
        await CsrfAsync(client, audience);
        return await client.PostAsJsonAsync($"/api/v1/auth/{audience}/login", new LoginRequest(email, password));
    }
    private static async Task CreateStaffAsync(PostgresFixture fixture, string email, string password, string role = "Admin")
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = new ApplicationUser { Id = Guid.NewGuid(), UserName = email, Email = email, Kind = AccountKind.Staff };
        Assert.IsTrue((await users.CreateAsync(user, password)).Succeeded);
        Assert.IsTrue((await users.AddToRoleAsync(user, role)).Succeeded);
    }

    [TestMethod]
    public async Task First_admin_requires_valid_supplied_password_and_provisioning_closes_after_creation()
    {
        await using var fixture = await PostgresFixture.CreateAsync();
        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            var provisioner = scope.ServiceProvider.GetRequiredService<AdminProvisioner>();
            await Assert.ThrowsExactlyAsync<InputException>(() => provisioner.ProvisionFirstAsync(Email(), "weak"));
        }
        var email = Email();
        var password = Password();
        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<AdminProvisioner>().ProvisionFirstAsync(email, password);
        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
            await Assert.ThrowsExactlyAsync<DomainException>(() => scope.ServiceProvider.GetRequiredService<AdminProvisioner>().ProvisionFirstAsync(Email(), Password()));
        await using var db = fixture.OpenDb();
        var user = await db.Users.SingleAsync();
        Assert.AreEqual(email, user.Email);
        Assert.AreNotEqual(password, user.PasswordHash);
        Assert.IsGreaterThanOrEqualTo(600_000u, System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(Convert.FromBase64String(user.PasswordHash!).AsSpan(5, 4)));
    }

    [TestMethod]
    public async Task Admin_login_requires_csrf_and_https_and_issues_secure_role_authorized_cookie()
    {
        await using var fixture = await PostgresFixture.CreateAsync();
        var email = Email(); var password = Password();
        await CreateStaffAsync(fixture, email, password);
        using var client = fixture.Factory.HttpsClient();
        Assert.AreEqual(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/v1/auth/admin/login", new LoginRequest(email, password))).StatusCode);
        var login = await LoginAsync(client, "admin", email, password);
        Assert.AreEqual(HttpStatusCode.OK, login.StatusCode, await login.Content.ReadAsStringAsync());
        var cookie = login.Headers.GetValues("Set-Cookie").Single(value => value.StartsWith("__Host-ripplers-admin=", StringComparison.Ordinal));
        StringAssert.Contains(cookie.ToLowerInvariant(), "secure");
        StringAssert.Contains(cookie.ToLowerInvariant(), "httponly");
        StringAssert.Contains(cookie.ToLowerInvariant(), "samesite=strict");
        Assert.IsFalse(cookie.Contains("domain=", StringComparison.OrdinalIgnoreCase));
        Assert.AreEqual(HttpStatusCode.OK, (await client.GetAsync("/api/v1/admin/status")).StatusCode);
        Assert.AreEqual(HttpStatusCode.OK, (await client.GetAsync("/api/v1/auth/admin/me")).StatusCode);
        using var insecure = fixture.Factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { BaseAddress = new Uri("http://localhost") });
        Assert.AreEqual(HttpStatusCode.BadRequest, (await insecure.GetAsync("/api/v1/auth/admin/csrf")).StatusCode);
        insecure.DefaultRequestHeaders.Add("Cookie", cookie.Split(';')[0]);
        Assert.AreEqual(HttpStatusCode.BadRequest, (await insecure.GetAsync("/api/v1/admin/status")).StatusCode);
    }

    [TestMethod]
    public async Task Customer_registration_persists_customer_and_cannot_grant_staff_access()
    {
        await using var fixture = await PostgresFixture.CreateAsync();
        using var client = fixture.Factory.HttpsClient();
        var email = Email(); var password = Password();
        await CsrfAsync(client, "customer");
        var register = await client.PostAsJsonAsync("/api/v1/auth/customer/register", new RegisterRequest("Fixture customer", email, password));
        Assert.AreEqual(HttpStatusCode.Created, register.StatusCode, await register.Content.ReadAsStringAsync());
        Assert.AreEqual(HttpStatusCode.OK, (await LoginAsync(client, "customer", email, password)).StatusCode);
        Assert.AreEqual(HttpStatusCode.OK, (await client.GetAsync("/api/v1/auth/customer/me")).StatusCode);
        Assert.AreEqual(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/admin/status")).StatusCode);
        Assert.AreEqual(HttpStatusCode.Unauthorized, (await LoginAsync(client, "admin", email, password)).StatusCode);
        await using var db = fixture.OpenDb();
        Assert.AreEqual(1, await db.Customers.CountAsync());
        Assert.AreEqual(AccountKind.Customer, (await db.Users.SingleAsync()).Kind);
    }

    [TestMethod]
    public async Task Staff_role_changes_and_disablement_apply_to_existing_sessions()
    {
        await using var fixture = await PostgresFixture.CreateAsync();
        var email = Email(); var password = Password();
        await CreateStaffAsync(fixture, email, password, "CatalogManager");
        using var client = fixture.Factory.HttpsClient();
        Assert.AreEqual(HttpStatusCode.OK, (await LoginAsync(client, "admin", email, password)).StatusCode);
        Assert.AreEqual(HttpStatusCode.Forbidden, (await client.GetAsync("/api/v1/admin/status")).StatusCode);
        Assert.AreEqual(HttpStatusCode.OK, (await client.GetAsync("/api/v1/auth/admin/me")).StatusCode);
        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = (await users.FindByEmailAsync(email))!;
            Assert.IsTrue((await users.AddToRoleAsync(user, "Admin")).Succeeded);
        }
        Assert.AreEqual(HttpStatusCode.OK, (await client.GetAsync("/api/v1/admin/status")).StatusCode);
        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = (await users.FindByEmailAsync(email))!;
            Assert.IsTrue((await users.RemoveFromRoleAsync(user, "Admin")).Succeeded);
        }
        Assert.AreEqual(HttpStatusCode.Forbidden, (await client.GetAsync("/api/v1/admin/status")).StatusCode);
        await using (var db = fixture.OpenDb()) await db.Users.Where(user => user.Email == email).ExecuteUpdateAsync(setters => setters.SetProperty(user => user.IsActive, false));
        Assert.AreEqual(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/auth/admin/me")).StatusCode);
    }

    [TestMethod]
    public async Task Logout_requires_fresh_csrf_and_revokes_copied_cookie()
    {
        await using var fixture = await PostgresFixture.CreateAsync();
        var email = Email(); var password = Password();
        await CreateStaffAsync(fixture, email, password);
        using var client = fixture.Factory.HttpsClient();
        var login = await LoginAsync(client, "admin", email, password);
        var cookie = login.Headers.GetValues("Set-Cookie").Single(value => value.StartsWith("__Host-ripplers-admin=", StringComparison.Ordinal)).Split(';')[0];
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        Assert.AreEqual(HttpStatusCode.BadRequest, (await client.PostAsync("/api/v1/auth/admin/logout", null)).StatusCode);
        await CsrfAsync(client, "admin");
        Assert.AreEqual(HttpStatusCode.NoContent, (await client.PostAsync("/api/v1/auth/admin/logout", null)).StatusCode);
        using var copied = fixture.Factory.HttpsClient();
        copied.DefaultRequestHeaders.Add("Cookie", cookie);
        Assert.AreEqual(HttpStatusCode.Unauthorized, (await copied.GetAsync("/api/v1/admin/status")).StatusCode);
    }

    [TestMethod]
    public async Task Invalid_inputs_and_unrecognized_role_fields_return_safe_problem_details()
    {
        await using var fixture = await PostgresFixture.CreateAsync();
        using var client = fixture.Factory.HttpsClient();
        await CsrfAsync(client, "customer");
        var invalid = await client.PostAsJsonAsync("/api/v1/auth/customer/register", new RegisterRequest("", "not-email", "short"));
        Assert.AreEqual(HttpStatusCode.BadRequest, invalid.StatusCode);
        StringAssert.Contains(invalid.Content.Headers.ContentType!.MediaType!, "application/problem+json");
        var body = await invalid.Content.ReadAsStringAsync();
        StringAssert.Contains(body, "errors");
        Assert.IsFalse(body.Contains("short", StringComparison.Ordinal));
        var extraRoles = await client.PostAsJsonAsync("/api/v1/auth/customer/register", new { name = "Test", email = Email(), password = Password(), roles = new[] { "Admin" } });
        Assert.AreEqual(HttpStatusCode.BadRequest, extraRoles.StatusCode);
        await using var db = fixture.OpenDb();
        Assert.AreEqual(0, await db.Users.CountAsync());
    }

    [TestMethod]
    public async Task Failed_logins_lock_the_database_account_and_then_hit_request_throttle()
    {
        await using var fixture = await PostgresFixture.CreateAsync();
        var email = Email(); var password = Password();
        await CreateStaffAsync(fixture, email, password);
        using var client = fixture.Factory.HttpsClient();
        for (var attempt = 0; attempt < 5; attempt++)
            Assert.AreEqual(HttpStatusCode.Unauthorized, (await LoginAsync(client, "admin", email, "Incorrect-test-password!4")).StatusCode);
        Assert.AreEqual(HttpStatusCode.TooManyRequests, (await LoginAsync(client, "admin", email, password)).StatusCode);
        await using var db = fixture.OpenDb();
        Assert.IsTrue((await db.Users.SingleAsync()).LockoutEnd > DateTimeOffset.UtcNow);
    }

    [TestMethod]
    public async Task Durable_keys_allow_cookie_validation_by_an_independent_API_host()
    {
        await using var fixture = await PostgresFixture.CreateAsync();
        var email = Email(); var password = Password();
        await CreateStaffAsync(fixture, email, password);
        using var client = fixture.Factory.HttpsClient();
        var login = await LoginAsync(client, "admin", email, password);
        var cookie = login.Headers.GetValues("Set-Cookie").Single(value => value.StartsWith("__Host-ripplers-admin=", StringComparison.Ordinal)).Split(';')[0];
        await using var secondHost = new DatabaseApiFactory(fixture);
        using var second = secondHost.HttpsClient();
        second.DefaultRequestHeaders.Add("Cookie", cookie);
        Assert.AreEqual(HttpStatusCode.OK, (await second.GetAsync("/api/v1/admin/status")).StatusCode);
    }
    private sealed record CsrfToken(string Token);

    [TestMethod]
    public async Task Admin_and_customer_sessions_and_csrf_work_independently_in_one_cookie_jar()
    {
        await using var fixture = await PostgresFixture.CreateAsync();
        var staffEmail = Email(); var staffPassword = Password();
        var customerEmail = Email(); var customerPassword = Password();
        await CreateStaffAsync(fixture, staffEmail, staffPassword);
        using var client = fixture.Factory.HttpsClient();
        await CsrfAsync(client, "customer");
        Assert.AreEqual(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/v1/auth/customer/register", new RegisterRequest("Fixture customer", customerEmail, customerPassword))).StatusCode);
        Assert.AreEqual(HttpStatusCode.OK, (await LoginAsync(client, "customer", customerEmail, customerPassword)).StatusCode);
        Assert.AreEqual(HttpStatusCode.OK, (await LoginAsync(client, "admin", staffEmail, staffPassword)).StatusCode);
        Assert.AreEqual(HttpStatusCode.OK, (await client.GetAsync("/api/v1/auth/customer/me")).StatusCode);
        Assert.AreEqual(HttpStatusCode.OK, (await client.GetAsync("/api/v1/admin/status")).StatusCode);
        await CsrfAsync(client, "customer");
        Assert.AreEqual(HttpStatusCode.NoContent, (await client.PostAsync("/api/v1/auth/customer/logout", null)).StatusCode);
        Assert.AreEqual(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/auth/customer/me")).StatusCode);
        Assert.AreEqual(HttpStatusCode.OK, (await client.GetAsync("/api/v1/admin/status")).StatusCode);
    }
}
