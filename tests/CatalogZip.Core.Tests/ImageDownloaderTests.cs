using System.Net;
using System.Security.Cryptography;
using CatalogZip.Core.Downloads;
using CatalogZip.Core.Export;
using static CatalogZip.Core.Tests.DownloadTestSupport;

namespace CatalogZip.Core.Tests;

public sealed class ImageDownloaderTests
{
    [Fact]
    public async Task Ordinary_stream_failure_counts_once()
    {
        using var directory = new TestDirectory();
        using var handler = new ResponseHandler((_, _) =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new ChunkStream(Png, failAtEnd: true)) };
            response.Content.Headers.ContentType = new("image/png");
            return Task.FromResult(response);
        });
        using var client = Client(handler);
        using var context = new ExportContext(Limits with { MaximumAttempts = 1 });
        var result = Assert.Single(await new ImageDownloader(client).DownloadAsync([Source()], directory.Path, context));
        Assert.Equal("DOWNLOAD_FAILED", result.ErrorCode);
        Assert.Equal(1, context.ProcessedSources);
        Assert.Equal(1, context.FailureCounts["DOWNLOAD_FAILED"]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Interrupted_stream_exception_is_not_counted_as_source_failure(bool budgetStop)
    {
        using var directory = new TestDirectory();
        using var cancellation = new CancellationTokenSource();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var handler = new ResponseHandler(async (request, _) =>
        {
            Stream stream;
            if (request.RequestUri!.AbsolutePath.EndsWith("/a", StringComparison.Ordinal))
            {
                stream = new StopExceptionStream(entered, release);
            }
            else
            {
                await entered.Task;
                stream = new ChunkStream(Png);
            }
            var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(stream) };
            response.Content.Headers.ContentType = new("image/png");
            return response;
        });
        using var client = Client(handler);
        using var context = new ExportContext(Limits with { MaximumAttempts = 1, MaximumResponseBytes = 10 }, cancellationToken: cancellation.Token);
        var running = new ImageDownloader(client).DownloadAsync(budgetStop ? [Source("a"), Source("b")] : [Source("a")], directory.Path, context);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        if (budgetStop)
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, context.Token).ContinueWith(_ => { }, TaskScheduler.Default).WaitAsync(TimeSpan.FromSeconds(5));
        }
        else { cancellation.Cancel(); }
        release.SetResult();
        if (budgetStop) { Assert.Equal("LIMIT_EXCEEDED", (await Assert.ThrowsAsync<ExportFailureException>(() => running)).Code); }
        else { await Assert.ThrowsAnyAsync<OperationCanceledException>(() => running); }
        Assert.Equal(0, context.ProcessedSources);
        Assert.Empty(context.FailureCounts);
    }

    private sealed class StopExceptionStream(TaskCompletionSource entered, TaskCompletionSource release) : Stream
    {
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            entered.TrySetResult();
            await release.Task;
            throw new IOException("Controlled interruption");
        }
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override void Flush() => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    [Theory]
    [InlineData(302, "image/png", "REDIRECT_BLOCKED", 1, false)]
    [InlineData(404, "image/png", "HTTP_ERROR", 1, true)]
    [InlineData(503, "image/png", "HTTP_ERROR", 3, true)]
    [InlineData(200, "video/mp4", "INVALID_IMAGE_TYPE", 1, false)]
    public async Task Rejected_headers_never_read_body_or_create_attempt(int status, string type, string expected, int attempts, bool throws)
    {
        using var directory = new TestDirectory();
        var streams = new List<ObservedStream>();
        using var handler = new ResponseHandler((_, _) =>
        {
            var stream = new ObservedStream(throws);
            streams.Add(stream);
            var response = new HttpResponseMessage((HttpStatusCode)status) { Content = new StreamContent(stream) };
            response.Content.Headers.ContentType = new(type);
            return Task.FromResult(response);
        });
        using var client = Client(handler);
        using var context = new ExportContext(Limits with { MaximumImageBytes = 16 });
        var result = Assert.Single(await new ImageDownloader(client).DownloadAsync([Source()], directory.Path, context));
        Assert.Equal(expected, result.ErrorCode);
        Assert.Equal(attempts, handler.Requests);
        Assert.All(streams, stream => { Assert.Equal(0, stream.Reads); Assert.True(stream.Disposed); });
        Assert.Equal(0, context.ReceivedBytes);
        Assert.Empty(Directory.GetFiles(directory.Path));
    }

    private sealed class ObservedStream(bool throws) : Stream
    {
        public int Reads { get; private set; }
        public bool Disposed { get; private set; }
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            Reads++;
            if (throws) { throw new IOException("Unexpected read"); }
            buffer.Span.Fill(42);
            return ValueTask.FromResult(buffer.Length);
        }
        protected override void Dispose(bool disposing) { Disposed = true; base.Dispose(disposing); }
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override void Flush() => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    [Theory]
    [InlineData("jpeg", ".jpg")]
    [InlineData("png", ".png")]
    [InlineData("webp", ".webp")]
    public async Task Supported_bytes_are_streamed_unchanged_with_content_extension_and_hash(string type, string extension)
    {
        var bytes = type == "jpeg" ? Jpeg : type == "png" ? Png : Webp;
        using var directory = new TestDirectory();
        using var handler = new ResponseHandler((request, _) =>
        {
            Assert.Equal(Source().Url, request.RequestUri!.OriginalString);
            Assert.Empty(request.Headers);
            return Task.FromResult(Response(bytes, "image/" + type));
        });
        using var client = Client(handler);
        using var context = new ExportContext(Limits);
        var result = Assert.Single(await new ImageDownloader(client).DownloadAsync([Source()], directory.Path, context));
        Assert.True(result.Succeeded);
        Assert.Equal(extension, result.Extension);
        Assert.Equal(bytes, await File.ReadAllBytesAsync(result.FilePath!));
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(bytes)), result.Sha256);
        Assert.Equal(bytes.Length, result.Bytes);
        Assert.Equal(bytes.Length, context.ReceivedBytes);
    }

    [Theory]
    [InlineData("html", "image/jpeg")]
    [InlineData("empty", "image/png")]
    [InlineData("short", "image/webp")]
    [InlineData("jpeg_header", "image/jpeg")]
    [InlineData("png_header", "image/png")]
    [InlineData("webp_header", "image/webp")]
    [InlineData("png", "image/jpeg")]
    [InlineData("png", "text/html")]
    [InlineData("svg", "image/svg+xml")]
    public async Task Invalid_contents_fail_once_and_leave_no_attempt_file(string content, string type)
    {
        var bytes = content switch
        {
            "html" => "<html>bad</html>"u8.ToArray(),
            "empty" => [],
            "short" => "RIFF"u8.ToArray(),
            "jpeg_header" => Jpeg[..4],
            "png_header" => Png[..8],
            "webp_header" => Webp[..16],
            "svg" => "<svg/>"u8.ToArray(),
            _ => Png
        };
        using var directory = new TestDirectory();
        using var handler = new ResponseHandler((_, _) => Task.FromResult(Response(bytes, type)));
        using var client = Client(handler);
        using var context = new ExportContext(Limits);
        var result = Assert.Single(await new ImageDownloader(client).DownloadAsync([Source()], directory.Path, context));
        Assert.Equal("INVALID_IMAGE_TYPE", result.ErrorCode);
        Assert.Equal(1, handler.Requests);
        Assert.Empty(Directory.GetFiles(directory.Path));
    }

    [Theory]
    [InlineData(404, 1, "HTTP_ERROR")]
    [InlineData(403, 1, "HTTP_ERROR")]
    [InlineData(206, 1, "HTTP_ERROR")]
    [InlineData(301, 1, "REDIRECT_BLOCKED")]
    [InlineData(429, 3, "HTTP_ERROR")]
    [InlineData(500, 3, "HTTP_ERROR")]
    [InlineData(502, 3, "HTTP_ERROR")]
    [InlineData(503, 3, "HTTP_ERROR")]
    [InlineData(504, 3, "HTTP_ERROR")]
    [InlineData(501, 1, "HTTP_ERROR")]
    public async Task Status_policy_caps_retries_without_reading_error_bodies(int status, int attempts, string code)
    {
        using var directory = new TestDirectory();
        using var handler = new ResponseHandler((_, _) => Task.FromResult(Response(Png, status: (HttpStatusCode)status)));
        using var client = Client(handler);
        using var context = new ExportContext(Limits);
        var result = Assert.Single(await new ImageDownloader(client).DownloadAsync([Source()], directory.Path, context));
        Assert.Equal(code, result.ErrorCode);
        Assert.Equal(attempts, handler.Requests);
        Assert.Equal(0, context.ReceivedBytes);
        Assert.Empty(Directory.GetFiles(directory.Path));
    }

    [Theory]
    [InlineData(404, "image/png", "HTTP_ERROR")]
    [InlineData(302, "image/png", "REDIRECT_BLOCKED")]
    [InlineData(200, "text/html", "INVALID_IMAGE_TYPE")]
    public async Task Terminal_response_is_not_retried_even_if_its_body_stream_fails(int status, string type, string expectedCode)
    {
        using var directory = new TestDirectory();
        using var handler = new ResponseHandler((_, _) =>
        {
            var response = new HttpResponseMessage((HttpStatusCode)status) { Content = new StreamContent(new ChunkStream(Png, failAtEnd: true)) };
            response.Content.Headers.ContentType = new(type);
            return Task.FromResult(response);
        });
        using var client = Client(handler);
        using var context = new ExportContext(Limits);
        var result = Assert.Single(await new ImageDownloader(client).DownloadAsync([Source()], directory.Path, context));
        Assert.Equal(expectedCode, result.ErrorCode);
        Assert.Equal(1, handler.Requests);
        Assert.Empty(Directory.GetFiles(directory.Path));
    }

    [Fact]
    public async Task Detected_HTML_signature_is_not_retried_on_later_transport_failure()
    {
        using var directory = new TestDirectory();
        using var handler = new ResponseHandler((_, _) =>
        {
            var html = System.Text.Encoding.UTF8.GetBytes("<html>" + new string('a', 100) + "</html>");
            var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new ChunkStream(html, failAtEnd: true)) };
            response.Content.Headers.ContentType = new("image/png");
            return Task.FromResult(response);
        });
        using var client = Client(handler);
        using var context = new ExportContext(Limits);
        var result = Assert.Single(await new ImageDownloader(client).DownloadAsync([Source()], directory.Path, context));
        Assert.Equal("INVALID_IMAGE_TYPE", result.ErrorCode);
        Assert.Equal(1, handler.Requests);
        Assert.Empty(Directory.GetFiles(directory.Path));
    }

    [Fact]
    public async Task Attempt_timeouts_have_at_most_three_attempts()
    {
        using var directory = new TestDirectory();
        using var handler = new ResponseHandler((_, _) => throw new TaskCanceledException("Controlled attempt timeout."));
        using var client = Client(handler);
        using var context = new ExportContext(Limits);
        var result = Assert.Single(await new ImageDownloader(client).DownloadAsync([Source()], directory.Path, context));
        Assert.Equal("DOWNLOAD_TIMEOUT", result.ErrorCode);
        Assert.Equal(3, handler.Requests);
        Assert.Empty(Directory.GetFiles(directory.Path));
    }

    [Fact]
    public async Task Failed_stream_attempts_count_towards_budget_and_successful_retry_is_unchanged()
    {
        using var directory = new TestDirectory();
        var attempts = 0;
        using var handler = new ResponseHandler((_, _) =>
        {
            var response = ++attempts < 3
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new ChunkStream(Png, failAtEnd: true)) }
                : Response(Png);
            response.Content.Headers.ContentType = new("image/png");
            return Task.FromResult(response);
        });
        using var client = Client(handler);
        using var context = new ExportContext(Limits);
        var result = Assert.Single(await new ImageDownloader(client).DownloadAsync([Source()], directory.Path, context));
        Assert.True(result.Succeeded);
        Assert.Equal(3, result.Attempts);
        Assert.Equal(3 * Png.Length, context.ReceivedBytes);
        Assert.Single(Directory.GetFiles(directory.Path));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(1L)]
    [InlineData(999999L)]
    public async Task Actual_read_limit_cannot_be_bypassed_by_content_length(long? length)
    {
        using var directory = new TestDirectory();
        using var handler = new ResponseHandler((_, _) => Task.FromResult(Response(Png, length: length)));
        using var client = Client(handler);
        using var context = new ExportContext(Limits with { MaximumImageBytes = 10 });
        var result = Assert.Single(await new ImageDownloader(client).DownloadAsync([Source()], directory.Path, context));
        Assert.Equal("IMAGE_TOO_LARGE", result.ErrorCode);
        Assert.Equal(1, handler.Requests);
        Assert.Equal(14, context.ReceivedBytes);
        Assert.Empty(Directory.GetFiles(directory.Path));
    }

    [Fact]
    public async Task Aggregate_limit_includes_previous_attempts_and_stops_job()
    {
        using var directory = new TestDirectory();
        using var handler = new ResponseHandler((_, _) =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new ChunkStream(Png, failAtEnd: true)) };
            response.Content.Headers.ContentType = new("image/png");
            return Task.FromResult(response);
        });
        using var client = Client(handler);
        using var context = new ExportContext(Limits with { MaximumResponseBytes = Png.Length + 10 });
        await Assert.ThrowsAsync<ExportFailureException>(async () => await new ImageDownloader(client).DownloadAsync([Source()], directory.Path, context));
        Assert.Equal("LIMIT_EXCEEDED", Assert.Throws<ExportFailureException>(context.ThrowIfStopped).Code);
        Assert.Equal(2, handler.Requests);
        Assert.True(context.ReceivedBytes > Png.Length + 10);
        Assert.Empty(Directory.GetFiles(directory.Path));
    }

    [Fact]
    public async Task Caller_cancellation_cleans_open_attempt()
    {
        using var directory = new TestDirectory();
        using var cancellation = new CancellationTokenSource();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var handler = new ResponseHandler((_, _) =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new BlockingStream(entered)) };
            response.Content.Headers.ContentType = new("image/png");
            return Task.FromResult(response);
        });
        using var client = Client(handler);
        using var context = new ExportContext(Limits, cancellationToken: cancellation.Token);
        var running = new ImageDownloader(client).DownloadAsync([Source()], directory.Path, context);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => running);
        Assert.Empty(Directory.GetFiles(directory.Path));
        Assert.Equal(1, handler.Requests);
    }

    [Fact]
    public async Task Attempt_timeout_is_distinct_from_global_deadline_and_cleanup_is_observable()
    {
        using var directory = new TestDirectory();
        var time = new TestTimeProvider();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var handler = new ResponseHandler((_, _) =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new BlockingStream(entered)) };
            response.Content.Headers.ContentType = new("image/png");
            return Task.FromResult(response);
        });
        using var client = Client(handler);
        using var context = new ExportContext(Limits with { MaximumAttempts = 1 }, time);
        var running = new ImageDownloader(client).DownloadAsync([Source()], directory.Path, context);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        time.Advance(TimeSpan.FromSeconds(31));
        var result = Assert.Single(await running);
        Assert.Equal("DOWNLOAD_TIMEOUT", result.ErrorCode);
        Assert.Empty(Directory.GetFiles(directory.Path));
    }

    [Fact]
    public async Task Retry_after_is_capped_and_global_deadline_cancels_backoff()
    {
        using var directory = new TestDirectory();
        var time = new TestTimeProvider();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var handler = new ResponseHandler((_, _) =>
        {
            entered.TrySetResult();
            var response = Response(Png, status: HttpStatusCode.TooManyRequests);
            response.Headers.RetryAfter = new(TimeSpan.FromHours(1));
            return Task.FromResult(response);
        });
        using var client = Client(handler);
        using var context = new ExportContext(Limits with { MaximumDuration = TimeSpan.FromSeconds(5), MaximumRetryDelay = TimeSpan.FromSeconds(10) }, time);
        var running = new ImageDownloader(client).DownloadAsync([Source()], directory.Path, context);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        time.Advance(TimeSpan.FromSeconds(6));
        await Assert.ThrowsAsync<ExportFailureException>(async () => await running);
        Assert.Equal("LIMIT_EXCEEDED", Assert.Throws<ExportFailureException>(context.ThrowIfStopped).Code);
        Assert.Equal(1, handler.Requests);
        Assert.Empty(Directory.GetFiles(directory.Path));
    }

    [Fact]
    public async Task Cleanup_failure_retains_original_failure_and_prevents_retry()
    {
        using var directory = new TestDirectory();
        using var handler = new ResponseHandler((_, _) => Task.FromResult(Response(Png, status: HttpStatusCode.ServiceUnavailable)));
        using var client = Client(handler);
        using var context = new ExportContext(Limits);
        var downloader = new ImageDownloader(client, path => { File.Delete(path); return "CLEANUP_FAILED"; });
        var result = Assert.Single(await downloader.DownloadAsync([Source()], directory.Path, context));
        Assert.Equal("HTTP_ERROR", result.ErrorCode);
        Assert.Equal("CLEANUP_FAILED", Assert.Single(result.CleanupErrors));
        Assert.Equal("CLEANUP_FAILED", Assert.Single(context.CleanupErrors));
        Assert.Equal(1, handler.Requests);
    }

    [Theory]
    [InlineData("http://cdn.shopify.com/a")]
    [InlineData("https://cdn.shopify.com:444/a")]
    [InlineData("https://cdn.shopify.com.evil.test/a")]
    [InlineData("https://localhost/a")]
    [InlineData("https://user:secret@cdn.shopify.com/a")]
    [InlineData("https://@cdn.shopify.com/a")]
    [InlineData("https://cdn.shopify.com/a#")]
    [InlineData("not-a-url")]
    public async Task Untrusted_sources_are_revalidated_before_transport_even_if_plan_claims_allowed(string url)
    {
        using var directory = new TestDirectory();
        using var handler = new ResponseHandler((_, _) => throw new InvalidOperationException("Transport must not be reached."));
        using var client = Client(handler);
        using var context = new ExportContext(Limits);
        var result = Assert.Single(await new ImageDownloader(client).DownloadAsync([Source() with { Url = url }], directory.Path, context));
        Assert.False(result.Succeeded);
        Assert.Equal(0, result.Attempts);
        Assert.Equal(0, handler.Requests);
        Assert.Empty(Directory.GetFiles(directory.Path));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Retry_after_delta_or_date_is_honored_up_to_configured_cap(bool date)
    {
        using var directory = new TestDirectory();
        var time = new TestTimeProvider();
        var waiting = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        time.TimerCreated = duration => { if (duration == TimeSpan.FromSeconds(10)) { waiting.TrySetResult(); } };
        var attempt = 0;
        using var handler = new ResponseHandler((_, _) =>
        {
            var response = Response(Png, status: ++attempt == 1 ? HttpStatusCode.TooManyRequests : HttpStatusCode.OK);
            response.Headers.RetryAfter = date ? new(time.GetUtcNow().AddHours(1)) : new(TimeSpan.FromHours(1));
            return Task.FromResult(response);
        });
        using var client = Client(handler);
        using var context = new ExportContext(Limits with { MaximumRetryDelay = TimeSpan.FromSeconds(10) }, time);
        var running = new ImageDownloader(client).DownloadAsync([Source()], directory.Path, context);
        await waiting.Task.WaitAsync(TimeSpan.FromSeconds(5));
        time.Advance(TimeSpan.FromSeconds(9));
        Assert.Equal(1, handler.Requests);
        time.Advance(TimeSpan.FromSeconds(1));
        Assert.True(Assert.Single(await running).Succeeded);
        Assert.Equal(2, handler.Requests);
    }

    [Fact]
    public async Task Concurrent_image_bodies_cannot_bypass_shared_budget()
    {
        using var directory = new TestDirectory();
        var both = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var requests = 0;
        using var handler = new ResponseHandler(async (_, token) =>
        {
            if (Interlocked.Increment(ref requests) == 2) { both.TrySetResult(); }
            await both.Task.WaitAsync(token);
            return Response(Png);
        });
        using var client = Client(handler);
        using var context = new ExportContext(Limits with { MaximumResponseBytes = Png.Length, MaximumAttempts = 1 });
        await Assert.ThrowsAsync<ExportFailureException>(async () => await new ImageDownloader(client).DownloadAsync([Source("a"), Source("b")], directory.Path, context));
        Assert.True(context.ReceivedBytes > Png.Length);
    }

    [Fact]
    public async Task At_most_two_sources_are_active_and_results_keep_input_order()
    {
        using var directory = new TestDirectory();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var active = 0;
        var peak = 0;
        var stateLock = new object();
        using var handler = new ResponseHandler((_, _) =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StreamContent(new GatedReadStream(new ChunkStream(Png), async token =>
                {
                    lock (stateLock)
                    {
                        active++;
                        peak = Math.Max(peak, active);
                        if (active == 2) { entered.TrySetResult(); }
                    }

                    await release.Task.WaitAsync(token);
                }, () => { lock (stateLock) { active--; } })),
            };
            response.Content.Headers.ContentType = new("image/png");
            return Task.FromResult(response);
        });
        using var client = Client(handler);
        using var context = new ExportContext(Limits);
        var sources = Enumerable.Range(0, 8).Select(index => Source("image" + index)).ToArray();
        var running = new ImageDownloader(client).DownloadAsync(sources, directory.Path, context);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(2, handler.Requests);
        release.SetResult();
        var results = await running;
        Assert.Equal(2, peak);
        Assert.Equal(0, active);
        Assert.Equal(sources.Select(source => source.Id), results.Select(result => result.SourceId));
        Assert.All(results, result => Assert.True(result.Succeeded));
    }
}
