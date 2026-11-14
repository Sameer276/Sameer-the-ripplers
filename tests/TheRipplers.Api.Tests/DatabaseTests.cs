using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Npgsql;
using TheRipplers.Api.Domain;
using TheRipplers.Api.Infrastructure;
using TheRipplers.Api.Modules.Catalog;
using TheRipplers.Api.Modules.Identity;
using TheRipplers.Api.Modules.Inventory;

namespace TheRipplers.Api.Tests;

[TestClass]
public sealed class DatabaseTests
{
    [TestMethod]
    public async Task Migrations_apply_cleanly_and_seed_only_system_roles()
    {
        await using var fixture = await PostgresFixture.CreateAsync();
        await using var db = fixture.OpenDb();
        Assert.AreEqual(db.Database.GetMigrations().Count(), (await db.Database.GetAppliedMigrationsAsync()).Count());
        Assert.IsFalse(db.Database.HasPendingModelChanges());
        Assert.AreEqual(Access.Roles.Length, await db.Roles.CountAsync());
        Assert.AreEqual(0, await db.Users.CountAsync());
        Assert.AreEqual(0, await db.Products.CountAsync());
        await db.Database.MigrateAsync();
        Assert.AreEqual(db.Database.GetMigrations().Count(), (await db.Database.GetAppliedMigrationsAsync()).Count());
    }

    [TestMethod]
    public async Task Product_category_collection_and_options_persist_with_real_relationships()
    {
        await using var fixture = await PostgresFixture.CreateAsync();
        var (variantId, _) = await fixture.SeedInventoryAsync();
        await using var db = fixture.OpenDb();
        var variant = await db.ProductVariants.SingleAsync(value => value.Id == variantId);
        var category = new Category { Name = "Test category", Slug = "test-category" };
        var collection = new Collection { Name = "Test collection", Slug = "test-collection" };
        var option = new ProductOption { ProductId = variant.ProductId, Name = "Size" };
        var value = new ProductOptionValue { ProductId = variant.ProductId, Option = option, OptionId = option.Id, Label = "M" };
        db.ProductCategories.Add(new ProductCategory { ProductId = variant.ProductId, Category = category });
        db.ProductCollections.Add(new ProductCollection { ProductId = variant.ProductId, Collection = collection });
        db.VariantOptionValues.Add(new VariantOptionValue { VariantId = variantId, ProductId = variant.ProductId, OptionId = option.Id, OptionValue = value });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var read = await db.ProductVariants.Include(item => item.OptionValues).ThenInclude(item => item.OptionValue).SingleAsync(item => item.Id == variantId);
        Assert.AreEqual(1999.95m, read.Price);
        Assert.AreEqual("M", read.OptionValues.Single().OptionValue.Label);
        Assert.AreEqual(1, await db.ProductCategories.CountAsync());
        Assert.AreEqual(1, await db.ProductCollections.CountAsync());
        Assert.AreEqual(TimeSpan.Zero, read.CreatedAt.Offset);
    }

    [TestMethod]
    public async Task Database_rejects_cross_product_option_values()
    {
        await using var fixture = await PostgresFixture.CreateAsync();
        var first = await fixture.SeedInventoryAsync();
        var second = await fixture.SeedInventoryAsync();
        await using var db = fixture.OpenDb();
        var variant = await db.ProductVariants.SingleAsync(item => item.Id == second.VariantId);
        var option = new ProductOption { ProductId = variant.ProductId, Name = "Color" };
        var value = new ProductOptionValue { ProductId = variant.ProductId, Option = option, Label = "Black" };
        db.ProductOptionValues.Add(value);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        db.VariantOptionValues.Add(new VariantOptionValue { VariantId = first.VariantId, ProductId = variant.ProductId, OptionId = option.Id, OptionValueId = value.Id });
        var error = await Assert.ThrowsExactlyAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.AreEqual(PostgresErrorCodes.ForeignKeyViolation, ((PostgresException)error.InnerException!).SqlState);
    }

