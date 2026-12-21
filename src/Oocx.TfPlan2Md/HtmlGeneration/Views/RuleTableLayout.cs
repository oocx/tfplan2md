using Oocx.TfPlan2Md.Reporting.Tables;

namespace Oocx.TfPlan2Md.HtmlGeneration.Views;

/// <summary>
/// How a rule table column is shown.
/// </summary>
internal enum RuleCellStyle
{
    /// <summary>Values as chips.</summary>
    Normal,

    /// <summary>Each value as its icon only, with the value as accessible name and tooltip (direction, access, TLS).</summary>
    Icons,

    /// <summary>A short value such as a priority; the header is abbreviated.</summary>
    Narrow,

    /// <summary>A text such as a description, which gets the most room.</summary>
    Wide,

    /// <summary>Unlabelled parts on one line (a protocol and its ports); a labelled part on a line of its own.</summary>
    Inline,
}

/// <summary>
/// One part of a shown column: the values of one column of the <see cref="ElementTable"/>.
/// </summary>
/// <param name="Source">The header of the table column.</param>
/// <param name="Label">The label before the part's values, such as <c>ports</c>, or <c>null</c> for none.</param>
internal sealed record RuleTablePart(string Source, string? Label = null);

/// <summary>
/// A column as the HTML rule table shows it: one or more table columns merged into one cell.
/// </summary>
/// <param name="Header">The header.</param>
/// <param name="Parts">The merged table columns, in order.</param>
/// <param name="Style">How the values are shown.</param>
/// <param name="Short">An abbreviated header, with <see cref="Header"/> as its title, or <c>null</c>.</param>
internal sealed record RuleTableColumn(string Header, IReadOnlyList<RuleTablePart> Parts, RuleCellStyle Style = RuleCellStyle.Normal, string? Short = null);

/// <summary>
/// Lays out the columns of every HTML rule table (firewall rule collections, firewall policy rule collections, NSG
/// rules) in the same compact way: icon-only direction, access and TLS inspection, the protocol and its ports in one
/// column, a narrow priority, and the most room for the description. Markdown keeps its own columns.
/// </summary>
/// <remarks>
/// The rules go by the neutral column headers, so a view gets them without its own layout.
/// Related feature: docs/features/171-html-output/decisions.md (Handoff 2026-12-21, preview feedback 4, and the
/// second round: ports in their own column, merged with the protocol).
/// </remarks>
internal static class RuleTableLayout
{
    /// <summary>The header of the column of a rule's other attributes, which the description cell takes, as in markdown.</summary>
    internal const string OtherAttributes = "Other attributes";

    /// <summary>The label of an NSG rule's source ports, which follow the protocol and the destination ports.</summary>
    private const string SourcePortsLabel = "source ports";

    /// <summary>The headers of the destination port columns: classic firewall and NSG rules, then policy rules.</summary>
    private static readonly string[] DestinationPorts = ["Destination Ports", "Ports"];

    /// <summary>
    /// Returns the shown columns of a table.
    /// </summary>
    /// <param name="columns">The table's columns.</param>
    /// <returns>The shown columns, each table column in exactly one of them.</returns>
    internal static IReadOnlyList<RuleTableColumn> For(IReadOnlyList<ElementColumn> columns)
    {
        var headers = columns.Select(column => column.Header).ToList();
        var used = new HashSet<string>(StringComparer.Ordinal);
        var shown = new List<RuleTableColumn>();
        foreach (var header in headers.Where(header => !used.Contains(header)))
        {
            used.Add(header);
            shown.Add(header switch
            {
                "Priority" => new RuleTableColumn(header, [new(header)], RuleCellStyle.Narrow, "Prio"),
                "Direction" => Merge("Access", RuleCellStyle.Icons, header, "Access", null),
                "Access" => new RuleTableColumn(header, [new(header)], RuleCellStyle.Icons),
                "TLS inspection" => new RuleTableColumn(header, [new(header)], RuleCellStyle.Icons, "TLS"),
                "Protocol" or "Protocols" => ProtocolAndPorts(header),
                "Source Addresses" => Merge("Source", RuleCellStyle.Normal, header, "Source IP Groups", null),
                "Destination Addresses" => Merge("Destination", RuleCellStyle.Normal, header, "Destination IP Groups", null),
                "Description" => Merge(header, RuleCellStyle.Wide, header, OtherAttributes, null),
                _ => new RuleTableColumn(header, [new(header)]),
            });
        }

        return shown;

        bool Has(string header) => headers.Contains(header, StringComparer.Ordinal);

        // The protocol and the destination ports on one line (TCP 443, 8080), an NSG rule's source ports on a line
        // below; without port columns the protocol stays alone.
        RuleTableColumn ProtocolAndPorts(string protocol)
        {
            var ports = Array.Find(DestinationPorts, candidate => Has(candidate) && !used.Contains(candidate));
            if (ports is null)
            {
                return new RuleTableColumn(protocol, [new(protocol)]);
            }

            used.Add(ports);
            List<RuleTablePart> parts = [new(protocol), new(ports)];
            if (Has("Source Ports") && used.Add("Source Ports"))
            {
                parts.Add(new("Source Ports", SourcePortsLabel));
            }

            return new RuleTableColumn(protocol + " / Ports", parts, RuleCellStyle.Inline);
        }

        RuleTableColumn Merge(string name, RuleCellStyle style, string first, string second, string? label)
        {
            if (!Has(second) || used.Contains(second))
            {
                // Addresses alone still read as "Source" and "Destination"; a direction without access keeps its name.
                return new RuleTableColumn(first.EndsWith(" Addresses", StringComparison.Ordinal) ? name : first, [new(first)], style);
            }

            used.Add(second);
            return new RuleTableColumn(name, [new(first), new(second, label)], style);
        }
    }
}
