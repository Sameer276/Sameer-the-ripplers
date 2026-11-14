using Microsoft.EntityFrameworkCore;
using TheRipplers.Api.Domain;
using TheRipplers.Api.Infrastructure;
using TheRipplers.Api.Modules.Catalog;
using TheRipplers.Api.Modules.Identity;

namespace TheRipplers.Api.Modules.Inventory;

public sealed record InventoryAdjustmentInput(Guid LocationId, int Delta, string Reason, uint Version);
public sealed record InventoryThresholdInput(int LowStockThreshold);
public sealed record InventoryReleaseInput(string Reason);

public static class AdminInventoryEndpoints
{
    public static void MapAdminInventoryEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/admin/inventory").RequireAuthorization("InventoryWrite")
            .AddEndpointFilter<HttpsFilter>().AddEndpointFilter<UnsafeCsrfFilter>();
        group.MapGet("/variants", ListAsync);
        group.MapGet("/locations", (RipplersDbContext db, CancellationToken ct) => db.InventoryLocations.AsNoTracking().OrderBy(l => l.Name).Select(l => new { l.Id, l.Name, l.Enabled }).ToArrayAsync(ct));
        group.MapGet("/variants/{id:guid}", async (Guid id, RipplersDbContext db, CancellationToken ct) =>
        {
            var variant = await Rows(db, db.ProductVariants.Where(v => v.Id == id)).SingleOrDefaultAsync(ct) ?? throw new DomainException(404, "Variant not found.");
            var locations = await db.InventoryLocations.AsNoTracking().OrderBy(l => l.FulfillmentPriority).ThenBy(l => l.Name).Select(l => new { l.Id, l.Name, l.Enabled }).ToArrayAsync(ct);
            var stock = await db.InventoryBalances.AsNoTracking().Where(b => b.VariantId == id).ToDictionaryAsync(b => b.LocationId, ct);
            // xmin is PostgreSQL xid, so do not SQL-COALESCE it with an integer.
            var balances = locations.Select(l => new { locationId = l.Id, l.Name, l.Enabled, onHand = stock.GetValueOrDefault(l.Id)?.OnHand ?? 0, reserved = stock.GetValueOrDefault(l.Id)?.Reserved ?? 0, version = stock.GetValueOrDefault(l.Id)?.Version ?? 0 }).ToArray();
            return Results.Ok(new { variant, balances });
        });
        group.MapPost("/variants/{id:guid}/adjustments", async (Guid id, InventoryAdjustmentInput input, HttpContext context, InventoryService inventory, RipplersDbContext db, CancellationToken ct) =>
        {
            if (!Guid.TryParse(context.Request.Headers["Idempotency-Key"], out var operation) || operation == Guid.Empty)
                throw new DomainException(400, "Supply a UUID Idempotency-Key; reuse it when retrying the same adjustment.");
            if (input.Delta is < -1000000 or > 1000000) throw new DomainException(400, "An adjustment is limited to 1,000,000 units in either direction.");
            var movement = await inventory.AdjustAsync(operation, id, input.LocationId, input.Delta, input.Reason, AdminCatalogService.Actor(context), ct, input.Version);
            // Return persisted timestamp precision on both the first response and replay.
            movement = await db.InventoryMovements.AsNoTracking().SingleAsync(m => m.Id == movement.Id, ct);
            return Results.Ok(new { movement.Id, movement.OperationId, movement.VariantId, movement.LocationId, movement.OnHandDelta, movement.CreatedAt });
        });
        group.MapPut("/variants/{id:guid}/threshold", async (Guid id, InventoryThresholdInput input, HttpContext context, RipplersDbContext db, CancellationToken ct) =>
        {
            if (input.LowStockThreshold is < 0 or > 1000000) throw new DomainException(400, "Use a low-stock threshold from 0 to 1,000,000.");
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var productId = await db.ProductVariants.Where(v => v.Id == id).Select(v => (Guid?)v.ProductId).SingleOrDefaultAsync(ct) ?? throw new DomainException(404, "Variant not found.");
            var product = await db.Products.FromSqlInterpolated($"SELECT p.*, p.xmin FROM ripplers.products p WHERE id = {productId} FOR UPDATE").SingleAsync(ct);
            var variant = await db.ProductVariants.FromSqlInterpolated($"SELECT v.*, v.xmin FROM ripplers.product_variants v WHERE id = {id} FOR UPDATE").SingleAsync(ct);
            AdminCatalogService.CheckVersion(context.Request, variant.Version);
            variant.LowStockThreshold = input.LowStockThreshold;
            db.Entry(product).Property(p => p.UpdatedAt).IsModified = true;
            db.AuditLogs.Add(new AuditLog { ActorId = AdminCatalogService.Actor(context), Action = "Inventory.ThresholdChanged", EntityId = id, EntityType = "ProductVariant", Summary = "Low-stock threshold changed." });
            await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
            return Results.Ok(new { variant.Version, variant.LowStockThreshold });
        });
        group.MapGet("/movements", async (Guid variantId, Guid? locationId, int? page, int? pageSize, RipplersDbContext db, CancellationToken ct) =>
        {
            var number = page ?? 1; var size = pageSize ?? 20; AdminCatalogService.Page(number, size);
            var query = db.InventoryMovements.AsNoTracking().Where(m => m.VariantId == variantId);
            if (locationId.HasValue) query = query.Where(m => m.LocationId == locationId);
            var count = await query.CountAsync(ct);
            var items = await query.OrderByDescending(m => m.CreatedAt).ThenByDescending(m => m.Id).Skip((number - 1) * size).Take(size).Select(m => new
            { m.Id, m.OperationId, m.LocationId, location = m.Balance.Location.Name, kind = m.Kind.ToString(), m.OnHandDelta, m.ReservedDelta, m.Reason, m.ActorId, m.ReservationId, m.CreatedAt }).ToArrayAsync(ct);
            return Results.Ok(new { items, totalItems = count, page = number, totalPages = (int)Math.Ceiling(count / (double)size) });
        });
        group.MapGet("/reservations", async (string? state, int? page, RipplersDbContext db, CancellationToken ct) =>
        {
            var number = page ?? 1; AdminCatalogService.Page(number, 20);
            var query = db.InventoryReservations.AsNoTracking();
            if (!string.IsNullOrEmpty(state)) { if (!Enum.TryParse<ReservationState>(state, out var parsed) || !Enum.IsDefined(parsed)) throw new DomainException(400, "Unknown reservation state."); query = query.Where(r => r.State == parsed); }
            var count = await query.CountAsync(ct);
            var items = await query.OrderByDescending(r => r.CreatedAt).ThenBy(r => r.Id).Skip((number - 1) * 20).Take(20)
                .Select(r => new { r.Id, state = r.State.ToString(), r.ExpiresAt, r.CreatedAt, units = r.Allocations.Sum(a => (long)a.Quantity) }).ToArrayAsync(ct);
            return Results.Ok(new { items, totalItems = count, page = number, totalPages = (int)Math.Ceiling(count / 20d) });
        });
        group.MapPost("/reservations/{id:guid}/release", async (Guid id, InventoryReleaseInput input, HttpContext context, InventoryService inventory, CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(input.Reason) || input.Reason.Length > 500) throw new DomainException(400, "A release reason of up to 500 characters is required.");
            var reservation = await inventory.ReleaseAsync(id, ct, AdminCatalogService.Actor(context), input.Reason.Trim());
            return Results.Ok(new { reservation.Id, state = reservation.State.ToString() });
        });
    }

    private sealed record Row(Guid Id, uint Version, Guid ProductId, string Title, string Slug, string Status, string? Sku, bool Tracked, bool Retired, int LowStockThreshold, long OnHand, long Reserved, string[] Options);
    private static IQueryable<Row> Rows(RipplersDbContext db, IQueryable<ProductVariant> source) => source.AsNoTracking().Select(v => new Row(v.Id, v.Version, v.ProductId, v.Product.Title, v.Product.Slug, v.Product.Status.ToString(), v.Sku, v.TrackInventory, v.ArchivedAt != null, v.LowStockThreshold,
        db.InventoryBalances.Where(b => b.VariantId == v.Id && b.Location.Enabled).Sum(b => (long?)b.OnHand) ?? 0,
        db.InventoryBalances.Where(b => b.VariantId == v.Id && b.Location.Enabled).Sum(b => (long?)b.Reserved) ?? 0,
        v.OptionValues.OrderBy(l => l.OptionValue.Option.SortOrder).Select(l => l.OptionValue.Label).ToArray()));

    private static async Task<IResult> ListAsync(string? q, string? stock, Guid? locationId, int? page, int? pageSize, RipplersDbContext db, IConfiguration config, CancellationToken ct)
    {
        var number = page ?? 1; var size = pageSize ?? 20; AdminCatalogService.Page(number, size);
        if (q?.Length > 100 || stock is not (null or "" or "all" or "low" or "out")) throw new DomainException(400, "Invalid inventory filters.");
        var query = db.ProductVariants.AsNoTracking().Where(v => v.ArchivedAt == null);
        if (!string.IsNullOrWhiteSpace(q)) { var term = q.Trim().ToLower(); query = query.Where(v => v.Product.Title.ToLower().Contains(term) || v.Product.Slug.Contains(term) || v.Sku != null && v.Sku.ToLower().Contains(term)); }
        if (locationId.HasValue) query = query.Where(v => db.InventoryBalances.Any(b => b.VariantId == v.Id && b.LocationId == locationId));
        var alertsEnabled = config.GetValue("Inventory:LowStockAlertsEnabled", true);
        if (stock is "low" or "out") query = query.Where(v => v.TrackInventory && v.Product.Status == PublicationStatus.Active &&
            (db.InventoryBalances.Where(b => b.VariantId == v.Id && b.Location.Enabled).Sum(b => (long?)(b.OnHand - b.Reserved)) ?? 0) <= (stock == "out" ? 0 : v.LowStockThreshold));
        if (stock == "low" && !alertsEnabled) query = query.Where(v => false);
        var count = await query.CountAsync(ct);
        var ids = query.OrderBy(v => v.Product.Title).ThenBy(v => v.Id).Skip((number - 1) * size).Take(size).Select(v => v.Id);
        var items = await Rows(db, db.ProductVariants.Where(v => ids.Contains(v.Id)).OrderBy(v => v.Product.Title).ThenBy(v => v.Id)).AsSplitQuery().ToArrayAsync(ct);
        return Results.Ok(new { items, alertsEnabled, totalItems = count, page = number, totalPages = (int)Math.Ceiling(count / (double)size) });
    }
}
