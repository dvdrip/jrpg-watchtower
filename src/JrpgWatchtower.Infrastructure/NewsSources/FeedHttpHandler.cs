using System.Net;
using System.Net.Sockets;

namespace JrpgWatchtower.Infrastructure.NewsSources;

public static class FeedHttpHandler
{
    public static SocketsHttpHandler Create(IFeedAddressPolicy policy) => new()
    {
        AutomaticDecompression = DecompressionMethods.All,
        // A proxy would resolve the host itself and bypass the address check.
        UseProxy = false,
        ConnectCallback = (context, cancellationToken) => ConnectAsync(context, policy, cancellationToken)
    };

    private static async ValueTask<Stream> ConnectAsync(
        SocketsHttpConnectionContext context,
        IFeedAddressPolicy policy,
        CancellationToken cancellationToken)
    {
        // Redirects are followed inside the handler, so their scheme is checked here.
        var uri = context.InitialRequestMessage.RequestUri;
        if (uri is null || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            throw new HttpRequestException($"Feed URL scheme '{uri?.Scheme}' is not allowed.");
        }

        var endPoint = context.DnsEndPoint;
        var addresses = (await Dns.GetHostAddressesAsync(endPoint.Host, cancellationToken))
            .Where(policy.IsAllowed)
            .ToArray();
        if (addresses.Length == 0)
        {
            throw new HttpRequestException($"Feed host '{endPoint.Host}' has no allowed address.");
        }

        for (var index = 0; ; index++)
        {
            var address = addresses[index];
            var socket = new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
            try
            {
                await socket.ConnectAsync(address, endPoint.Port, cancellationToken);
                return new NetworkStream(socket, ownsSocket: true);
            }
            catch (SocketException) when (index < addresses.Length - 1)
            {
                socket.Dispose();
            }
            catch
            {
                socket.Dispose();
                throw;
            }
        }
    }
}
