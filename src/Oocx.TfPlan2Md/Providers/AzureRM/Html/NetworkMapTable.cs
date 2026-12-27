using Oocx.TfPlan2Md.HtmlGeneration;
using Oocx.TfPlan2Md.HtmlGeneration.Explanations;
using Oocx.TfPlan2Md.HtmlGeneration.Views;
using Oocx.TfPlan2Md.Providers.AzureRM.Networks;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Collections;
using Oocx.TfPlan2Md.Reporting.Masking;
using Oocx.TfPlan2Md.Reporting.Networks;
using Oocx.TfPlan2Md.Reporting.States;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Html;

/// <summary>
/// Lists the address space of a virtual network, its subnets and the networks it is peered with.
/// </summary>
/// <remarks>
/// Azure reserves the first four addresses and the last one of each subnet; the smallest IPv4 subnet is /29.
/// Source, checked on 2026-12-26: https://learn.microsoft.com/azure/virtual-network/virtual-networks-faq (section
/// "Configuration"). It does not say what applies to a subnet with several ranges, so such a subnet has no number.
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 5).
/// </remarks>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Joins the network model with the shared table (docs/features/171-html-output/).")]
internal static class NetworkMapTable
{
    /// <summary>The addresses Azure reserves in each subnet.</summary>
    private const int Reserved = 5;

    /// <summary>The prefix of the smallest subnet.</summary>
    private const int LongestPrefix = 29;

    /// <summary>
    /// Writes the table.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="network">The network.</param>
    /// <param name="open">Whether the table is open.</param>
    internal static void Write(HtmlReportContext context, VirtualNetwork network, bool open)
    {
        var html = context.Writer;
        var table = new DataTableView(html, "Address space, subnets and peered networks", open, "Subnet", "Range", "Usable addresses", "Change");
        table.Row().Text("Address space");
        table.Cell();
        WriteRanges(html, network.SpaceBefore, network.SpaceAfter);
        table.Cell().Text("-");
        table.Cell().Text(SpaceChange(network));
        var clashes = NetworkNotes.Clashes(network);
        var subnets = new CompactList<Subnet>();
        network.Subnets.ForEach(subnet => subnets.Insert(subnet, (left, right) => string.CompareOrdinal(SortKey(left), SortKey(right))));
        foreach (var subnet in subnets)
        {
            table.Row();
            WriteName(context, subnet);
            table.Cell();
            WriteRanges(html, subnet.Before, subnet.After);
            table.Cell().Text(Usable(subnet));
            table.Cell();
            WriteChange(html, subnet, clashes, NetworkNotes.NotCovered(network, subnet).Count > 0);
        }

        foreach (var peer in network.Peers.FindAll(peer => peer.Name.Length > 0))
        {
            table.Row().Code(peer.Name).Text(" (peered)");
            table.Cell();
            WriteRanges(html, null, peer.Network?.SpaceAfter);
            table.Cell().Text("-");
            table.Cell();
            WriteClash(html, peer.Clash(network));
        }

        table.End();
    }

    /// <summary>
    /// Returns a text that sorts subnets by their first range, with those without a readable range at the end.
    /// </summary>
    /// <param name="subnet">The subnet.</param>
    /// <returns>The text.</returns>
    private static string SortKey(Subnet subnet) => (subnet.After ?? subnet.Before) is { Known: [var first, ..] } ? first.SortKey : "9";

    /// <summary>
    /// Says how the address space changes.
    /// </summary>
    /// <param name="network">The network.</param>
    /// <returns>The words.</returns>
    private static string SpaceChange(VirtualNetwork network)
    {
        var action = network.Resource.Action;
        if (action != TerraformActions.Update)
        {
            return ActionLabels.Label(action);
        }

        if (network.ChangesSpace)
        {
            return ActionLabels.Label(TerraformActions.Update);
        }

        return ((network.SpaceBefore!.Gaps | network.SpaceAfter!.Gaps) & StateGap.Sensitive) != StateGap.None ? "Not compared, sensitive" : ActionLabels.Label(TerraformActions.NoOp);
    }

