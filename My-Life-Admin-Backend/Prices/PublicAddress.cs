using System.Net;
using System.Net.Sockets;

namespace My_Life_Admin.Prices;

// Users choose which address the server opens, so it must never reach the server itself or its home network.
public static class PublicAddress
{
    private static readonly IPNetwork[] NotPublic =
    [
        IPNetwork.Parse("0.0.0.0/8"),
        IPNetwork.Parse("10.0.0.0/8"),
        IPNetwork.Parse("100.64.0.0/10"),
        IPNetwork.Parse("127.0.0.0/8"),
        IPNetwork.Parse("169.254.0.0/16"),
        IPNetwork.Parse("172.16.0.0/12"),
        IPNetwork.Parse("192.0.0.0/24"),
        IPNetwork.Parse("192.0.2.0/24"),
        IPNetwork.Parse("192.88.99.0/24"),
        IPNetwork.Parse("192.168.0.0/16"),
        IPNetwork.Parse("198.18.0.0/15"),
        IPNetwork.Parse("198.51.100.0/24"),
        IPNetwork.Parse("203.0.113.0/24"),
        IPNetwork.Parse("224.0.0.0/3")
    ];

    // Computers at home can have public IPv6 addresses, so only IPv4 can be told apart safely.
    public static bool IsAllowed(IPAddress address) =>
        address.AddressFamily == AddressFamily.InterNetwork &&
        !NotPublic.Any(network => network.Contains(address));

    public static SocketsHttpHandler CreateHandler(bool allowLocalAddresses) => new()
    {
        UseProxy = false,
        UseCookies = false,
        AutomaticDecompression = DecompressionMethods.All,
        MaxAutomaticRedirections = 5,
        ConnectTimeout = TimeSpan.FromSeconds(10),
        PooledConnectionIdleTimeout = TimeSpan.FromSeconds(10),
        // Runs for every connection, also after a redirect, and connects to the very address it has checked.
        ConnectCallback = (context, token) => ConnectAsync(context.DnsEndPoint, allowLocalAddresses, token)
    };

    private static async ValueTask<Stream> ConnectAsync(
        DnsEndPoint endPoint,
        bool allowLocalAddresses,
        CancellationToken cancellationToken)
    {
        if (!allowLocalAddresses && endPoint.Port is not (80 or 443))
        {
            throw new IOException("Only the standard web ports are allowed.");
        }

        var addresses = (await Dns.GetHostAddressesAsync(endPoint.Host, AddressFamily.InterNetwork, cancellationToken))
            .Where(a => allowLocalAddresses || IsAllowed(a))
            .ToArray();

        if (addresses.Length == 0)
        {
            throw new IOException("The address is not on the public internet.");
        }

        var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            await socket.ConnectAsync(addresses, endPoint.Port, cancellationToken);
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }
}
