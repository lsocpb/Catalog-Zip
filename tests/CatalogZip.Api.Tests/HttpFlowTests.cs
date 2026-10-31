using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using CatalogZip.Api;

namespace CatalogZip.Api.Tests;

public sealed class HttpFlowTests
{
    [Theory]
    [InlineData("good", "completed", 1, 0)]
    [InlineData("good,bad", "completed_with_errors", 1, 1)]
    [InlineData("bad", "failed", 0, 1)]
    public async Task Complete_HTTP_flow_has_real_ZIP_and_honest_counts(string paths, string state, int succeeded, int failed)
    {
        using var app = new ApiFixture();
        using var client = await app.SessionAsync();
        var import = await ApiFixture.UploadAsync(client, ApiFixture.Csv(paths));
        Assert.Equal(0, app.Images.Calls);
        using var preview = await client.GetAsync("/api/imports/" + import.GetProperty("importId").GetString());
        Assert.Equal(HttpStatusCode.OK, preview.StatusCode);
        Assert.Equal(0, app.Images.Calls);
        Assert.DoesNotContain("cdn.shopify", await preview.Content.ReadAsStringAsync());
        var id = await ApiFixture.EnqueueAsync(client, import);
        var status = await app.TerminalAsync(client, id);
        Assert.Equal(state, status.GetProperty("state").GetString());
        Assert.Equal(succeeded, status.GetProperty("succeeded").GetInt32());
        Assert.Equal(failed, status.GetProperty("failed").GetInt32());
        using var download = await client.GetAsync($"/api/exports/{id}/download");
        if (succeeded == 0)
        {
            Assert.Equal(HttpStatusCode.NotFound, download.StatusCode);
            Assert.False(File.Exists(app.Files.Archive(id)));
            return;
        }
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        using var zip = new ZipArchive(new MemoryStream(await download.Content.ReadAsByteArrayAsync()));
        Assert.Equal(4, zip.Entries.Count);
        using var image = new MemoryStream();
        await zip.GetEntry("products/p/p_01.png")!.Open().CopyToAsync(image);
        Assert.Equal(ControlledImages.Png, image.ToArray());
        using var manifest = new StreamReader(zip.GetEntry("manifest.csv")!.Open());
        var text = await manifest.ReadToEndAsync();
        Assert.Contains("downloaded", text);
        if (failed > 0) { Assert.Contains("HTTP_ERROR", text); }
        Assert.DoesNotContain(Directory.GetCurrentDirectory(), await client.GetStringAsync($"/api/exports/{id}"));
        Assert.DoesNotContain(Directory.EnumerateFiles(app.Files.Root, "*", SearchOption.AllDirectories), p => p.EndsWith(".csv", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Session_cookie_and_mutation_protection_match_contract()
    {
        using var app = new ApiFixture();
        using var bare = app.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        using var bootstrap = await bare.GetAsync("/api/session");
        var cookie = Assert.Single(bootstrap.Headers.GetValues("Set-Cookie"));
        Assert.Contains("__Host-CatalogZip=", cookie);
        Assert.Contains("secure", cookie);
        Assert.Contains("httponly", cookie);
        Assert.Contains("samesite=lax", cookie);
        Assert.Contains("path=/", cookie);
        Assert.DoesNotContain("domain=", cookie);
        Assert.Equal("no-store", bootstrap.Headers.CacheControl!.ToString());
        using var missing = await bare.DeleteAsync("/api/imports/unknown");
        Assert.Equal(HttpStatusCode.Forbidden, missing.StatusCode);
        bare.DefaultRequestHeaders.Add("Origin", "https://localhost");
        using var headerMissing = await bare.DeleteAsync("/api/imports/unknown");
        Assert.Equal(HttpStatusCode.Forbidden, headerMissing.StatusCode);
        bare.DefaultRequestHeaders.Add("X-CatalogZip-Request", "1");
        using var valid = await bare.DeleteAsync("/api/imports/unknown");
        Assert.Equal(HttpStatusCode.NotFound, valid.StatusCode);
    }

    [Theory]
    [InlineData(null, "1")]
    [InlineData("null", "1")]
    [InlineData("https://foreign.example", "1")]
    [InlineData("https://localhost", "0")]
    public async Task Forged_multipart_is_rejected_before_reading(string? origin, string header)
    {
        using var app = new ApiFixture();
        using var client = await app.SessionAsync();
        client.DefaultRequestHeaders.Remove("Origin");
        client.DefaultRequestHeaders.Remove("X-CatalogZip-Request");
        if (origin is not null) { client.DefaultRequestHeaders.Add("Origin", origin); }
        client.DefaultRequestHeaders.Add("X-CatalogZip-Request", header);
        using var body = new MultipartFormDataContent();
        body.Add(new StringContent(ApiFixture.Csv()), "file", "data.csv");
        using var response = await client.PostAsync("/api/imports", body);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("CSRF_REJECTED", (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
        Assert.Equal(0, app.Images.Calls);
    }

    [Fact]
    public async Task Two_sessions_cannot_read_mutate_or_download_each_others_resources()
    {
        using var app = new ApiFixture();
        using var a = await app.SessionAsync();
        using var b = await app.SessionAsync();
        var import = await ApiFixture.UploadAsync(a);
        var importId = import.GetProperty("importId").GetString();
        var id = await ApiFixture.EnqueueAsync(a, import);
        await app.TerminalAsync(a, id);
        foreach (var path in new[] { $"/api/imports/{importId}", $"/api/exports/{id}", $"/api/exports/{id}/download" })
        {
            using var response = await b.GetAsync(path);
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.DoesNotContain("Example", await response.Content.ReadAsStringAsync());
        }
        foreach (var path in new[] { $"/api/imports/{importId}", $"/api/exports/{id}" })
        {
            using var response = await b.DeleteAsync(path);
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }
        using var cancel = await b.PostAsync($"/api/exports/{id}/cancel", null);
        Assert.Equal(HttpStatusCode.NotFound, cancel.StatusCode);
        using var start = await ApiFixture.StartAsync(b, ApiFixture.Selection(import));
        Assert.Equal(HttpStatusCode.NotFound, start.StatusCode);
        using var own = await a.GetAsync($"/api/exports/{id}/download");
        Assert.Equal(HttpStatusCode.OK, own.StatusCode);
    }

    [Theory]
    [InlineData("not a csv", 400, "INVALID_CSV")]
    [InlineData("Handle,Image Src\np,", 400, "NO_EXPORTABLE_IMAGES")]
    public async Task Invalid_input_and_empty_source_selection_fail_without_network(string csv, int code, string error)
    {
        using var app = new ApiFixture();
        using var client = await app.SessionAsync();
        using var body = new MultipartFormDataContent();
        body.Add(new StringContent(csv), "file", "data.csv");
        using var response = await client.PostAsync("/api/imports", body);
        HttpResponseMessage result = response;
        if (response.IsSuccessStatusCode)
        {
            result = await ApiFixture.StartAsync(client, ApiFixture.Selection(await response.Content.ReadFromJsonAsync<JsonElement>()));
        }
        using (result)
        {
            Assert.Equal(code, (int)result.StatusCode);
            Assert.Equal(error, (await result.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
        }
        Assert.Equal(0, app.Images.Calls);
    }

    [Theory]
    [InlineData(129)]
    [InlineData(256)]
    [InlineData(131072)]
    public async Task Unknown_length_upload_enforces_actual_CSV_size(int bytes)
    {
        using var app = new ApiFixture { ConfigureOptions = o => o.Export = o.Export with { MaximumInputBytes = 128 } };
        using var client = await app.SessionAsync();
        using var body = new MultipartFormDataContent();
        body.Add(new StreamContent(new NonSeekable(new MemoryStream(Encoding.UTF8.GetBytes(new string('x', bytes))))), "file", "data.csv");
        using var response = await client.PostAsync("/api/imports", body);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
        Assert.Empty(await app.JobsAsync());
    }

    [Fact]
    public async Task Unknown_product_and_missing_idempotency_key_are_rejected()
    {
        using var app = new ApiFixture();
        using var client = await app.SessionAsync();
        var import = await ApiFixture.UploadAsync(client);
        var other = await ApiFixture.UploadAsync(client, ApiFixture.Csv().Replace("p,Example", "different,Example", StringComparison.Ordinal));
        using var unknown = await ApiFixture.StartAsync(client, new { importId = import.GetProperty("importId").GetString(), productIds = new[] { other.GetProperty("products")[0].GetProperty("productId").GetString() } });
        Assert.Equal(HttpStatusCode.BadRequest, unknown.StatusCode);
        using var missing = await client.PostAsJsonAsync("/api/exports", ApiFixture.Selection(import));
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        Assert.Empty(await app.JobsAsync());
    }

    private sealed class NonSeekable(Stream stream) : Stream
    {
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override int Read(byte[] buffer, int offset, int count) => stream.Read(buffer, offset, count);
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) => stream.ReadAsync(buffer, cancellationToken);
        public override void Flush() => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        protected override void Dispose(bool disposing) { if (disposing) { stream.Dispose(); } base.Dispose(disposing); }
    }
}
