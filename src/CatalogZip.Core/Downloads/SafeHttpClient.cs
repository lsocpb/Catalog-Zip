using System.Net;
using System.Net.Sockets;
using CatalogZip.Core.Export;

namespace CatalogZip.Core.Downloads;

internal interface IDestinationResolver
{
    ValueTask<IPAddress[]> ResolveAsync(string host, CancellationToken cancellationToken);
}

internal interface IAddressConnector
{
    ValueTask<Stream> ConnectAsync(IPAddress address, int port, CancellationToken cancellationToken);
}

internal sealed class SystemDestinationResolver : IDestinationResolver
{
    public async ValueTask<IPAddress[]> ResolveAsync(string host, CancellationToken cancellationToken) =>
        await Dns.GetHostAddressesAsync(host, cancellationToken).ConfigureAwait(false);
}

internal sealed class SocketAddressConnector : IAddressConnector
{
    public async ValueTask<Stream> ConnectAsync(IPAddress address, int port, CancellationToken cancellationToken)
    {
        if (address.IsIPv4MappedToIPv6) { address = address.MapToIPv4(); }
        var socket = new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            // IPEndPoint is deliberate: no second hostname lookup after validation.
            await socket.ConnectAsync(new IPEndPoint(address, port), cancellationToken).ConfigureAwait(false);
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }
}

internal sealed class SafeConnectionPolicy(IDestinationResolver resolver, IAddressConnector connector)
{
    internal async ValueTask<Stream> ConnectAsync(DnsEndPoint destination, CancellationToken cancellationToken)
    {
        if (destination.Port != 443 || !string.Equals(destination.Host, "cdn.shopify.com", StringComparison.OrdinalIgnoreCase))
        {
            throw new ExportFailureException("UNSAFE_DESTINATION", "The connection endpoint is not permitted.");
        }

        var addresses = await resolver.ResolveAsync(destination.Host, cancellationToken).ConfigureAwait(false);
        if (addresses.Length == 0 || addresses.Any(address => !DestinationAddressPolicy.IsAllowed(address)))
        {
            throw new ExportFailureException("UNSAFE_DESTINATION", "DNS returned an empty or prohibited destination set.");
        }

        SocketException? lastFailure = null;
        foreach (var address in addresses.Select(address => address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address).Distinct())
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                return await connector.ConnectAsync(address, destination.Port, cancellationToken).ConfigureAwait(false);
            }
            catch (SocketException exception)
            {
                lastFailure = exception;
            }
        }

        throw lastFailure!;
    }
}

public static class SafeHttpClient
{
    public static HttpClient Create() => new(CreateHandler(new SystemDestinationResolver(), new SocketAddressConnector()))
    {
        Timeout = Timeout.InfiniteTimeSpan,
        DefaultRequestVersion = HttpVersion.Version11,
        DefaultVersionPolicy = HttpVersionPolicy.RequestVersionExact,
    };

    internal static SocketsHttpHandler CreateHandler(IDestinationResolver resolver, IAddressConnector connector)
    {
        var policy = new SafeConnectionPolicy(resolver, connector);
        return new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseProxy = false,
            UseCookies = false,
            Credentials = null,
            AutomaticDecompression = DecompressionMethods.None,
            MaxResponseDrainSize = 0,
            MaxConnectionsPerServer = 2,
            MaxResponseHeadersLength = 32,
            PooledConnectionLifetime = TimeSpan.FromMinutes(2),
            ConnectCallback = (context, token) => policy.ConnectAsync(context.DnsEndPoint, token),
            // SocketsHttpHandler performs normal TLS with the original URI hostname/SNI.
        };
    }
}
