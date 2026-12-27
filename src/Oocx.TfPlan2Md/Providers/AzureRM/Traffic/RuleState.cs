using System.Globalization;
using Oocx.TfPlan2Md.Reporting.Collections;
using Oocx.TfPlan2Md.Reporting.States;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Traffic;

/// <summary>
/// A security rule on one side of the change, or a default rule of Azure.
/// </summary>
/// <remarks>
/// Default rules, checked on 2026-12-26:
/// https://learn.microsoft.com/azure/virtual-network/network-security-groups-overview (section "Default security rules").
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 6).
/// </remarks>
internal sealed class RuleState
{
    /// <summary>The protocol of a rule for all protocols.</summary>
    internal const string AnyProtocol = "*";

    /// <summary>The default rules for inbound traffic.</summary>
    private static readonly CompactList<RuleState> InboundDefaults =
    [
        new("AllowVnetInBound", 65000, true, Peer.VirtualNetwork, Peer.VirtualNetwork),
        new("AllowAzureLoadBalancerInBound", 65001, true, Peer.LoadBalancer, Peer.Any),
        new("DenyAllInBound", 65500, false, Peer.Any, Peer.Any),
    ];

    /// <summary>The default rules for outbound traffic.</summary>
    private static readonly CompactList<RuleState> OutboundDefaults =
    [
        new("AllowVnetOutBound", 65000, true, Peer.VirtualNetwork, Peer.VirtualNetwork),
        new("AllowInternetOutBound", 65001, true, Peer.Any, Peer.Internet),
        new("DenyAllOutBound", 65500, false, Peer.Any, Peer.Any),
    ];

