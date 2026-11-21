using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TheRipplers.Api.Infrastructure;
using TheRipplers.Api.Modules.Catalog;

namespace TheRipplers.Api.Tests;

[TestClass]
public sealed class ColorSwatchTests
{
    private const string Root = "/api/v1/admin/catalog/products";
    private static void Version(HttpClient client, uint version)
    { client.DefaultRequestHeaders.Remove("If-Match"); client.DefaultRequestHeaders.TryAddWithoutValidation("If-Match", $"\"{version}\""); }
    private static AdminProductInput Input() => AdminCatalogTests.Input("swatches") with
    {
        Options = [new("Color", ["White", "Indigo Blue"], new() { ["White"] = "#FFFFFF", ["Indigo Blue"] = "#1234ab" })],
        Variants = [AdminCatalogTests.Variant(new() { ["Color"] = "White" }), AdminCatalogTests.Variant(new() { ["Color"] = "Indigo Blue" })]
    };
    private static async Task<AdminProductView> Read(HttpResponseMessage response)
    { Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, await response.Content.ReadAsStringAsync()); return (await response.Content.ReadFromJsonAsync<AdminProductView>())!; }

    [TestMethod]
    public async Task Swatches_persist_update_preserve_legacy_clients_clear_and_duplicate_without_changing_variants()
    {
        await using var f = await PostgresFixture.CreateAsync(); using var c = await AdminCatalogTests.StaffAsync(f);
        var p = await Read(await c.PostAsJsonAsync(Root, Input())); var ids = p.Data.Variants.Select(v => v.Id).ToArray();
        Assert.AreEqual("#ffffff", p.Data.Options[0].ColorValues!["White"]);
        Assert.AreEqual(HttpStatusCode.NotFound, (await c.GetAsync("/api/v1/catalog/products/" + p.Data.Slug)).StatusCode);
        Version(c, p.Version); p = await Read(await c.PostAsJsonAsync(Root + $"/{p.Id}/publish", new { }));
        var detail = await c.GetFromJsonAsync<CatalogProductDto>("/api/v1/catalog/products/" + p.Data.Slug);
        Assert.AreEqual("#1234ab", detail!.Variants.SelectMany(v => v.Options).Single(o => o.Value == "Indigo Blue").Color);
        _ = await c.GetStringAsync("/api/v1/catalog/products");
        Version(c, p.Version); p = await Read(await c.PutAsJsonAsync(Root + $"/{p.Id}", p.Data with { Options = [new("Color", ["White", "Indigo Blue"], new() { ["Indigo Blue"] = "#8844aa" })] }));
        Assert.AreEqual("#ffffff", p.Data.Options[0].ColorValues!["White"]); CollectionAssert.AreEqual(ids, p.Data.Variants.Select(v => v.Id).ToArray());
        detail = await c.GetFromJsonAsync<CatalogProductDto>("/api/v1/catalog/products/" + p.Data.Slug);
        Assert.AreEqual("#8844aa", detail!.Variants.SelectMany(v => v.Options).Single(o => o.Value == "Indigo Blue").Color);
        StringAssert.Contains(await c.GetStringAsync("/api/v1/catalog/products"), "#8844aa");
        Version(c, p.Version); p = await Read(await c.PutAsJsonAsync(Root + $"/{p.Id}", p.Data with { Options = [new("Color", ["White", "Indigo Blue"])] }));
        Assert.AreEqual("#8844aa", p.Data.Options[0].ColorValues!["Indigo Blue"]);
        Version(c, p.Version); var copy = await Read(await c.PostAsJsonAsync(Root + $"/{p.Id}/duplicate", new { }));
        Assert.AreEqual("#8844aa", copy.Data.Options[0].ColorValues!["Indigo Blue"]); Assert.AreEqual(PublicationStatus.Draft, copy.Data.Status);
        Version(c, p.Version); p = await Read(await c.PutAsJsonAsync(Root + $"/{p.Id}", p.Data with { Options = [new("Color", ["White", "Indigo Blue"], new() { ["Indigo Blue"] = null })] }));
        Assert.IsNull(p.Data.Options[0].ColorValues!["Indigo Blue"]);
        await using var scope = f.Factory.Services.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<RipplersDbContext>();
        Assert.AreEqual(0, await db.InventoryBalances.CountAsync());
    }

    [TestMethod]
    public async Task Invalid_swatches_are_rejected_without_writing_products()
    {
        await using var f = await PostgresFixture.CreateAsync(); using var c = await AdminCatalogTests.StaffAsync(f);
        foreach (var hex in new[] { "red", "#fff", "#12345g", "url(https://example.invalid/image)", "#123456;display:none" })
        {
            var invalid = Input() with { Options = [new("Color", ["White", "Indigo Blue"], new() { ["White"] = hex })] };
            Assert.AreEqual(HttpStatusCode.BadRequest, (await c.PostAsJsonAsync(Root, invalid)).StatusCode);
        }
        Assert.AreEqual(HttpStatusCode.BadRequest, (await c.PostAsJsonAsync(Root, Input() with { Options = [new("Color", ["White", "Indigo Blue"], new() { ["Missing"] = "#123456" })] })).StatusCode);
        var sized = Input() with { Options = [new("Size", ["S"], new() { ["S"] = "#123456" })], Variants = [AdminCatalogTests.Variant(new() { ["Size"] = "S" })] };
        Assert.AreEqual(HttpStatusCode.BadRequest, (await c.PostAsJsonAsync(Root, sized)).StatusCode);
        await using var scope = f.Factory.Services.CreateAsyncScope();
        Assert.AreEqual(0, await scope.ServiceProvider.GetRequiredService<RipplersDbContext>().Products.CountAsync());
    }
}
