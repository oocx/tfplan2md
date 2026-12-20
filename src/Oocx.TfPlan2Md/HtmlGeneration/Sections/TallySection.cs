using Oocx.TfPlan2Md.Reporting;

namespace Oocx.TfPlan2Md.HtmlGeneration.Sections;

/// <summary>
/// Writes the tally that the toolbar's live count counts.
/// </summary>
/// <remarks>
/// A CSS counter counts the tally entries that the filters leave visible. The tally comes before the toolbar in
/// document order, so the toolbar can show the counter, and it is laid out (only visually hidden), because an element
/// without a box does not count. The resource cards cannot be counted themselves: a closed <c>&lt;details&gt;</c> or a
/// container query applies style containment, which keeps the counter increments of nested children inside.
/// Related feature: docs/features/171-html-output/specification.md (§2.5 live counts), architecture.md (§3.5.1).
/// </remarks>
internal static class TallySection
{
    /// <summary>
    /// Writes the tally: a visually hidden list with one entry per resource, in navigator order, that carries the same
    /// filter attributes as the resource cards. Merged children follow their parent as entries of their own, so a
    /// child is counted when it matches the filters, whether its parent matches or not.
    /// </summary>
    /// <param name="context">The report context.</param>
    internal static void Write(HtmlReportContext context)
    {
        var html = context.Writer;
        html.Start("ol", "tally").Attribute("aria-hidden", "true");
        foreach (var module in context.Model.ModuleChanges)
        {
            html.Start("li").Attribute("data-fm", HtmlWriterExtensions.Number(context.Facets.ModuleSlot(module)));
            html.Start("ol");
            WriteEntries(context, module.Changes);
            html.End().End();
        }

        html.End();
    }

    /// <summary>
    /// Writes the tally entries of a list of resources, each followed by the entries of its merged children.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="changes">The resources.</param>
    private static void WriteEntries(HtmlReportContext context, IReadOnlyList<ResourceChangeModel> changes)
    {
        var html = context.Writer;
        foreach (var change in changes)
        {
            html.Start("li").Attribute("data-action", change.Action);
            ResourceFacetKeys.WriteAttributes(html, context.Facets, change);
            html.End();
            WriteEntries(context, change.MergedChildResources);
        }
    }
}