    /// <summary>
    /// Initializes a new instance of the <see cref="RuleState"/> class from the plan.
    /// </summary>
    /// <param name="node">The rule.</param>
    /// <param name="mayApply">Whether the plan does not prove that the rule belongs to the security group.</param>
    /// <param name="groups">Reads the application security groups of an attribute.</param>
    internal RuleState(StateNode node, bool mayApply, Func<StateNode, string, CompactList<Peer>> groups)
    {
        Node = node;
        MayApply = mayApply;
        Name = node["name"].Shown("(no name)");
        Priority = int.TryParse(node["priority"].Text, NumberStyles.None, CultureInfo.InvariantCulture, out var priority) ? priority : null;
        Allows = OneOf(node["access"], "ALLOW", "DENY");
        IsInbound = OneOf(node["direction"], "INBOUND", "OUTBOUND");
        Protocol = node["protocol"].Text?.ToUpperInvariant() is AnyProtocol or "TCP" or "UDP" or "ICMP" or "ESP" or "AH" ? node["protocol"].Text!.ToUpperInvariant() : null;
        Sources = Peers(node, "source", groups);
        Destinations = Peers(node, "destination", groups);
        SourcePorts = PortSet.Read(Values(node, "source_port_range"));
        Ports = PortSet.Read(Values(node, "destination_port_range"));
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="RuleState"/> class for a default rule, which has all ports and protocols.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="priority">The priority.</param>
    /// <param name="allows">Whether it allows the traffic.</param>
    /// <param name="source">The source.</param>
    /// <param name="destination">The destination.</param>
    private RuleState(string name, int priority, bool allows, Peer source, Peer destination)
    {
        Name = name;
        Priority = priority;
        Allows = allows;
        IsInbound = name.EndsWith("InBound", StringComparison.Ordinal);
        Protocol = AnyProtocol;
        Sources = [source];
        Destinations = [destination];
        SourcePorts = Ports = PortSet.All;
    }

    /// <summary>Gets the rule in the plan, or <c>null</c> for a default rule.</summary>
    internal StateNode? Node { get; }

    /// <summary>Gets a value indicating whether the plan does not prove that the rule belongs to the security group.</summary>
    internal bool MayApply { get; }

    /// <summary>Gets the priority for the reader.</summary>
    internal string Number => Priority?.ToString(CultureInfo.InvariantCulture) ?? Node!["priority"].Shown("(no priority)");

    /// <summary>Gets the name for the reader.</summary>
    internal string Name { get; }

    /// <summary>Gets the priority, or <c>null</c> if it cannot be read.</summary>
    internal int? Priority { get; }

    /// <summary>Gets the place in the order of the rules. A rule without a readable priority may come before all others.</summary>
    internal int Order => Priority ?? 0;

    /// <summary>Gets whether the rule allows the traffic, or <c>null</c> if that cannot be read.</summary>
    internal bool? Allows { get; }

    /// <summary>Gets whether the rule is for inbound traffic, or <c>null</c> if that cannot be read.</summary>
    internal bool? IsInbound { get; }

    /// <summary>Gets the protocol in upper case, or <c>null</c> if it cannot be read.</summary>
    internal string? Protocol { get; }

    /// <summary>Gets the sources.</summary>
    internal CompactList<Peer> Sources { get; }

    /// <summary>Gets the destinations.</summary>
    internal CompactList<Peer> Destinations { get; }

    /// <summary>Gets the ports of the source.</summary>
    internal PortSet SourcePorts { get; }

    /// <summary>Gets the ports of the destination.</summary>
    internal PortSet Ports { get; }

    /// <summary>Gets a value indicating whether the plan proves that the rule is in the group, where it comes in the order, and its direction.</summary>
    internal bool IsPlaced => !MayApply && Priority is not null && IsInbound is not null;

    /// <summary>
    /// Returns the default rules.
    /// </summary>
    /// <param name="inbound">Whether to return those for inbound traffic.</param>
    /// <returns>The rules.</returns>
    internal static CompactList<RuleState> Defaults(bool inbound) => inbound ? InboundDefaults : OutboundDefaults;

    /// <summary>
    /// Returns the values of one end of the traffic.
    /// </summary>
    /// <param name="inbound">The direction of the traffic.</param>
    /// <param name="own">Whether to return the end behind the security group.</param>
    /// <returns>The values.</returns>
    internal CompactList<Peer> End(bool inbound, bool own) => inbound == own ? Destinations : Sources;

    /// <summary>
    /// Tells how the protocol and the ports fit to some traffic.
    /// </summary>
    /// <param name="kind">The traffic.</param>
    /// <returns>How they fit.</returns>
    internal Fit Of(TrafficKind kind)
    {
        var protocol = Protocol switch
        {
            null => Fit.Part,
            AnyProtocol => Fit.Full,
            _ => Protocol == kind.Protocol ? Fit.Full : Fit.None,
        };
        return Least(Least(protocol, Ports.Of(kind, Protocol)), HasAllSourcePorts ? Fit.Full : Fit.Part);
    }

    /// <summary>
    /// Tells whether the protocol and the ports of another rule are all in those of this one.
    /// </summary>
    /// <param name="other">The other rule.</param>
    /// <returns><c>true</c> if that is certain.</returns>
    internal bool IncludesPorts(RuleState other)
    {
        var hasPorts = other.Protocol is "TCP" or "UDP";
        var isSame = Protocol is not null && Protocol == other.Protocol;

        // A rule for all protocols that names some ports is not about the protocols without ports.
        return (isSame || (Protocol == AnyProtocol && other.Protocol is not null && (hasPorts || Ports.IsAll)))
            && ((hasPorts && Ports.IsAll) || Ports.Includes(other.Ports)) && (HasAllSourcePorts || SourcePorts.Includes(other.SourcePorts));
    }

    /// <summary>
    /// Tells whether the addresses of another rule for the same direction are all in those of this one, at one end. This is
    /// certain even if the plan does not show them, for example if both name the same application security group.
    /// </summary>
    /// <param name="other">The other rule.</param>
    /// <param name="inbound">The direction.</param>
    /// <param name="own">Whether to compare the end behind the security group. Everything there is in the virtual network.</param>
    /// <returns><c>true</c> if that is certain.</returns>
    internal bool IncludesEnd(RuleState other, bool inbound, bool own)
    {
        var peers = End(inbound, own);
        return (own && peers.Exists(peer => peer.Kind == PeerKind.VirtualNetwork)) || !other.End(inbound, own).Exists(wanted => !peers.Exists(peer => peer.Includes(wanted)));
    }

    /// <summary>Gets a value indicating whether the rule applies to traffic from every port.</summary>
    internal bool HasAllSourcePorts => SourcePorts.IsAll;

    /// <summary>
    /// Returns the smaller of two fits.
    /// </summary>
    /// <param name="left">One.</param>
    /// <param name="right">The other.</param>
    /// <returns>The smaller one.</returns>
    internal static Fit Least(Fit left, Fit right) => left < right ? left : right;

    /// <summary>
    /// Returns the values of an attribute that has a form for one value and one for several. Both can be set.
    /// </summary>
    /// <param name="node">The rule.</param>
    /// <param name="attribute">The form for one value; the other one ends with an <c>s</c>, or with <c>es</c>.</param>
    /// <returns>The values.</returns>
    internal static List<StateNode> Values(StateNode node, string attribute)
    {
        // A rule that cannot be read has the same gap in both.
        var values = node[attribute].Filled();
        var plural = attribute.EndsWith('x') ? "es" : "s";
        return node.Gap == StateGap.None ? [.. values, .. node[attribute + plural].Filled()] : values;
    }

    /// <summary>
    /// Reads one end of the traffic.
    /// </summary>
    /// <param name="node">The rule.</param>
    /// <param name="end">The first word of the attributes.</param>
    /// <param name="groups">Reads the application security groups of an attribute.</param>
    /// <returns>The values; never empty.</returns>
    private static CompactList<Peer> Peers(StateNode node, string end, Func<StateNode, string, CompactList<Peer>> groups)
    {
        var peers = new CompactList<Peer>();
        Values(node, end + "_address_prefix").ForEach(value => peers.Add(Peer.Read(value)));
        if (node.Gap == StateGap.None)
        {
            peers.AddRange(groups(node, end + "_application_security_group_ids"));
        }

        // A rule always names both ends, so without any value the plan leaves it out.
        return peers.Count > 0 ? peers : [Peer.Unread(PeerKind.Unreadable, node[end + "_address_prefix"])];
    }

    /// <summary>
    /// Reads a value that is one of two words.
    /// </summary>
    /// <param name="node">The value.</param>
    /// <param name="yes">The word for <c>true</c>.</param>
    /// <param name="no">The word for <c>false</c>.</param>
    /// <returns>The value, or <c>null</c> for another one.</returns>
    private static bool? OneOf(StateNode node, string yes, string no)
    {
        var text = node.Text?.ToUpperInvariant();
        if (text == yes)
        {
            return true;
        }

        return text == no ? false : null;
    }
}
