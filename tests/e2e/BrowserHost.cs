using System.Net;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

// Test executable only: real production API/worker/storage, controlled outbound image transport.
// No test controls, no relaxed CSRF/ownership/TLS and no public test endpoints.
internal static class BrowserHarness
{
    public static async Task Main()
    {
        using var factory = new BrowserFactory();
        factory.UseKestrel(server => server.Listen(IPAddress.Loopback, 7241, endpoint => endpoint.UseHttps()));
        factory.StartServer();
        Console.WriteLine("Framepack offline browser host ready: https://localhost:7241");
        await Task.Delay(Timeout.InfiniteTimeSpan);
    }
}

internal sealed class BrowserFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../.."));
        builder.UseContentRoot(Path.Combine(root, "src/CatalogZip.Api"));
        builder.UseWebRoot(Path.Combine(root, "web/dist"));
        builder.UseSetting("CatalogZip:DataRoot", Path.Combine(root, ".artifacts/m5/browser-data", Guid.NewGuid().ToString("N")));
        builder.UseSetting("CatalogZip:Origin", "https://localhost:7241");
        builder.ConfigureLogging(logging => logging.ClearProviders());
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<HttpClient>();
            services.AddSingleton(new HttpClient(new BrowserImages()) { Timeout = Timeout.InfiniteTimeSpan });
        });
    }
}

internal sealed class BrowserImages : HttpMessageHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var path = request.RequestUri!.AbsolutePath;
        if (path.Contains("slow", StringComparison.Ordinal)) { await Task.Delay(TimeSpan.FromSeconds(30), cancellationToken); }
        var demo = path.Contains("static/sample-images/", StringComparison.Ordinal);
        var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../.."));
        var bytes = demo ? await File.ReadAllBytesAsync(Path.Combine(root, "web/public/demo", path.Contains("bath", StringComparison.Ordinal) ? "tea-cup.jpg" : "stoneware-cup.jpg"), cancellationToken)
            : Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+jRZkAAAAASUVORK5CYII=");
        var result = new HttpResponseMessage(path.Contains("bad", StringComparison.Ordinal) ? HttpStatusCode.NotFound : HttpStatusCode.OK)
        {
            Content = new ByteArrayContent(bytes),
        };
        result.Content.Headers.ContentType = new MediaTypeHeaderValue(demo ? "image/jpeg" : "image/png");
        return result;
    }
}
