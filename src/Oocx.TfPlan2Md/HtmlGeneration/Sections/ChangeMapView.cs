using System.Globalization;
using Oocx.TfPlan2Md.Reporting;

namespace Oocx.TfPlan2Md.HtmlGeneration.Sections;

/// <summary>
/// Writes the change map at the end of the summary: one square per resource, grouped by module and sorted by risk. Each
/// square is a link to the resource's card and shows the action, address and findings on hover and keyboard focus.
/// </summary>
/// <remarks>
/// Plain links and radios, so everything works without scripts. The stylesheet draws the symbols of the actions, dims
/// what a filter or the highlight leaves out, and puts each address together from the module (<c>data-module</c>), the
/// type (<c>data-type</c>) and the name in the square. Repeating them in every square would take a third more bytes (R8).
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 1).
/// </remarks>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Writes one view from the report-wide facets, ids and labels (docs/features/171-html-output/).")]
internal static class ChangeMapView
{
    /// <summary>The smallest number of resources that gets a map: a shorter report shows them all in the navigator.</summary>
    internal const int MinResources = 50;

    /// <summary>The actions from the highest risk to the lowest; every other action comes last.</summary>
    private static readonly string[] ByRisk =
        [TerraformActions.Delete, TerraformActions.Replace, TerraformActions.ReplaceKeep, TerraformActions.Update, TerraformActions.Create];

    /// <summary>
    /// Writes the map, or nothing when it is off or the report has few resources.
    /// </summary>
    /// <param name="context">The report context.</param>
    internal static void Write(HtmlReportContext context)
    {
        if (!context.Insights.Options.ChangeMap || context.Facets.Total < MinResources)
        {
            return;
        }

        var html = context.Writer;
        html.Start("section", "change-map").Attribute("aria-labelledby", "change-map-heading");
        html.Heading(3, "change-map-heading", "Change map");
        var mark = context.Facets.WithFindings > 0 ? " A dot marks code analysis findings." : string.Empty;
        html.Element("p", "One square per resource. Select a square to open its card." + mark);
        WriteHighlight(context);
        foreach (var module in context.Model.ModuleChanges)
        {
            WriteModule(context, module);
        }

        html.End();
    }

    /// <summary>
    /// Writes the choice of what to highlight, with the number of resources of each choice.
    /// </summary>
    /// <param name="context">The report context.</param>
    private static void WriteHighlight(HtmlReportContext context)
    {
        var risky = context.Facets.Actions
            .Where(action => action.Label is TerraformActions.Delete or TerraformActions.Replace or TerraformActions.ReplaceKeep)
            .Sum(action => action.Count);
        var choices = new (string Id, string Label, int Count)[]
        {
            ("xm-risk", "Replaced or destroyed", risky),
            ("xm-findings", "With findings", context.Facets.WithFindings),
        }.Where(choice => choice.Count > 0).ToList();
        if (choices.Count == 0)
        {
            return;
        }

        FormControls.Radios(
            context.Writer,
            "Highlight",
            "xm",
            ["xm-all", .. choices.Select(choice => choice.Id)],
            ["All", .. choices.Select(choice => $"{choice.Label} ({HtmlWriterExtensions.Number(choice.Count)})")]);
    }

    /// <summary>
    /// Writes one module: its name, its number of resources and its squares, grouped by action and then by type.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="module">The module.</param>
    private static void WriteModule(HtmlReportContext context, ModuleChangeGroup module)
    {
        var resources = module.Changes.SelectMany(ResourceFacetKeys.WithMergedChildren).ToList();
        var html = context.Writer;
        html.Start("div").Attribute("data-fm", HtmlWriterExtensions.Number(context.Facets.ModuleSlot(module)));
        if (!string.IsNullOrWhiteSpace(module.ModuleAddress))
        {
            html.Attribute("data-module", module.ModuleAddress + ".");
        }

        html.Start("p").Element("strong", ResourceFacetKeys.ModuleLabel(module.ModuleAddress)).Text(" ").Count(resources.Count).End();
        foreach (var group in resources.GroupBy(change => change.Action, StringComparer.Ordinal).OrderBy(group => Risk(group.Key)))
        {
            html.Start("div").Attribute("data-action", group.Key).Attribute("data-word", ActionLabels.Word(group.Key) + ": ");
            foreach (var type in group.GroupBy(change => (Prefix: TypePrefix(change), Provider: context.Facets.ProviderSlot(change), Type: context.Facets.TypeSlot(change))))
            {
                html.Start("div").Attribute("data-type", type.Key.Prefix)
                    .Attribute("data-fp", HtmlWriterExtensions.Number(type.Key.Provider)).Attribute("data-ft", HtmlWriterExtensions.Number(type.Key.Type));
                foreach (var change in type)
                {
                    WriteSquare(context, change, type.Key.Prefix.Length);
                }

                html.End();
            }

            html.End();
        }

        html.End();
    }

    /// <summary>
    /// Writes the square of a resource. Its text, with what the stylesheet adds, is the tooltip and the link's name.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="change">The resource.</param>
    /// <param name="prefixLength">The length of the part of its address that the stylesheet adds.</param>
    private static void WriteSquare(HtmlReportContext context, ResourceChangeModel change, int prefixLength)
    {
        var html = context.Writer;
        html.Start("a").Attribute("href", "#" + context.ResourceId(change));

        // The number is the resource's own; a parent whose merged child has findings passes the filter with 0.
        var findings = change.CodeAnalysisFindings.Count;
        if (ResourceFacetKeys.HasFindings(change))
        {
            html.Attribute("data-findings", HtmlWriterExtensions.Number(findings));
        }

        if (context.Facets.HasSameChange(change))
        {
            html.Attribute("data-same");
        }

        html.Start("i").Text(change.ModuleRelativeHeadingScope[prefixLength..]);
        if (findings > 0)
        {
            html.Text(string.Create(CultureInfo.InvariantCulture, $", {findings} finding{(findings == 1 ? string.Empty : "s")}"));
        }

        html.End().End();
    }

    /// <summary>
    /// Returns the part of an address inside its module up to the resource's name, such as <c>azurerm_subnet.</c> or
    /// <c>data.azurerm_client_config.</c>.
    /// </summary>
    /// <param name="change">The resource.</param>
    /// <returns>The prefix; empty when the address does not contain the type.</returns>
    private static string TypePrefix(ResourceChangeModel change)
    {
        var address = change.ModuleRelativeHeadingScope;
        var marker = change.Type + ".";
        var start = address.StartsWith("data.", StringComparison.Ordinal) ? "data.".Length : 0;
        return string.CompareOrdinal(address, start, marker, 0, marker.Length) == 0 ? address[..(start + marker.Length)] : string.Empty;
    }

    /// <summary>
    /// Returns the position of an action in the order of risk.
    /// </summary>
    /// <param name="action">The action.</param>
    /// <returns>The position.</returns>
    private static int Risk(string action)
        => Array.IndexOf(ByRisk, action) is var index && index >= 0 ? index : ByRisk.Length;
}
