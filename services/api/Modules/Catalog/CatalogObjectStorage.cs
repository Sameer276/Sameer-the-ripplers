using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.EntityFrameworkCore;
using SkiaSharp;
using TheRipplers.Api.Domain;
using TheRipplers.Api.Infrastructure;

namespace TheRipplers.Api.Modules.Catalog;

public sealed class CatalogObjectStorage : IDisposable
{
    private readonly IAmazonS3? client;
    private readonly string bucket;
    private readonly string prefix;
    private readonly IServiceScopeFactory scopes;
    private readonly ILogger<CatalogObjectStorage> logger;
    private static readonly SemaphoreSlim ProcessSlots = new(2);
    public CatalogObjectStorage(IConfiguration config, IServiceScopeFactory scopes, ILogger<CatalogObjectStorage> logger)
    {
        this.scopes = scopes; this.logger = logger;
        bucket = config["ObjectStorage:Bucket"] ?? "ripplers-media";
        prefix = config["ObjectStorage:Namespace"] ?? "store";
        if (!System.Text.RegularExpressions.Regex.IsMatch(prefix, "^[a-zA-Z0-9-]{1,64}$")) throw new InvalidOperationException("Invalid storage namespace.");
        if (config["ObjectStorage:ServiceUrl"] is { Length: > 0 } url && config["ObjectStorage:AccessKey"] is { Length: > 0 } key && config["ObjectStorage:SecretKey"] is { Length: > 0 } secret)
            client = new AmazonS3Client(new BasicAWSCredentials(key, secret), new AmazonS3Config
            { ServiceURL = url, ForcePathStyle = true, AuthenticationRegion = config["ObjectStorage:Region"] ?? "garage", RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED, ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED });
    }
    private IAmazonS3 Client => client ?? throw new DomainException(503, "Object storage is not configured.");
    public async Task<ProductMedia> UploadAsync(Guid productId, Stream input, long length, CancellationToken ct)
    {
        if (length is <= 0 or > 8 * 1024 * 1024) throw new DomainException(400, "Choose a JPEG, PNG or WebP image up to 8 MiB.");
        using var bytes = new MemoryStream(); await input.CopyToAsync(bytes, ct);
        if (bytes.Length > 8 * 1024 * 1024) throw new DomainException(400, "Image exceeds 8 MiB.");
        await ProcessSlots.WaitAsync(ct);
        var written = new List<string>();
        try
        {
            using var data = SKData.CreateCopy(bytes.ToArray()); using var codec = SKCodec.Create(data);
            if (codec is null || codec.EncodedFormat is not (SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Png or SKEncodedImageFormat.Webp) || codec.FrameCount > 1) throw new DomainException(400, "Unsupported image bytes. Use a still JPEG, PNG or WebP image.");
            var info = codec.Info;
            if (info.Width < 64 || info.Height < 64 || info.Width > 8000 || info.Height > 8000 || (long)info.Width * info.Height > 20000000) throw new DomainException(400, "Images must be at least 64 × 64, at most 8000 per side and 20 megapixels.");
            using var decoded = SKBitmap.Decode(codec) ?? throw new DomainException(400, "The image could not be decoded.");
            using var bitmap = Orient(decoded, codec.EncodedOrigin);
            var type=codec.EncodedFormat==SKEncodedImageFormat.Jpeg?"image/jpeg":codec.EncodedFormat==SKEncodedImageFormat.Png?"image/png":"image/webp";
            var extension=codec.EncodedFormat==SKEncodedImageFormat.Jpeg?"jpg":codec.EncodedFormat==SKEncodedImageFormat.Png?"png":"webp";
            var media = new ProductMedia { ProductId = productId, ContentType = type, Width = bitmap.Width, Height = bitmap.Height };
            var root = $"catalog/{prefix}/{productId:N}/{media.Id:N}";
            // Preserve validated upload bytes privately. Originals (including metadata)
            // are never used by public image routes; only re-encoded derivatives are.
            media.ObjectKey = "private/" + root + "/original."+extension; media.SizeBytes = bytes.Length;
            await PutAsync(media.ObjectKey, bytes.ToArray(), ct,type); written.Add(media.ObjectKey);
            var widths = new[] { 160, 320, 640, 1024, 1536, 2048, 2560 }.Where(w => w < bitmap.Width).Append(Math.Min(bitmap.Width, 2560)).Distinct().Order();
            foreach (var width in widths)
            {
                ct.ThrowIfCancellationRequested(); var height = Math.Max(1, (int)Math.Round(bitmap.Height * (double)width / bitmap.Width));
                using var resized = bitmap.Resize(new SKImageInfo(width, height), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear)) ?? throw new DomainException(400, "Image resize failed.");
                using var image = SKImage.FromBitmap(resized); using var encoded = image.Encode(SKEncodedImageFormat.Webp, 82);
                var objectKey = $"public/{root}/{width}.webp";
                await PutAsync(objectKey, encoded.ToArray(), ct); written.Add(objectKey);
                media.Sources.Add(new ProductMediaSource { MediaId = media.Id, ObjectKey = objectKey, Width = width, Height = height, SizeBytes = encoded.Size, ContentType = "image/webp" });
            }
            return media;
        }
        catch { await CompensateAsync(written); throw; }
        finally { ProcessSlots.Release(); }
    }
    private static SKBitmap Orient(SKBitmap source, SKEncodedOrigin origin)
    {
        var swap = origin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        var output = new SKBitmap(swap ? source.Height : source.Width, swap ? source.Width : source.Height, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(output);
        switch (origin)
        {
            case SKEncodedOrigin.TopRight: canvas.Translate(output.Width, 0); canvas.Scale(-1, 1); break;
            case SKEncodedOrigin.BottomRight: canvas.Translate(output.Width, output.Height); canvas.RotateDegrees(180); break;
            case SKEncodedOrigin.BottomLeft: canvas.Translate(0, output.Height); canvas.Scale(1, -1); break;
            case SKEncodedOrigin.LeftTop: canvas.RotateDegrees(90); canvas.Scale(1, -1); break;
            case SKEncodedOrigin.RightTop: canvas.Translate(output.Width, 0); canvas.RotateDegrees(90); break;
            case SKEncodedOrigin.RightBottom: canvas.Translate(output.Width, output.Height); canvas.RotateDegrees(90); canvas.Scale(-1, 1); break;
            case SKEncodedOrigin.LeftBottom: canvas.Translate(0, output.Height); canvas.RotateDegrees(270); break;
        }
        canvas.DrawBitmap(source, 0, 0, new SKSamplingOptions(SKFilterMode.Linear)); canvas.Flush(); return output;
    }
    private async Task PutAsync(string key, byte[] bytes, CancellationToken ct,string contentType="image/webp")
    { using var stream = new MemoryStream(bytes); await Client.PutObjectAsync(new PutObjectRequest { BucketName = bucket, Key = key, InputStream = stream, ContentType = contentType, UseChunkEncoding = false }, ct); }
    public async Task DeleteAsync(string key, CancellationToken ct)
    { ValidateOwned(key); await Client.DeleteObjectAsync(bucket, key, ct); }
    private void ValidateOwned(string key)
    { if (!(key.StartsWith($"private/catalog/{prefix}/", StringComparison.Ordinal) || key.StartsWith($"public/catalog/{prefix}/", StringComparison.Ordinal)) || key.Contains("..")) throw new InvalidOperationException("Object is outside the configured catalog namespace."); }
    public async Task<ProductMedia> CopyAsync(ProductMedia original, Guid owner, CancellationToken ct)
    {
        var copy = new ProductMedia { ProductId = owner, ContentType = original.ContentType, AltText = original.AltText, Width = original.Width, Height = original.Height, SizeBytes = original.SizeBytes, SortOrder = original.SortOrder };
        var root = $"catalog/{prefix}/{owner:N}/{copy.Id:N}"; copy.ObjectKey = $"private/{root}/"+(original.ObjectKey.Contains("/original.")?"original."+(original.ContentType=="image/jpeg"?"jpg":original.ContentType=="image/png"?"png":"webp"):"master.webp");
        var objects = new List<string>();
        try
        {
            await CopyKey(original.ObjectKey, copy.ObjectKey, ct); objects.Add(copy.ObjectKey);
            foreach (var s in original.Sources)
            {
                var key = $"public/{root}/{s.Width}.webp"; await CopyKey(s.ObjectKey, key, ct); objects.Add(key);
                copy.Sources.Add(new ProductMediaSource { MediaId = copy.Id, ObjectKey = key, ContentType = s.ContentType, Width = s.Width, Height = s.Height, SizeBytes = s.SizeBytes });
            }
            return copy;
        }
        catch { await CompensateAsync(objects); throw; }
    }
    private async Task CompensateAsync(List<string> keys)
    {
        var pending = new List<string>();
        foreach (var key in keys) { try { await DeleteAsync(key, CancellationToken.None); } catch { pending.Add(key); } }
        if (pending.Count == 0) return;
        try
        {
            using var scope = scopes.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<RipplersDbContext>();
            db.OutboxMessages.Add(new OutboxMessage { Type = "Catalog.MediaDelete", Payload = System.Text.Json.JsonSerializer.Serialize(pending) });
            await db.SaveChangesAsync(CancellationToken.None);
        }
        catch { logger.LogError("Catalog object compensation could not be persisted. Namespace {Namespace}; orphan reconciliation required.", prefix); }
    }
    private Task CopyKey(string source, string target, CancellationToken ct)
    { ValidateOwned(source); ValidateOwned(target); return Client.CopyObjectAsync(new CopyObjectRequest { SourceBucket = bucket, SourceKey = source, DestinationBucket = bucket, DestinationKey = target }, ct); }
    public async Task<IResult> ImageAsync(string key, CancellationToken ct)
    {
        ValidateOwned(key);
        try
        {
            var response = await Client.GetObjectAsync(bucket, key, ct);
            // The result owns/disposes the response stream after sending it.
            return Results.Stream(response.ResponseStream, "image/webp", enableRangeProcessing: false);
        }
        catch (AmazonS3Exception error) when (error.StatusCode == System.Net.HttpStatusCode.NotFound) { throw new DomainException(404, "Image object not found."); }
    }
    public async Task<IResult> OriginalAsync(string key,Guid mediaId,CancellationToken ct)
    {
        ValidateOwned(key);if(!key.StartsWith("private/catalog/",StringComparison.Ordinal)||!key.Contains("/original.",StringComparison.Ordinal))throw new DomainException(404,"An original upload is not retained for this older image. Keep your source file or re-upload it after review.");
        try{var response=await Client.GetObjectAsync(bucket,key,ct);return Results.Stream(response.ResponseStream,"application/octet-stream",fileDownloadName:$"ripplers-original-{mediaId:N}."+(key.EndsWith(".jpg",StringComparison.Ordinal)?"jpg":key.EndsWith(".png",StringComparison.Ordinal)?"png":"webp"));}
        catch(AmazonS3Exception error)when(error.StatusCode==System.Net.HttpStatusCode.NotFound){throw new DomainException(404,"Original image object not found.");}
    }
    public async Task<byte[]> EmailThumbnailAsync(string key,CancellationToken ct)
    {
        ValidateOwned(key);
        if(!key.StartsWith("public/catalog/",StringComparison.Ordinal))throw new DomainException(404,"Public product image required.");
        using var response=await Client.GetObjectAsync(bucket,key,ct);
        if(response.ContentLength is <=0 or >8*1024*1024)throw new InvalidOperationException("Product image exceeds thumbnail limits.");
        using var bytes=new MemoryStream();var buffer=new byte[16384];int read;
        while((read=await response.ResponseStream.ReadAsync(buffer,ct))>0){if(bytes.Length+read>8*1024*1024)throw new InvalidOperationException("Image exceeds thumbnail limits.");await bytes.WriteAsync(buffer.AsMemory(0,read),ct);}
        using var data=SKData.CreateCopy(bytes.ToArray());using var codec=SKCodec.Create(data);
        if(codec is null||codec.FrameCount>1||codec.Info.Width<=0||codec.Info.Height<=0||(long)codec.Info.Width*codec.Info.Height>20000000)throw new InvalidOperationException("Invalid thumbnail source.");
        using var decoded=SKBitmap.Decode(codec)??throw new InvalidOperationException("Invalid thumbnail source.");
        using var oriented=Orient(decoded,codec.EncodedOrigin);
        using var thumbnail=new SKBitmap(160,212);using var canvas=new SKCanvas(thumbnail);canvas.Clear(SKColors.White);
        var scale=Math.Min(160f/oriented.Width,212f/oriented.Height);var width=oriented.Width*scale;var height=oriented.Height*scale;
        canvas.DrawBitmap(oriented,new SKRect((160-width)/2,(212-height)/2,(160+width)/2,(212+height)/2),new SKSamplingOptions(SKFilterMode.Linear));
        using var image=SKImage.FromBitmap(thumbnail);using var encoded=image.Encode(SKEncodedImageFormat.Jpeg,82);
        return encoded.ToArray();
    }
    public void Dispose() => client?.Dispose();
}

