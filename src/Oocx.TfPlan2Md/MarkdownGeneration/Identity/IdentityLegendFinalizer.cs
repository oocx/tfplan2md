using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Identity;

/// <summary>
/// Finalizes one output scope (a resource's <c>&lt;details&gt;</c> block or a drift entry): builds the identifier legend
/// from the markers in order of first appearance, decides same-name collisions on the values the scope shows, replaces
/// each marker with nothing or with <c> (id)</c>, and writes the legend at the anchor.
/// </summary>
/// <remarks>
/// Related decision: docs/adr-014-identity-resolution-and-legend-markers.md.
/// </remarks>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1506:Avoid excessive class coupling", Justification = "Scope finalization combines markers, legend rows and text placement by design (ADR-014).")]
internal static class IdentityLegendFinalizer
{
    /// <summary>Closing tag before which the legend goes when the scope has no anchor.</summary>
    private const string DetailsClose = "</details>";

    /// <summary>
    /// Finalizes a scope's text.
    /// </summary>
    /// <param name="text">The scope text, with markers and at most one anchor.</param>
    /// <param name="table">The marker table the markers belong to.</param>
    /// <returns>The finalized text.</returns>
    internal static string Finalize(string text, IdentityMarkerTable table)
    {
        var entries = new List<IdentityMarkerEntry>();
        foreach (var (_, index) in IdentityMarkers.Find(text))
        {
            if (table.TryGet(index, out var entry))
            {
                entries.Add(entry);
            }
        }

        var rows = entries
            .SelectMany(entry => entry.Rows)
            .DistinctBy(row => (row.Id.ToLowerInvariant(), row.Name, row.Source))
            .ToList();

        var colliding = entries
            .Where(entry => entry.CollisionName is not null && entry.Rows.Count > 0)
            .GroupBy(entry => entry.CollisionName!, System.StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Select(entry => entry.Rows[0].Id.ToLowerInvariant()).Distinct(System.StringComparer.Ordinal).Count() > 1)
            .Select(group => group.Key)
            .ToHashSet(System.StringComparer.OrdinalIgnoreCase);

        var result = IdentityMarkers.Replace(text, index =>
            table.TryGet(index, out var entry)
                && entry.SuffixId is not null
                && entry.CollisionName is not null
                && colliding.Contains(entry.CollisionName)
                ? $" ({entry.SuffixId})"
                : string.Empty);

        return rows.Count == 0 ? IdentityMarkers.RemoveAnchors(result) : InsertLegend(result, IdentityLegendRenderer.Render(rows));
    }

    /// <summary>
    /// Writes the legend at the first anchor, or before the scope's last closing <c>&lt;/details&gt;</c>.
    /// </summary>
    private static string InsertLegend(string text, string legend)
    {
        var anchor = IdentityMarkers.FindAnchor(text);
        if (anchor.Success)
        {
            var builder = new StringBuilder(text.Length + legend.Length);
            builder.Append(text, 0, anchor.Index);
            builder.Append(legend);
            builder.Append(IdentityMarkers.RemoveAnchors(text[(anchor.Index + anchor.Length)..]));
            return builder.ToString();
        }

        var close = text.LastIndexOf(DetailsClose, System.StringComparison.Ordinal);
        if (close < 0)
        {
            return text + "\n" + legend;
        }

        var prefix = text[..close];
        var separator = "\n\n";
        if (prefix.EndsWith("\n\n", System.StringComparison.Ordinal))
        {
            separator = string.Empty;
        }
        else if (prefix.EndsWith('\n'))
        {
            separator = "\n";
        }

        return prefix + separator + legend + "\n" + text[close..];
    }
}

/// <summary>
/// Renders the collapsed <c>🆔 Identifiers (N)</c> legend.
/// </summary>
internal static class IdentityLegendRenderer
{
    /// <summary>
    /// Renders the legend for the given rows.
    /// </summary>
    /// <param name="rows">The rows, in order of first appearance.</param>
    /// <returns>The legend markdown, ending with a blank line.</returns>
    internal static string Render(IReadOnlyList<IdentityLegendRow> rows)
    {
        var builder = new StringBuilder();
        builder.Append("<details><summary>🆔 Identifiers (")
            .Append(rows.Count.ToString(System.Globalization.CultureInfo.InvariantCulture))
            .Append(")</summary>\n\n");
        builder.Append("| Name | ID | Source |\n");
        builder.Append("| ------ | ---- | -------- |\n");
        foreach (var row in rows)
        {
            builder.Append("| ").Append(EscapeText(row.Name))
                .Append(" | ").Append(MarkdownHelpers.FormatCodeTable(row.Id))
                .Append(" | ").Append(EscapeText(row.Source))
                .Append(" |\n");
        }

        builder.Append("\n</details>\n\n");
        return builder.ToString();
    }

    /// <summary>
    /// Escapes untrusted text for a plain table cell, so names cannot break the table or inject HTML.
    /// </summary>
    private static string EscapeText(string text)
        => MarkdownHelpers.EscapeMarkdownTableCell(text)
            .Replace("<", "&lt;", System.StringComparison.Ordinal)
            .Replace(">", "&gt;", System.StringComparison.Ordinal);
}
