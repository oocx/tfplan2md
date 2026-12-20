using Oocx.TfPlan2Md.Reporting;

namespace Oocx.TfPlan2Md.HtmlGeneration.Sections;

/// <summary>
/// Writes the module and resource navigator: one entry per module with its change counts, and a deep link per resource.
/// </summary>
/// <remarks>
/// The navigator is plain links, so it works without scripts; the current-section highlight follows from
/// <c>:target</c> in CSS. Live filtering and scroll-spy are alpha.2.
/// Related feature: docs/features/171-html-output/specification.md (§2.5 module/resource navigator).
/// </remarks>
internal static class NavigatorSection
{
    /// <summary>
    /// Writes the navigator, or nothing when the plan has no resource changes.
    /// </summary>
    /// <param name="context">The report context.</param>
    internal static void Write(HtmlReportContext context)
    {
        var modules = context.Model.ModuleChanges;
        if (modules.Count == 0)
        {
            return;
        }

        var html = context.Writer;
        html.Start("nav", "navigator").Attribute("aria-labelledby", "navigator-heading");
        html.Heading(2, "navigator-heading", "Resources");
        html.Start("ol");
        foreach (var module in modules)
        {
            html.Start("li").Attribute("data-fm", HtmlWriterExtensions.Number(context.Facets.ModuleSlot(module)));
            html.Start("details").Attribute("open");
            html.Start("summary");
            html.Start("a").Attribute("href", "#" + context.ModuleId(module));
            WriteBreakableAddress(html, ModuleLabel(module.ModuleAddress));
            html.End();
            NavigatorCounts.Write(html, module.Changes.SelectMany(ResourceFacetKeys.WithMergedChildren).ToList());
            html.End();
            WriteEntries(context, module.Changes);
            html.End();
            html.End();
        }

        html.End();
        html.End();
    }

    /// <summary>
    /// Writes one link per resource, with the child resources merged into a resource nested below it.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="changes">The resources.</param>
    private static void WriteEntries(HtmlReportContext context, IReadOnlyList<ResourceChangeModel> changes)
    {
        var html = context.Writer;
        html.Start("ol");
        foreach (var change in changes)
        {
            html.Start("li").Attribute("data-action", change.Action);
            ResourceFacetKeys.WriteAttributes(html, context.Facets, change);
            html.Start("a").Attribute("href", "#" + context.ResourceId(change));
            html.Element("span", ActionLabels.Icon(change.Action)).Text(" ");
            html.Start("span");
            WriteBreakableAddress(html, change.ModuleRelativeHeadingScope);
            html.End();
            html.End();
            if (change.MergedChildResources.Count > 0)
            {
                WriteEntries(context, change.MergedChildResources);
            }

            html.End();
        }

        html.End();
    }

    /// <summary>
    /// Writes an address with a line-break opportunity after each dot, so a long address in the narrow navigator wraps
    /// between its parts instead of inside a name.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="address">The address.</param>
    private static void WriteBreakableAddress(HtmlWriter html, string address)
    {
        var parts = address.Split('.');
        for (var index = 0; index < parts.Length; index++)
        {
            if (index > 0)
            {
                html.Text(".").Void("wbr");
            }

            html.Text(parts[index]);
        }
    }

    /// <summary>
    /// Returns the label of a module: <c>root</c> or its address.
    /// </summary>
    /// <param name="moduleAddress">The module address, empty for the root module.</param>
    /// <returns>The label.</returns>
    internal static string ModuleLabel(string moduleAddress)
        => string.IsNullOrWhiteSpace(moduleAddress) ? "root" : moduleAddress;
}
