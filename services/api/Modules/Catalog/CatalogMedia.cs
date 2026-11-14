namespace TheRipplers.Api.Modules.Catalog;

public sealed class CatalogMedia(IConfiguration configuration)
{
    public static IQueryable<ProductMedia> Candidates(IQueryable<ProductMedia> images) => images.Where(image =>
        ((image.ContentType == "image/webp" || image.ContentType == "image/avif" || image.ContentType == "image/jpeg" || image.ContentType == "image/png") &&
            image.ObjectKey.StartsWith("public/catalog/") && !image.ObjectKey.Contains("\\") && !image.ObjectKey.Contains("//") && !image.ObjectKey.EndsWith("/") &&
            !System.Text.RegularExpressions.Regex.IsMatch(image.ObjectKey, @"(^|/)\.{1,2}(/|$)")) ||
        image.Sources.Any(source => (source.ContentType == "image/webp" || source.ContentType == "image/avif" || source.ContentType == "image/jpeg" || source.ContentType == "image/png") &&
            source.ObjectKey.StartsWith("public/catalog/") && !source.ObjectKey.Contains("\\") && !source.ObjectKey.Contains("//") && !source.ObjectKey.EndsWith("/") &&
            !System.Text.RegularExpressions.Regex.IsMatch(source.ObjectKey, @"(^|/)\.{1,2}(/|$)")));

    public CatalogMediaDto? Public(MediaRow row)
    {
        var sources = row.Sources.Select(source => Source(source.Key, source.Type, source.Width, source.Height)).OfType<ImageSourceDto>().ToList();
        if (Source(row.Key, row.Type, row.Width, row.Height) is { } original) sources.Add(original);
        var ordered = sources.DistinctBy(source => source.Width).OrderBy(source => source.Width).ToArray();
        if (ordered.Length == 0) return null;
        var largest = ordered[^1];
        return new(row.Id, largest.Url, row.Alt, largest.Width, largest.Height, ordered);
    }
    private ImageSourceDto? Source(string key, string type, int width, int height)
    {
        var configured = configuration["Catalog:MediaBaseUrl"];
        if (!Uri.TryCreate(configured, UriKind.Absolute, out var origin) || origin.UserInfo.Length > 0 || origin.Query.Length > 0 || origin.Fragment.Length > 0 ||
            (origin.Scheme != "https" && !(origin.Scheme == "http" && origin.IsLoopback))) return null;
        if (!key.StartsWith("public/catalog/", StringComparison.Ordinal) || key.Split('/').Any(segment => segment is "" or "." or ".." || segment.Contains('\\')) ||
            type is not "image/webp" and not "image/avif" and not "image/jpeg" and not "image/png" || width <= 0 || height <= 0) return null;
        var url = configured!.TrimEnd('/') + "/" + string.Join('/', key.Split('/').Select(Uri.EscapeDataString));
        return new(url, width, height);
    }
}

public sealed class MediaRow
{
    public Guid Id { get; set; }
    public string Key { get; set; } = "";
    public string Type { get; set; } = "";
    public string Alt { get; set; } = "";
    public int Width { get; set; }
    public int Height { get; set; }
    public List<MediaSourceRow> Sources { get; set; } = [];
}
public sealed record MediaSourceRow(string Key, string Type, int Width, int Height);
