using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using CatalogZip.Api;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;

namespace CatalogZip.Api.Tests;

public sealed class ApiFixture : WebApplicationFactory<Program>
{
    private PrivateFiles? ownedFiles;
    public string Root { get; } = Path.Combine(Path.GetTempPath(), "catalogzip-api-tests-" + Guid.NewGuid().ToString("N"));
    public FakeTimeProvider Clock { get; } = new(new DateTimeOffset(2026, 10, 31, 12, 0, 0, TimeSpan.Zero));
    public ControlledImages Images { get; } = new();
    public bool RunWorker { get; init; } = true;
    public bool KeepRoot { get; init; }
    public DownloadControl? DownloadControl { get; init; }
    public Action<ApiOptions>? ConfigureOptions { get; init; }
    public string? ExistingRoot { get; init; }
    public string Origin { get; init; } = "https://localhost";
    public string? TrustedProxy { get; init; }
    public Lifecycle Lifecycle => Services.GetRequiredService<Lifecycle>();
    public PrivateFiles Files => Services.GetRequiredService<PrivateFiles>();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("CatalogZip:DataRoot", ExistingRoot ?? Root);
        builder.UseSetting("CatalogZip:Origin", Origin);
        if (TrustedProxy is not null) { builder.UseSetting("CatalogZip:TrustedProxy", TrustedProxy); }
        builder.ConfigureLogging(logging => logging.ClearProviders());
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<PrivateFiles>();
            services.AddSingleton(provider => ownedFiles = new PrivateFiles(provider.GetRequiredService<ApiOptions>(), provider.GetRequiredService<IWebHostEnvironment>()));
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);
            services.RemoveAll<HttpClient>();
            services.AddSingleton(new HttpClient(Images) { Timeout = Timeout.InfiniteTimeSpan });
            // Options are shared by the HTTP middleware, worker and lifecycle.
            var descriptor = services.Single(d => d.ServiceType == typeof(ApiOptions));
            var options = (ApiOptions)descriptor.ImplementationInstance!;
            ConfigureOptions?.Invoke(options);
            options.Validate();
            if (DownloadControl is not null) { services.AddSingleton<IStartupFilter>(new DownloadFilter(DownloadControl)); }
            if (!RunWorker) { services.RemoveAll<IHostedService>(); }
        });
    }

    public async Task<HttpClient> SessionAsync()
    {
        var client = CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false });
        using var response = await client.GetAsync("/api/session");
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        client.DefaultRequestHeaders.Add("Origin", "https://localhost");
        client.DefaultRequestHeaders.Add("X-CatalogZip-Request", "1");
        return client;
    }

    public static string Csv(string paths = "good") => "Handle,Title,Image Src,Image Position\n" + string.Join('\n', paths.Split(',').Select((p, i) => $"p,Example,https://cdn.shopify.com/{p},{i + 1}"));

    public static async Task<JsonElement> UploadAsync(HttpClient client, string? csv = null)
    {
        using var body = new MultipartFormDataContent();
        body.Add(new StringContent(csv ?? Csv(), Encoding.UTF8, "text/plain"), "file", "../../untrusted.exe");
        using var response = await client.PostAsync("/api/imports", body);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    public static object Selection(JsonElement import) => new { importId = import.GetProperty("importId").GetString(), productIds = import.GetProperty("products").EnumerateArray().Select(p => p.GetProperty("productId").GetString()).ToArray() };

    public static async Task<HttpResponseMessage> StartAsync(HttpClient client, object selection, string? key = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/exports") { Content = JsonContent.Create(selection) };
        request.Headers.Add("Idempotency-Key", key ?? Guid.NewGuid().ToString("D"));
        return await client.SendAsync(request);
    }

    public static async Task<string> EnqueueAsync(HttpClient client, JsonElement import, string? key = null)
    {
        using var response = await StartAsync(client, Selection(import), key);
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(json.GetProperty("statusUrl").GetString(), response.Headers.Location!.OriginalString);
        return json.GetProperty("jobId").GetString()!;
    }

    public async Task<JsonElement> TerminalAsync(HttpClient client, string id)
    {
        for (var i = 0; i < 300; i++)
        {
            var status = await client.GetFromJsonAsync<JsonElement>($"/api/exports/{id}");
            if (status.GetProperty("state").GetString() is "completed" or "completed_with_errors" or "failed" or "cancelled") { return status; }
            Clock.Advance(TimeSpan.FromMilliseconds(200));
            await Task.Delay(5); // Yield to actual SQLite/file IO; job time is exclusively the fake clock.
        }
        throw new TimeoutException("Worker did not reach a terminal state.");
    }

    public Task<List<JobRow>> JobsAsync() => Lifecycle.LockedAsync(db => db.Jobs.AsNoTracking().ToListAsync());

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        // Deferred minimal-host disposal can finish after WebApplicationFactory's
        // host wrapper. Explicitly release this fixture's root lock before removal.
        ownedFiles?.Dispose();
        if (!KeepRoot && ExistingRoot is null && Directory.Exists(Root)) { Directory.Delete(Root, true); }
    }
}

public sealed class ControlledImages : HttpMessageHandler
{
    public static readonly byte[] Png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+jRZkAAAAASUVORK5CYII=");
    private int calls;
    public int Calls => Volatile.Read(ref calls);
    public TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public TaskCompletionSource EnteredTwo { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public bool Block { get; set; }
    public Func<int, HttpStatusCode>? StatusForCall { get; set; }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var call = Interlocked.Increment(ref calls);
        Entered.TrySetResult();
        if (call >= 2) { EnteredTwo.TrySetResult(); }
        if (Block) { await Release.Task.WaitAsync(cancellationToken); }
        var result = new HttpResponseMessage(StatusForCall?.Invoke(call) ?? (request.RequestUri!.AbsolutePath.Contains("bad", StringComparison.Ordinal) ? HttpStatusCode.NotFound : HttpStatusCode.OK)) { Content = new ByteArrayContent(Png) };
        result.Content.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        return result;
    }
}
