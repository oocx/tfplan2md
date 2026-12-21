using Oocx.TfPlan2Md.HtmlGeneration.Sections;
using Oocx.TfPlan2Md.RenderTargets;
using Oocx.TfPlan2Md.Reporting;

namespace Oocx.TfPlan2Md.HtmlGeneration.Views;

/// <summary>
/// Writes one resource in the generic view: an <c>&lt;article&gt;</c> with a collapsible body that holds every
/// attribute row, the notes, findings and the child resources merged into it.
/// </summary>
/// <remarks>
/// Completeness by construction (ADR-013): the view starts from every row in the model, including the inline child
/// rows and child resources that parent-child grouping moved into the markdown child tables. A provider view
/// (<see cref="IHtmlResourceView"/>) adds its parts above and below the attribute table and takes the rows it writes
/// out of it. Resource types with a markdown provider view but no HTML view get a note that their specialised HTML
/// view is not yet available.
/// Related feature: docs/features/146 and 163 (generic attribute tables), docs/features/171-html-output/architecture.md
/// (§3.4 completeness by construction, §3.7 step 2).
/// </remarks>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "The resource card composes every part of a resource (docs/features/171-html-output/).")]
internal static class ResourceView
{
    /// <summary>
    /// Writes a resource.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="change">The resource.</param>
    /// <param name="headingLevel">The level of the resource heading.</param>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "The resource card composes every part of a resource.")]
    internal static void Write(HtmlReportContext context, ResourceChangeModel change, int headingLevel)
    {
        var html = context.Writer;
        using var values = context.Values.BeginResource(change);
        var id = context.ResourceId(change);
        var parts = context.Views.TryGetValue(change.Type, out var view) ? view.Prepare(context, change) : null;
        html.Start("article", "resource").Attribute("id", id).Attribute("data-action", change.Action).Attribute("data-address", change.Address);
        context.BeginResource(change, id);
        html.Start("details");
        if (parts?.Open ?? IsOpen(context.Model.DetailsDisplayMode, change))
        {
            html.Attribute("open");
        }

        html.Start("summary");
        ResourceSummaryLine.Write(html, change, headingLevel, context.Values.SummaryDetails(change));
        html.End();

        html.Start("div");
        html.Start("p").Text("Address ").StartCode(change.Address).Attribute("data-copy").Text(change.Address).End().End();
        if (parts is null && context.SpecialisedResourceTypes.Contains(change.Type))
        {
            html.Start("p", "note").Attribute("role", "note").Attribute("data-tone", "notice")
                .Text("🚧\u00A0Specialised view not yet available in the HTML report; all attributes are shown as generic rows.").End();
        }

        ResourceNotes.Write(html, change);
        parts?.WriteBeforeTable?.Invoke(context);
        AttributeTableView.Write(context, change, parts);
        parts?.WriteAfterTable?.Invoke(context);
        foreach (var row in context.LargeRows(change).Where(row => parts?.Claimed.Contains(row) != true))
        {
            LargeValueView.Write(context, change, row);
        }
        IdentityLegendView.Write(context, values.Legend);
        ChildResourcesView.Write(context, change, headingLevel);
        FindingsSection.WriteResourceFindings(html, change);
        ResourceNotes.WriteActions(html, change);
        html.End();

        html.End();
        html.End();
    }

    /// <summary>
    /// Decides whether a resource starts expanded, like the markdown <c>--details</c> option.
    /// </summary>
    /// <param name="mode">The display mode.</param>
    /// <param name="change">The resource.</param>
    /// <returns><c>true</c> to write the <c>open</c> attribute.</returns>
    private static bool IsOpen(DetailsDisplayMode mode, ResourceChangeModel change) => mode switch
    {
        DetailsDisplayMode.Open => true,
        DetailsDisplayMode.Closed => false,
        _ => change.CodeAnalysisFindings.Count > 0,
    };

}
