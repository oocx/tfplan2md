using Oocx.TfPlan2Md.Reporting.Values;

namespace Oocx.TfPlan2Md.HtmlGeneration.Views;

/// <summary>
/// Writes the identifier legend of a resource: every name the report shows in place of an identifier, with the
/// identifier and where the name came from.
/// </summary>
/// <remarks>
/// The markdown report writes the same legend per resource, as a collapsed "🆔 Identifiers" table.
/// Related feature: docs/features/147-guid-display-name-resolution/specification.md and
/// docs/features/171-html-output/architecture.md (§3.4, identities).
/// </remarks>
internal static class IdentityLegendView
{
    /// <summary>
    /// Writes the legend, or nothing when the resource shows no resolved name.
    /// </summary>
    /// <param name="context">The report context, whose popovers for the resource are written after the legend.</param>
    /// <param name="legend">The identifiers in order of first use.</param>
    internal static void Write(HtmlReportContext context, IReadOnlyList<DisplayIdentity> legend)
    {
        var html = context.Writer;
        if (legend.Count == 0)
        {
            context.Popovers.End(html);
            return;
        }

        html.Start("details", "identifiers");
        html.Element("summary", $"🆔\u00A0Identifiers ({legend.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)})");
        html.Start("table");
        html.Start("thead").Start("tr");
        foreach (var header in (string[])["Name", "ID", "Source"])
        {
            html.Start("th").Attribute("scope", "col").Text(header).End();
        }

        html.End().End();
        html.Start("tbody");
        foreach (var identity in legend)
        {
            html.Start("tr");
            html.Element("td", identity.Name);
            html.Start("td").Code(identity.Id).End();
            html.Element("td", identity.Source);
            html.End();
        }

        html.End();
        html.End();
        html.End();
        context.Popovers.End(html);
    }
}
