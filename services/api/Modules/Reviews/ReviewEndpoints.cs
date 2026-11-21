using Microsoft.EntityFrameworkCore;
using TheRipplers.Api.Infrastructure;
using TheRipplers.Api.Modules.Identity;

namespace TheRipplers.Api.Modules.Reviews;

public static class ReviewEndpoints
{
    public static void MapReviewEndpoints(this WebApplication app)
    {
        var publicApi = app.MapGroup("/api/v1/reviews").AllowAnonymous();
        publicApi.AddEndpointFilter(async (c, next) => { c.HttpContext.Response.Headers.CacheControl = "no-store";return await next(c); });
        publicApi.MapGet("/", (int? page, int? pageSize, ReviewService service, CancellationToken ct) => service.ListAsync(false, null, null, page ?? 1, pageSize ?? 12, ct));
        publicApi.MapGet("/{id:guid}/image", (Guid id, Guid imageId, ReviewService service, CancellationToken ct) => service.ImageAsync(id, imageId, false, ct));
        var admin = app.MapGroup("/api/v1/admin/reviews").RequireAuthorization(Access.Admin).AddEndpointFilter<HttpsFilter>().AddEndpointFilter<UnsafeCsrfFilter>();
        admin.AddEndpointFilter(async (c, next) => { c.HttpContext.Response.Headers.CacheControl = "no-store";return await next(c); });
        admin.MapGet("/", (string? q, string? status, int? page, int? pageSize, ReviewService service, CancellationToken ct) => service.ListAsync(true, q, status, page ?? 1, pageSize ?? 20, ct));
        admin.MapGet("/products", async (string? q, RipplersDbContext db, CancellationToken ct) =>
        {
            if (q?.Length > 100) throw new TheRipplers.Api.Domain.DomainException(400, "Search up to 100 characters.");
            return await db.Products.AsNoTracking().Where(p => q == null || q == "" || EF.Functions.ILike(p.Title, "%" + q + "%"))
                .OrderBy(p => p.Title).ThenBy(p => p.Id).Take(20).Select(p => new { p.Id, name = p.Title, status = p.Status.ToString() }).ToArrayAsync(ct);
        });
        admin.MapGet("/{id:guid}", (Guid id, ReviewService service, CancellationToken ct) => service.GetAsync(id, ct));
        admin.MapPost("/", (ReviewInput input, HttpContext c, ReviewService service, CancellationToken ct) => service.SaveAsync(null, input, c, ct));
        admin.MapPut("/{id:guid}", (Guid id, ReviewInput input, HttpContext c, ReviewService service, CancellationToken ct) => service.SaveAsync(id, input, c, ct));
        admin.MapPatch("/{id:guid}/publish", (Guid id, ReviewPublishInput input, HttpContext c, ReviewService service, CancellationToken ct) => service.PublishAsync(id, input.IsPublished, c, ct));
        admin.MapDelete("/{id:guid}", async (Guid id, HttpContext c, ReviewService service, CancellationToken ct) => { await service.DeleteAsync(id, c, ct);return Results.NoContent(); });
        admin.MapPost("/{id:guid}/image", (Guid id, HttpContext c, ReviewService service, CancellationToken ct) => service.UploadAsync(id, c, ct))
            .WithMetadata(new Microsoft.AspNetCore.Http.Features.FormOptions { MultipartBodyLengthLimit = 15 * 1024 * 1024 + 65536 });
        admin.MapPost("/{id:guid}/images", (Guid id, HttpContext c, ReviewService service, CancellationToken ct) => service.UploadAsync(id, c, ct, append: true));
        admin.MapPut("/{id:guid}/images/order", (Guid id, ReviewImageOrder input, HttpContext c, ReviewService service, CancellationToken ct) => service.ReorderAsync(id, input, c, ct));
        admin.MapPut("/{id:guid}/images/{imageId:guid}", (Guid id, Guid imageId, HttpContext c, ReviewService service, CancellationToken ct) => service.UploadAsync(id, c, ct, replaceId: imageId));
        admin.MapDelete("/{id:guid}/images/{imageId:guid}", (Guid id, Guid imageId, HttpContext c, ReviewService service, CancellationToken ct) => service.RemoveImageAsync(id, c, ct, imageId));
        admin.MapDelete("/{id:guid}/image", (Guid id, HttpContext c, ReviewService service, CancellationToken ct) => service.RemoveImageAsync(id, c, ct));
        admin.MapGet("/{id:guid}/image", (Guid id, Guid imageId, ReviewService service, CancellationToken ct) => service.ImageAsync(id, imageId, true, ct));
    }
}