    [TestMethod]
    public async Task Database_constraints_reject_negative_stock_and_category_cycles()
    {
        await using var fixture = await PostgresFixture.CreateAsync();
        var item = await fixture.SeedInventoryAsync();
        await using var db = fixture.OpenDb();
        var error = await Assert.ThrowsExactlyAsync<PostgresException>(() => db.Database.ExecuteSqlInterpolatedAsync($"UPDATE ripplers.inventory_balances SET on_hand = -1 WHERE variant_id = {item.VariantId}"));
        Assert.AreEqual(PostgresErrorCodes.CheckViolation, error.SqlState);
        var first = new Category { Name = "First", Slug = "first" };
        var second = new Category { Name = "Second", Slug = "second", Parent = first };
        db.Categories.Add(second);
        await db.SaveChangesAsync();
        first.ParentId = second.Id;
        var cycle = await Assert.ThrowsExactlyAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.AreEqual(PostgresErrorCodes.CheckViolation, ((PostgresException)cycle.InnerException!).SqlState);
    }

    [TestMethod]
    public async Task Unique_slugs_xmin_conflicts_and_price_precision_are_enforced()
    {
        await using var fixture = await PostgresFixture.CreateAsync();
        var item = await fixture.SeedInventoryAsync();
        await using var first = fixture.OpenDb();
        await using var second = fixture.OpenDb();
        var a = await first.ProductVariants.SingleAsync(value => value.Id == item.VariantId);
        var b = await second.ProductVariants.SingleAsync(value => value.Id == item.VariantId);
        a.Price = 10.25m;
        await first.SaveChangesAsync();
        b.Price = 12.25m;
        await Assert.ThrowsExactlyAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync());
        a.Price = 12.001m;
        await Assert.ThrowsExactlyAsync<InputException>(() => first.SaveChangesAsync());
        first.ChangeTracker.Clear();
        first.Products.Add(new Product { Title = "Duplicate", Slug = await first.Products.Select(value => value.Slug).FirstAsync() });
        var duplicate = await Assert.ThrowsExactlyAsync<DbUpdateException>(() => first.SaveChangesAsync());
        Assert.AreEqual(PostgresErrorCodes.UniqueViolation, ((PostgresException)duplicate.InnerException!).SqlState);
    }

    [TestMethod]
    public async Task Audit_history_is_append_only_even_for_direct_SQL()
    {
        await using var fixture = await PostgresFixture.CreateAsync();
        await using var db = fixture.OpenDb();
        var audit = new AuditLog { Action = "Test", EntityType = "Test", Summary = "Test-only record" };
        db.AuditLogs.Add(audit);
        await db.SaveChangesAsync();
        var error = await Assert.ThrowsExactlyAsync<PostgresException>(() => db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM ripplers.audit_logs WHERE id = {audit.Id}"));
        Assert.AreEqual(PostgresErrorCodes.CheckViolation, error.SqlState);
    }

    [TestMethod]
    public async Task Customer_address_city_must_belong_to_selected_province()
    {
        await using var fixture = await PostgresFixture.CreateAsync();
        await using var db = fixture.OpenDb();
        var first = new Province { Name = "Fixture province A" };
        var second = new Province { Name = "Fixture province B" };
        var city = new City { Name = "Fixture city", Province = first };
        var customer = new Customer { Name = "Guest fixture" };
        db.AddRange(city, second, customer);
        await db.SaveChangesAsync();
        db.CustomerAddresses.Add(new CustomerAddress { CustomerId = customer.Id, ProvinceId = second.Id, CityId = city.Id, FullName = "Fixture", Phone = "+923001234567", Locality = "Fixture locality", Street = "Fixture street" });
        var error = await Assert.ThrowsExactlyAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.AreEqual(PostgresErrorCodes.ForeignKeyViolation, ((PostgresException)error.InnerException!).SqlState);
    }

    [TestMethod]
    public async Task Concurrent_category_parent_changes_cannot_create_a_cycle()
    {
        await using var fixture = await PostgresFixture.CreateAsync();
        var first = new Category { Name = "First", Slug = "first" };
        var second = new Category { Name = "Second", Slug = "second" };
        await using (var db = fixture.OpenDb()) { db.AddRange(first, second); await db.SaveChangesAsync(); }
        async Task<bool> ChangeParent(Guid id, Guid parentId)
        {
            await using var db = fixture.OpenDb();
            var category = await db.Categories.SingleAsync(item => item.Id == id);
            category.ParentId = parentId;
            try { await db.SaveChangesAsync(); return true; }
            catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.CheckViolation or PostgresErrorCodes.DeadlockDetected }) { return false; }
        }
        var outcomes = await Task.WhenAll(ChangeParent(first.Id, second.Id), ChangeParent(second.Id, first.Id));
        Assert.AreEqual(1, outcomes.Count(value => value));
        await using var check = fixture.OpenDb();
        Assert.AreEqual(1, await check.Categories.CountAsync(item => item.ParentId == null));
    }
}
