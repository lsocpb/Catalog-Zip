using System.Net;
using System.Security.Cryptography;
using CatalogZip.Core.Export;
using CatalogZip.Core.Planning;

namespace CatalogZip.Core.Downloads;

// The caller owns the HttpClient and private working directory. Production uses SafeHttpClient.
public sealed class ImageDownloader
{
    private readonly HttpClient client;
    private readonly Func<string, string?> deleteAttempt;

    public ImageDownloader(HttpClient client) : this(client, FileCleanup.TryDelete) { }

    internal ImageDownloader(HttpClient client, Func<string, string?> deleteAttempt)
    {
        this.client = client;
        this.deleteAttempt = deleteAttempt;
    }

    public async Task<IReadOnlyList<DownloadResult>> DownloadAsync(IReadOnlyList<DownloadSource> sources, string workingDirectory, ExportContext context)
    {
        ArgumentNullException.ThrowIfNull(sources);
        ArgumentNullException.ThrowIfNull(context);
        var results = new DownloadResult[sources.Count];
        try
        {
            await Parallel.ForEachAsync(Enumerable.Range(0, sources.Count), new ParallelOptions
            {
                MaxDegreeOfParallelism = context.Limits.Concurrency,
                CancellationToken = context.Token,
            }, async (index, _) =>
            {
                results[index] = await DownloadOneAsync(sources[index], workingDirectory, context).ConfigureAwait(false);
                context.RecordSourceResult(results[index].ErrorCode);
            }).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            context.ThrowIfStopped();
            throw;
        }

        context.ThrowIfStopped();
        return results;
    }

