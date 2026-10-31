using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CatalogZip.Api;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace CatalogZip.Api.Tests;

public sealed class LifecycleTests
{
    [Fact]
    public async Task Concurrent_matching_replays_are_one_job_and_terminal_replay_precedes_import_expiry()
    {
        using var app = new ApiFixture();
        using var client = await app.SessionAsync();
        var import = await ApiFixture.UploadAsync(client);
        var key = Guid.NewGuid().ToString("D");
        var replies = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => ApiFixture.StartAsync(client, ApiFixture.Selection(import), key)));
        var ids = new List<string>();
        foreach (var reply in replies)
        {
            using (reply)
            {
                Assert.Equal(HttpStatusCode.Accepted, reply.StatusCode);
                ids.Add((await reply.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetString()!);
            }
        }
        Assert.Single(ids.Distinct());
        Assert.Single(await app.JobsAsync());
        await app.TerminalAsync(client, ids[0]);
        Assert.Equal(1, app.Images.Calls);
        using var conflict = await ApiFixture.StartAsync(client, new { importId = "changed", productIds = Array.Empty<string>() }, key);
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        Assert.Contains("IDEMPOTENCY_CONFLICT", await conflict.Content.ReadAsStringAsync());
        // Delete import after completion; the job has its own snapshot and replay mapping.
        using var deleteImport = await client.DeleteAsync("/api/imports/" + import.GetProperty("importId").GetString());
        Assert.Equal(HttpStatusCode.NoContent, deleteImport.StatusCode);
        using var replay = await ApiFixture.StartAsync(client, ApiFixture.Selection(import), key);
        Assert.Equal(HttpStatusCode.Accepted, replay.StatusCode);
        using var download = await client.GetAsync($"/api/exports/{ids[0]}/download");
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        using var deleteJob = await client.DeleteAsync($"/api/exports/{ids[0]}");
        using var hiddenReplay = await ApiFixture.StartAsync(client, ApiFixture.Selection(import), key);
        Assert.Equal(HttpStatusCode.NotFound, hiddenReplay.StatusCode);
        Assert.Single(await app.JobsAsync());
    }

    [Fact]
    public async Task Queue_overflow_is_atomic_and_queued_cancellation_releases_capacity()
    {
        using var app = new ApiFixture { RunWorker = false, ConfigureOptions = o => o.QueueCapacity = 1 };
        using var a = await app.SessionAsync();
        using var b = await app.SessionAsync();
        var ia = await ApiFixture.UploadAsync(a);
        var ib = await ApiFixture.UploadAsync(b);
        var first = await ApiFixture.EnqueueAsync(a, ia);
        var key = Guid.NewGuid().ToString("D");
        using var rejected = await ApiFixture.StartAsync(b, ApiFixture.Selection(ib), key);
        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);
        Assert.Contains("QUEUE_FULL", await rejected.Content.ReadAsStringAsync());
        Assert.Single(await app.JobsAsync());
        using var cancel = await a.PostAsync($"/api/exports/{first}/cancel", null);
        Assert.Equal(HttpStatusCode.NoContent, cancel.StatusCode);
        Assert.Equal("cancelled", (await a.GetFromJsonAsync<JsonElement>($"/api/exports/{first}")).GetProperty("state").GetString());
        using var retry = await ApiFixture.StartAsync(b, ApiFixture.Selection(ib), key);
        Assert.Equal(HttpStatusCode.Accepted, retry.StatusCode);
        Assert.Equal(2, (await app.JobsAsync()).Count);
        Assert.Equal(0, app.Images.Calls);
    }

    [Fact]
    public async Task Running_cancellation_and_delete_never_publish_success()
    {
        using var app = new ApiFixture();
        app.Images.Block = true;
        using var client = await app.SessionAsync();
        var import = await ApiFixture.UploadAsync(client);
        var id = await ApiFixture.EnqueueAsync(client, import);
        app.Clock.Advance(TimeSpan.FromSeconds(1));
        await app.Images.Entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
        using var retained = await client.DeleteAsync("/api/imports/" + import.GetProperty("importId").GetString());
        Assert.Equal(HttpStatusCode.Conflict, retained.StatusCode);
        using var cancel = await client.PostAsync($"/api/exports/{id}/cancel", null);
        Assert.Equal(HttpStatusCode.NoContent, cancel.StatusCode);
        var status = await app.TerminalAsync(client, id);
        Assert.Equal("cancelled", status.GetProperty("state").GetString());
        Assert.Equal(0, status.GetProperty("processed").GetInt32());
        Assert.False(File.Exists(app.Files.Archive(id)));
        using var delete = await client.DeleteAsync($"/api/exports/{id}");
        using var repeat = await client.DeleteAsync($"/api/exports/{id}");
        Assert.Equal(HttpStatusCode.NoContent, repeat.StatusCode);
    }

    [Fact]
    public async Task Running_delete_hides_immediately_and_worker_cleans_after_stopping()
    {
        using var app = new ApiFixture();
        app.Images.Block = true;
        using var client = await app.SessionAsync();
        var id = await ApiFixture.EnqueueAsync(client, await ApiFixture.UploadAsync(client));
        app.Clock.Advance(TimeSpan.FromSeconds(1));
        await app.Images.Entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
        using var delete = await client.DeleteAsync($"/api/exports/{id}");
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        using var status = await client.GetAsync($"/api/exports/{id}");
        Assert.Equal(HttpStatusCode.NotFound, status.StatusCode);
        for (var i = 0; i < 100 && (await app.JobsAsync()).Single().Active; i++) { await Task.Delay(5); }
        var job = Assert.Single(await app.JobsAsync());
        Assert.Equal("cancelled", job.State);
        await app.Lifecycle.CleanupAsync();
        Assert.False(Directory.Exists(app.Files.JobDirectory(id)));
    }

    [Fact]
    public async Task Deadline_in_queue_is_terminal_without_download_and_releases_import()
    {
        using var app = new ApiFixture { RunWorker = false };
        using var client = await app.SessionAsync();
        var import = await ApiFixture.UploadAsync(client);
        var id = await ApiFixture.EnqueueAsync(client, import);
        app.Clock.Advance(TimeSpan.FromMinutes(10));
        await app.Lifecycle.CleanupAsync();
        var job = Assert.Single(await app.JobsAsync());
        Assert.Equal("failed", job.State);
        Assert.Equal("LIMIT_EXCEEDED", job.ErrorCode);
        using var delete = await client.DeleteAsync("/api/imports/" + import.GetProperty("importId").GetString());
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        Assert.Equal(0, app.Images.Calls);
        Assert.False(File.Exists(app.Files.Archive(id)));
    }

    [Fact]
    public async Task Expiry_blocks_access_before_cleanup_and_purges_content_then_metadata()
    {
        using var app = new ApiFixture { ConfigureOptions = o => o.CleanupInterval = TimeSpan.FromDays(30) };
        using var client = await app.SessionAsync();
        var import = await ApiFixture.UploadAsync(client);
        var key = Guid.NewGuid().ToString("D");
        var id = await ApiFixture.EnqueueAsync(client, import, key);
        await app.TerminalAsync(client, id);
        app.Clock.Advance(TimeSpan.FromHours(1) + TimeSpan.FromSeconds(1));
        Assert.True(File.Exists(app.Files.Archive(id)));
        using var download = await client.GetAsync($"/api/exports/{id}/download");
        Assert.Equal(HttpStatusCode.NotFound, download.StatusCode);
        using var replay = await ApiFixture.StartAsync(client, ApiFixture.Selection(import), key);
        Assert.Equal(HttpStatusCode.NotFound, replay.StatusCode);
        await app.Lifecycle.CleanupAsync();
        Assert.False(File.Exists(app.Files.Archive(id)));
        Assert.Null((await app.JobsAsync()).Single().PlanJson);
        Assert.Empty(await app.Lifecycle.LockedAsync(db => db.Imports.ToListAsync()));
        app.Clock.Advance(TimeSpan.FromDays(8));
        await app.Lifecycle.CleanupAsync();
        Assert.Empty(await app.JobsAsync());
        Assert.Empty(await app.Lifecycle.LockedAsync(db => db.Sessions.ToListAsync()));
    }

    [Fact]
    public async Task Open_lease_defers_delete_blocks_new_downloads_and_releases_idempotently()
    {
        using var app = new ApiFixture { ConfigureOptions = o => o.MaxDownloadLeases = 1 };
        using var client = await app.SessionAsync();
        var id = await ApiFixture.EnqueueAsync(client, await ApiFixture.UploadAsync(client));
        await app.TerminalAsync(client, id);
        var job = Assert.Single(await app.JobsAsync());
        var lease = await app.Lifecycle.OpenDownloadAsync(job.SessionId, id);
        using var overLimit = await client.GetAsync($"/api/exports/{id}/download");
        Assert.Equal(HttpStatusCode.TooManyRequests, overLimit.StatusCode);
        using var delete = await client.DeleteAsync($"/api/exports/{id}");
        using var second = await client.GetAsync($"/api/exports/{id}/download");
        Assert.Equal(HttpStatusCode.NotFound, second.StatusCode);
        await app.Lifecycle.CleanupAsync();
        Assert.True(File.Exists(app.Files.Archive(id)));
        using var destination = new MemoryStream();
        await lease.Stream.CopyToAsync(destination);
        Assert.True(destination.Length > 0);
        await lease.DisposeAsync();
        await lease.DisposeAsync();
        await app.Lifecycle.CleanupAsync();
        Assert.False(Directory.Exists(app.Files.JobDirectory(id)));
    }

    [Fact]
    public async Task Startup_recovery_fails_interrupted_resumes_queued_removes_orphans_and_is_repeatable()
    {
        using var app = new ApiFixture { RunWorker = false };
        using var a = await app.SessionAsync();
        using var b = await app.SessionAsync();
        var interrupted = await ApiFixture.EnqueueAsync(a, await ApiFixture.UploadAsync(a));
        var queued = await ApiFixture.EnqueueAsync(b, await ApiFixture.UploadAsync(b));
        await app.Lifecycle.LockedAsync(async db =>
        {
            var job = await db.Jobs.SingleAsync(j => j.Id == interrupted);
            job.State = "packaging";
            await db.SaveChangesAsync();
            return true;
        });
        var orphan = Lifecycle.NewId();
        Directory.CreateDirectory(app.Files.JobDirectory(orphan));
        await File.WriteAllTextAsync(Path.Combine(app.Files.JobDirectory(orphan), "incomplete.tmp"), "incomplete");
        await app.Lifecycle.InitializeAsync();
        await app.Lifecycle.InitializeAsync();
        var rows = await app.JobsAsync();
        Assert.Equal("JOB_INTERRUPTED", rows.Single(j => j.Id == interrupted).ErrorCode);
        Assert.Equal("queued", rows.Single(j => j.Id == queued).State);
        Assert.False(Directory.Exists(app.Files.JobDirectory(orphan)));
        // Run the actual hosted worker on the durable queue after recovery.
        using var worker = new ExportWorker(app.Lifecycle, app.Files, app.Services.GetRequiredService<ApiOptions>(), app.Clock,
            app.Services.GetRequiredService<Core.Downloads.ImageDownloader>(), Microsoft.Extensions.Logging.Abstractions.NullLogger<ExportWorker>.Instance);
        await worker.StartAsync(CancellationToken.None);
        var status = await app.TerminalAsync(b, queued);
        Assert.Equal("completed", status.GetProperty("state").GetString());
        await worker.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task Import_expiry_racing_enqueue_has_no_dangling_snapshot()
    {
        using var app = new ApiFixture { RunWorker = false };
        using var client = await app.SessionAsync();
        var import = await ApiFixture.UploadAsync(client);
        app.Clock.Advance(TimeSpan.FromHours(1));
        var results = await Task.WhenAll(ApiFixture.StartAsync(client, ApiFixture.Selection(import)), CleanupResponse());
        using var response = results[0];
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Empty(await app.JobsAsync());
        async Task<HttpResponseMessage> CleanupResponse() { await app.Lifecycle.CleanupAsync(); return new HttpResponseMessage(HttpStatusCode.NoContent); }
        results[1].Dispose();
    }

    [Fact]
    public async Task Storage_session_job_and_rate_limits_reject_without_extra_rows()
    {
        using var app = new ApiFixture { RunWorker = false, ConfigureOptions = o => { o.StartsPerSessionHour = 1; o.ImportsPerSession = 1; } };
        using var client = await app.SessionAsync();
        var import = await ApiFixture.UploadAsync(client);
        var first = await ApiFixture.EnqueueAsync(client, import);
        using var active = await ApiFixture.StartAsync(client, ApiFixture.Selection(import));
        Assert.Equal(HttpStatusCode.Conflict, active.StatusCode);
        using var cancel = await client.PostAsync($"/api/exports/{first}/cancel", null);
        using var limited = await ApiFixture.StartAsync(client, ApiFixture.Selection(import));
        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.Contains("RATE_LIMITED", await limited.Content.ReadAsStringAsync());
        using var body = new MultipartFormDataContent();
        body.Add(new StringContent(ApiFixture.Csv()), "file", "data.csv");
        using var upload = await client.PostAsync("/api/imports", body);
        Assert.Equal(HttpStatusCode.TooManyRequests, upload.StatusCode);
        Assert.Single(await app.JobsAsync());
    }
}
