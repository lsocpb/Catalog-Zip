using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CatalogZip.Api;

namespace CatalogZip.Api.Tests;

public sealed class AdmissionTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Global_and_IP_rate_limits_apply_across_sessions(bool global)
    {
        using var app = new ApiFixture { RunWorker = false, ConfigureOptions = o => { if (global) { o.StartsGlobalHour = 1; } else { o.StartsPerIpHour = 1; } } };
        using var a = await app.SessionAsync();
        using var b = await app.SessionAsync();
        var id = await ApiFixture.EnqueueAsync(a, await ApiFixture.UploadAsync(a));
        using var cancel = await a.PostAsync($"/api/exports/{id}/cancel", null);
        using var limited = await ApiFixture.StartAsync(b, ApiFixture.Selection(await ApiFixture.UploadAsync(b)));
        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.Contains("RATE_LIMITED", await limited.Content.ReadAsStringAsync());
        Assert.Single(await app.JobsAsync());
    }

    [Fact]
    public async Task Storage_reservation_rejects_before_queue_row_or_files_exist()
    {
        using var app = new ApiFixture { RunWorker = false, ConfigureOptions = o => o.StorageBudgetBytes = o.JobReservation };
        using var client = await app.SessionAsync();
        using var rejected = await ApiFixture.StartAsync(client, ApiFixture.Selection(await ApiFixture.UploadAsync(client)));
        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);
        Assert.Contains("STORAGE_LIMIT", await rejected.Content.ReadAsStringAsync());
        Assert.Empty(await app.JobsAsync());
        Assert.Empty(app.Files.JobDirectories());
    }

    [Fact]
    public async Task Transient_cleanup_failure_retries_and_missing_files_do_not_stall_it()
    {
        using var app = new ApiFixture();
        using var client = await app.SessionAsync();
        var id = await ApiFixture.EnqueueAsync(client, await ApiFixture.UploadAsync(client));
        await app.TerminalAsync(client, id);
        await using (var blocker = new FileStream(app.Files.Archive(id), FileMode.Open, FileAccess.Read, FileShare.None))
        {
            using var delete = await client.DeleteAsync($"/api/exports/{id}");
            Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
            if (OperatingSystem.IsWindows())
            {
                Assert.True(File.Exists(app.Files.Archive(id)));
                Assert.False((await app.JobsAsync()).Single().Purged);
            }
        }
        // Simulate a previously removed/missing file and retry cleanup.
        File.Delete(app.Files.Archive(id));
        await app.Lifecycle.CleanupAsync();
        Assert.True((await app.JobsAsync()).Single().Purged);
        Assert.False(Directory.Exists(app.Files.JobDirectory(id)));
    }

    [Fact]
    public async Task Simultaneous_cancel_and_completion_do_not_lose_cancel_or_expose_partial_ZIP()
    {
        using var app = new ApiFixture();
        app.Images.Block = true;
        using var client = await app.SessionAsync();
        var id = await ApiFixture.EnqueueAsync(client, await ApiFixture.UploadAsync(client));
        app.Clock.Advance(TimeSpan.FromSeconds(1));
        await app.Images.Entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
        var cancel = client.PostAsync($"/api/exports/{id}/cancel", null);
        app.Images.Release.SetResult();
        using var cancelled = await cancel;
        var status = await app.TerminalAsync(client, id);
        var row = (await app.JobsAsync()).Single();
        if (row.CancelRequested)
        {
            Assert.Equal("cancelled", status.GetProperty("state").GetString());
            Assert.False(File.Exists(app.Files.Archive(id)));
        }
        else
        {
            Assert.Equal("completed", status.GetProperty("state").GetString());
            using var download = await client.GetAsync($"/api/exports/{id}/download");
            Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        }
    }

    [Fact]
    public async Task HTTPS_session_bootstrap_is_required_before_valid_mutations()
    {
        using var app = new ApiFixture();
        using var client = app.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        client.DefaultRequestHeaders.Add("Origin", "https://localhost");
        client.DefaultRequestHeaders.Add("X-CatalogZip-Request", "1");
        using var response = await client.DeleteAsync("/api/imports/unknown");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        using var insecure = app.CreateClient(new() { BaseAddress = new Uri("http://localhost") });
        using var http = await insecure.GetAsync("/api/session");
        Assert.Equal(HttpStatusCode.BadRequest, http.StatusCode);
        Assert.False(http.Headers.Contains("Set-Cookie"));
    }

    [Fact]
    public async Task Bad_JSON_uses_safe_ProblemDetails()
    {
        using var app = new ApiFixture();
        using var client = await app.SessionAsync();
        using var request = new StringContent("{ broken", System.Text.Encoding.UTF8, "application/json");
        using var response = await client.PostAsync("/api/exports", request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType!.MediaType);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("INVALID_REQUEST", json.GetProperty("code").GetString());
    }

    [Theory]
    [InlineData("queue")]
    [InlineData("origin")]
    [InlineData("storage")]
    [InlineData("concurrency")]
    public void Invalid_configuration_fails_before_host_start(string invalid)
    {
        var options = new ApiOptions();
        switch (invalid)
        {
            case "queue": options.QueueCapacity = 0; break;
            case "origin": options.Origin = "http://localhost"; break;
            case "storage": options.StorageBudgetBytes = 1; break;
            case "concurrency": options.Export = options.Export with { Concurrency = 3 }; break;
        }
        Assert.ThrowsAny<Exception>(options.Validate);
    }
}
