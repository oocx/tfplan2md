using Oocx.TfPlan2Md.Providers.AzureRM.Networks;
using Oocx.TfPlan2Md.Reporting.Networks;
using Oocx.TfPlan2Md.Reporting.States;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Traffic;

/// <summary>
/// The kinds of values that name one end of the traffic in a security rule.
/// </summary>
internal enum PeerKind
{
    /// <summary>Everything.</summary>
    Any,

    /// <summary>An address or an address range.</summary>
    Range,

    /// <summary>The service tag <c>VirtualNetwork</c>.</summary>
    VirtualNetwork,

    /// <summary>The service tag <c>Internet</c>.</summary>
    Internet,

    /// <summary>Another service tag. Its addresses are not in the plan.</summary>
    Tag,

    /// <summary>An application security group.</summary>
    Group,

    /// <summary>A value that is sensitive, known only after apply, or not understood.</summary>
    Unreadable,
}

/// <summary>
/// One value of a security rule that names an end of the traffic.
/// </summary>
/// <remarks>
/// The tag <c>AzureLoadBalancer</c> is the address 168.63.129.16. Source, checked on 2026-12-26:
/// https://learn.microsoft.com/azure/virtual-network/service-tags-overview.
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 6).
/// </remarks>
/// <param name="kind">The kind.</param>
/// <param name="text">The name for the reader.</param>
/// <param name="key">The text that is equal for equal values; empty if the value cannot be read.</param>
internal sealed class Peer(PeerKind kind, string text, string key)
{
    /// <summary>The name of the tag for the health probes of Azure.</summary>
    internal const string LoadBalancerName = "AzureLoadBalancer";

    /// <summary>Gets everything.</summary>
    internal static Peer Any { get; } = new(PeerKind.Any, "*", "*");

    /// <summary>Gets the virtual network.</summary>
    internal static Peer VirtualNetwork { get; } = new(PeerKind.VirtualNetwork, "VirtualNetwork", "VirtualNetwork");

    /// <summary>Gets the Internet.</summary>
    internal static Peer Internet { get; } = new(PeerKind.Internet, "Internet", "Internet");

    /// <summary>Gets the address that the health probes of Azure come from.</summary>
    internal static Peer LoadBalancer { get; } = Of(AddressRange.TryParse("168.63.129.16/32")!, LoadBalancerName);

    /// <summary>Gets the kind.</summary>
    internal PeerKind Kind { get; } = kind;

    /// <summary>Gets the name for the reader.</summary>
    internal string Text { get; } = text;

    /// <summary>Gets the text that is equal for equal values; empty if the value cannot be read.</summary>
    internal string Key { get; } = key;

    /// <summary>Gets the range of a <see cref="PeerKind.Range"/>.</summary>
    internal AddressRange? Range { get; private init; }

    /// <summary>Gets why a value cannot be read.</summary>
    internal StateGap Gap { get; private init; }

    /// <summary>Gets a value indicating whether it is the tag of a platform service, whose addresses are not public.</summary>
    internal bool IsPlatform => Kind == PeerKind.Tag && Key.StartsWith("AZUREPLATFORM", StringComparison.Ordinal);

    /// <summary>
    /// Tells whether a service tag is another one or its part for a region: <c>Storage</c> has <c>Storage.WestUS</c>.
    /// </summary>
    /// <param name="tag">The other service tag.</param>
    /// <returns><c>true</c> if all addresses of the other one belong to it.</returns>
    internal bool Contains(Peer tag) => (tag.Key + ".").StartsWith(Key + ".", StringComparison.Ordinal);

    /// <summary>
    /// Tells whether another value names only addresses that this one names too, whatever they are.
    /// </summary>
    /// <param name="other">The other value.</param>
    /// <returns><c>true</c> if that is certain.</returns>
    internal bool Includes(Peer other)
        => Kind == PeerKind.Any || (Kind == PeerKind.VirtualNetwork && other.Kind == PeerKind.Group) || (Kind == other.Kind && other.Key.Length > 0 && Kind switch
        {
            PeerKind.Range => Range!.Contains(other.Range!),
            PeerKind.Tag => Contains(other),
            _ => Key == other.Key,
        });

    /// <summary>
    /// Creates a value that cannot be read.
    /// </summary>
    /// <param name="kind">The kind, which the attribute can tell.</param>
    /// <param name="node">The value.</param>
    /// <returns>A value without a name.</returns>
    internal static Peer Unread(PeerKind kind, StateNode node)
        => new(kind, string.Empty, string.Empty) { Gap = node.Gap == StateGap.None ? StateGap.Unexpected : node.Gap };

    /// <summary>
    /// Reads an address prefix.
    /// </summary>
    /// <param name="node">The value.</param>
    /// <returns>What it names.</returns>
    internal static Peer Read(StateNode node)
    {
        if (node.Text?.Trim() is not { Length: > 0 } name)
        {
            return Unread(PeerKind.Unreadable, node);
        }

        var upper = name.ToUpperInvariant();
        switch (upper)
        {
            case "*" or "ANY":
                return Any;
            case "VIRTUALNETWORK":
                return VirtualNetwork;
            case "INTERNET":
                return Internet;
            case "AZURELOADBALANCER":
                return LoadBalancer;
        }

        if ((AddressRange.TryParse(name) ?? AddressRange.TryParse(name + (name.Contains(':', StringComparison.Ordinal) ? "/128" : "/32"))) is { } range)
        {
            return Of(range, name);
        }

        return char.IsAsciiLetter(name[0]) && name.All(character => char.IsAsciiLetterOrDigit(character) || character == '.')
            ? new Peer(PeerKind.Tag, name, upper)
            : Unread(PeerKind.Unreadable, node);
    }

    /// <summary>
    /// Creates a value from a range.
    /// </summary>
    /// <param name="range">The range.</param>
    /// <param name="name">The name for the reader.</param>
    /// <returns>The value.</returns>
    private static Peer Of(AddressRange range, string name) => new(PeerKind.Range, name, range.SortKey) { Range = range };
}
