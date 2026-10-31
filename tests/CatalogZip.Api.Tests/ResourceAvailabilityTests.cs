using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace CatalogZip.Api.Tests;

public sealed class ResourceAvailabilityTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Expired_or_deleted_export_mutations_are_concealed_before_cleanup(bool deleted)
    {
        using var app = new ApiFixture { RunWorker = false };
        using var a = await app.SessionAsync();
        using var b = await app.SessionAsync();
        var id = await ApiFixture.EnqueueAsync(a, await ApiFixture.UploadAsync(a));
        using var cancel = await a.PostAsync($"/api/exports/{id}/cancel", null);
        Assert.Equal(HttpStatusCode.NoContent, cancel.StatusCode);
        if (deleted)
        {
            using var delete = await a.DeleteAsync($"/api/exports/{id}");
            Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        }
        else { app.Clock.Advance(TimeSpan.FromHours(1)); }
        foreach (var client in new[] { a, b })
        {
            using var status = await client.GetAsync($"/api/exports/{id}");
            await AssertMissingAsync(status);
            using var repeatedCancel = await client.PostAsync($"/api/exports/{id}/cancel", null);
            await AssertMissingAsync(repeatedCancel);
            using var delete = await client.DeleteAsync($"/api/exports/{id}");
            await AssertMissingAsync(delete);
        }
    }

    [Fact]
    public async Task Expired_import_delete_is_concealed_without_physical_cleanup()
    {
        using var app = new ApiFixture { RunWorker = false };
        using var a = await app.SessionAsync();
        using var b = await app.SessionAsync();
        var import = await ApiFixture.UploadAsync(a);
        app.Clock.Advance(TimeSpan.FromHours(1));
        var path = "/api/imports/" + import.GetProperty("importId").GetString();
        foreach (var client in new[] { a, b })
        {
            using var get = await client.GetAsync(path);
            await AssertMissingAsync(get);
            using var delete = await client.DeleteAsync(path);
            await AssertMissingAsync(delete);
        }
        Assert.Equal(1, await app.Lifecycle.LockedAsync(db => Task.FromResult(db.Imports.Count())));
    }

    private static async Task AssertMissingAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("NOT_FOUND", (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
    }
}
