using Oocx.TfPlan2Md.Reporting;

namespace Oocx.TfPlan2Md.HtmlGeneration.Views;

/// <summary>
/// Writes the child resources that parent-child grouping merged into a parent, each in the generic view, and the warning about children managed both inline and separately.
/// </summary>
/// <remarks>
/// Related feature: docs/features/068-parent-child-resource-grouping, docs/features/171-html-output/architecture.md (§3.4 completeness by construction).
/// </remarks>
internal static class ChildResourcesView
{
    /// <summary>
    /// Writes the child resources that parent-child grouping merged into the resource, each in the generic view.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="change">The parent resource.</param>
    /// <param name="headingLevel">The level of the parent's heading.</param>
    internal static void Write(HtmlReportContext context, ResourceChangeModel change, int headingLevel)
    {
        var html = context.Writer;
        foreach (var group in change.ChildResourceGroups.Where(group => group.HasMixedSources))
        {
            html.Start("p", "note").Attribute("role", "note").Attribute("data-tone", "warning")
                .Text($"⚠️\u00A0{group.Label}: this resource has children managed both inline and as separate resources. This configuration will cause conflicts.")
                .End();
        }

        if (change.MergedChildResources.Count == 0)
        {
            return;
        }

        var level = Math.Min(headingLevel + 1, 6);
        html.Start("section", "children").Attribute("aria-label", "Child resources of " + change.Address);
        html.Element(HtmlWriterExtensions.HeadingName(level), $"Child resources ({change.MergedChildResources.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)})");
        foreach (var child in change.MergedChildResources)
        {
            ResourceView.Write(context, child, Math.Min(level + 1, 6));
        }

        html.End();
    }
}
