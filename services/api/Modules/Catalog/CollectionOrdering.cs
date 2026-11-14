using Microsoft.EntityFrameworkCore;
using TheRipplers.Api.Domain;
using TheRipplers.Api.Infrastructure;

namespace TheRipplers.Api.Modules.Catalog;

public sealed record MoveCollectionProduct(Guid ProductId,int Direction);
public static class CollectionOrdering
{
    public static void MapCollectionOrdering(this RouteGroupBuilder group)
    {
        group.MapGet("/collections/{id:guid}/products",async(Guid id,int? page,RipplersDbContext db,CancellationToken ct)=>{
            var p=page??1;AdminCatalogService.Page(p,20);var collection=await db.Collections.AsNoTracking().Where(c=>c.Id==id).Select(c=>new{c.Id,c.Name,c.Version}).SingleOrDefaultAsync(ct)??throw new DomainException(404,"Collection not found.");
            var q=db.ProductCollections.AsNoTracking().Where(l=>l.CollectionId==id);var count=await q.CountAsync(ct);return new{collection,page=p,totalItems=count,totalPages=(int)Math.Ceiling(count/20d),items=await q.OrderBy(l=>l.SortOrder).ThenBy(l=>l.ProductId).Skip((p-1)*20).Take(20).Select(l=>new{l.ProductId,l.SortOrder,l.Product.Title,l.Product.Slug,status=l.Product.Status.ToString()}).ToArrayAsync(ct)};
        });
        group.MapPost("/collections/{id:guid}/move-product",async(Guid id,MoveCollectionProduct input,HttpContext c,RipplersDbContext db,AdminCatalogService service,CancellationToken ct)=>{
            if(input.Direction is not (-1 or 1))throw new DomainException(400,"Move a product one place earlier (-1) or later (1).");
            await using var tx=await db.Database.BeginTransactionAsync(ct);await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(731805)",ct);
            var collection=await db.Collections.FromSqlInterpolated($"SELECT c.*,c.xmin FROM ripplers.collections c WHERE id={id} FOR UPDATE").SingleOrDefaultAsync(ct)??throw new DomainException(404,"Collection not found.");AdminCatalogService.CheckVersion(c.Request,collection.Version);
            if(!await db.ProductCollections.AnyAsync(l=>l.CollectionId==id&&l.ProductId==input.ProductId,ct))throw new DomainException(400,"This product is not in the collection.");
            // Legacy assignments shared rank zero. Normalize tied ranks once under
            // the same lock used by product membership writes, retaining stable order.
            if(await db.ProductCollections.Where(l=>l.CollectionId==id).GroupBy(l=>l.SortOrder).AnyAsync(g=>g.Count()>1,ct))
                await db.Database.ExecuteSqlInterpolatedAsync($"WITH ranked AS (SELECT product_id,(row_number() OVER(ORDER BY sort_order,product_id)-1)::integer AS position FROM ripplers.product_collections WHERE collection_id={id}) UPDATE ripplers.product_collections p SET sort_order=r.position FROM ranked r WHERE p.collection_id={id} AND p.product_id=r.product_id",ct);
            var row=await db.ProductCollections.SingleAsync(l=>l.CollectionId==id&&l.ProductId==input.ProductId,ct);
            var neighbor=input.Direction<0?await db.ProductCollections.Where(l=>l.CollectionId==id&&l.SortOrder<row.SortOrder).OrderByDescending(l=>l.SortOrder).FirstOrDefaultAsync(ct):await db.ProductCollections.Where(l=>l.CollectionId==id&&l.SortOrder>row.SortOrder).OrderBy(l=>l.SortOrder).FirstOrDefaultAsync(ct);
            if(neighbor is not null){(row.SortOrder,neighbor.SortOrder)=(neighbor.SortOrder,row.SortOrder);db.Entry(collection).Property(l=>l.UpdatedAt).IsModified=true;service.Audit(AdminCatalogService.Actor(c),"CollectionOrderChanged",id,"Collection");await db.SaveChangesAsync(ct);}
            await tx.CommitAsync(ct);return new{moved=neighbor is not null,version=collection.Version};
        });
    }
}
