using Oocx.TfPlan2Md.Providers.AzureRM.Networks;
using Oocx.TfPlan2Md.Reporting.Networks;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Traffic;

/// <summary>
/// Tells public addresses from others.
/// </summary>
/// <remarks>
/// Sources, checked on 2026-12-26: https://www.iana.org/assignments/iana-ipv4-special-registry/ and
/// https://www.iana.org/assignments/ipv6-address-space/. The address of Azure's host is public by its number only.
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 6).
/// </remarks>
internal static class AddressSpaces
{
    /// <summary>The ranges without public IPv4 addresses. They do not overlap.</summary>
    private static readonly AddressRange[] NotPublic = Read("0.0.0.0/8", "10.0.0.0/8", "100.64.0.0/10", "127.0.0.0/8", "169.254.0.0/16", "168.63.129.16/32", "172.16.0.0/12", "192.168.0.0/16", "224.0.0.0/3");

    /// <summary>The range with all public IPv6 addresses.</summary>
    private static readonly AddressRange[] PublicIpv6 = Read("2000::/3");

    /// <summary>Gets all addresses of each family.</summary>
    internal static AddressRange[] Everything { get; } = Read("0.0.0.0/0", "::/0");

    /// <summary>
    /// Counts the public addresses in a range.
    /// </summary>
    /// <param name="range">The range.</param>
    /// <returns>The number. It is exact for IPv4.</returns>
    internal static double PublicCount(AddressRange range)
        => range.IsIpv6 ? Count(range, PublicIpv6) : range.Count - Count(range, NotPublic);

    /// <summary>
    /// Tells whether a range can have addresses of a virtual network. Such a network can also use public addresses.
    /// </summary>
    /// <param name="range">The range.</param>
    /// <param name="networks">The address ranges of the virtual networks in the plan.</param>
    /// <returns><c>true</c> if it can.</returns>
    internal static bool HasPrivate(AddressRange range, List<AddressRange> networks)
        => (PublicCount(range) < range.Count && range.SortKey != Peer.LoadBalancer.Key) || networks.Exists(network => network.Shared(range) is not null);

    /// <summary>
    /// Counts the addresses of a range that are in others.
    /// </summary>
    /// <param name="range">The range.</param>
    /// <param name="others">The others, which do not overlap.</param>
    /// <returns>The number.</returns>
    private static double Count(AddressRange range, AddressRange[] others)
    {
        var count = 0.0;
        foreach (var other in others)
        {
            count += range.Shared(other)?.Count ?? 0;
        }

        return count;
    }

    /// <summary>
    /// Reads ranges.
    /// </summary>
    /// <param name="texts">The ranges in CIDR form.</param>
    /// <returns>The parsed ranges.</returns>
    private static AddressRange[] Read(params string[] texts) => Array.ConvertAll(texts, text => AddressRange.TryParse(text)!);
}
