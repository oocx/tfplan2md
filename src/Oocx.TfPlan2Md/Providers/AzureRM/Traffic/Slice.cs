using Oocx.TfPlan2Md.Providers.AzureRM.Networks;
using Oocx.TfPlan2Md.Reporting.Collections;
using Oocx.TfPlan2Md.Reporting.Networks;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Traffic;

/// <summary>
/// The groups of addresses that <see cref="Slices"/> makes of all addresses.
/// </summary>
internal enum SliceKind
{
    /// <summary>A range that a rule names, without smaller ones that a rule names too.</summary>
    Range,

    /// <summary>A service tag that a rule names.</summary>
    Tag,

    /// <summary>The members of an application security group that a rule names.</summary>
    Group,

    /// <summary>All other addresses of the virtual network.</summary>
    VirtualNetwork,

    /// <summary>All other public addresses.</summary>
    Internet,

    /// <summary>All other private addresses. The report does not show them.</summary>
    Private,
}

/// <summary>
/// Addresses that the rules of a security group treat alike, as far as the plan can tell.
/// </summary>
/// <remarks>
/// Meaning of the service tags, checked on 2026-12-26:
/// https://learn.microsoft.com/azure/virtual-network/service-tags-overview and
/// https://learn.microsoft.com/azure/virtual-network/network-security-groups-overview.
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 6).
/// </remarks>
/// <param name="kind">The kind.</param>
/// <param name="peer">The value that names the addresses.</param>
/// <param name="family">The kind of the addresses.</param>
/// <param name="isOwn">Whether the addresses are behind the security group, so they are in the virtual network.</param>
internal sealed class Slice(SliceKind kind, Peer peer, IpFamily family, bool isOwn)
{
    /// <summary>Gets the kind.</summary>
    internal SliceKind Kind { get; } = kind;

    /// <summary>Gets the value that names the addresses.</summary>
    internal Peer Peer { get; } = peer;

    /// <summary>Gets the kind of the addresses.</summary>
    internal IpFamily Family { get; } = family;

    /// <summary>Gets a value indicating whether a rule names a part of the addresses, which has a slice of its own.</summary>
    internal bool IsRest { get; init; }

    /// <summary>Gets a value indicating whether the report leaves the addresses out.</summary>
    internal bool IsHidden { get; init; }

    /// <summary>Gets a value indicating whether there are public addresses in it.</summary>
    internal bool HasPublic { get; init; } = kind == SliceKind.Internet;

    /// <summary>Gets a value indicating whether there may be addresses of the virtual network in it.</summary>
    internal bool HasPrivate { get; init; }

    /// <summary>Gets the address ranges of the virtual networks in the plan, for the members of a security group.</summary>
    internal List<AddressRange> Networks { get; init; } = [];

    /// <summary>Gets a value indicating whether it is the address that the health probes of Azure come from.</summary>
    private bool IsLoadBalancer => !isOwn && Kind == SliceKind.Range && Peer.Key == Peer.LoadBalancer.Key;

    /// <summary>
    /// Returns the kind of addresses that a packet between two slices has.
    /// </summary>
    /// <param name="left">One slice.</param>
    /// <param name="right">The other slice.</param>
    /// <returns>The kind, or <c>null</c> if there is no such packet.</returns>
    internal static IpFamily? FamilyOf(Slice left, Slice right)
    {
        if (left.Family == IpFamily.Any || left.Family == right.Family)
        {
            return right.Family;
        }

        return right.Family == IpFamily.Any ? left.Family : null;
    }

    /// <summary>
    /// Tells how the values of a rule fit to the addresses.
    /// </summary>
    /// <param name="peers">The values, of which one is enough.</param>
    /// <param name="packets">The kind of the addresses of the traffic.</param>
    /// <returns>How they fit.</returns>
    internal Fit Of(CompactList<Peer> peers, IpFamily packets)
    {
        var best = Fit.None;
        foreach (var candidate in peers)
        {
            var fit = Of(candidate, packets);
            best = fit > best ? fit : best;
        }

        return best;
    }

