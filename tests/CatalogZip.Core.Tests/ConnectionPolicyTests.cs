using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using CatalogZip.Core.Downloads;
using CatalogZip.Core.Export;

namespace CatalogZip.Core.Tests;

public sealed class ConnectionPolicyTests
{
    [Fact]
    public async Task Real_socket_connector_connects_mapped_ipv4_to_local_listener()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var endpoint = (IPEndPoint)listener.LocalEndpoint;
        var accept = listener.AcceptSocketAsync(timeout.Token);
        await using var stream = await new SocketAddressConnector().ConnectAsync(IPAddress.Loopback.MapToIPv6(), endpoint.Port, timeout.Token);
        using var peer = await accept;
        await stream.WriteAsync(new byte[] { 42 }, timeout.Token);
        var bytes = new byte[1];
        Assert.Equal(1, await peer.ReceiveAsync(bytes, SocketFlags.None, timeout.Token));
        Assert.Equal(42, bytes[0]);
    }

    [Theory]
    [InlineData("0.1.2.3")]
    [InlineData("10.0.0.1")]
    [InlineData("100.64.0.1")]
    [InlineData("100.127.255.255")]
    [InlineData("127.0.0.1")]
    [InlineData("169.254.169.254")]
    [InlineData("172.16.0.1")]
    [InlineData("172.31.255.255")]
    [InlineData("192.0.0.9")]
    [InlineData("192.0.2.1")]
    [InlineData("192.31.196.1")]
    [InlineData("192.52.193.1")]
    [InlineData("192.88.99.1")]
    [InlineData("192.168.0.1")]
    [InlineData("192.175.48.1")]
    [InlineData("198.18.0.1")]
    [InlineData("198.19.255.255")]
    [InlineData("198.51.100.1")]
    [InlineData("203.0.113.1")]
    [InlineData("224.0.0.1")]
    [InlineData("240.0.0.1")]
    [InlineData("255.255.255.255")]
    [InlineData("::")]
    [InlineData("::1")]
    [InlineData("::192.168.1.1")]
    [InlineData("::ffff:127.0.0.1")]
    [InlineData("::ffff:169.254.169.254")]
    [InlineData("::ffff:10.0.0.1")]
    [InlineData("::ffff:1.1.1.1%3")]
    [InlineData("fe80::1")]
    [InlineData("fc00::1")]
    [InlineData("fd00::1")]
    [InlineData("ff02::1")]
    [InlineData("64:ff9b::808:808")]
    [InlineData("64:ff9b:1::1")]
    [InlineData("100::1")]
    [InlineData("2001::1")]
    [InlineData("2001:2::1")]
    [InlineData("2001:db8::1")]
    [InlineData("2002:0808:0808::1")]
    [InlineData("2620:4f:8000::1")]
    [InlineData("3fff::1")]
    [InlineData("5f00::1")]
    public async Task Prohibited_or_mixed_DNS_answers_never_reach_connector(string address)
    {
        var connector = new RecordingConnector();
        var resolver = new StubResolver([IPAddress.Parse("1.1.1.1"), IPAddress.Parse(address)]);
        var policy = new SafeConnectionPolicy(resolver, connector);
        var failure = await Assert.ThrowsAsync<ExportFailureException>(async () => await policy.ConnectAsync(new("cdn.shopify.com", 443), CancellationToken.None));
        Assert.Equal("UNSAFE_DESTINATION", failure.Code);
        Assert.Empty(connector.Addresses);
    }

    [Theory]
    [InlineData("1.1.1.1")]
    [InlineData("8.8.8.8")]
    [InlineData("100.128.0.1")]
    [InlineData("172.32.0.1")]
    [InlineData("::ffff:1.1.1.1")]
    [InlineData("2606:4700:4700::1111")]
    [InlineData("2001:4860:4860::8888")]
    public async Task Connection_uses_exact_vetted_address_without_second_DNS_lookup(string address)
    {
        var expected = IPAddress.Parse(address);
        var resolver = new StubResolver([expected]);
        var connector = new RecordingConnector();
        var policy = new SafeConnectionPolicy(resolver, connector);
        await using var stream = await policy.ConnectAsync(new("cdn.shopify.com", 443), CancellationToken.None);
        Assert.Equal(expected.IsIPv4MappedToIPv6 ? expected.MapToIPv4() : expected, Assert.Single(connector.Addresses));
        Assert.Equal(1, resolver.Calls);
        Assert.Equal(443, connector.Port);
        // A second answer would be prohibited. Reconnecting must revalidate and refuse it.
        resolver.Answer = [IPAddress.Loopback];
        await Assert.ThrowsAsync<ExportFailureException>(async () => await policy.ConnectAsync(new("cdn.shopify.com", 443), CancellationToken.None));
        Assert.Single(connector.Addresses);
    }

    [Fact]
    public async Task Empty_DNS_and_wrong_connection_endpoint_are_refused()
    {
        var resolver = new StubResolver([]);
        var connector = new RecordingConnector();
        var policy = new SafeConnectionPolicy(resolver, connector);
        await Assert.ThrowsAsync<ExportFailureException>(async () => await policy.ConnectAsync(new("cdn.shopify.com", 443), CancellationToken.None));
        await Assert.ThrowsAsync<ExportFailureException>(async () => await policy.ConnectAsync(new("localhost", 443), CancellationToken.None));
        await Assert.ThrowsAsync<ExportFailureException>(async () => await policy.ConnectAsync(new("cdn.shopify.com", 80), CancellationToken.None));
        Assert.Empty(connector.Addresses);
    }

    [Fact]
    public void Production_handler_disables_ambient_credentials_redirects_cookies_and_proxy()
    {
        using var handler = SafeHttpClient.CreateHandler(new StubResolver([]), new RecordingConnector());
        Assert.False(handler.AllowAutoRedirect);
        Assert.False(handler.UseCookies);
        Assert.False(handler.UseProxy);
        Assert.Null(handler.Credentials);
        Assert.Null(handler.SslOptions.RemoteCertificateValidationCallback);
        Assert.Null(handler.SslOptions.ClientCertificates);
        Assert.Equal(DecompressionMethods.None, handler.AutomaticDecompression);
        Assert.Equal(0, handler.MaxResponseDrainSize);
        Assert.Equal(2, handler.MaxConnectionsPerServer);
    }

    [Fact]
    public async Task Unsafe_destination_survives_handler_exception_wrapping_without_retry_or_socket()
    {
        using var directory = new TestDirectory();
        var resolver = new StubResolver([IPAddress.Loopback]);
        var connector = new RecordingConnector();
        using var handler = SafeHttpClient.CreateHandler(resolver, connector);
        using var client = new HttpClient(handler);
        using var context = new ExportContext(DownloadTestSupport.Limits);
        var result = Assert.Single(await new ImageDownloader(client).DownloadAsync([DownloadTestSupport.Source()], directory.Path, context));
        Assert.Equal("UNSAFE_DESTINATION", result.ErrorCode);
        Assert.Equal(1, result.Attempts);
        Assert.Equal(1, resolver.Calls);
        Assert.Empty(connector.Addresses);
    }

    [Fact]
    public async Task Real_handler_keeps_hostname_SNI_and_rejects_untrusted_certificate()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=cdn.shopify.com", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var serverEndpoint = (IPEndPoint)listener.LocalEndpoint;
        var observedSni = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var server = ServeAsync();
        var resolver = new StubResolver([IPAddress.Parse("1.1.1.1")]);
        var connector = new LoopbackTestConnector(serverEndpoint);
        using var handler = SafeHttpClient.CreateHandler(resolver, connector);
        using var client = new HttpClient(handler);
        var clientFailure = await Assert.ThrowsAsync<HttpRequestException>(() => client.GetAsync("https://cdn.shopify.com/test?v=1", timeout.Token));
        Assert.True(observedSni.Task.IsCompletedSuccessfully, clientFailure.ToString());
        Assert.Equal("cdn.shopify.com", await observedSni.Task.WaitAsync(timeout.Token));
        Assert.Equal(IPAddress.Parse("1.1.1.1"), connector.VettedAddress);
        Assert.Equal(1, resolver.Calls);
        await server;

        async Task ServeAsync()
        {
            using var socket = await listener.AcceptSocketAsync(timeout.Token);
            await using var tls = new SslStream(new NetworkStream(socket, ownsSocket: false));
            try
            {
                await tls.AuthenticateAsServerAsync(new SslServerAuthenticationOptions
                {
                    ServerCertificateSelectionCallback = (_, host) => { observedSni.TrySetResult(host); return certificate; },
                }, timeout.Token);
                _ = await tls.ReadAsync(new byte[1], timeout.Token);
            }
            catch (AuthenticationException exception) { observedSni.TrySetException(exception); }
            catch (IOException exception) { observedSni.TrySetException(exception); }
        }
    }

    private sealed class StubResolver(IPAddress[] answer) : IDestinationResolver
    {
        internal IPAddress[] Answer { get; set; } = answer;
        internal int Calls { get; private set; }
        public ValueTask<IPAddress[]> ResolveAsync(string host, CancellationToken cancellationToken)
        {
            Assert.Equal("cdn.shopify.com", host);
            Calls++;
            return ValueTask.FromResult(Answer);
        }
    }

    private sealed class RecordingConnector : IAddressConnector
    {
        internal List<IPAddress> Addresses { get; } = [];
        internal int Port { get; private set; }
        public ValueTask<Stream> ConnectAsync(IPAddress address, int port, CancellationToken cancellationToken)
        {
            Addresses.Add(address);
            Port = port;
            return ValueTask.FromResult<Stream>(new MemoryStream());
        }
    }

    // Only the test dialer maps a vetted address to a local controlled TLS server.
    // Production URL/DNS policy and SocketsHttpHandler remain unchanged.
    private sealed class LoopbackTestConnector(IPEndPoint endpoint) : IAddressConnector
    {
        internal IPAddress? VettedAddress { get; private set; }
        public ValueTask<Stream> ConnectAsync(IPAddress address, int port, CancellationToken cancellationToken)
        {
            VettedAddress = address;
            Assert.Equal(443, port);
            return new SocketAddressConnector().ConnectAsync(endpoint.Address, endpoint.Port, cancellationToken);
        }
    }
}
