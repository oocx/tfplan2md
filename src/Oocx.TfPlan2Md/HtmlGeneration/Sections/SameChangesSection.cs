using System.Globalization;
using Oocx.TfPlan2Md.HtmlGeneration.Views;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.SameChanges;

namespace Oocx.TfPlan2Md.HtmlGeneration.Sections;

/// <summary>
/// Writes the groups of resources that change in the same way: the common change once, then the resources that also
/// change something else, then the names of the equal ones. The cards of all these resources stay in their modules.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 2).
/// </remarks>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Writes one view from groups, resources and shared views (docs/features/171-html-output/).")]
internal static class SameChangesSection
{
    /// <summary>The id of the heading.</summary>
    private const string HeadingId = "same-changes-heading";

    /// <summary>
    /// Writes the section when at least one group exists.
    /// </summary>
    /// <param name="context">The report context.</param>
    internal static void Write(HtmlReportContext context)
    {
        var groups = context.PlanInsights.Groups;
        if (groups.Count == 0)
        {
            return;
        }

        var html = context.Writer;
        html.Start("section", "same-changes").Attribute("aria-labelledby", HeadingId);
        html.Heading(2, HeadingId, "Same change, many resources");
        foreach (var group in groups)
        {
            WriteGroup(context, group);
        }

        html.End();
    }

    /// <summary>
    /// Writes one group.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="group">The group.</param>
    private static void WriteGroup(HtmlReportContext context, SameChangeGroup group)
    {
        var html = context.Writer;
        var different = group.Different.Count;
        var modules = group.Equal.Concat(group.Different.Select(entry => entry.Resource)).Select(resource => resource.ModuleAddress).Distinct(StringComparer.Ordinal).Count();
        html.Start("article").Attribute("id", context.PlanInsights.Id(group)).Start("details").Attribute("open");
        html.Start("summary").Start("h3").Element("strong", ActionLabels.Label(TerraformActions.Update)).Text(" ").Text(group.Type).Text(" ")
            .Count(group.Equal.Count + different).Text(" resources").End();
        html.Element("span", modules == 1 ? " — in one module" : $" — in {Number(modules)} modules");
        if (different > 0)
        {
            html.Text(" ").Element("small", $"⚠️\u00A0{Number(different)} {(different == 1 ? "differs" : "differ")}");
        }

        html.End().Start("div");
        WriteStrip(html, group);
        html.Element("h4", $"{Number(group.Equal.Count)} change in exactly this way");
        SameChangeTable.WriteCommon(context, group);
        if (different > 0)
        {
            html.Element("h4", $"⚠️\u00A0{Number(different)} also {(different == 1 ? "changes" : "change")} something else");
            SameChangeTable.WriteDifferent(context, group);
        }

        WriteNames(context, group);
        html.End().End().End();
    }

    /// <summary>
    /// Writes one square per resource; the ones that differ come first and are marked.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="group">The group.</param>
    private static void WriteStrip(HtmlWriter html, SameChangeGroup group)
    {
        html.Start("div", "strip").Attribute("role", "img").Attribute("aria-label", $"{Number(group.Equal.Count)} equal, {Number(group.Different.Count)} different");
        for (var index = 0; index < group.Different.Count + group.Equal.Count; index++)
        {
            html.Start("i");
            if (index < group.Different.Count)
            {
                html.Attribute("data-odd");
            }

            html.End();
        }

        html.End();
    }

    /// <summary>
    /// Writes the links to the cards of the equal resources, by module.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="group">The group.</param>
    private static void WriteNames(HtmlReportContext context, SameChangeGroup group)
    {
        var html = context.Writer;
        html.Start("details").Element("summary", $"Show the {Number(group.Equal.Count)} resources");
        foreach (var module in group.Equal.GroupBy(resource => resource.ModuleAddress ?? string.Empty, StringComparer.Ordinal))
        {
            html.Start("p").Text("In ").Code(ResourceFacetKeys.ModuleLabel(module.Key)).End();
            html.Start("ul");
            foreach (var resource in module)
            {
                // The stylesheet sets the code font: an element for it would cost 13 bytes per resource (R8).
                html.Start("li").Link(context.ResourceId(resource), resource.NameWithInstanceSuffix).End();
            }

            html.End();
        }

        html.End();
    }

    /// <summary>
    /// Formats a number.
    /// </summary>
    /// <param name="value">The number.</param>
    /// <returns>The digits.</returns>
    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
}