    /// <summary>
    /// Tells how a value of a rule fits to the addresses.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="packets">The kind of the addresses of the traffic.</param>
    /// <returns>How it fits.</returns>
    internal Fit Of(Peer value, IpFamily packets) => value.Kind switch
    {
        PeerKind.Any => Fit.Full,
        PeerKind.Unreadable => Fit.Part,
        PeerKind.Range => OfRange(value.Range!, packets),
        PeerKind.VirtualNetwork => OfNetwork(),
        PeerKind.Internet => OfInternet(),
        PeerKind.Tag => OfTag(value),
        _ => OfGroup(value),
    };

    /// <summary>
    /// Tells how a range fits. The slices are cut at all ranges, so it has either all addresses of a range or none.
    /// </summary>
    /// <param name="range">The range.</param>
    /// <param name="packets">The kind of the addresses of the traffic.</param>
    /// <returns>How it fits.</returns>
    private Fit OfRange(AddressRange range, IpFamily packets)
    {
        if (range.Length == 0)
        {
            // "0.0.0.0/0 represents all IP addresses", but the documentation does not say whether that includes IPv6.
            return packets switch
            {
                IpFamily.V6 => range.IsIpv6 ? Fit.Full : Fit.Part,
                IpFamily.V4 => range.IsIpv6 ? Fit.None : Fit.Full,
                _ => Fit.Part,
            };
        }

        return Kind switch
        {
            _ when packets == (range.IsIpv6 ? IpFamily.V4 : IpFamily.V6) => Fit.None,
            SliceKind.Range => range.Contains(Peer.Range!) ? Fit.Full : Fit.None,
            SliceKind.Tag => AddressSpaces.PublicCount(range) > 0 || Peer.IsPlatform ? Fit.Part : Fit.None,
            SliceKind.Group => isOwn || AddressSpaces.HasPrivate(range, Networks) ? Fit.Part : Fit.None,
            _ => Fit.None,
        };
    }

    /// <summary>
    /// Tells how the tag <c>VirtualNetwork</c> fits. It also has connected networks and the address of the host, so the
    /// plan does not say whether a private address belongs to it.
    /// </summary>
    /// <returns>How it fits.</returns>
    private Fit OfNetwork() => Kind switch
    {
        _ when isOwn => Fit.Full,
        SliceKind.VirtualNetwork or SliceKind.Group => Fit.Full,
        SliceKind.Range => HasPrivate ? Fit.Part : Fit.None,
        SliceKind.Tag => Peer.IsPlatform ? Fit.Part : Fit.None,
        _ => Fit.None,
    };

    /// <summary>
    /// Tells how the tag <c>Internet</c> fits. It has all public addresses outside the virtual network, also those of Azure.
    /// </summary>
    /// <returns>How it fits.</returns>
    private Fit OfInternet() => Kind switch
    {
        _ when isOwn => Fit.None,
        SliceKind.Internet => Fit.Full,
        SliceKind.Range when HasPublic => HasPrivate ? Fit.Part : Fit.Full,
        SliceKind.Tag => Peer.IsPlatform ? Fit.Part : Fit.Full,
        _ => Fit.None,
    };

    /// <summary>
    /// Tells how another service tag fits. Its addresses are not in the plan.
    /// </summary>
    /// <param name="tag">The tag.</param>
    /// <returns>How it fits.</returns>
    private Fit OfTag(Peer tag) => Kind switch
    {
        _ when isOwn => Fit.Part,

        // "Storage" has all addresses of "Storage.WestUS", which is a part of its own.
        SliceKind.Tag when tag.Contains(Peer) => Fit.Full,
        SliceKind.Tag => Peer.Contains(tag) ? Fit.None : Fit.Part,
        SliceKind.Range => HasPublic || IsLoadBalancer || tag.IsPlatform ? Fit.Part : Fit.None,
        _ => Fit.None,
    };

    /// <summary>
    /// Tells how an application security group fits. Its members are network interfaces of the virtual network.
    /// </summary>
    /// <param name="group">The group; without a key if the plan does not say which one it is.</param>
    /// <returns>How it fits.</returns>
    private Fit OfGroup(Peer group) => Kind switch
    {
        SliceKind.Group => group.Key.Length > 0 && group.Key == Peer.Key ? Fit.Full : Fit.Part,
        SliceKind.Range => isOwn || (HasPrivate && !IsLoadBalancer) ? Fit.Part : Fit.None,
        SliceKind.VirtualNetwork => group.Key.Length > 0 ? Fit.None : Fit.Part,
        _ => Fit.None,
    };
}
