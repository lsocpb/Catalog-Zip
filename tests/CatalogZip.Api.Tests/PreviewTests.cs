using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CatalogZip.Api;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CatalogZip.Api.Tests;

public sealed class PreviewTests
{
    private static string Thumbnail(JsonElement import, int index = 0) => import.GetProperty("products")[index].GetProperty("thumbnailUrl").GetString()!;

    [Fact]
    public async Task ImportPreviewIsOwnedDeduplicatedAndUsesCoreCounts()
    {
        await using var app = new ApiFixture { RunWorker = false };
        using var a = await app.SessionAsync();
        using var b = await app.SessionAsync();
        var import = await ApiFixture.UploadAsync(a, ApiFixture.Csv("good,good"));
        Assert.Equal("untrusted.exe", import.GetProperty("fileName").GetString());
        Assert.Equal(1, import.GetProperty("products")[0].GetProperty("imageCount").GetInt32());
        var url = Thumbnail(import);
        Assert.Equal(HttpStatusCode.NotFound, (await b.GetAsync(url)).StatusCode);
        var responses = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => a.GetAsync(url)));
        Assert.All(responses, response => { Assert.Equal(HttpStatusCode.OK, response.StatusCode); Assert.True(response.Headers.CacheControl!.NoStore); Assert.Equal("image/png", response.Content.Headers.ContentType!.MediaType); });
        Assert.Equal(1, app.Images.Calls);
        Assert.Empty(app.Files.PreviewDirectories());
        Assert.Empty(await app.JobsAsync());
    }

    [Theory]
    [InlineData("https://evil.example/image.png")]
    [InlineData("http://cdn.shopify.com/image.png")]
    [InlineData("https://cdn.shopify.com:444/image.png")]
    public async Task PreviewDoesNotBypassDownloaderPolicy(string source)
    {
        await using var app = new ApiFixture { RunWorker = false };
        using var client = await app.SessionAsync();
        var import = await ApiFixture.UploadAsync(client, $"Handle,Title,Image Src\np,Product,{source}");
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(Thumbnail(import))).StatusCode);
        Assert.Equal(0, app.Images.Calls);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/imports/{import.GetProperty("importId").GetString()}")).StatusCode);
    }

    [Fact]
    public async Task NegativePreviewIsCachedAndDoesNotChangeCatalogue()
    {
        await using var app = new ApiFixture { RunWorker = false };
        using var client = await app.SessionAsync();
        var import = await ApiFixture.UploadAsync(client, ApiFixture.Csv("bad"));
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(Thumbnail(import))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(Thumbnail(import))).StatusCode);
        Assert.Equal(1, app.Images.Calls);
        var after = await client.GetFromJsonAsync<JsonElement>($"/api/imports/{import.GetProperty("importId").GetString()}");
        Assert.True(after.GetProperty("products")[0].GetProperty("hasImages").GetBoolean());
    }

    [Fact]
    public async Task StorageLimitIsNotCachedAsMissing()
    {
        await using var app = new ApiFixture { RunWorker = false, ConfigureOptions = o => o.StorageBudgetBytes = o.JobReservation + 512 * 1024 };
        using var client = await app.SessionAsync();
        var import = await ApiFixture.UploadAsync(client);
        await ApiFixture.EnqueueAsync(client, import);
        var url = Thumbnail(import);
        using var first = await client.GetAsync(url);
        using var second = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.TooManyRequests, first.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, second.StatusCode);
        Assert.Contains("STORAGE_LIMIT", await first.Content.ReadAsStringAsync());
        Assert.Equal(0, app.Images.Calls);
        Assert.Empty(app.Files.PreviewDirectories());
    }

    [Fact]
    public async Task RemovedImportCannotRecreatePreviewCacheAfterMetadataRead()
    {
        await using var app = new ApiFixture { RunWorker = false };
        using var client = await app.SessionAsync();
        var import = await ApiFixture.UploadAsync(client);
        var id = import.GetProperty("importId").GetString()!;
        app.Services.GetRequiredService<ImportPreviews>().Remove(id);
        using var response = await client.GetAsync(Thumbnail(import));
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(0, app.Images.Calls);
    }

    [Fact]
    public async Task TemporarySourceFailureCanBeRetriedAndSuccessIsCached()
    {
        await using var app = new ApiFixture { RunWorker = false };
        app.Images.StatusForCall = call => call == 1 ? HttpStatusCode.ServiceUnavailable : HttpStatusCode.OK;
        using var client = await app.SessionAsync();
        var import = await ApiFixture.UploadAsync(client);
        var url = Thumbnail(import);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(url)).StatusCode);
        Assert.Equal(2, app.Images.Calls);
    }

    [Fact]
    public async Task QueuedImportPreviewHasSeparateBoundedWaitBudget()
    {
        await using var app = new ApiFixture { RunWorker = false };
        using var client = await app.SessionAsync();
        app.Images.Block = true;
        var import = await ApiFixture.UploadAsync(client, "Handle,Title,Image Src\na,A,https://cdn.shopify.com/one\nb,B,https://cdn.shopify.com/two\nc,C,https://cdn.shopify.com/three");
        var requests = Enumerable.Range(0, 3).Select(i => client.GetAsync(Thumbnail(import, i))).ToArray();
        await app.Images.EnteredTwo.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var service = app.Services.GetRequiredService<ImportPreviews>();
        Assert.True(SpinWait.SpinUntil(() => service.Pending == 3, TimeSpan.FromSeconds(5)));
        app.Clock.Advance(TimeSpan.FromSeconds(6));
        using var rejected = await (await Task.WhenAny(requests)).WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);
        Assert.Contains("PREVIEW_LIMIT", await rejected.Content.ReadAsStringAsync());
        app.Images.Release.TrySetResult();
        var results = await Task.WhenAll(requests);
        Assert.Equal(2, results.Count(r => r.StatusCode == HttpStatusCode.OK));
        Assert.Equal(0, service.Pending);
        Assert.Empty(app.Files.PreviewDirectories());
    }

    [Fact]
    public async Task PreviewLimitsBoundRequestsAndBytes()
    {
        await using var app = new ApiFixture { RunWorker = false, ConfigureOptions = o => { o.PreviewSourcesPerImport = 1; o.PreviewImageBytes = 20; } };
        using var client = await app.SessionAsync();
        var import = await ApiFixture.UploadAsync(client, "Handle,Title,Image Src\na,A,https://cdn.shopify.com/one\nb,B,https://cdn.shopify.com/two");
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(Thumbnail(import))).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.GetAsync(Thumbnail(import, 1))).StatusCode);
        Assert.Equal(1, app.Images.Calls);
        Assert.Empty(app.Files.PreviewDirectories());
    }

    [Fact]
    public async Task DeleteCancelsInflightPreviewAndCleanupRemovesWorkspace()
    {
        await using var app = new ApiFixture { RunWorker = false };
        using var client = await app.SessionAsync();
        app.Images.Block = true;
        var import = await ApiFixture.UploadAsync(client);
        var pending = client.GetAsync(Thumbnail(import));
        await app.Images.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/imports/{import.GetProperty("importId").GetString()}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await pending).StatusCode);
        await app.Lifecycle.CleanupAsync();
        Assert.Empty(app.Files.PreviewDirectories());
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(Thumbnail(import))).StatusCode);
    }

    [Fact]
    public async Task ExpiredImportCannotReadCachedImage()
    {
        await using var app = new ApiFixture { RunWorker = false };
        using var client = await app.SessionAsync();
        var import = await ApiFixture.UploadAsync(client);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(Thumbnail(import))).StatusCode);
        app.Clock.Advance(TimeSpan.FromHours(1));
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(Thumbnail(import))).StatusCode);
        await app.Lifecycle.CleanupAsync();
        Assert.Empty(app.Files.PreviewDirectories());
    }

    [Fact]
    public async Task RestartClearsEphemeralPreviewsAndMigratesSchemaOne()
    {
        var original = new ApiFixture { RunWorker = false, KeepRoot = true };
        var root = original.Root;
        string importId;
        using (var client = await original.SessionAsync())
        {
            var import = await ApiFixture.UploadAsync(client);
            importId = import.GetProperty("importId").GetString()!;
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(Thumbnail(import))).StatusCode);
            var orphan = original.Files.PreviewDirectory(Lifecycle.NewId());
            Directory.CreateDirectory(orphan);
            await File.WriteAllTextAsync(Path.Combine(orphan, "interrupted.part"), "partial");
            await original.Lifecycle.LockedAsync(async db =>
            {
                await db.Database.ExecuteSqlRawAsync("ALTER TABLE Imports DROP COLUMN FileName");
                await db.Database.ExecuteSqlRawAsync("PRAGMA user_version = 1");
                return true;
            });
        }
        await original.DisposeAsync();
        await using var restarted = new ApiFixture { RunWorker = false, ExistingRoot = root };
        using var session = await restarted.SessionAsync(); // Initializes and migrates before metadata access.
        Assert.Empty(restarted.Files.PreviewDirectories());
        var row = await restarted.Lifecycle.LockedAsync(db => db.Imports.SingleAsync(i => i.Id == importId));
        Assert.Equal("Shopify products.csv", row.FileName);
        Assert.Equal(0, restarted.Images.Calls);
        await restarted.DisposeAsync();
        Directory.Delete(root, true);
    }

    [Fact]
    public async Task QueryUrlsAndTraversalCannotSelectPreviewSources()
    {
        await using var app = new ApiFixture { RunWorker = false };
        using var client = await app.SessionAsync();
        var import = await ApiFixture.UploadAsync(client);
        var url = Thumbnail(import);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync(url + "?url=https://cdn.shopify.com/good")).StatusCode);
        var traversal = url[..url.IndexOf("/products/", StringComparison.Ordinal)] + "/products/%2E%2E%2Fmetadata.sqlite/preview";
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(traversal)).StatusCode);
        Assert.Equal(0, app.Images.Calls);
    }

    [Fact]
    public async Task ConcurrentSourcesUseOnlyTwoDownloadSlotsAndRateLimitsSurviveDelete()
    {
        await using var app = new ApiFixture { RunWorker = false, ConfigureOptions = o => o.PreviewStartsPerSessionHour = 3 };
        using var client = await app.SessionAsync();
        app.Images.Block = true;
        var import = await ApiFixture.UploadAsync(client, "Handle,Title,Image Src\na,A,https://cdn.shopify.com/one\nb,B,https://cdn.shopify.com/two\nc,C,https://cdn.shopify.com/three\nd,D,https://cdn.shopify.com/four");
        var pending = Enumerable.Range(0, 3).Select(i => client.GetAsync(Thumbnail(import, i))).ToArray();
        await app.Images.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await Task.Delay(50);
        Assert.InRange(app.Images.Calls, 1, 2);
        app.Images.Release.TrySetResult();
        Assert.All(await Task.WhenAll(pending), response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.GetAsync(Thumbnail(import, 3))).StatusCode);
        await client.DeleteAsync($"/api/imports/{import.GetProperty("importId").GetString()}");
        var replacement = await ApiFixture.UploadAsync(client);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.GetAsync(Thumbnail(replacement))).StatusCode);
    }

    [Fact]
    public async Task ResultPreviewMatchesZipAndProtectsEveryImage()
    {
        await using var app = new ApiFixture();
        using var a = await app.SessionAsync();
        using var b = await app.SessionAsync();
        var import = await ApiFixture.UploadAsync(a, ApiFixture.Csv("good,bad"));
        var id = await ApiFixture.EnqueueAsync(a, import);
        await app.TerminalAsync(a, id);
        var url = $"/api/exports/{id}/contents";
        Assert.Equal(HttpStatusCode.NotFound, (await b.GetAsync(url)).StatusCode);
        var contents = await a.GetFromJsonAsync<ArchiveContents>(url);
        using var download = await a.GetAsync($"/api/exports/{id}/download");
        Assert.Equal(download.Content.Headers.ContentLength, contents!.ArchiveBytes);
        Assert.Equal(contents!.FileName, download.Content.Headers.ContentDisposition!.FileName!.Trim('"'));
        Assert.Equal($"framepack-export-{DateTimeOffset.FromUnixTimeMilliseconds((await app.JobsAsync()).Single(j => j.Id == id).Created):yyyy-MM-dd}.zip", contents.FileName);
        Assert.Equal(contents.FileName, (await a.GetFromJsonAsync<ArchiveContents>(url))!.FileName);
        using var zip = new ZipArchive(await download.Content.ReadAsStreamAsync());
        var actual = zip.Entries.Select(e => e.FullName).Order().ToArray();
        var listed = contents!.Folders.SelectMany(f => f.Files.Select(file => file.Path)).Concat(contents.Reports.Select(r => r.Name)).Order().ToArray();
        Assert.Equal(actual, listed);
        var image = Assert.Single(Assert.Single(contents.Folders).Files);
        Assert.Equal(HttpStatusCode.NotFound, (await b.GetAsync(image.ImageUrl)).StatusCode);
        using var preview = await a.GetAsync(image.ImageUrl);
        Assert.Equal(ControlledImages.Png, await preview.Content.ReadAsByteArrayAsync());
        Assert.True(preview.Headers.CacheControl!.NoStore);
        Assert.Equal(HttpStatusCode.BadRequest, (await a.GetAsync(image.ImageUrl + "?url=https://evil.example")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await a.GetAsync($"/api/exports/{id}/images/%2E%2E%2Fmetadata.sqlite")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await a.DeleteAsync($"/api/exports/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await a.GetAsync(image.ImageUrl)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await a.GetAsync(url)).StatusCode);
    }

    [Fact]
    public async Task ContentsRemainReadableDuringLargeImageGallery()
    {
        await using var app = new ApiFixture();
        using var client = await app.SessionAsync();
        var sources = string.Join(',', Enumerable.Range(0, 20).Select(i => $"good{i}"));
        var import = await ApiFixture.UploadAsync(client, ApiFixture.Csv(sources));
        var id = await ApiFixture.EnqueueAsync(client, import);
        await app.TerminalAsync(client, id);
        var path = $"/api/exports/{id}/contents";
        var contents = await client.GetFromJsonAsync<ArchiveContents>(path);
        var images = Assert.Single(contents!.Folders).Files;
        Assert.Equal(20, images.Count);
        var requests = images.Select(image => client.GetAsync(image.ImageUrl)).ToArray();
        using var metadata = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, metadata.StatusCode);
        foreach (var response in await Task.WhenAll(requests))
        {
            using (response) { Assert.Equal(HttpStatusCode.OK, response.StatusCode); }
        }
    }

    [Fact]
    public async Task ExpiryRevokesResultPreviewWhileExistingLeaseProtectsCleanup()
    {
        await using var app = new ApiFixture();
        using var client = await app.SessionAsync();
        var import = await ApiFixture.UploadAsync(client);
        var id = await ApiFixture.EnqueueAsync(client, import);
        await app.TerminalAsync(client, id);
        var contents = await client.GetFromJsonAsync<ArchiveContents>($"/api/exports/{id}/contents");
        var image = contents!.Folders[0].Files[0];
        var session = await app.Lifecycle.LockedAsync(db => db.Jobs.Where(j => j.Id == id).Select(j => j.SessionId).SingleAsync());
        await using (var lease = await app.Lifecycle.OpenDownloadAsync(session, id))
        {
            app.Clock.Advance(TimeSpan.FromHours(2));
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(image.ImageUrl)).StatusCode);
            await app.Lifecycle.CleanupAsync();
            Assert.True(File.Exists(app.Files.Archive(id)));
        }
        await app.Lifecycle.CleanupAsync();
        Assert.False(File.Exists(app.Files.Archive(id)));
    }
}
