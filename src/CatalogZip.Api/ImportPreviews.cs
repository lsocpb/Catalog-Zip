using CatalogZip.Core;
using CatalogZip.Core.Downloads;
using CatalogZip.Core.Export;
using CatalogZip.Core.Planning;

namespace CatalogZip.Api;

// A disposable, bounded cache. Source URLs never cross the HTTP boundary.
public sealed class ImportPreviews(ImageDownloader downloader, PrivateFiles files, ApiOptions options, TimeProvider clock, IHostApplicationLifetime lifetime) : IDisposable
{
    private sealed class Cache
    {
        public CancellationTokenSource Cancellation { get; } = new();
        public Dictionary<string, Lazy<Task<PreviewImage?>>> Sources { get; } = new(StringComparer.Ordinal);
        public int Starts;
        public long Bytes;
    }
    private readonly object sync = new();
    private readonly Dictionary<string, Cache> imports = new(StringComparer.Ordinal);
    private readonly Dictionary<string, long> removed = new(StringComparer.Ordinal);
    private readonly Queue<(long Time, string Session)> starts = new();
    private readonly HashSet<string> workspaces = new(StringComparer.Ordinal);
    private readonly HashSet<Task<PreviewImage?>> fetches = [];
    private readonly SemaphoreSlim downloads = new(2);
    private readonly SemaphoreSlim responses = new(16);
    private long bytes;
    private int pending;
    public int Pending { get { lock (sync) { return pending; } } }

    public async Task ServeAsync(string session, string id, string productId, HttpContext http, Lifecycle lifecycle)
    {
        if (http.Request.Query.Count != 0) { throw new ApiException(400, "INVALID_REQUEST"); }
        if (!await responses.WaitAsync(0, http.RequestAborted)) { http.Response.Headers.RetryAfter = "1"; throw new ApiException(429, "PREVIEW_LIMIT"); }
        try
        {
            var row = await lifecycle.ImportAsync(session, id);
            var plan = ExportPlanner.Create(Lifecycle.Decode<Catalogue>(row.CatalogueJson));
            var product = plan.Products.SingleOrDefault(p => p.ProductId == productId) ?? throw ApiException.Missing();
            var source = product.Images.Select(i => plan.DownloadSources.Single(s => s.Id == i.SourceId)).FirstOrDefault(s => s.IsAllowed);
            if (source is null) { throw ApiException.Missing(); }
            Lazy<Task<PreviewImage?>> task;
            lock (sync)
            {
                if (removed.ContainsKey(id)) { throw ApiException.Missing(); }
                if (!imports.TryGetValue(id, out var cache)) { imports.Add(id, cache = new Cache()); }
                if (!cache.Sources.TryGetValue(source.Id, out task!))
                {
                    var now = clock.GetUtcNow().ToUnixTimeMilliseconds();
                    while (starts.TryPeek(out var first) && first.Time <= now - 3_600_000) { starts.Dequeue(); }
                    if (cache.Starts >= options.PreviewSourcesPerImport || pending >= 10 || starts.Count >= options.PreviewStartsGlobalHour
                        || starts.Count(s => s.Session == session) >= options.PreviewStartsPerSessionHour
                        || bytes + (pending + 1) * options.PreviewImageBytes > options.PreviewCacheBytes)
                    { throw new ApiException(429, "PREVIEW_LIMIT"); }
                    starts.Enqueue((now, session));
                    cache.Starts++;
                    pending++;
                    task = new Lazy<Task<PreviewImage?>>(() =>
                    {
                        var fetch = FetchAsync(session, id, source, cache, lifecycle);
                        lock (sync) { fetches.Add(fetch); }
                        _ = fetch.ContinueWith(completed =>
                        {
                            lock (sync)
                            {
                                fetches.Remove(completed);
                                if (!completed.IsCompletedSuccessfully
                                    && cache.Sources.TryGetValue(source.Id, out var current) && ReferenceEquals(current, task))
                                { cache.Sources.Remove(source.Id); }
                            }
                        }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
                        return fetch;
                    });
                    cache.Sources.Add(source.Id, task);
                }
            }
            var image = await task.Value.WaitAsync(http.RequestAborted);
            await lifecycle.ImportAsync(session, id); // Revalidate after an in-flight fetch.
            if (image is null) { throw ApiException.Missing(); }
            http.Response.ContentType = image.ContentType;
            http.Response.ContentLength = image.Bytes.Length;
            using var timeout = new CancellationTokenSource(options.PreviewTimeout, clock);
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(timeout.Token, http.RequestAborted);
            using var abort = linked.Token.Register(http.Abort);
            await http.Response.Body.WriteAsync(image.Bytes, linked.Token);
        }
        catch (ApiException ex) when (ex.Status == 429)
        {
            http.Response.Headers.RetryAfter = "1";
            throw;
        }
        finally { responses.Release(); }
    }

    private async Task<PreviewImage?> FetchAsync(string session, string id, DownloadSource source, Cache cache, Lifecycle lifecycle)
    {
        string? workspace = null;
        var acquired = false;
        try
        {
            using var queueTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(5), clock);
            using (var queueCancellation = CancellationTokenSource.CreateLinkedTokenSource(cache.Cancellation.Token, lifetime.ApplicationStopping, queueTimeout.Token))
            {
                try { await downloads.WaitAsync(queueCancellation.Token); }
                catch (OperationCanceledException) when (queueTimeout.IsCancellationRequested && !cache.Cancellation.IsCancellationRequested)
                { throw new ApiException(429, "PREVIEW_LIMIT"); }
            }
            acquired = true;
            using var deadline = new CancellationTokenSource(options.PreviewTimeout, clock);
            using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(cache.Cancellation.Token, lifetime.ApplicationStopping, deadline.Token);
            await using var reservation = await lifecycle.ReservePreviewAsync(session, id);
            workspace = Lifecycle.NewId();
            lock (sync) { workspaces.Add(workspace); }
            var directory = files.PreviewDirectory(workspace);
            Directory.CreateDirectory(directory);
            var limits = options.Export with
            {
                MaximumImageBytes = options.PreviewImageBytes,
                MaximumResponseBytes = options.PreviewImageBytes,
                MaximumDuration = options.PreviewTimeout,
                AttemptTimeout = options.PreviewTimeout,
                MaximumAttempts = 1,
                Concurrency = 1,
            };
            using var context = new ExportContext(limits, clock, cancellation.Token);
            var result = (await downloader.DownloadAsync([source], directory, context))[0];
            if (!result.Succeeded)
            {
                if (result.HttpStatus is 404 or 410 || result.ErrorCode is "INVALID_IMAGE_TYPE" or "IMAGE_TOO_LARGE" or "UNSAFE_DESTINATION" or "REDIRECT_BLOCKED" or "UNSUPPORTED_SOURCE" or "INVALID_IMAGE_URL") { return null; }
                throw new ApiException(503, "PREVIEW_FAILED");
            }
            var data = await File.ReadAllBytesAsync(result.FilePath!, cancellation.Token);
            await lifecycle.ImportAsync(session, id);
            var image = new PreviewImage(data, ArchivePreviewService.ContentType(result.Extension!));
            lock (sync)
            {
                if (!imports.TryGetValue(id, out var current) || current != cache || cache.Cancellation.IsCancellationRequested) { return null; }
                bytes += data.Length;
                cache.Bytes += data.Length;
            }
            return image;
        }
        catch (OperationCanceledException) when (cache.Cancellation.IsCancellationRequested) { throw ApiException.Missing(); }
        catch (OperationCanceledException) { throw new ApiException(504, "PREVIEW_TIMEOUT"); }
        catch (ApiException) { throw; }
        catch (ExportFailureException ex) when (ex.Code == "LIMIT_EXCEEDED") { return null; }
        catch (Exception ex) when (ex is ExportFailureException or IOException or UnauthorizedAccessException) { throw new ApiException(503, "PREVIEW_FAILED"); }
        finally
        {
            if (workspace is not null)
            {
                lock (sync) { files.RemovePreview(workspace); workspaces.Remove(workspace); }
            }
            lock (sync) { pending--; }
            if (acquired) { downloads.Release(); }
        }
    }