    private async Task<DownloadResult> DownloadOneAsync(DownloadSource source, string directory, ExportContext context)
    {
        var policyError = ImageUrlPolicy.GetErrorCode(source.Url);
        if (policyError is not null)
        {
            return new DownloadResult(source.Id, null, null, 0, null, policyError, 0, []);
        }

        var cleanupErrors = new List<string>();
        int? terminalStatus = null;
        for (var attempt = 1; ; attempt++)
        {
            context.ThrowIfStopped();
            var path = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".part");
            var keepFile = false;
            var retry = false;
            var delay = TimeSpan.Zero;
            string? error = null;
            string? terminalResponseError = null;
            try
            {
                using var timeout = new CancellationTokenSource(context.Limits.AttemptTimeout, context.TimeProvider);
                using var linked = CancellationTokenSource.CreateLinkedTokenSource(context.Token, timeout.Token);
                using var request = new HttpRequestMessage(HttpMethod.Get, source.Url)
                {
                    Version = HttpVersion.Version11,
                    VersionPolicy = HttpVersionPolicy.RequestVersionExact,
                };
                using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, linked.Token).ConfigureAwait(false);
                var status = (int)response.StatusCode;
                retry = status is 429 or 500 or 502 or 503 or 504;
                delay = GetRetryDelay(response, attempt, context);
                error = status is >= 300 and <= 399 ? "REDIRECT_BLOCKED" : status != 200 ? "HTTP_ERROR" : null;
                if (error is not null && !retry)
                {
                    terminalResponseError = error;
                    terminalStatus = status;
                }

                var mediaType = response.Content.Headers.ContentType?.MediaType;
                if (response.Content.Headers.ContentEncoding.Count != 0 || !ImageSignature.IsSupportedMediaType(mediaType))
                {
                    error ??= "INVALID_IMAGE_TYPE";
                    if (!retry) { terminalResponseError = error; }
                }

                context.ThrowIfStopped();
                if (error is null)
                {
                    await using var body = await response.Content.ReadAsStreamAsync(linked.Token).ConfigureAwait(false);
                    await using var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 64 * 1024, FileOptions.Asynchronous);
                    using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                    var buffer = new byte[64 * 1024];
                    var header = new byte[32];
                    var headerLength = 0;
                    long bytes = 0;
                    while (true)
                    {
                        int read;
                        try
                        {
                            read = await body.ReadAsync(buffer, linked.Token).ConfigureAwait(false);
                        }
                        catch (IOException exception)
                        {
                            throw new HttpRequestException("Response stream failed.", exception);
                        }
                        if (read == 0)
                        {
                            break;
                        }

                        bytes += read;
                        context.AddReceivedBytes(read);
                        if (bytes > context.Limits.MaximumImageBytes)
                        {
                            throw new ExportFailureException("IMAGE_TOO_LARGE", "Response exceeds the per-attempt byte limit.");
                        }

                        var take = Math.Min(read, header.Length - headerLength);
                        buffer.AsSpan(0, take).CopyTo(header.AsSpan(headerLength));
                        headerLength += take;
                        if (error is null && headerLength == header.Length && ImageSignature.GetExtension(header, mediaType) is null)
                        {
                            throw new ExportFailureException("INVALID_IMAGE_TYPE", "Response signature does not match a supported image media type.");
                        }

                        hash.AppendData(buffer, 0, read);
                        await output.WriteAsync(buffer.AsMemory(0, read), linked.Token).ConfigureAwait(false);
                    }

                    if (response.Content.Headers.ContentLength is long length && length != bytes)
                    {
                        // A truncated/misframed response is a transport failure, not a valid image.
                        throw new HttpRequestException("Response length mismatch.");
                    }

                    var extension = ImageSignature.GetExtension(header.AsSpan(0, headerLength), mediaType);
                    error ??= extension is null ? "INVALID_IMAGE_TYPE" : null;
                    if (error is null)
                    {
                        await output.FlushAsync(linked.Token).ConfigureAwait(false);
                        context.ThrowIfStopped();
                        keepFile = true;
                        return new DownloadResult(source.Id, path, extension, bytes, Convert.ToHexStringLower(hash.GetHashAndReset()), null, attempt, cleanupErrors);
                    }
                }
            }
            catch (ExportFailureException exception) when (exception.Code != "LIMIT_EXCEEDED")
            {
                error = exception.Code;
                retry = false;
            }
            catch (HttpRequestException exception)
            {
                context.ThrowIfStopped();
                var unsafeFailure = FindPolicyFailure(exception);
                error = unsafeFailure?.Code ?? terminalResponseError ?? "DOWNLOAD_FAILED";
                retry = unsafeFailure is null && terminalResponseError is null;
            }
            catch (OperationCanceledException)
            {
                context.ThrowIfStopped();
                error = terminalResponseError ?? "DOWNLOAD_TIMEOUT";
                retry = terminalResponseError is null;
            }
            finally
            {
                if (!keepFile && deleteAttempt(path) is string cleanupError)
                {
                    cleanupErrors.Add(cleanupError);
                    context.RecordCleanupError(cleanupError);
                }
            }

            context.ThrowIfStopped();
            if (!retry || attempt == context.Limits.MaximumAttempts || cleanupErrors.Count != 0)
            {
                return new DownloadResult(source.Id, null, null, 0, null, error, attempt, cleanupErrors, terminalStatus);
            }

            if (delay == TimeSpan.Zero)
            {
                delay = GetBackoff(attempt, context.Limits);
            }

            await Task.Delay(delay, context.TimeProvider, context.Token).ConfigureAwait(false);
        }
    }

    private static ExportFailureException? FindPolicyFailure(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is ExportFailureException policyFailure)
            {
                return policyFailure;
            }
        }

        return null;
    }

    private static TimeSpan GetBackoff(int attempt, ExportLimits limits) =>
        TimeSpan.FromTicks((long)Math.Min(limits.MaximumRetryDelay.Ticks, limits.RetryDelay.Ticks * (double)(1 << (attempt - 1))));

    private static TimeSpan GetRetryDelay(HttpResponseMessage response, int attempt, ExportContext context)
    {
        var retryAfter = response.Headers.RetryAfter;
        var requested = retryAfter?.Delta ?? (retryAfter?.Date - context.TimeProvider.GetUtcNow()) ?? TimeSpan.Zero;
        return TimeSpan.FromTicks(Math.Clamp(Math.Max(requested.Ticks, GetBackoff(attempt, context.Limits).Ticks), 0, context.Limits.MaximumRetryDelay.Ticks));
    }
}
