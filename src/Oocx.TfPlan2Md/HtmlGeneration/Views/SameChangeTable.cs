using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.SameChanges;

namespace Oocx.TfPlan2Md.HtmlGeneration.Views;

/// <summary>
/// Writes the changes of a group of equal resources, and the further changes of the resources that differ, in the form
/// of an attribute table. The popovers of the values stay in the cards.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 2).
/// </remarks>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Shows every form of a value with the shared value views (docs/features/171-html-output/).")]
internal static class SameChangeTable
{
    /// <summary>The most further changes that are listed for one resource; its card shows all of them.</summary>
    internal const int MaxListed = 10;

    /// <summary>
    /// Writes the changes that all resources of a group have, with the values of the first one.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="group">The group.</param>
    internal static void WriteCommon(HtmlReportContext context, SameChangeGroup group)
    {
        Start(context.Writer, "Attribute", "The common change");
        context.Writer.Start("tbody");
        WriteChanges(context, group.Equal[0], group.Common);
        context.Writer.End().End();
    }

    /// <summary>
    /// Writes the further changes of each resource that differs.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="group">The group.</param>
    internal static void WriteDifferent(HtmlReportContext context, SameChangeGroup group)
    {
        var html = context.Writer;
        Start(html, "Resource and attribute", "Resources that differ");
        foreach (var (resource, extra) in group.Different)
        {
            html.Start("tbody").Start("tr").Attribute("data-element").Start("th").Attribute("scope", "rowgroup").Attribute("colspan", "3");
            context.WriteCardLink(resource, resource.NameWithInstanceSuffix);
            if (!string.IsNullOrEmpty(resource.ModuleAddress))
            {
                html.Text(" in ").Code(resource.ModuleAddress);
            }

            ResourceSummaryLine.WriteDetails(html, resource, context.Values.SummaryDetails(resource));
            html.End().End();
            WriteExtra(context, resource, extra);
            html.End();
        }

        foreach (var (larger, extra) in group.Larger)
        {
            html.Start("tbody").Start("tr").Attribute("data-element").Start("th").Attribute("scope", "rowgroup").Attribute("colspan", "3");
            html.Link(context.PlanInsights.Id(larger), $"{HtmlWriterExtensions.Number(larger.Equal.Count)} resources").Text(" that change in the same way").End().End();
            WriteExtra(context, larger.Equal[0], extra);
            html.End();
        }

        html.End();
    }

    /// <summary>
    /// Writes the changes that a group does not have, and how many are left out.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="resource">The resource that has them.</param>
    /// <param name="extra">The changes.</param>
    private static void WriteExtra(HtmlReportContext context, ResourceChangeModel resource, IReadOnlyList<ComparedChange> extra)
    {
        WriteChanges(context, resource, extra.Take(MaxListed));
        if (extra.Count > MaxListed)
        {
            WriteFact(context.Writer, $"{HtmlWriterExtensions.Number(extra.Count - MaxListed)} more changes in its card");
        }
    }

    /// <summary>
    /// Starts a table with its header row.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="first">The first column header.</param>
    /// <param name="label">The accessible name.</param>
    private static void Start(HtmlWriter html, string first, string label)
    {
        html.Start("table", "attr-table").Attribute("data-sides", "2").Attribute("aria-label", label).Start("thead").Start("tr");
        foreach (var header in new[] { first, "Before", "After" })
        {
            html.Start("th").Attribute("scope", "col").Text(header).End();
        }

        html.End().End();
    }

    /// <summary>
    /// Writes one row per change.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="resource">The resource that has the changes.</param>
    /// <param name="changes">The changes.</param>
    private static void WriteChanges(HtmlReportContext context, ResourceChangeModel resource, IEnumerable<ComparedChange> changes)
    {
        using var values = context.Values.BeginResource(resource);
        var html = context.Writer;
        var table = new AttributeTableContext(resource, context);
        foreach (var change in changes)
        {
            if (change.Row is not { } row)
            {
                WriteFact(html, change.Text!);
                continue;
            }

            html.Start("tr").Start("th").Attribute("scope", "row").Text(row.Name).End();
            foreach (var beforeSide in new[] { true, false })
            {
                html.Start("td");
                WriteSide(table, row, beforeSide, beforeSide ? "del" : "ins");
                html.End();
            }

            html.End();
        }
    }

    /// <summary>
    /// Writes a row without values.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="text">The text.</param>
    private static void WriteFact(HtmlWriter html, string text)
        => html.Start("tr").Start("td").Attribute("colspan", "3").Text(text).End().End();

    /// <summary>
    /// Writes one side of a change without popovers.
    /// </summary>
    /// <param name="table">The resource.</param>
    /// <param name="row">The attribute row.</param>
    /// <param name="beforeSide">Whether to write the value before the change.</param>
    /// <param name="edit">The element around the value.</param>
    internal static void WriteSide(AttributeTableContext table, AttributeChangeModel row, bool beforeSide, string edit)
    {
        var html = table.Report.Writer;
        var value = beforeSide ? row.Before : row.After;
        var isHidden = row.IsHidden(beforeSide);
        if (row.Collection is not null && !row.IsLarge)
        {
            ValueView.WriteCollection(html, row, beforeSide, withMarkers: true, table.ElementDisplay(row), popovers: null, explanations: null);
        }
        else if (row.IsLarge && !isHidden)
        {
            html.Text(string.IsNullOrEmpty(value) ? "-" : "large value, shown in the card");
        }
        else
        {
            ValueView.WriteValue(html, isHidden ? null : table.Display(row, value, beforeSide), value, isHidden, edit);
        }
    }
}
