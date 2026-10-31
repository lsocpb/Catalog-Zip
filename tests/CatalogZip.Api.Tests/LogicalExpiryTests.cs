using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CatalogZip.Api;
using Microsoft.Extensions.DependencyInjection;

namespace CatalogZip.Api.Tests;

public sealed class LogicalExpiryTests
{
    [Fact]
    public async Task Released_reservation_does_not_discount_files_still_on_disk()
    {
        using var app = new ApiFixture { RunWorker = false };
        using var client = await app.SessionAsync();
        var import = await ApiFixture.UploadAsync(client);
        var oldId = await ApiFixture.EnqueueAsync(client, import);
        var old = (await app.JobsAsync()).Single();
        var residual = Path.Combine(app.Files.Workspace(oldId).FullName, "residual.part");
        await File.WriteAllBytesAsync(residual, new byte[2 * 1024 * 1024]);
        var options = app.Services.GetRequiredService<ApiOptions>();
        options.StorageBudgetBytes = app.Files.UsedBytes() + old.ReservedBytes - 512 * 1024;
        app.Clock.Advance(TimeSpan.FromMinutes(10));
        var key = Guid.NewGuid().ToString("D");
        using var rejected = await ApiFixture.StartAsync(client, ApiFixture.Selection(import), key);
        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);
        Assert.Contains("STORAGE_LIMIT", await rejected.Content.ReadAsStringAsync());
        Assert.Equal(0, (await app.JobsAsync()).Single().ReservedBytes);
        Assert.True(File.Exists(residual));
        File.Delete(residual);
        using var accepted = await ApiFixture.StartAsync(client, ApiFixture.Selection(import), key);
        Assert.Equal(HttpStatusCode.Accepted, accepted.StatusCode);
    }

    [Fact]
    public async Task Running_worker_retains_import_and_reservation_until_completion_even_after_deadline()
    {
        using var app = new ApiFixture { RunWorker = false, ConfigureOptions = o => o.ImportLifetime = TimeSpan.FromSeconds(1) };
        using var client = await app.SessionAsync();
        var import = await ApiFixture.UploadAsync(client);
        await ApiFixture.EnqueueAsync(client, import);
        using var cancellation = new CancellationTokenSource();
        var claimed = await app.Lifecycle.ClaimAsync(cancellation);
        app.Clock.Advance(TimeSpan.FromMinutes(10));
        using var deletion = await client.DeleteAsync("/api/imports/" + import.GetProperty("importId").GetString());
        Assert.Equal(HttpStatusCode.Conflict, deletion.StatusCode);
        var row = (await app.JobsAsync()).Single();
        Assert.True(row.Active);
        Assert.Equal(claimed!.ReservedBytes, row.ReservedBytes);
        Assert.True(row.ReservedBytes > 0);
    }
    [Fact]
    public async Task Expired_session_does_not_consume_bootstrap_capacity()
    {
        using var app = new ApiFixture { RunWorker = false, ConfigureOptions = o => { o.MaxSessions = 1; o.SessionLifetime = TimeSpan.FromSeconds(1); } };
        using var old = await app.SessionAsync();
        app.Clock.Advance(TimeSpan.FromSeconds(1));
        using var replacement = await app.SessionAsync();
        using var oldAccess = await old.GetAsync("/api/imports/unknown");
        Assert.Equal(HttpStatusCode.Unauthorized, oldAccess.StatusCode);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Expired_import_does_not_consume_session_or_global_capacity(bool global)
    {
        using var app = new ApiFixture { RunWorker = false, ConfigureOptions = o => { o.ImportsPerSession = 1; if (global) { o.MaxImports = 1; } } };
        using var a = await app.SessionAsync();
        using var b = await app.SessionAsync();
        var first = await ApiFixture.UploadAsync(a);
        app.Clock.Advance(TimeSpan.FromHours(1));
        await ApiFixture.UploadAsync(global ? b : a);
        using var expired = await a.GetAsync("/api/imports/" + first.GetProperty("importId").GetString());
        Assert.Equal(HttpStatusCode.NotFound, expired.StatusCode);
    }

    [Fact]
    public async Task Queue_deadline_is_persisted_on_status_and_releases_active_job_and_import_retention()
    {
        using var app = new ApiFixture { RunWorker = false };
        using var client = await app.SessionAsync();
        var import = await ApiFixture.UploadAsync(client);
        var id = await ApiFixture.EnqueueAsync(client, import);
        app.Clock.Advance(TimeSpan.FromMinutes(10));
        var status = await client.GetFromJsonAsync<JsonElement>($"/api/exports/{id}");
        Assert.Equal("failed", status.GetProperty("state").GetString());
        Assert.Equal("LIMIT_EXCEEDED", status.GetProperty("errorCode").GetString());
        Assert.Equal("failed", status.GetProperty("summary").GetProperty("outcome").GetString());
        var row = (await app.JobsAsync()).Single();
        Assert.Equal("failed", row.State);
        Assert.Equal(0, row.ReservedBytes);
        await ApiFixture.EnqueueAsync(client, import);
        Assert.Equal(0, app.Images.Calls);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Queue_deadline_releases_capacity_and_import_delete_without_cleanup(bool deleteFirst)
    {
        using var app = new ApiFixture { RunWorker = false, ConfigureOptions = o => o.QueueCapacity = 1 };
        using var a = await app.SessionAsync();
        using var b = await app.SessionAsync();
        var oldImport = await ApiFixture.UploadAsync(a);
        var oldId = await ApiFixture.EnqueueAsync(a, oldImport);
        var nextImport = await ApiFixture.UploadAsync(b);
        app.Clock.Advance(TimeSpan.FromMinutes(10));
        if (deleteFirst)
        {
            using var remove = await a.DeleteAsync("/api/imports/" + oldImport.GetProperty("importId").GetString());
            Assert.Equal(HttpStatusCode.NoContent, remove.StatusCode);
        }
        var next = await ApiFixture.EnqueueAsync(b, nextImport);
        var rows = await app.JobsAsync();
        Assert.Equal("failed", rows.Single(j => j.Id == oldId).State);
        Assert.Equal("queued", rows.Single(j => j.Id == next).State);
    }

    [Fact]
    public async Task Concurrent_requests_at_deadline_resolve_once_without_double_reservation_release()
    {
        using var app = new ApiFixture { RunWorker = false, ConfigureOptions = o => o.QueueCapacity = 1 };
        using var client = await app.SessionAsync();
        var import = await ApiFixture.UploadAsync(client);
        var id = await ApiFixture.EnqueueAsync(client, import);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var key = Guid.NewGuid().ToString("D");
        var nextRequests = Enumerable.Range(0, 4).Select(async _ =>
        {
            await release.Task;
            return await ApiFixture.EnqueueAsync(client, import, key);
        }).ToArray();
        var statusRequest = Task.Run(async () => { await release.Task; return await client.GetFromJsonAsync<JsonElement>($"/api/exports/{id}"); });
        app.Clock.Advance(TimeSpan.FromMinutes(10));
        release.SetResult();
        // Observe every in-flight request even when one assertion fails, so
        // fixture disposal cannot race a still-running status request.
        await Task.WhenAll(nextRequests.Cast<Task>().Append(statusRequest));
        var next = await Task.WhenAll(nextRequests);
        Assert.Single(next.Distinct());
        Assert.Equal("failed", (await statusRequest).GetProperty("state").GetString());
        var old = (await app.JobsAsync()).Single(j => j.Id == id);
        var finished = old.Finished;
        Assert.Equal(0, old.ReservedBytes);
        using var again = await client.GetAsync($"/api/exports/{id}");
        Assert.Equal(finished, (await app.JobsAsync()).Single(j => j.Id == id).Finished);
        Assert.Equal(2, (await app.JobsAsync()).Count);
    }
}
