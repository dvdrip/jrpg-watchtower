using System.Net;
using System.Net.Sockets;

namespace JrpgWatchtower.Infrastructure.NewsSources;

public interface IFeedAddressPolicy
{
    bool IsAllowed(IPAddress address);
}

public sealed class PublicAddressPolicy : IFeedAddressPolicy
{
    private static readonly IPNetwork[] BlockedIPv4 =
    [
        IPNetwork.Parse("0.0.0.0/8"),
        IPNetwork.Parse("10.0.0.0/8"),
        IPNetwork.Parse("100.64.0.0/10"),
        IPNetwork.Parse("127.0.0.0/8"),
        IPNetwork.Parse("169.254.0.0/16"),
        IPNetwork.Parse("172.16.0.0/12"),
        IPNetwork.Parse("192.0.0.0/24"),
        IPNetwork.Parse("192.168.0.0/16"),
        IPNetwork.Parse("198.18.0.0/15"),
        IPNetwork.Parse("224.0.0.0/4"),
        IPNetwork.Parse("240.0.0.0/4")
    ];

    private static readonly IPNetwork GlobalIPv6 = IPNetwork.Parse("2000::/3");
    private static readonly IPNetwork Nat64 = IPNetwork.Parse("64:ff9b::/96");

    // Teredo and 6to4 addresses can carry a private IPv4 address.
    private static readonly IPNetwork[] BlockedIPv6 =
    [
        IPNetwork.Parse("2001::/32"),
        IPNetwork.Parse("2002::/16")
    ];

    public bool IsAllowed(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }
        else if (Nat64.Contains(address))
        {
            address = new IPAddress(address.GetAddressBytes().AsSpan(12));
        }

        return address.AddressFamily == AddressFamily.InterNetwork
            ? !BlockedIPv4.Any(network => network.Contains(address))
            : GlobalIPv6.Contains(address) && !BlockedIPv6.Any(network => network.Contains(address));
    }
}
