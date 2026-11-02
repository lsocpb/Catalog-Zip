using System.IO.Compression;
using CatalogZip.Core.Planning;

namespace CatalogZip.Api;

// Central-directory metadata and individual entries share the existing archive lease.
// No extracted copies, client-supplied paths, source requests or whole-archive buffers.
public sealed class ArchivePreviewService(ApiOptions options, TimeProvider clock) : IDisposable
{
    private readonly SemaphoreSlim reads = new(2);
    private readonly SemaphoreSlim imageReads = new(1);
    private readonly SemaphoreSlim requests = new(16);
    private readonly SemaphoreSlim waiting = new(16);
    private static ApiException Limit(HttpContext http)
    {
        http.Response.Headers.RetryAfter = "1";
        return new ApiException(429, "PREVIEW_LIMIT");
    }
    public static string ContentType(string extension) => extension.TrimStart('.') switch
    {
        "jpg" => "image/jpeg",
        "png" => "image/png",
        "webp" => "image/webp",
        _ => throw ApiException.Missing(),
    };
    private ArchiveContents Inspect(string id, DownloadLease lease, ZipArchive zip)
    {
        if (zip.Entries.Count > options.Export.MaximumArchiveImages + 3 || lease.PlanJson is null) { throw ApiException.Missing(); }
        var plan = Lifecycle.Decode<ExportPlan>(lease.PlanJson);
        var entries = zip.Entries.ToDictionary(e => e.FullName, StringComparer.Ordinal);
        var folders = new List<ArchiveFolder>();
        var accounted = new HashSet<string>(StringComparer.Ordinal);
        foreach (var product in plan.Products)
        {
            var images = new List<ArchiveFile>();
            foreach (var image in product.Images)
            {
                foreach (var ext in new[] { ".jpg", ".png", ".webp" })
                {
                    var path = image.RelativePathStem + ext;
                    if (!entries.TryGetValue(path, out var entry)) { continue; }
                    if (entry.Length > options.Export.MaximumImageBytes) { throw ApiException.Missing(); }
                    accounted.Add(path);
                    var fileId = Lifecycle.Hash(id + "\n" + path);
                    images.Add(new ArchiveFile(fileId, Path.GetFileName(path), path, entry.Length, $"/api/exports/{id}/images/{fileId}"));
                }
            }
            if (images.Count != 0) { folders.Add(new ArchiveFolder(product.ProductId, product.Title ?? product.Handle, product.Folder, images)); }
        }
        var reports = new List<ArchiveReport>();
        foreach (var name in new[] { "manifest.csv", "errors.csv", "README.txt" })
        {
            if (entries.TryGetValue(name, out var report)) { accounted.Add(name); reports.Add(new ArchiveReport(name, report.Length)); }
        }
        if (accounted.Count != entries.Count) { throw ApiException.Missing(); }
        return new ArchiveContents(lease.FileName, folders, reports, plan.Products.Count(p => !p.HasImages), lease.Stream.Length);
    }

    public async Task<ArchiveContents> ContentsAsync(string session, string id, Lifecycle lifecycle, HttpContext http)
    {
        if (!await reads.WaitAsync(TimeSpan.FromSeconds(2), http.RequestAborted)) { throw Limit(http); }
        try
        {
            await using var lease = await lifecycle.OpenDownloadAsync(session, id);
            using var zip = new ZipArchive(lease.Stream, ZipArchiveMode.Read, true);
            return Inspect(id, lease, zip);
        }
        finally { reads.Release(); }
    }

    public async Task ImageAsync(string session, string id, string fileId, HttpContext http, Lifecycle lifecycle)
    {
        if (http.Request.Query.Count != 0 || fileId.Length != 64 || fileId.Any(c => !char.IsAsciiHexDigit(c))) { throw new ApiException(400, "INVALID_REQUEST"); }
        if (!await waiting.WaitAsync(0, http.RequestAborted)) { throw Limit(http); }
        var requestAcquired = false;
        try
        {
            if (!await requests.WaitAsync(TimeSpan.FromSeconds(2), http.RequestAborted)) { throw Limit(http); }
            requestAcquired = true;
        }
        finally { waiting.Release(); }
        var acquired = false;
        var imageAcquired = false;
        try
        {
            if (!await imageReads.WaitAsync(TimeSpan.FromSeconds(10), http.RequestAborted)) { throw Limit(http); }
            imageAcquired = true;
            if (!await reads.WaitAsync(TimeSpan.FromSeconds(2), http.RequestAborted)) { throw Limit(http); }
            acquired = true;
            await using var lease = await lifecycle.OpenDownloadAsync(session, id);
            using var zip = new ZipArchive(lease.Stream, ZipArchiveMode.Read, true);
            var contents = Inspect(id, lease, zip);
            var image = contents.Folders.SelectMany(f => f.Files).SingleOrDefault(f => f.Id == fileId) ?? throw ApiException.Missing();
            var entry = zip.GetEntry(image.Path)!;
            http.Response.ContentType = ContentType(Path.GetExtension(image.Name));
            http.Response.ContentLength = entry.Length;
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20), clock);
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(timeout.Token, http.RequestAborted);
            using var abort = linked.Token.Register(http.Abort);
            await using var stream = entry.Open();
            await stream.CopyToAsync(http.Response.Body, 64 * 1024, linked.Token);
        }
        finally { if (acquired) { reads.Release(); } if (imageAcquired) { imageReads.Release(); } if (requestAcquired) { requests.Release(); } }
    }
    public void Dispose() { reads.Dispose(); imageReads.Dispose(); requests.Dispose(); waiting.Dispose(); }
}

public sealed record ArchiveFile(string Id, string Name, string Path, long Bytes, string ImageUrl);
public sealed record ArchiveFolder(string ProductId, string Title, string Name, IReadOnlyList<ArchiveFile> Files);
public sealed record ArchiveReport(string Name, long Bytes);
public sealed record ArchiveContents(string FileName, IReadOnlyList<ArchiveFolder> Folders, IReadOnlyList<ArchiveReport> Reports, int NoImageProductCount, long ArchiveBytes);
