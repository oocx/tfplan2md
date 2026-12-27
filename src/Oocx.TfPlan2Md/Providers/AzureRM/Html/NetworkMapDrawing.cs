using Oocx.TfPlan2Md.HtmlGeneration;
using Oocx.TfPlan2Md.HtmlGeneration.Explanations;
using Oocx.TfPlan2Md.HtmlGeneration.Views;
using Oocx.TfPlan2Md.Providers.AzureRM.Networks;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Networks;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Html;

/// <summary>
/// Draws each IPv4 range of a virtual network with the subnets in it. A range that grows or shrinks has one drawing, with
/// the larger range as its scale.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 5).
/// </remarks>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Joins the network model with the shared drawing (docs/features/171-html-output/).")]
internal static class NetworkMapDrawing
{
    /// <summary>
    /// Writes the drawings.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="network">The network.</param>
    /// <returns><c>true</c> if there is at least one and all subnets show their name; IPv6 ranges are not drawn.</returns>
    internal static bool Write(HtmlReportContext context, VirtualNetwork network)
    {
        var scales = new List<AddressRange>();
        foreach (var range in Known(network.SpaceBefore).Concat(Known(network.SpaceAfter)))
        {
            // Only the largest ranges get a drawing; the others are in one of them.
            if (!range.IsIpv6 && !scales.Exists(scale => scale.Contains(range)))
            {
                scales.RemoveAll(range.Contains);
                scales.Add(range);
            }
        }

        var isComplete = scales.Count > 0;
        foreach (var scale in scales)
        {
            isComplete &= WriteOne(context, network, scale);
        }

        return isComplete;
    }

    /// <summary>
    /// Returns the ranges that can be read.
    /// </summary>
    /// <param name="ranges">The ranges, or <c>null</c>.</param>
    /// <returns>The readable ranges.</returns>
    private static IReadOnlyList<AddressRange> Known(AddressRanges? ranges) => ranges?.Known ?? [];

    /// <summary>
    /// Writes a drawing.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="network">The network.</param>
    /// <param name="scale">The range that fills the width.</param>
    /// <returns><c>true</c> if all subnets show their name.</returns>
    private static bool WriteOne(HtmlReportContext context, VirtualNetwork network, AddressRange scale)
    {
        var before = Inside(scale, Known(network.SpaceBefore));
        var after = Inside(scale, Known(network.SpaceAfter));
        var isSame = IsSame(network, scale, before, after);
        var peers = network.Peers.FindAll(peer => Inside(scale, peer.Clash(network)).Count > 0);
        var clashes = NetworkNotes.Clashes(network).ConvertAll(clash => clash.Shared);
        peers.ForEach(peer => clashes.AddRange(peer.Clash(network)));
        clashes = Inside(scale, clashes);
        var name = $"Address map of {network.Name}, {scale.Text}";
        var rows = (before.Count > 0 && !isSame ? 1 : 0) + (after.Count > 0 ? 1 : 0) + peers.Count;
        var drawing = new ScaleDrawing(context.Writer, name, rows);
        var hatch = clashes.Count > 0 ? drawing.Hatch(context.Ids.Next("ht")) : null;
        var parts = scale.Length <= 30 ? 4u : 1u;
        for (var part = 0u; part < parts; part++)
        {
            drawing.Tick((double)part / parts, scale.Address((uint)(scale.Count / parts) * part));
        }

        if (before.Count > 0 && !isSame)
        {
            WriteRow(network.After is null ? "Destroyed" : "Before", before, [], isBefore: true);
        }

        if (after.Count > 0)
        {
            var title = network.Before is null ? "New" : "After";
            WriteRow(isSame ? "No change" : title, after, clashes, isBefore: false);
        }

        foreach (var peer in peers)
        {
            drawing.Row(peer.Name, "peered");
            Areas(drawing, "clash", scale, Inside(scale, peer.Clash(network)), hatch);
        }

        return drawing.End();

        void WriteRow(string title, List<AddressRange> spaces, List<AddressRange> marked, bool isBefore)
        {
            drawing.Row(title, spaces.Count == 1 ? spaces[0].Text : $"{HtmlWriterExtensions.Number(spaces.Count)} ranges");
            Areas(drawing, "space", scale, spaces, fill: null);
            Areas(drawing, "clash", scale, marked, hatch);
            WriteSubnets(drawing, network, scale, isBefore);
        }
    }