public sealed class CatalogMediaCleanup(IServiceScopeFactory scopes, ILogger<CatalogMediaCleanup> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(15));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try { await ProcessBatchAsync(stoppingToken); Operations.WorkerSucceeded("media-cleanup"); }
            catch (Exception error) when (error is not OperationCanceledException) { Operations.WorkerFailed("media-cleanup"); logger.LogWarning("Catalog cleanup unavailable: {ErrorType}", error.GetType().Name); }
        }
    }
    public async Task<int> ProcessBatchAsync(CancellationToken ct)
    {
        using var scope = scopes.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<RipplersDbContext>();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var jobs = await db.OutboxMessages.FromSqlRaw("SELECT o.*, o.xmin FROM ripplers.outbox_messages o WHERE type = 'Catalog.MediaDelete' AND processed_at IS NULL AND (next_attempt_at IS NULL OR next_attempt_at <= now()) ORDER BY created_at LIMIT 10 FOR UPDATE SKIP LOCKED").ToArrayAsync(ct);
        foreach (var job in jobs)
        {
            try
            {
                foreach (var key in System.Text.Json.JsonSerializer.Deserialize<string[]>(job.Payload) ?? []) await scope.ServiceProvider.GetRequiredService<CatalogObjectStorage>().DeleteAsync(key, ct);
                job.ProcessedAt = DateTimeOffset.UtcNow;
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                job.Attempts++; job.NextAttemptAt = DateTimeOffset.UtcNow.AddSeconds(Math.Min(3600, 15 * Math.Pow(2, Math.Min(job.Attempts, 8))));
                logger.LogWarning("Catalog media cleanup deferred. Job {JobId}; error type {ErrorType}", job.Id, error.GetType().Name);
            }
        }
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return jobs.Length;
    }
}
