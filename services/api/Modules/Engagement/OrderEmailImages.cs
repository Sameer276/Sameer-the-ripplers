using Microsoft.EntityFrameworkCore;
using TheRipplers.Api.Infrastructure;
using TheRipplers.Api.Modules.Catalog;
using TheRipplers.Api.Modules.Shopping;

namespace TheRipplers.Api.Modules.Engagement;

public sealed record NotificationImage(string ContentId,byte[] Data);
public sealed record OrderEmailPhotos(Dictionary<Guid,string> ByVariant,NotificationImage[] Images);

public sealed class OrderEmailImages(RipplersDbContext db,CatalogObjectStorage storage,ILogger<OrderEmailImages> logger)
{
    public async Task<OrderEmailPhotos> PrepareAsync(CustomerOrder order,CancellationToken ct)
    {
        var ids=order.Items.Select(i=>i.VariantId).Distinct().ToArray();
        var variants=await db.ProductVariants.AsNoTracking().Where(v=>ids.Contains(v.Id)).Select(v=>new{v.Id,v.ProductId,v.MediaId}).ToArrayAsync(ct);
        var products=variants.Select(v=>v.ProductId).Distinct().ToArray();
        var images=await CatalogMedia.Candidates(db.ProductMedia.AsNoTracking().Where(m=>products.Contains(m.ProductId))).Include(m=>m.Sources).OrderBy(m=>m.SortOrder).ThenBy(m=>m.Id).ToArrayAsync(ct);
        var attached=new Dictionary<Guid,NotificationImage>();var byVariant=new Dictionary<Guid,string>();
        using var deadline=CancellationTokenSource.CreateLinkedTokenSource(ct);deadline.CancelAfter(TimeSpan.FromSeconds(10));
        foreach(var variant in variants)
        {
            ct.ThrowIfCancellationRequested();
            var image=images.FirstOrDefault(m=>m.ProductId==variant.ProductId&&m.Id==variant.MediaId)??images.FirstOrDefault(m=>m.ProductId==variant.ProductId);
            if(image is null)continue;
            if(!attached.TryGetValue(image.Id,out var photo))
            {
                try
                {
                    if(deadline.IsCancellationRequested)continue;
                    var source=image.Sources.Where(s=>s.ObjectKey.StartsWith("public/catalog/",StringComparison.Ordinal)&&s.Width>=160).OrderBy(s=>s.Width).FirstOrDefault();
                    var bytes=await storage.EmailThumbnailAsync(source?.ObjectKey??image.ObjectKey,deadline.Token);
                    if(bytes.Length>64000||attached.Values.Sum(p=>p.Data.Length)+bytes.Length>1024*1024)continue;
                    photo=new("product-"+image.Id.ToString("N"),bytes);attached[image.Id]=photo;
                }
                catch(Exception e)when(!ct.IsCancellationRequested){logger.LogWarning("Optional order image {MediaId} unavailable ({ErrorType}); email will retain its text details.",image.Id,e.GetType().Name);continue;}
            }
            byVariant[variant.Id]=photo.ContentId;
        }
        return new(byVariant,attached.Values.ToArray());
    }
}
