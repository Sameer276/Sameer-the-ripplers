using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TheRipplers.Api.Infrastructure;
using TheRipplers.Api.Modules.Identity;

namespace TheRipplers.Api.Modules.Catalog;

// Explicit local maintenance operation; no HTTP endpoint or authentication bypass is exposed.
public static class DevelopmentCatalogImport
{
    public static async Task RunAsync(IServiceProvider services,IHostEnvironment environment)
    {
        var db=services.GetRequiredService<RipplersDbContext>();
        var connection=db.Database.GetDbConnection();
        if(!environment.IsDevelopment()||connection.Database!="ripplers"||!connection.DataSource.Contains("127.0.0.1"))throw new InvalidOperationException("Catalog import is restricted to local Development ripplers.");
        var root=Directory.GetCurrentDirectory();while(!File.Exists(Path.Combine(root,"global.json")))root=Directory.GetParent(root)?.FullName??throw new InvalidOperationException("Workspace not found.");
        var backup=JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(root,".local/catalog-backups/latest-verified.json"))).RootElement;
        if(!backup.GetProperty("restoredSuccessfully").GetBoolean()||!File.Exists(backup.GetProperty("path").GetString()))throw new InvalidOperationException("Restore-verified backup required.");
        if(Convert.ToHexString(SHA256.HashData(await File.ReadAllBytesAsync(backup.GetProperty("path").GetString()!))).ToLowerInvariant()!=backup.GetProperty("sha256").GetString())throw new InvalidOperationException("Backup checksum mismatch.");
        var rehearsal=JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(root,"docs/all58-import/rehearsal.json"))).RootElement;
        if(rehearsal.GetProperty("products").GetInt32()!=58||rehearsal.GetProperty("variants").GetInt32()!=175||!rehearsal.GetProperty("repeatRunUnchanged").GetBoolean())throw new InvalidOperationException("Full 58-product rehearsal required.");
        var users=services.GetRequiredService<UserManager<ApplicationUser>>();var admins=await users.GetUsersInRoleAsync("Admin");if(admins.Count!=1)throw new InvalidOperationException("Exactly one existing administrator required for maintenance audit attribution.");
        var actor=admins[0].Id;
        var plan=JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(root,"docs/all58-import/plan.json"))).RootElement;
        if(!plan.GetProperty("importApproved").GetBoolean()||plan.GetProperty("products").GetArrayLength()!=58)throw new InvalidOperationException("Authorized complete plan required.");
        var service=services.GetRequiredService<AdminCatalogService>();var storage=services.GetRequiredService<CatalogObjectStorage>();
        var mappings=new Dictionary<string,Guid>();var json=new JsonSerializerOptions(JsonSerializerDefaults.Web);
        var journal=Path.Combine(root,".local/shopify-migration/all58-journal.jsonl");
        async Task Record(object item)=>await File.AppendAllTextAsync(journal,JsonSerializer.Serialize(item,json)+"\n");
        foreach(var c in plan.GetProperty("collections").EnumerateArray())
        {
            var slug=c.GetProperty("slug").GetString()!;var existing=await db.Collections.SingleOrDefaultAsync(v=>v.Slug==slug);
            if(existing is null){existing=new Collection{Name=c.GetProperty("name").GetString()!,Slug=slug,Description=c.GetProperty("description").GetString()??"",Status=PublicationStatus.Draft};db.Collections.Add(existing);service.Audit(actor,"MigrationCollectionCreated",existing.Id,"Collection");await db.SaveChangesAsync();await Record(new{action="collection-created",sourceId=c.GetProperty("sourceId").GetString(),targetId=existing.Id});}
            else if(existing.Name!=c.GetProperty("name").GetString())throw new InvalidOperationException("Collection slug conflict; no overwrite performed.");
            mappings[slug]=existing.Id;
        }
        foreach(var p in plan.GetProperty("products").EnumerateArray())
        {
            var sourceId=p.GetProperty("sourceId").GetString()!;var marker="migration-shopify-"+sourceId;
            var prior=await db.ProductTags.Where(t=>t.Tag.Name==marker).Select(t=>t.ProductId).SingleOrDefaultAsync();
            if(prior!=Guid.Empty){var old=await service.GetAsync(prior,default);var complete=File.Exists(journal)&&(await File.ReadAllLinesAsync(journal)).Any(line=>{using var entry=JsonDocument.Parse(line);return entry.RootElement.GetProperty("action").GetString()=="draft-complete"&&entry.RootElement.GetProperty("sourceId").GetString()==sourceId&&entry.RootElement.GetProperty("targetId").GetGuid()==prior;});if(!complete||old.Media.Length!=p.GetProperty("images").GetArrayLength()||old.Data.Variants.Length!=p.GetProperty("variants").GetArrayLength())throw new InvalidOperationException("Partial import requires reviewed recovery: "+sourceId);continue;}
            var input=p.GetProperty("draft").Deserialize<AdminProductInput>(json)!;
            input=input with{CollectionIds=p.GetProperty("collections").EnumerateArray().Select(c=>mappings[c.GetString()!]).ToArray()};
            if(input.Status!=PublicationStatus.Draft||input.Variants.Any(v=>v.Stock.Length!=0)||await db.Products.AnyAsync(v=>v.Slug==input.Slug))throw new InvalidOperationException("Unsafe plan or existing slug conflict.");
            var context=new DefaultHttpContext();var view=await service.SaveAsync(null,input,context.Request,actor,default);
            await Record(new{action="draft-created",sourceId,targetId=view.Id,source=p,variants=view.Data.Variants});
            var media=new Dictionary<string,Guid>();
            foreach(var image in p.GetProperty("images").EnumerateArray())
            {
                var download=plan.GetProperty("downloads").EnumerateArray().Single(d=>d.GetProperty("url").GetString()==image.GetProperty("url").GetString());
                var file=Path.GetFullPath(Path.Combine(root,download.GetProperty("file").GetString()!));
                if(!file.StartsWith(Path.Combine(root,".local","shopify-migration","images")+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Invalid cache path.");
                var bytes=await File.ReadAllBytesAsync(file);if(Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant()!=download.GetProperty("sha256").GetString())throw new InvalidOperationException("Image checksum mismatch.");
                using var stream=new MemoryStream(bytes);var uploaded=await storage.UploadAsync(view.Id,stream,bytes.Length,default);uploaded.AltText=image.GetProperty("alt").GetString()??"";uploaded.SortOrder=media.Count;db.ProductMedia.Add(uploaded);service.Audit(actor,"MigrationMediaUploaded",view.Id);await db.SaveChangesAsync();media[image.GetProperty("sourceId").GetString()!]=uploaded.Id;
            }
            view=await service.GetAsync(view.Id,default);context.Request.Headers.IfMatch="\""+view.Version+"\"";
            var sourceVariants=p.GetProperty("variants").EnumerateArray().ToArray();
            string Key(Dictionary<string,string> options)=>string.Join("|",options.OrderBy(k=>k.Key).Select(k=>k.Key+"="+k.Value));
            var variants=view.Data.Variants.Select(v=>{var source=sourceVariants.Single(s=>Key(s.GetProperty("options").Deserialize<Dictionary<string,string>>(json)!)==Key(v.Options));var imageId=source.GetProperty("sourceImageId").GetString();return v with{MediaId=imageId is not null&&media.TryGetValue(imageId,out var id)?id:null};}).ToArray();
            await service.SaveAsync(view.Id,view.Data with{Variants=variants},context.Request,actor,default);await Record(new{action="draft-complete",sourceId,targetId=view.Id,media});
        }
        var importedProducts=0;var variantCount=0;var imageCount=0;var nullWeights=0;var nullSkus=0;var readback=new List<object>();
        foreach(var p in plan.GetProperty("products").EnumerateArray())
        {
            var marker="migration-shopify-"+p.GetProperty("sourceId").GetString();
            var id=await db.ProductTags.Where(t=>t.Tag.Name==marker).Select(t=>t.ProductId).SingleAsync();var view=await service.GetAsync(id,default);
            if(view.Data.Status!=PublicationStatus.Draft||view.Data.Variants.Length!=p.GetProperty("variants").GetArrayLength()||view.Data.Variants.Any(v=>v.Stock.Length!=0))throw new InvalidOperationException("Imported draft/inventory verification failed.");
            var records=await db.ProductMedia.Include(m=>m.Sources).Where(m=>m.ProductId==id).OrderBy(m=>m.SortOrder).ToArrayAsync();
            var images=p.GetProperty("images").EnumerateArray().ToArray();if(records.Length!=images.Length)throw new InvalidOperationException("Image count mismatch.");
            for(var i=0;i<records.Length;i++)
            {
                var download=plan.GetProperty("downloads").EnumerateArray().Single(d=>d.GetProperty("url").GetString()==images[i].GetProperty("url").GetString());
                var readContext=new DefaultHttpContext{RequestServices=services};using var output=new MemoryStream();readContext.Response.Body=output;
                await (await storage.OriginalAsync(records[i].ObjectKey,records[i].Id,default)).ExecuteAsync(readContext);
                if(Convert.ToHexString(SHA256.HashData(output.ToArray())).ToLowerInvariant()!=download.GetProperty("sha256").GetString())throw new InvalidOperationException("Stored original image checksum mismatch.");
                var derivative=records[i].Sources.OrderBy(s=>s.Width).First();var imageContext=new DefaultHttpContext{RequestServices=services};using var imageOutput=new MemoryStream();imageContext.Response.Body=imageOutput;await(await storage.ImageAsync(derivative.ObjectKey,default)).ExecuteAsync(imageContext);if(imageOutput.Length==0)throw new InvalidOperationException("Derivative unavailable.");
            }
            importedProducts++;variantCount+=view.Data.Variants.Length;imageCount+=records.Length;nullWeights+=view.Data.Variants.Count(v=>v.WeightKg==null);nullSkus+=view.Data.Variants.Count(v=>v.Sku==null);
            readback.Add(new{sourceId=p.GetProperty("sourceId").GetString(),view});
        }
        var verification=new{verifiedAt=DateTimeOffset.UtcNow,database=connection.Database,importedProducts,variants=variantCount,collections=mappings.Count,imageReferences=imageCount,uniqueSourceImageUrls=plan.GetProperty("downloads").GetArrayLength(),originalChecksumsVerified=imageCount,derivativesAccessible=imageCount,unconfiguredWeights=nullWeights,nullMerchantSkus=nullSkus,allDraft=true,inventoryWrites=0};
        await File.WriteAllTextAsync(Path.Combine(root,"docs/all58-import/verification.json"),JsonSerializer.Serialize(verification,json));
        await File.WriteAllTextAsync(Path.Combine(root,"docs/all58-import/readback.json"),JsonSerializer.Serialize(readback,json));
        Console.WriteLine(JsonSerializer.Serialize(verification,json));
    }
}
