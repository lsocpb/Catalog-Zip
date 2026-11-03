using System.Net;
using System.Net.Sockets;
using CatalogZip.Api;
using Microsoft.AspNetCore.Hosting;

namespace CatalogZip.Api.Tests;

public sealed class ProxyTests
{
    [Theory]
    [InlineData("127.0.0.1", HttpStatusCode.NoContent)]
    [InlineData("127.0.0.2", HttpStatusCode.BadRequest)]
    public async Task Only_configured_proxy_can_forward_https(string proxy, HttpStatusCode expected)
    {
        using var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        var port = ((IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();
        using var app = new ApiFixture { TrustedProxy = proxy, RunWorker = false };
        app.UseKestrel(server => server.Listen(IPAddress.Loopback, port));
        app.StartServer();
        using var client = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{port}") };
        client.DefaultRequestHeaders.Add("X-Forwarded-Proto", "https");
        client.DefaultRequestHeaders.Add("X-Forwarded-For", "203.0.113.1");
        using var health = await client.GetAsync("/health");
        Assert.Equal(expected, health.StatusCode);
        using var session = await client.GetAsync("/api/session");
        Assert.Equal(expected, session.StatusCode);
        if (expected == HttpStatusCode.NoContent)
        {
            var cookie = Assert.Single(session.Headers.GetValues("Set-Cookie"));
            Assert.Contains("secure", cookie);
            using var rejected = await client.DeleteAsync("/api/imports/unknown");
            Assert.Equal(HttpStatusCode.Forbidden, rejected.StatusCode);
            client.DefaultRequestHeaders.Add("Cookie", cookie.Split(';')[0]);
            client.DefaultRequestHeaders.Add("Origin", "https://foreign.example");
            client.DefaultRequestHeaders.Add("X-CatalogZip-Request", "1");
            using var foreign = await client.DeleteAsync("/api/imports/unknown");
            Assert.Equal(HttpStatusCode.Forbidden, foreign.StatusCode);
            client.DefaultRequestHeaders.Remove("Origin");
            client.DefaultRequestHeaders.Add("Origin", "https://localhost");
            var import = await ApiFixture.UploadAsync(client);
            await ApiFixture.EnqueueAsync(client, import);
            Assert.Equal(Lifecycle.Hash("203.0.113.1"), Assert.Single(await app.JobsAsync()).IpHash);
        }
    }

    [Fact]
    public async Task Direct_http_cannot_spoof_https_without_proxy_configuration()
    {
        using var app = new ApiFixture();
        using var client = app.CreateClient(new() { BaseAddress = new Uri("http://localhost") });
        client.DefaultRequestHeaders.Add("X-Forwarded-Proto", "https");
        using var response = await client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
