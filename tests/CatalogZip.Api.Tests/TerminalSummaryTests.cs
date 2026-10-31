using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CatalogZip.Api;
using CatalogZip.Core.Downloads;
using CatalogZip.Core.Export;
using CatalogZip.Core.Planning;
using Microsoft.Extensions.DependencyInjection;

namespace CatalogZip.Api.Tests;

public sealed class TerminalSummaryTests
{
    [Theory]
    [InlineData("success", "completed", null, 1)]
    [InlineData("partial", "completed_with_errors", null, 1)]
    [InlineData("cancel", "cancelled", "JOB_INTERRUPTED", 0)]
    [InlineData("stop", "failed", "JOB_INTERRUPTED", 0)]
    [InlineData("deadline", "failed", "LIMIT_EXCEEDED", 0)]
    [InlineData("missing", "failed", "ARTIFACT_MISSING", 0)]
    [InlineData("missing_restart", "failed", "ARTIFACT_MISSING", 0)]
    [InlineData("running_restart", "failed", "JOB_INTERRUPTED", 0)]
    [InlineData("legacy_failed_restart", "failed", "JOB_INTERRUPTED", 0)]
    public async Task Status_and_durable_summary_agree_after_terminal_resolution(string scenario, string state, string? error, int images)
    {
        using var app = new ApiFixture { RunWorker = false };
        using var client = await app.SessionAsync();
        var import = await ApiFixture.UploadAsync(client, ApiFixture.Csv(scenario == "partial" ? "good,bad" : "good"));
        var id = await ApiFixture.EnqueueAsync(client, import);
        using var cancellation = new CancellationTokenSource();
        var claimed = await app.Lifecycle.ClaimAsync(cancellation);
        Assert.Equal(id, claimed!.Id);
        var exporter = new ExportService(app.Services.GetRequiredService<ImageDownloader>(), new ExportLimits(), app.Clock, () => app.Files.Workspace(id));
        Directory.CreateDirectory(app.Files.JobDirectory(id));
        if (scenario == "stop") { await cancellation.CancelAsync(); }
        var candidate = await exporter.ExportPlanAsync(Lifecycle.Decode<ExportPlan>(claimed.PlanJson!), app.Files.Archive(id), cancellationToken: cancellation.Token);
        if (scenario == "cancel")
        {
            Assert.Equal(ExportOutcome.Completed, candidate.Outcome);
            using var cancel = await client.PostAsync($"/api/exports/{id}/cancel", null);
            Assert.Equal(HttpStatusCode.NoContent, cancel.StatusCode);
        }
        if (scenario == "deadline") { app.Clock.Advance(TimeSpan.FromMinutes(10)); }
        if (scenario == "missing") { File.Delete(app.Files.Archive(id)); }
        await app.Lifecycle.CompleteAsync(id, candidate, scenario == "stop");
        if (scenario == "missing_restart")
        {
            File.Delete(app.Files.Archive(id));
            await app.Lifecycle.InitializeAsync();
        }
        if (scenario is "running_restart" or "legacy_failed_restart")
        {
            await app.Lifecycle.LockedAsync(async db =>
            {
                var job = (await db.Jobs.FindAsync(id))!;
                job.State = scenario == "running_restart" ? "packaging" : "failed";
                job.ErrorCode = scenario == "running_restart" ? null : "JOB_INTERRUPTED";
                await db.SaveChangesAsync();
                return true;
            });
            await app.Lifecycle.InitializeAsync();
        }
        var status = await client.GetFromJsonAsync<JsonElement>($"/api/exports/{id}");
        Assert.Equal(state, status.GetProperty("state").GetString());
        Assert.Equal(error, status.GetProperty("errorCode").GetString());
        Assert.Equal(images > 0, status.GetProperty("downloadAvailable").GetBoolean());
        var summary = status.GetProperty("summary");
        Assert.Equal(state, summary.GetProperty("outcome").GetString());
        Assert.Equal(error, summary.GetProperty("errorCode").GetString());
        Assert.Equal(images, summary.GetProperty("archiveImageCount").GetInt32());
        Assert.Equal(status.GetProperty("processed").GetInt32(), summary.GetProperty("processedSourceCount").GetInt32());
        Assert.Equal(status.GetProperty("succeeded").GetInt32(), summary.GetProperty("successfulSourceCount").GetInt32());
        Assert.Equal(status.GetProperty("failed").GetInt32(), summary.GetProperty("failedSourceCount").GetInt32());
        var stored = Lifecycle.Decode<ExportResult>((await app.JobsAsync()).Single().ResultJson!);
        Assert.Equal(error, stored.ErrorCode);
        Assert.Equal(images, stored.ArchiveImageCount);
        Assert.Equal(state == "cancelled" ? ExportOutcome.Cancelled : images > 0 ? candidate.Outcome : ExportOutcome.Failed, stored.Outcome);
        using var download = await client.GetAsync($"/api/exports/{id}/download");
        Assert.Equal(images > 0 ? HttpStatusCode.OK : HttpStatusCode.NotFound, download.StatusCode);
    }
}
