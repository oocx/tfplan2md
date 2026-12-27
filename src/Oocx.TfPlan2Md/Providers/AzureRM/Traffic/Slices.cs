using Oocx.TfPlan2Md.Providers.AzureRM.Networks;
using Oocx.TfPlan2Md.Reporting.Collections;
using Oocx.TfPlan2Md.Reporting.Networks;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Traffic;

/// <summary>
/// Splits all addresses at the values that the rules of a security group name, so no two parts overlap.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 6).
/// </remarks>
internal static class Slices
{
    /// <summary>
    /// Splits the addresses behind the security group.
    /// </summary>
    /// <param name="peers">The values that the rules name.</param>
    /// <returns>The parts, with those that no rule names at the end.</returns>
    internal static CompactList<Slice> Own(CompactList<Peer> peers)
    {
        var slices = new CompactList<Slice>();
        foreach (var part in Cut(peers, []))
        {
            slices.Add(new Slice(SliceKind.Range, part.Peer, part.Family, true) { IsRest = part.Holes.Count > 0 });
        }

        AddNamed(slices, peers, PeerKind.Group, true, []);
        slices.Add(new Slice(SliceKind.VirtualNetwork, Peer.VirtualNetwork, IpFamily.Any, true) { IsRest = slices.Count > 0 });
        return slices;
    }

    /// <summary>
    /// Splits the addresses at the other end of the traffic.
    /// </summary>
    /// <param name="peers">The values that the rules name.</param>
    /// <param name="networks">The address ranges of the virtual networks in the plan.</param>
    /// <param name="showProbes">Whether the address of the health probes is of interest even if no rule names it.</param>
    /// <param name="hasIpv6">Whether a rule names IPv6 addresses. Otherwise, the parts have only IPv4 addresses.</param>
    /// <returns>The parts.</returns>
    internal static CompactList<Slice> Other(CompactList<Peer> peers, List<AddressRange> networks, bool showProbes, bool hasIpv6)
    {
        var parts = Cut([.. peers, Peer.LoadBalancer], networks);
        var slices = new CompactList<Slice>();
        AddRest(IpFamily.V4, hasIpv6 ? " (IPv4)" : string.Empty);
        if (hasIpv6)
        {
            AddRest(IpFamily.V6, " (IPv6)");
        }

        foreach (var part in parts.FindAll(part => part.Peer.Key != Peer.LoadBalancer.Key))
        {
            slices.Add(new Slice(SliceKind.Range, part.Peer, part.Family, false) { IsRest = part.Holes.Count > 0, HasPublic = part.Public > 0, HasPrivate = part.HasPrivate });
        }

        AddNamed(slices, peers, PeerKind.Tag, false, networks);
        AddNamed(slices, peers, PeerKind.Group, false, networks);
        var isNamed = peers.Exists(peer => peer.Key == Peer.LoadBalancer.Key);
        slices.Add(new Slice(SliceKind.Range, Peer.LoadBalancer, IpFamily.V4, false) { HasPrivate = true, IsHidden = !showProbes && !isNamed });
        return slices;

        void AddRest(IpFamily family, string suffix)
        {
            var named = parts.FindAll(part => part.Family == family && part.Outer is null);
            var isIpv6 = family == IpFamily.V6;
            var left = AddressSpaces.PublicCount(AddressSpaces.Everything[isIpv6 ? 1 : 0]) - Sum(named, part => part.AllPublic);
            if (left > 0)
            {
                Add(SliceKind.Internet, Peer.Internet, named.Exists(part => part.AllPublic > 0) || peers.Exists(peer => peer.Kind == PeerKind.Tag));
            }

            Add(SliceKind.VirtualNetwork, Peer.VirtualNetwork, parts.Exists(part => part.Family == family && part.HasPrivate && part.Peer.Key != Peer.LoadBalancer.Key) || peers.Exists(peer => peer.Kind == PeerKind.Group));
            slices.Add(new Slice(SliceKind.Private, Peer.Any, family, false) { IsHidden = true });

            void Add(SliceKind kind, Peer peer, bool isRest)
                => slices.Add(new Slice(kind, new Peer(peer.Kind, peer.Text + suffix, peer.Key), family, false) { IsRest = isRest });
        }
    }