    /// <summary>
    /// Writes the name of a subnet, with a link to its card if it has one.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="subnet">The subnet.</param>
    private static void WriteName(HtmlReportContext context, Subnet subnet)
    {
        var name = NetworkNotes.SubnetName(subnet);
        if (subnet.Resource is { } resource && context.FindCard(resource.Address) is { } card)
        {
            context.WriteCardLink(card, name);
        }
        else
        {
            context.Writer.Code(name);
        }
    }

    /// <summary>
    /// Writes the ranges on both sides of the change and marks the ones that are only on one side.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="before">The ranges before the change, or <c>null</c>.</param>
    /// <param name="after">The ranges after the change, or <c>null</c>.</param>
    private static void WriteRanges(HtmlWriter html, AddressRanges? before, AddressRanges? after)
    {
        var old = Texts(before);
        var current = Texts(after);
        var sides = before is not null && after is not null;
        var first = true;
        foreach (var text in old)
        {
            if (!sides || !current.Contains(text))
            {
                Write(text, "del");
            }
        }

        foreach (var text in current)
        {
            Write(text, old.Contains(text) ? null : "ins");
        }

        if (old.Count + current.Count == 0)
        {
            html.Text(before is null && after is null ? "-" : "Not in the plan");
        }

        void Write(string text, string? edit)
        {
            html.Text(first ? string.Empty : ", ");
            first = false;
            ValueView.WriteScalar(html, text, text == SensitiveValueTokens.Placeholder, sides ? edit : null);
        }
    }

    /// <summary>
    /// Returns the ranges as the table shows them.
    /// </summary>
    /// <param name="ranges">The ranges, or <c>null</c>.</param>
    /// <returns>The texts, each once.</returns>
    private static List<string> Texts(AddressRanges? ranges)
        => ranges is null ? [] : ranges.Nodes.Select(node => node.Shown("Not a range")).Distinct(StringComparer.Ordinal).ToList();

    /// <summary>
    /// Returns the number of addresses that a subnet can give to resources after the change, or before it is destroyed.
    /// </summary>
    /// <param name="subnet">The subnet.</param>
    /// <returns>The number, or a hyphen if it is not certain.</returns>
    private static string Usable(Subnet subnet)
    {
        if ((subnet.After ?? subnet.Before) is not { Gaps: StateGap.None } ranges)
        {
            return "-";
        }

        AddressRange? only = null;
        foreach (var range in ranges.Known)
        {
            if (only is not null && !range.IsIpv6)
            {
                return "-";
            }

            only = range.IsIpv6 ? only : range;
        }

        return only is { Length: <= LongestPrefix } ? Ipv4RangeExplainer.Number((long)only.Count - Reserved) : "-";
    }

    /// <summary>
    /// Writes what happens to a subnet, and which other ranges it conflicts with.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="subnet">The subnet.</param>
    /// <param name="clashes">The subnets that share addresses.</param>
    /// <param name="isOutside">Whether the address space does not contain the subnet.</param>
    private static void WriteChange(HtmlWriter html, Subnet subnet, List<SubnetClash> clashes, bool isOutside)
    {
        html.Text(subnet.Action == TerraformActions.Unknown ? "Not compared, no readable name" : ActionLabels.Label(subnet.Action));
        foreach (var clash in clashes)
        {
            if (clash.First == subnet || clash.Second == subnet)
            {
                html.Text(". Overlaps ").Code(NetworkNotes.SubnetName(clash.First == subnet ? clash.Second : clash.First)).Text(" at ").Code(clash.Shared.Text);
            }
        }

        if (isOutside)
        {
            html.Text(". Outside the address space");
        }
    }

    /// <summary>
    /// Writes the ranges that a peered network shares with this one.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="clash">The shared ranges.</param>
    private static void WriteClash(HtmlWriter html, List<AddressRange> clash)
    {
        html.Text(clash.Count == 0 ? "-" : "Overlaps at ");
        for (var index = 0; index < clash.Count; index++)
        {
            html.Text(index == 0 ? string.Empty : ", ").Code(clash[index].Text);
        }
    }
}
