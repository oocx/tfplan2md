using Oocx.TfPlan2Md.HtmlGeneration;
using Oocx.TfPlan2Md.Reporting.Collections;
using Oocx.TfPlan2Md.Reporting.States;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Traffic;

/// <summary>
/// The ports of a security rule.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 6).
/// </remarks>
internal sealed class PortSet
{
    /// <summary>The highest port.</summary>
    internal const int Last = 65535;

    /// <summary>Gets all ports.</summary>
    internal static PortSet All { get; } = new() { IsStar = true, IsAll = true };

    /// <summary>Gets the ports and ranges, other than one that has all ports.</summary>
    internal CompactList<PortRange> Ranges { get; } = [];

    /// <summary>Gets a value indicating whether the rule names <c>*</c>, which also stands for traffic without ports.</summary>
    internal bool IsStar { get; private set; }

    /// <summary>Gets a value indicating whether the rule has all ports. Port 0 is reserved and does not count.</summary>
    internal bool IsAll { get; private set; }

    /// <summary>Gets why some ports cannot be read; <see cref="StateGap.None"/> when all can.</summary>
    internal StateGap Gaps { get; private set; }

    /// <summary>
    /// Reads the ports.
    /// </summary>
    /// <param name="nodes">The values.</param>
    /// <returns>The ports.</returns>
    internal static PortSet Read(List<StateNode> nodes)
    {
        // A rule always has ports, so without any the plan leaves them out.
        var ports = new PortSet { Gaps = nodes.Count == 0 ? StateGap.Unexpected : StateGap.None };
        foreach (var node in nodes)
        {
            if (node.Text?.Trim() is not { } text)
            {
                ports.Gaps |= node.Gap == StateGap.None ? StateGap.Unexpected : node.Gap;
            }
            else if (text == "*")
            {
                ports.IsStar = ports.IsAll = true;
            }
            else if (!WellKnownPorts.TryParseRange(text, out var low, out var high))
            {
                ports.Gaps |= StateGap.Unexpected;
            }
            else if (low <= 1 && high == Last)
            {
                ports.IsAll = true;
            }
            else
            {
                ports.Ranges.Add(new PortRange(low, high));
            }
        }

        return ports;
    }

    /// <summary>
    /// Tells how the ports fit to those of some traffic.
    /// </summary>
    /// <param name="kind">The traffic. Its ports are either all in a range of this set or none is.</param>
    /// <param name="protocol">The protocol of the rule, or <c>null</c>.</param>
    /// <returns>How they fit.</returns>
    internal Fit Of(TrafficKind kind, string? protocol)
    {
        if (IsStar || (IsAll && kind.HasPorts))
        {
            return Fit.Full;
        }

        if (kind.HasPorts)
        {
            return !kind.IsRest && Ranges.Exists(range => range.Low <= kind.Low && range.High >= kind.High) ? Fit.Full : Unread();
        }

        // Only TCP and UDP have ports. A rule for all protocols that names ports is a rule for these two.
        return protocol == RuleState.AnyProtocol && !IsAll ? Unread() : Fit.Part;
    }

    /// <summary>
    /// Tells whether the ports of another rule are all in these.
    /// </summary>
    /// <param name="other">The other ports.</param>
    /// <returns><c>true</c> if they are, also for protocols without ports, where <c>*</c> has more than all numbers.</returns>
    internal bool Includes(PortSet other)
    {
        if (IsStar || other.Gaps != StateGap.None || other.IsStar)
        {
            return IsStar;
        }

        return IsAll || (!other.IsAll && !other.Ranges.Exists(range => !Ranges.Exists(own => own.Low <= range.Low && own.High >= range.High)));
    }

    /// <summary>
    /// Tells whether ports that cannot be read may fit.
    /// </summary>
    /// <returns>How they fit.</returns>
    private Fit Unread() => Gaps == StateGap.None ? Fit.None : Fit.Part;
}

/// <summary>
/// A range of ports.
/// </summary>
/// <param name="low">The first port.</param>
/// <param name="high">The last port.</param>
internal sealed class PortRange(int low, int high)
{
    /// <summary>Gets the first port.</summary>
    internal int Low { get; } = low;

    /// <summary>Gets the last port.</summary>
    internal int High { get; } = high;
}