    /// <summary>
    /// Adds the service tags or the application security groups that rules name.
    /// </summary>
    /// <param name="slices">The list to add to.</param>
    /// <param name="peers">The values that the rules name.</param>
    /// <param name="kind">The kind of the values.</param>
    /// <param name="isOwn">Whether they are behind the security group.</param>
    /// <param name="networks">The address ranges of the virtual networks in the plan.</param>
    private static void AddNamed(CompactList<Slice> slices, CompactList<Peer> peers, PeerKind kind, bool isOwn, List<AddressRange> networks)
    {
        foreach (var peer in Different(peers, peer => peer.Kind == kind && peer.Key.Length > 0))
        {
            var isRest = kind == PeerKind.Tag && peers.Exists(other => other.Kind == kind && other.Key != peer.Key && peer.Contains(other));
            slices.Add(new Slice(kind == PeerKind.Tag ? SliceKind.Tag : SliceKind.Group, peer, IpFamily.Any, isOwn) { Networks = networks, IsRest = isRest });
        }
    }

    /// <summary>
    /// Returns the values that meet a condition, each once.
    /// </summary>
    /// <param name="peers">The values.</param>
    /// <param name="condition">The condition.</param>
    /// <returns>The different values.</returns>
    private static CompactList<Peer> Different(CompactList<Peer> peers, Func<Peer, bool> condition)
    {
        var known = new HashSet<string>(StringComparer.Ordinal);
        return peers.FindAll(peer => condition(peer) && known.Add(peer.Key));
    }

    /// <summary>
    /// Adds up numbers of addresses.
    /// </summary>
    /// <param name="parts">The ranges.</param>
    /// <param name="count">Returns the number of a range.</param>
    /// <returns>The sum.</returns>
    private static double Sum(CompactList<Part> parts, Func<Part, double> count)
    {
        var sum = 0.0;
        parts.ForEach(part => sum += count(part));
        return sum;
    }

    /// <summary>
    /// Cuts smaller ranges out of the larger ones that contain them.
    /// </summary>
    /// <param name="peers">The values that the rules name.</param>
    /// <param name="networks">The address ranges of the virtual networks in the plan.</param>
    /// <returns>The ranges in ascending order, without those that the smaller ones cover.</returns>
    private static CompactList<Part> Cut(CompactList<Peer> peers, List<AddressRange> networks)
    {
        var parts = new CompactList<Part>();
        var sorted = new CompactList<Peer>();

        // A range sorts before the ones inside it.
        Different(peers, peer => peer.Range is { Length: > 0 }).ForEach(peer => sorted.Insert(peer, (left, right) => string.CompareOrdinal(left.Key, right.Key)));
        Part? outer = null;
        foreach (var peer in sorted)
        {
            while (outer?.Peer.Range!.Contains(peer.Range!) == false)
            {
                outer = outer.Outer;
            }

            var part = new Part(peer, outer, networks);
            outer?.Holes.Add(part);
            outer = part;
            parts.Add(part);
        }

        return parts.FindAll(part => part.Total > 0);
    }

    /// <summary>
    /// A range without the smaller ones inside it that rules name too.
    /// </summary>
    /// <param name="peer">The value with the range.</param>
    /// <param name="outer">The smallest range that contains it, or <c>null</c>.</param>
    /// <param name="networks">The address ranges of the virtual networks in the plan.</param>
    private sealed class Part(Peer peer, Part? outer, List<AddressRange> networks)
    {
        /// <summary>Gets the value with the range.</summary>
        internal Peer Peer { get; } = peer;

        /// <summary>Gets the smallest range that contains it, or <c>null</c>.</summary>
        internal Part? Outer { get; } = outer;

        /// <summary>Gets the ranges that are cut out.</summary>
        internal CompactList<Part> Holes { get; } = [];

        /// <summary>Gets the kind of the addresses.</summary>
        internal IpFamily Family => Peer.Range!.IsIpv6 ? IpFamily.V6 : IpFamily.V4;

        /// <summary>Gets the number of public addresses, with those that are cut out.</summary>
        internal double AllPublic { get; } = AddressSpaces.PublicCount(peer.Range!);

        /// <summary>Gets the number of public addresses.</summary>
        internal double Public => AllPublic - Sum(Holes, hole => hole.AllPublic);

        /// <summary>Gets the number of addresses.</summary>
        internal double Total => Peer.Range!.Count - Sum(Holes, hole => hole.Peer.Range!.Count);

        /// <summary>Gets a value indicating whether there may be addresses of the virtual network in it. Such a network can also use public addresses.</summary>
        internal bool HasPrivate => Total > Public || networks.Exists(network => network.Shared(Peer.Range!) is not null);
    }
}
