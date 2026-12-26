using Oocx.TfPlan2Md.HtmlGeneration;
using Oocx.TfPlan2Md.HtmlGeneration.Views;
using Oocx.TfPlan2Md.Providers.AzureRM.Networks;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.States;
using Oocx.TfPlan2Md.Reporting.Values;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Html;

/// <summary>
/// Shows the address space of a virtual network with its subnets to scale, before and after the change.
/// </summary>
/// <remarks>
/// The map is in the card of the network. If the network does not change and has no card, it is in the card of its first
/// changed subnet.
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 5).
/// </remarks>
/// <param name="resourceType">The resource type.</param>
/// <param name="maps">The networks of the plan.</param>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Joins the network model with the shared drawing and table views (docs/features/171-html-output/).")]
internal sealed class NetworkMapHtmlView(string resourceType, NetworkMaps maps) : IHtmlResourceView
{
    /// <inheritdoc/>
    public string ResourceType { get; } = resourceType;

    /// <inheritdoc/>
    public HtmlResourceViewParts? Prepare(HtmlReportContext context, ResourceChangeModel change)
        => context.Insights.Options.NetworkMap && maps.MapOf(context.Model, change) is { } network
            ? new HtmlResourceViewParts { WriteBeforeTable = report => Write(report, network) }
            : null;

    /// <summary>
    /// Writes the drawings, the table and what they leave out.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="network">The network.</param>
    private static void Write(HtmlReportContext context, VirtualNetwork network)
    {
        var isComplete = NetworkMapDrawing.Write(context, network);
        NetworkMapTable.Write(context, network, open: !isComplete);
        WriteRemarks(new RemarksView(context.Writer), network);
    }

    /// <summary>
    /// Says what the map leaves out.
    /// </summary>
    /// <param name="remarks">Writes the list.</param>
    /// <param name="network">The network.</param>
    private static void WriteRemarks(RemarksView remarks, VirtualNetwork network)
    {
        remarks.Next().Text("This shows only subnets in this plan. Other subnets can use space that looks empty.");
        var gaps = Gaps(network.SpaceBefore) | Gaps(network.SpaceAfter);
        var hasIpv6 = HasIpv6(network.SpaceBefore) || HasIpv6(network.SpaceAfter);
        foreach (var subnet in network.Subnets)
        {
            gaps |= Gaps(subnet.Before) | Gaps(subnet.After);
            hasIpv6 = hasIpv6 || HasIpv6(subnet.Before) || HasIpv6(subnet.After);
        }

        if (gaps != StateGap.None)
        {
            remarks.Next().Text($"Ranges that are {RemarksView.Reasons(gaps)} are not drawn and were not checked for overlaps.");
        }

        if (hasIpv6)
        {
            remarks.Next().Text("IPv6 ranges are only in the table.");
        }

        if (network.PossibleSubnets.Count > 0)
        {
            remarks.WriteNames(string.Empty, network.PossibleSubnets.ConvertAll(subnet => subnet.Address), " may belong to this network. The plan does not say it, so they are not shown.");
        }

        foreach (var peer in network.Peers)
        {
            if (Remark(peer) is { } text)
            {
                var html = remarks.Next();
                _ = peer.Name.Length == 0 ? html.Text("A peered network") : html.Text("The peered network ").Code(peer.Name);
                html.Text(text);
            }
        }

        remarks.End();
    }

    /// <summary>
    /// Returns why ranges cannot be read.
    /// </summary>
    /// <param name="ranges">The ranges, or <c>null</c>.</param>
    /// <returns>The reasons.</returns>
    private static StateGap Gaps(AddressRanges? ranges) => ranges?.Gaps ?? StateGap.None;

    /// <summary>
    /// Tells whether there is an IPv6 range.
    /// </summary>
    /// <param name="ranges">The ranges, or <c>null</c>.</param>
    /// <returns><c>true</c> if there is one.</returns>
    private static bool HasIpv6(AddressRanges? ranges)
    {
        foreach (var range in ranges?.Known ?? [])
        {
            if (range.IsIpv6)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Says why the range of a peered network was not compared.
    /// </summary>
    /// <param name="peer">The peered network.</param>
    /// <returns>The end of the sentence, or <c>null</c> if it was compared.</returns>
    private static string? Remark(PeeredNetwork peer) => peer switch
    {
        { OnlySubnets: true } => " is peered only with single subnets, so the address spaces were not compared.",
        { Network: null } => " is not in this plan, so its range could not be compared.",
        { Network.SpaceAfter: null } => " is destroyed.",
        { Network.SpaceAfter.Gaps: not StateGap.None and var gaps } => $" has ranges that are {RemarksView.Reasons(gaps)}. They were not compared.",
        _ => null,
    };
}
