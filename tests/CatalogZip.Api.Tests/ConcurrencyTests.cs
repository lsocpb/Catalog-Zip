using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CatalogZip.Api;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CatalogZip.Api.Tests;

public sealed class ConcurrencyTests
{
    [Theory]
    [InlineData("finish")]
    [InlineData("failure")]
    [InlineData("disconnect")]
    [InlineData("timeout")]
    public async Task HTTP_download_lease_survives_delete_and_is_released_on_every_exit(string exit)
    {
        var control = new DownloadControl { Fail = exit == "failure" };
        using var app = new ApiFixture { DownloadControl = control };
        using var client = await app.SessionAsync();
        var id = await ApiFixture.EnqueueAsync(client, await ApiFixture.UploadAsync(client));
        await app.TerminalAsync(client, id);
        using var cancellation = new CancellationTokenSource();
        var download = client.GetAsync($"/api/exports/{id}/download", cancellation.Token);
        await control.Entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
        using var delete = await client.DeleteAsync($"/api/exports/{id}");
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        await app.Lifecycle.CleanupAsync();
        Assert.True(File.Exists(app.Files.Archive(id)));
        if (exit == "disconnect") { await cancellation.CancelAsync(); }
        else if (exit == "timeout")
        {
            app.Clock.Advance(TimeSpan.FromMinutes(5));
            Assert.True(control.WriteToken.IsCancellationRequested, "Response write must receive the timeout token");
        }
        else { control.Release.SetResult(); }
        try
        {
            using var response = await download.WaitAsync(TimeSpan.FromSeconds(10));
            if (exit == "finish")
            {
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                Assert.True((await response.Content.ReadAsByteArrayAsync()).Length > 0);
            }
            else { Assert.NotEqual(HttpStatusCode.OK, response.StatusCode); }
        }
        catch (Exception exception) when (exit != "finish" && exception is OperationCanceledException or HttpRequestException or IOException) { }
        for (var i = 0; i < 100 && File.Exists(app.Files.Archive(id)); i++)
        {
            await app.Lifecycle.CleanupAsync();
            await Task.Delay(5);
        }
        Assert.False(Directory.Exists(app.Files.JobDirectory(id)));
    }

    [Fact]
    public async Task Expired_import_is_retained_by_active_job_then_removed_without_breaking_job()
    {
        using var app = new ApiFixture { ConfigureOptions = o => o.ImportLifetime = TimeSpan.FromSeconds(1) };
        app.Images.Block = true;
        using var client = await app.SessionAsync();
        var import = await ApiFixture.UploadAsync(client);
        var id = await ApiFixture.EnqueueAsync(client, import);
        app.Clock.Advance(TimeSpan.FromSeconds(2));
        await app.Images.Entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
        await app.Lifecycle.CleanupAsync();
        Assert.Single(await app.Lifecycle.LockedAsync(db => db.Imports.ToListAsync()));
        app.Images.Release.SetResult();
        Assert.Equal("completed", (await app.TerminalAsync(client, id)).GetProperty("state").GetString());
        await app.Lifecycle.CleanupAsync();
        Assert.Empty(await app.Lifecycle.LockedAsync(db => db.Imports.ToListAsync()));
        using var download = await client.GetAsync($"/api/exports/{id}/download");
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
    }

    [Fact]
    public async Task Restart_reopens_real_SQLite_and_resolves_running_and_overdue_queued_jobs()
    {
        var original = new ApiFixture { RunWorker = false, KeepRoot = true };
        var root = original.Root;
        try
        {
            using var a = await original.SessionAsync();
            using var b = await original.SessionAsync();
            var running = await ApiFixture.EnqueueAsync(a, await ApiFixture.UploadAsync(a));
            var overdue = await ApiFixture.EnqueueAsync(b, await ApiFixture.UploadAsync(b));
            await original.Lifecycle.LockedAsync(async db =>
            {
                (await db.Jobs.SingleAsync(j => j.Id == running)).State = "downloading";
                await db.SaveChangesAsync();
                return true;
            });
            Directory.CreateDirectory(original.Files.JobDirectory(running));
            await File.WriteAllTextAsync(Path.Combine(original.Files.JobDirectory(running), "partial.tmp"), "unfinished");
            original.Dispose();
            using var restarted = new ApiFixture { ExistingRoot = root, RunWorker = false };
            restarted.Clock.Advance(TimeSpan.FromMinutes(11));
            using var client = await restarted.SessionAsync();
            await restarted.Lifecycle.CleanupAsync();
            var rows = await restarted.JobsAsync();
            Assert.Equal("JOB_INTERRUPTED", rows.Single(j => j.Id == running).ErrorCode);
            Assert.Equal("LIMIT_EXCEEDED", rows.Single(j => j.Id == overdue).ErrorCode);
            Assert.All(rows, j => Assert.False(j.Active));
            Assert.False(Directory.Exists(restarted.Files.JobDirectory(running)));
            Assert.Equal(0, restarted.Images.Calls);
        }
        finally
        {
            original.Dispose();
            if (Directory.Exists(root)) { Directory.Delete(root, true); }
        }
    }

    [Fact]
    public async Task Host_stop_cancels_active_download_and_persists_interrupted_outcome()
    {
        using var app = new ApiFixture { KeepRoot = true };
        app.Images.Block = true;
        using var client = await app.SessionAsync();
        var id = await ApiFixture.EnqueueAsync(client, await ApiFixture.UploadAsync(client));
        app.Clock.Advance(TimeSpan.FromSeconds(1));
        await app.Images.Entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
        var worker = app.Services.GetServices<Microsoft.Extensions.Hosting.IHostedService>().OfType<ExportWorker>().Single();
        using var bootstrap = await client.GetAsync("/api/session");
        var sessionCookie = Assert.Single(bootstrap.Headers.GetValues("Set-Cookie")).Split(';')[0];
        var root = app.Files.Root;
        await worker.StopAsync(CancellationToken.None);
        app.Dispose();
        try
        {
            using var restarted = new ApiFixture { ExistingRoot = root, RunWorker = false };
            using var newSession = await restarted.SessionAsync();
            var job = (await restarted.JobsAsync()).Single(j => j.Id == id);
            Assert.Equal("failed", job.State);
            Assert.Equal("JOB_INTERRUPTED", job.ErrorCode);
            Assert.False(File.Exists(restarted.Files.Archive(id)));
            using var resumed = restarted.CreateClient(new() { BaseAddress = new Uri("https://localhost"), HandleCookies = false });
            resumed.DefaultRequestHeaders.Add("Cookie", sessionCookie);
            var status = await resumed.GetFromJsonAsync<JsonElement>($"/api/exports/{id}");
            Assert.Equal("failed", status.GetProperty("state").GetString());
            Assert.Equal("JOB_INTERRUPTED", status.GetProperty("errorCode").GetString());
            Assert.False(status.GetProperty("downloadAvailable").GetBoolean());
            var summary = status.GetProperty("summary");
            Assert.Equal("failed", summary.GetProperty("outcome").GetString());
            Assert.Equal("JOB_INTERRUPTED", summary.GetProperty("errorCode").GetString());
            Assert.Equal(0, summary.GetProperty("archiveImageCount").GetInt32());
        }
        finally { Directory.Delete(root, true); }
    }
}