    /// <summary>
    /// Tells whether a drawing has nothing that changes, so that one row is enough.
    /// </summary>
    /// <param name="network">The network.</param>
    /// <param name="scale">The range of the drawing.</param>
    /// <param name="before">The address space in it before the change.</param>
    /// <param name="after">The address space in it after the change.</param>
    /// <returns><c>true</c> if both sides are the same.</returns>
    private static bool IsSame(VirtualNetwork network, AddressRange scale, List<AddressRange> before, List<AddressRange> after)
        => before.Count == after.Count && before.TrueForAll(range => after.Exists(other => other.SortKey == range.SortKey))
            && !network.Subnets.Exists(subnet => subnet.Kind != TerraformActions.NoOp && Inside(scale, Known(subnet.Before)).Count + Inside(scale, Known(subnet.After)).Count > 0);

    /// <summary>
    /// Returns the parts of ranges that a drawing shows.
    /// </summary>
    /// <param name="scale">The range that fills the width.</param>
    /// <param name="ranges">The ranges.</param>
    /// <returns>The parts.</returns>
    private static List<AddressRange> Inside(AddressRange scale, IReadOnlyList<AddressRange> ranges)
    {
        var inside = new List<AddressRange>();
        scale.AddShared(ranges, inside);
        return inside;
    }

    /// <summary>
    /// Draws areas without a label.
    /// </summary>
    /// <param name="drawing">The drawing.</param>
    /// <param name="cssClass">The class.</param>
    /// <param name="scale">The range that fills the width.</param>
    /// <param name="ranges">The areas.</param>
    /// <param name="fill">The fill, or <c>null</c>.</param>
    private static void Areas(ScaleDrawing drawing, string cssClass, AddressRange scale, List<AddressRange> ranges, string? fill)
    {
        foreach (var range in ranges)
        {
            var (from, to) = scale.Place(range);
            drawing.Area(cssClass, from, to, fill);
        }
    }

    /// <summary>
    /// Draws the subnets on one side of the change, the larger ones first, so a smaller one stays visible.
    /// </summary>
    /// <param name="drawing">The drawing.</param>
    /// <param name="network">The network.</param>
    /// <param name="scale">The range that fills the width.</param>
    /// <param name="isBefore">Whether it is the side before the change.</param>
    private static void WriteSubnets(ScaleDrawing drawing, VirtualNetwork network, AddressRange scale, bool isBefore)
    {
        // Large ranges first: a smaller one that overlaps them stays visible.
        var bars = new Dictionary<string, Action>(StringComparer.Ordinal);
        foreach (var subnet in network.Subnets)
        {
            foreach (var range in Known(isBefore ? subnet.Before : subnet.After))
            {
                if (scale.Shared(range) is { } shown)
                {
                    bars.Add($"{100 + range.Length} {range.SortKey} {100_000 + bars.Count}", () => WriteBar(drawing, scale, subnet, range, shown));
                }
            }
        }

        foreach (var bar in bars.Keys.Order(StringComparer.Ordinal))
        {
            bars[bar]();
        }
    }

    /// <summary>
    /// Writes the bar of a range.
    /// </summary>
    /// <param name="drawing">The drawing.</param>
    /// <param name="scale">The range of the drawing.</param>
    /// <param name="subnet">The subnet.</param>
    /// <param name="range">The range.</param>
    /// <param name="shown">The part of it in the drawing.</param>
    private static void WriteBar(ScaleDrawing drawing, AddressRange scale, Subnet subnet, AddressRange range, AddressRange shown)
    {
        var (from, to) = scale.Place(shown);
        var name = NetworkNotes.SubnetName(subnet);
        drawing.Bar(subnet.Kind, from, to, Symbol(subnet.Kind) + name, $"{name} {range.Text}, {Ipv4RangeExplainer.Number((long)range.Count)} addresses", hasTitle: true);
    }

    /// <summary>
    /// Returns the sign of a change, so that the colour is not the only one.
    /// </summary>
    /// <param name="kind">The kind of change.</param>
    /// <returns>The sign with a space, or nothing.</returns>
    private static string Symbol(string kind) => kind switch
    {
        TerraformActions.Create => "+ ",
        TerraformActions.Update => "~ ",
        TerraformActions.Replace => "± ",
        TerraformActions.Delete => "− ",
        _ => string.Empty,
    };
}
