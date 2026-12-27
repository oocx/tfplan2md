using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Networks;
using Oocx.TfPlan2Md.Reporting.States;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Networks;

/// <summary>
/// The address ranges of a network or a subnet on one side of a change, with the ones that cannot be read.
/// </summary>
/// <param name="nodes">The parts of the state that name the ranges.</param>
/// <param name="known">The ranges that can be read.</param>
/// <param name="gaps">Why the others cannot be read; <see cref="StateGap.None"/> when all can.</param>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 5, rule 2).
/// </remarks>
internal sealed class AddressRanges(IReadOnlyList<StateNode> nodes, IReadOnlyList<AddressRange> known, StateGap gaps)
{
    /// <summary>Gets the parts of the state that name the ranges.</summary>
    internal IReadOnlyList<StateNode> Nodes { get; } = nodes;

    /// <summary>Gets the ranges that can be read.</summary>
    internal IReadOnlyList<AddressRange> Known { get; } = known;

    /// <summary>Gets why the others cannot be read; <see cref="StateGap.None"/> when all can.</summary>
    internal StateGap Gaps { get; } = gaps;

    /// <summary>
    /// Reads the address space of a virtual network on one side of the change.
    /// </summary>
    /// <param name="network">The network.</param>
    /// <param name="before">Whether to read the side before the change.</param>
    /// <returns>The ranges, or <c>null</c> if the network does not exist on that side.</returns>
    internal static AddressRanges? Read(ResourceChangeModel network, bool before)
        => StateNode.Of(network, before) is { } state ? Read(state[VirtualNetwork.AddressSpace]) : null;

    /// <summary>
    /// Reads the ranges.
    /// </summary>
    /// <param name="attribute">The attribute with one range or a list.</param>
    /// <returns>The ranges.</returns>
    internal static AddressRanges Read(StateNode attribute)
    {
        var ranges = new List<AddressRange>();
        var unread = StateGap.None;
        var parts = attribute.Filled();
        foreach (var node in parts)
        {
            if (node.Text is { } text && AddressRange.TryParse(text) is { } range)
            {
                ranges.Add(range);
            }
            else
            {
                unread |= node.Gap == StateGap.None ? StateGap.Unexpected : node.Gap;
            }
        }

        if (parts.Count == 0)
        {
            // A network and a subnet always have a range, so the plan leaves it out.
            unread = StateGap.Unexpected;
        }

        return new AddressRanges(parts, ranges, unread);
    }

    /// <summary>
    /// Returns the addresses that both lists have.
    /// </summary>
    /// <param name="other">The other ranges.</param>
    /// <returns>The shared ranges.</returns>
    internal List<AddressRange> Shared(AddressRanges other)
    {
        var shared = new List<AddressRange>();
        foreach (var range in Known)
        {
            range.AddShared(other.Known, shared);
        }

        return shared;
    }

    /// <summary>
    /// Tells whether the ranges contain every address of a range.
    /// </summary>
    /// <param name="range">The range.</param>
    /// <returns><c>true</c> if one range contains it, or several do together.</returns>
    internal bool Cover(AddressRange range)
    {
        var parts = new List<AddressRange>();
        range.AddShared(Known, parts);

        // A part inside another part must not count twice.
        var count = 0.0;
        foreach (var part in parts)
        {
            count += parts.Exists(other => other.Length < part.Length && other.Contains(part)) ? 0 : part.Count;
        }

        return count >= range.Count;
    }
}
