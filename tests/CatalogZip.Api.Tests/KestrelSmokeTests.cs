using System.IO.Compression;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using CatalogZip.Api;
using Microsoft.AspNetCore.Hosting;

namespace CatalogZip.Api.Tests;

public sealed class KestrelSmokeTests
{
    [Fact]
    public async Task Local_HTTPS_smoke_upload_preview_export_status_download_delete()
    {
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest("CN=localhost", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var san = new SubjectAlternativeNameBuilder();
        san.AddDnsName("localhost");
        san.AddIpAddress(IPAddress.Loopback);
        request.CertificateExtensions.Add(san.Build());
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddHours(1));
        // Reimport gives Windows Schannel a native key handle for the server certificate.
        using var serverCertificate = X509CertificateLoader.LoadPkcs12(certificate.Export(X509ContentType.Pfx), null);
        using var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        var port = ((IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();
        var origin = $"https://localhost:{port}";
        using var app = new ApiFixture { Origin = origin };
        app.UseKestrel(server => server.Listen(IPAddress.Loopback, port, endpoint => endpoint.UseHttps(serverCertificate)));
        app.StartServer();
        using var handler = new HttpClientHandler();
        handler.ServerCertificateCustomValidationCallback = (_, remote, _, errors) =>
        {
            if (remote is null || (errors & ~SslPolicyErrors.RemoteCertificateChainErrors) != 0) { return false; }
            using var chain = new X509Chain();
            chain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
            chain.ChainPolicy.CustomTrustStore.Add(certificate);
            chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
            return chain.Build(remote);
        };
        using var client = new HttpClient(handler) { BaseAddress = new Uri(origin) };
        using var bootstrap = await client.GetAsync("/api/session");
        Assert.Equal(HttpStatusCode.NoContent, bootstrap.StatusCode);
        client.DefaultRequestHeaders.Add("Origin", origin);
        client.DefaultRequestHeaders.Add("X-CatalogZip-Request", "1");
        var import = await ApiFixture.UploadAsync(client);
        Assert.Equal(0, app.Images.Calls);
        using var preview = await client.GetAsync("/api/imports/" + import.GetProperty("importId").GetString());
        Assert.Equal(HttpStatusCode.OK, preview.StatusCode);
        var id = await ApiFixture.EnqueueAsync(client, import);
        var status = await app.TerminalAsync(client, id);
        Assert.Equal("completed", status.GetProperty("state").GetString());
        using var download = await client.GetAsync($"/api/exports/{id}/download");
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        using var zip = new ZipArchive(new MemoryStream(await download.Content.ReadAsByteArrayAsync()));
        Assert.NotNull(zip.GetEntry("products/p/p_01.png"));
        Assert.NotNull(zip.GetEntry("manifest.csv"));
        Assert.Equal(1, app.Images.Calls);
        using var delete = await client.DeleteAsync($"/api/exports/{id}");
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        Assert.False(File.Exists(app.Files.Archive(id)));
    }
}
