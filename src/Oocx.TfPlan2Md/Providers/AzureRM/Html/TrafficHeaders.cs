using System.Globalization;
using Oocx.TfPlan2Md.HtmlGeneration;
using Oocx.TfPlan2Md.HtmlGeneration.Views;
using Oocx.TfPlan2Md.Providers.AzureRM.Traffic;
using Oocx.TfPlan2Md.Reporting.Collections;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Html;

/// <summary>
/// Names the rows, columns and captions of a traffic matrix.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 6).
/// </remarks>
internal static class TrafficHeaders
{
    /// <summary>The most addresses or ports that a header names.</summary>
    private const int Named = 6;

    /// <summary>
    /// Writes the names of addresses.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="names">The names of networks and addresses.</param>
    /// <param name="slices">The addresses.</param>
    /// <param name="isOwn">Whether they are behind the security group.</param>
    internal static void WriteAddresses(HtmlWriter html, AddressNames names, CompactList<Slice> slices, bool isOwn)
    {
        for (var index = 0; index < Math.Min(slices.Count, Named); index++)
        {
            var slice = slices[index];
            html.Text(index == 0 ? string.Empty : ", ");
            if (isOwn && slice.Kind == SliceKind.VirtualNetwork)
            {
                html.Text(slices.Count == 1 || slice.IsRest ? "all other addresses" : "all addresses");
                continue;
            }

            _ = slice.Kind is SliceKind.Range or SliceKind.Group && slice.Peer != Peer.LoadBalancer ? html.Code(slice.Peer.Text) : html.Text(slice.Peer.Text);
            var name = slice is { Kind: SliceKind.Range, IsHidden: false } ? names.Find(slice.Peer.Text, change: null) : null;
            if (slices.Count == 1 && !isOwn)
            {
                AddressNameView.Write(html, name);
            }
            else
            {
                AddressNameView.WriteInline(html, name);
            }

            var more = slice switch
            {
                { IsRest: true } => "all other addresses",
                { Kind: SliceKind.Group } => "application security group",
                { Kind: SliceKind.Tag } => "service tag",
                { Kind: SliceKind.Range, IsHidden: false } when slice.Peer == Peer.LoadBalancer => "health probes",
                _ => string.Empty,
            };
            if (more.Length > 0)
            {
                _ = slices.Count == 1 && !isOwn ? html.Element("small", more) : html.Text($" ({more})");
            }
        }

        html.Text(More(slices.Count));
    }

    /// <summary>
    /// Writes the names of protocols and ports.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="kinds">The protocols and ports.</param>
    /// <param name="all">All that the rules of the group tell apart.</param>
    internal static void WriteKinds(HtmlWriter html, CompactList<TrafficKind> kinds, CompactList<TrafficKind> all)
    {
        // A rule for all traffic applies to each part, so all other parts have a column of their own.
        if (!all.Exists(kind => kind.IsRest && !kinds.Contains(kind)))
        {
            html.Text(kinds.Count == all.Count ? "All traffic" : "All other traffic");
            return;
        }

        var tcp = Ports(kinds, all, "TCP");
        var udp = Ports(kinds, all, "UDP");
        var others = kinds.FindAll(kind => !kind.HasPorts);
        var isBoth = tcp == udp;
        if (others.Count == 0 && (isBoth || tcp.Length * udp.Length == 0))
        {
            var first = kinds[0];
            var service = !kinds.Exists(kind => kind.Low != first.Low || kind.High != first.Low) ? WellKnownPorts.ShortName(first.Low) : null;
            var protocols = isBoth ? "TCP, UDP" : first.Protocol;
            html.Text(tcp.Length > 0 ? tcp : udp).Element("small", service is null ? protocols : $"{protocols}, {service}");
            return;
        }

        var isFirst = true;
        Write("TCP ", tcp);
        Write("UDP ", udp);
        others.ForEach(kind => Write(string.Empty, kind.Protocol));

        void Write(string protocol, string text)
        {
            if (text.Length > 0)
            {
                html.Text((isFirst ? string.Empty : "; ") + protocol + text);
                isFirst = false;
            }
        }
    }

    /// <summary>
    /// Returns the ports of a protocol.
    /// </summary>
    /// <param name="kinds">The protocols and ports of a column.</param>
    /// <param name="all">All that the rules of the group tell apart.</param>
    /// <param name="protocol">The protocol.</param>
    /// <returns>The ports; empty if the column has none.</returns>
    private static string Ports(CompactList<TrafficKind> kinds, CompactList<TrafficKind> all, string protocol)
    {
        var ports = kinds.FindAll(kind => kind.Protocol == protocol);
        if (ports.Exists(kind => kind.IsRest))
        {
            return ports.Count == all.FindAll(kind => kind.Protocol == protocol).Count ? "all ports" : "all other ports";
        }

        var names = new List<string>();
        for (var index = 0; index < ports.Count; index++)
        {
            var low = ports[index].Low;
            while (index + 1 < ports.Count && ports[index + 1].Low == ports[index].High + 1)
            {
                index++;
            }

            var high = ports[index].High;
            names.Add(low == high ? Number(low) : $"{Number(low)}–{Number(high)}");
        }

        return string.Join(", ", names.Take(Named)) + More(names.Count);
    }

    /// <summary>
    /// Returns the end of a list that does not name all items.
    /// </summary>
    /// <param name="count">The number of items.</param>
    /// <returns>The words, or an empty text.</returns>
    private static string More(int count) => count > Named ? $" and {Number(count - Named)} more" : string.Empty;

    /// <summary>
    /// Formats a number without culture.
    /// </summary>
    /// <param name="value">The number.</param>
    /// <returns>The digits.</returns>
    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
}