    public void Remove(string id)
    {
        lock (sync)
        {
            removed[id] = clock.GetUtcNow().ToUnixTimeMilliseconds() + (long)options.ImportLifetime.TotalMilliseconds;
            if (imports.Remove(id, out var cache)) { bytes -= cache.Bytes; cache.Cancellation.Cancel(); }
        }
    }
    public void Cleanup(HashSet<string> available)
    {
        lock (sync)
        {
            var now = clock.GetUtcNow().ToUnixTimeMilliseconds();
            foreach (var id in removed.Keys.Where(id => removed[id] <= now).ToArray()) { removed.Remove(id); }
            foreach (var id in imports.Keys.Where(id => !available.Contains(id)).ToArray()) { Remove(id); }
            foreach (var id in files.PreviewDirectories().Where(id => Guid.TryParseExact(id, "N", out _) && !workspaces.Contains(id))) { files.RemovePreview(id); }
        }
    }
    public void Reset() { lock (sync) { foreach (var id in imports.Keys.ToArray()) { Remove(id); } Cleanup([]); } }
    public async Task StopAsync()
    {
        Task<PreviewImage?>[] pendingTasks;
        lock (sync)
        {
            pendingTasks = fetches.ToArray();
            Reset();
        }
        await Task.WhenAll(pendingTasks);
    }
    public void Dispose() { Reset(); downloads.Dispose(); responses.Dispose(); }
}

public sealed record PreviewImage(byte[] Bytes, string ContentType);

public sealed class PreviewShutdown(ImportPreviews previews) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    public Task StopAsync(CancellationToken cancellationToken) => previews.StopAsync();
}
