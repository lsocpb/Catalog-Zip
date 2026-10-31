using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace CatalogZip.Api.Tests;

public sealed class UploadFailureTests
{
    [Fact]
    public async Task Storage_IO_error_after_valid_upload_is_not_mapped_to_a_client_error()
    {
        using var app = new ApiFixture { RunWorker = false };
        using var client = await app.SessionAsync();
        app.Files.BeforeScanEntry = (_, _) => throw new IOException("Controlled storage failure");
        using var body = new MultipartFormDataContent();
        body.Add(new StringContent(ApiFixture.Csv()), "file", "x.csv");
        using var response = await client.PostAsync("/api/imports", body);
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("INTERNAL_ERROR", (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
        Assert.Empty(await app.JobsAsync());
        Assert.Empty(app.Files.JobDirectories());
    }
    [Theory]
    [InlineData("")]
    [InlineData("hello world")]
    [InlineData("--abc\r\nContent-Disposition: form-data; name=\"file\"; filename=\"x.csv\"\r\n\r\nHandle,Image Src\np,https://cdn.shopify.com/good")]
    public async Task Malformed_multipart_returns_client_error_and_releases_admission(string raw)
    {
        using var app = new ApiFixture { RunWorker = false, ConfigureOptions = o => { o.MaxImports = 1; o.ImportsPerSession = 1; } };
        using var client = await app.SessionAsync();
        for (var attempt = 0; attempt < 3; attempt++)
        {
            using var body = new ByteArrayContent(Encoding.UTF8.GetBytes(raw));
            body.Headers.ContentType = MediaTypeHeaderValue.Parse("multipart/form-data; boundary=abc");
            using var response = await client.PostAsync("/api/imports", body);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal("INVALID_UPLOAD", (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
        }
        Assert.Empty(await app.Lifecycle.LockedAsync(db => Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ToListAsync(db.Imports)));
        Assert.Empty(await app.JobsAsync());
        Assert.Empty(app.Files.JobDirectories());
        Assert.Equal(0, app.Images.Calls);
        await ApiFixture.UploadAsync(client);
    }
}
