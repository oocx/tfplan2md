using Oocx.TfPlan2Md.Reporting.Networks;

namespace Oocx.TfPlan2Md.HtmlGeneration.Views;

/// <summary>
/// Writes what is known about an address: its networks, those around it and those inside it.
/// Related feature: docs/features/171-html-output/specification-network-names.md (§5).
/// </summary>
internal static class AddressPopoverView
{
    private const int Listed = 8;

    /// <summary>
    /// Returns the name of a popover that has a resource ID to copy.
    /// </summary>
    /// <param name="explanation">The explanation in the popover.</param>
    /// <returns>The name, or <c>null</c> if <see cref="Write"/> writes only text.</returns>
    internal static string? GroupLabel(ValueExplanation explanation)
        => explanation.Sides.Any(side => IdOf(side.Address?.Name) is not null)
            ? "About " + string.Join(" and ", explanation.Sides.Select(side => side.Value).Distinct(StringComparer.Ordinal))
            : null;

    /// <summary>
    /// Writes the lines of the popover.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="address">The networks of the address.</param>
    /// <param name="next">The address that the popover describes after this one, or <c>null</c>. Lines that both have in common stand there.</param>
    internal static void Write(HtmlWriter html, ExplainedAddress address, ExplainedAddress? next)
    {
        if (address.Name is { } name)
        {
            WriteNetworks(html, address, name);
            if (IdOf(name) is { } id && id != IdOf(next?.Name))
            {
                html.Start("p").Element("small", "Resource ID").Text(" ").StartCode(id).Attribute("data-copy").Text(id).End().End();
            }

            var around = Around(address);
            foreach (var line in around.Take(Listed).Except(next is null ? [] : Around(next), StringComparer.Ordinal))
            {
                html.Start("p").Element("small", "In").Text(" " + line).End();
            }

            WriteMore(html, "p", around.Count);
        }

        if (address.Inside.Count > 0)
        {
            html.Element("p", "Contains these named networks and addresses:");
            html.Start("ul");
            foreach (var network in address.Inside.Take(Listed))
            {
                html.Start("li").Text($"{address.Names.NameOf(network)} ({network.Range.Shown})").End();
            }

            WriteMore(html, "li", address.Inside.Count);
            html.End();
        }

        if (Source(address) is { } source && source != (next is null ? null : Source(next)))
        {
            html.Start("p").Element("small", "Source: " + source).End();
        }
    }

    /// <summary>
    /// Describes the networks around an address. A network that the plan resizes is there with both ranges, and only the
    /// smaller one counts.
    /// </summary>
    private static List<string> Around(ExplainedAddress address)
    {
        var lines = new List<string>();
        var known = address.Name?.Networks.Select(Key).ToHashSet(StringComparer.Ordinal) ?? [];
        foreach (var network in (address.Name?.Around ?? []).Where(network => known.Add(Key(network))))
        {
            lines.Add($"{address.Names.NameOf(network)} ({network.Range.Shown}){(network.Description is null ? string.Empty : " — " + network.Description)}");
        }

        return lines;

        static string Key(NamedNetwork network) => network.Owner is null ? network.Range.SortKey + network.FullName : network.Owner + " " + network.FullName;
    }

    /// <summary>
    /// Returns the resource ID of a name that means only one resource.
    /// </summary>
    private static string? IdOf(AddressName? name) => name?.Networks is [var network] ? network.ResourceId : null;

    private static void WriteNetworks(HtmlWriter html, ExplainedAddress address, AddressName name)
    {
        foreach (var network in name.Networks.Take(Listed))
        {
            html.Start("p").Element("strong", address.Names.NameOf(network)).Text(name.IsInside ? $" ({network.Range.Shown})" : string.Empty);
            var resource = network.Resource?.Text;
            if ((network.Description ?? resource) is { } text)
            {
                html.Void("br").Text(text);
            }

            if (network.Description is not null && resource is not null)
            {
                html.Void("br").Text(resource);
            }

            if (Change(network.Change) is { } change)
            {
                html.Void("br").Text(change);
            }

            html.End();
        }

        WriteMore(html, "p", name.Networks.Count);
        var current = name.Networks.Count(network => !network.IsGone);
        if (current > 1 || (current == 0 && name.Networks.Count > 1))
        {
            var what = name.Networks[0].Range.IsSingle ? "resources have this address" : "networks use this range";
            html.Element("p", $"{HtmlWriterExtensions.Number(current > 1 ? current : name.Networks.Count)} {what}. The plan does not show which one is meant.");
        }
    }

    private static void WriteMore(HtmlWriter html, string element, int count)
    {
        if (count > Listed)
        {
            html.Element(element, $"and {HtmlWriterExtensions.Number(count - Listed)} more");
        }
    }

    private static string? Change(NetworkChange change) => change switch
    {
        NetworkChange.Added => "➕ Added by this plan",
        NetworkChange.Changed => "🔄 Changed by this plan",
        NetworkChange.Removed => "❌ Removed by this plan",
        NetworkChange.Left => "❌ Loses this range in this plan",
        NetworkChange.None or NetworkChange.Read => "Not changed by this plan",
        _ => null,
    };

    private static string? Source(ExplainedAddress address)
    {
        var networks = address.Name?.Networks ?? [];
        var sources = new List<string>();
        if (networks.Any(network => network.IsInFile))
        {
            sources.Add(address.Names.FileName ?? "network mapping file");
        }

        if (networks.Any(network => network.IsInPlan))
        {
            sources.Add("this plan");
        }

        return sources.Count == 0 ? null : string.Join(" and ", sources);
    }
}
