using Oocx.TfPlan2Md.Reporting.Causes;

namespace Oocx.TfPlan2Md.HtmlGeneration.Views;

/// <summary>
/// Writes a drawing of replacement causes as a table: one row per connection, with both resources and the reason.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 3, rule 5).
/// </remarks>
internal static class CauseTable
{
    /// <summary>
    /// Writes the table, closed.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="chain">The drawing.</param>
    internal static void Write(HtmlReportContext context, CauseBranch chain)
    {
        var html = context.Writer;
        html.Start("details").Element("summary", "Show as table").Start("table", "stacked").Attribute("aria-label", "Causes and results").Start("thead").Start("tr");
        foreach (var header in new[] { "Resource", "Because of", "Reason" })
        {
            html.Start("th").Attribute("scope", "col").Text(header).End();
        }

        html.End().End().Start("tbody");
        WriteRows(context, chain, before: null);
        html.End().End().End();
    }

    /// <summary>
    /// Writes the row of a resource and the rows of what follows from it.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="branch">The resource with its place in the drawing.</param>
    /// <param name="before">The resource before it, or <c>null</c> at the start.</param>
    private static void WriteRows(HtmlReportContext context, CauseBranch branch, CauseNode? before)
    {
        var html = context.Writer;
        html.Start("tr").Start("th").Attribute("scope", "row").Text(ActionLabels.Label(branch.Node.Resource.Action) + " ");
        WriteAddress(html, branch.Node);
        html.End().Start("td");
        if (before is null)
        {
            html.Text("-");
        }
        else
        {
            WriteAddress(html, before);
        }

        html.End().Start("td");
        CauseNodeView.WriteNewValues(html, branch);
        if (!branch.IsLink)
        {
            CauseNodeView.WriteReasons(context, branch.Node, isStart: before is null);
        }

        html.End().End();
        foreach (var result in branch.Branches)
        {
            WriteRows(context, result, branch.Node);
        }
    }

    /// <summary>
    /// Writes the address of a resource, or the one that several instances share.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="node">The node.</param>
    private static void WriteAddress(HtmlWriter html, CauseNode node)
    {
        if (node.IsGroup)
        {
            // Instances in several modules share only the type and the name.
            var addresses = node.Instances.Select(instance => ReferenceTracer.WithoutIndex(instance.Address)).Distinct(StringComparer.Ordinal).ToList();
            html.Code(addresses.Count == 1 ? addresses[0] : $"{node.Resource.Type}.{node.Resource.Name}").Text(" (").Count(node.Instances.Count).Text(" instances)");
        }
        else
        {
            html.Code(node.Resource.Address);
        }
    }
}
