using Oocx.TfPlan2Md.Reporting.Collections;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Traffic;

/// <summary>
/// A protocol with a range of ports that no rule of a security group splits further.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 6).
/// </remarks>
/// <param name="protocol">The protocol.</param>
/// <param name="low">The first port; 0 for a protocol without ports and for the ports that no rule names.</param>
/// <param name="high">The last port.</param>
internal sealed class TrafficKind(string protocol, int low = 0, int high = 0)
{
    /// <summary>The protocols with ports.</summary>
    private static readonly string[] WithPorts = ["TCP", "UDP"];

    /// <summary>The protocols without ports.</summary>
    private static readonly string[] WithoutPorts = ["ICMP", "ESP", "AH"];

    /// <summary>Gets the protocol.</summary>
    internal string Protocol { get; } = protocol;

    /// <summary>Gets the first port; 0 for a protocol without ports and for the ports that no rule names.</summary>
    internal int Low { get; } = low;

    /// <summary>Gets the last port.</summary>
    internal int High { get; } = high;

    /// <summary>Gets a value indicating whether the protocol has ports.</summary>
    internal bool HasPorts => Protocol is "TCP" or "UDP";

    /// <summary>Gets a value indicating whether it has all traffic of the protocol that no rule names by port.</summary>
    internal bool IsRest => High == 0;

    /// <summary>Gets a value indicating whether no rule names a port of the protocol.</summary>
    internal bool IsWhole { get; private init; }

    /// <summary>
    /// Splits all traffic so that a rule applies to all or nothing of each part, as far as it can be read.
    /// </summary>
    /// <param name="rules">The rules.</param>
    /// <returns>The parts, those that no rule names by port at the end.</returns>
    internal static CompactList<TrafficKind> Split(CompactList<RuleState> rules)
    {
        var kinds = new CompactList<TrafficKind>();
        var rests = new CompactList<TrafficKind>();
        foreach (var name in WithPorts)
        {
            var named = kinds.Count;
            if (AddPorts(kinds, name, rules.FindAll(rule => rule.Protocol is null or RuleState.AnyProtocol || rule.Protocol == name)))
            {
                rests.Add(new TrafficKind(name) { IsWhole = kinds.Count == named });
            }
        }

        foreach (var name in WithoutPorts)
        {
            kinds.Add(new TrafficKind(name) { IsWhole = true });
        }

        kinds.AddRange(rests);
        return kinds;
    }

    /// <summary>
    /// Splits the ports of a protocol where a range of a rule starts or ends.
    /// </summary>
    /// <param name="kinds">The list to add the named ports to.</param>
    /// <param name="name">The protocol.</param>
    /// <param name="rules">The rules for it.</param>
    /// <returns><c>true</c> if there are ports that no rule names.</returns>
    private static bool AddPorts(CompactList<TrafficKind> kinds, string name, CompactList<RuleState> rules)
    {
        // The number of ranges that start at a port, and that end before it.
        var starts = new int[PortSet.Last + 2];
        var ends = new int[PortSet.Last + 2];
        rules.ForEach(rule => rule.Ports.Ranges.ForEach(range =>
        {
            starts[Math.Max(range.Low, 1)]++;
            ends[range.High + 1]++;
        }));

        var depth = 0;
        var first = 1;
        var hasRest = false;
        for (var port = 1; port <= PortSet.Last + 1; port++)
        {
            if (port <= PortSet.Last && starts[port] + ends[port] == 0)
            {
                continue;
            }

            if (port > first && depth > 0)
            {
                kinds.Add(new TrafficKind(name, first, port - 1));
            }
            else if (port > first)
            {
                hasRest = true;
            }

            depth += starts[port] - ends[port];
            first = port;
        }

        return hasRest;
    }
}
