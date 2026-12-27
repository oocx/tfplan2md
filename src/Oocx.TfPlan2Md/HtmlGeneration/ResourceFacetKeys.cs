using Oocx.TfPlan2Md.Reporting;

namespace Oocx.TfPlan2Md.HtmlGeneration;

/// <summary>
/// Derives the values a resource is filtered by (action group, provider, findings, module label) and writes them as the
/// attributes the stylesheet's filter rules match.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification.md (§2.5 filters).
/// </remarks>
internal static class ResourceFacetKeys
{
    /// <summary>The action group of every action without its own filter (no-op, open, unknown).</summary>
    internal const string OtherActions = "other";

    /// <summary>The action groups with a fixed filter rule, in the order of the summary table.</summary>
    internal static readonly string[] ActionGroups =
    [
        TerraformActions.Create, TerraformActions.Update, TerraformActions.Replace, TerraformActions.ReplaceKeep,
        TerraformActions.Delete, TerraformActions.Forget, TerraformActions.Read, OtherActions,
    ];

    /// <summary>
    /// Maps an action to its filter group.
    /// </summary>
    /// <param name="action">The Terraform action of a resource.</param>
    /// <returns>The action itself when it has a filter of its own, otherwise <see cref="OtherActions"/>.</returns>
    internal static string ActionGroup(string action)
        => Array.IndexOf(ActionGroups, action) >= 0 ? action : OtherActions;

    /// <summary>
    /// Finds the short provider name of a resource, such as <c>azurerm</c>.
    /// </summary>
    /// <param name="change">The resource change.</param>
    /// <returns>The last segment of the provider source address, or the type prefix when the plan names none.</returns>
    internal static string ProviderOf(ResourceChangeModel change)
    {
        var name = change.ProviderName;
        if (string.IsNullOrWhiteSpace(name))
        {
            var underscore = change.Type.IndexOf('_', StringComparison.Ordinal);
            return underscore > 0 ? change.Type[..underscore] : change.Type;
        }

        var slash = name.LastIndexOf('/', StringComparison.Ordinal);
        return slash >= 0 ? name[(slash + 1)..] : name;
    }

    /// <summary>
    /// Checks whether a resource or one of its merged children has findings, so the "has findings" filter keeps it.
    /// </summary>
    /// <param name="change">The resource change.</param>
    /// <returns><c>true</c> when any finding is attached to the resource or a merged child.</returns>
    internal static bool HasFindings(ResourceChangeModel change)
        => WithMergedChildren(change).Any(item => item.CodeAnalysisFindings.Count > 0);

    /// <summary>
    /// Returns the addresses of the resources that have a card, without those of deposed objects.
    /// </summary>
    /// <param name="model">The review model.</param>
    /// <returns>The addresses.</returns>
    internal static HashSet<string> CardAddresses(ReportModel model)
        => model.ModuleChanges.SelectMany(module => module.Changes).SelectMany(WithMergedChildren).Where(card => card.Deposed is null).Select(card => card.Address).ToHashSet(StringComparer.Ordinal);

    /// <summary>
    /// Lists a resource and its merged children, depth first.
    /// </summary>
    /// <param name="change">The resource change.</param>
    /// <returns>The resource, then each merged child with its own children.</returns>
    internal static IEnumerable<ResourceChangeModel> WithMergedChildren(ResourceChangeModel change)
        => change.MergedChildResources.SelectMany(WithMergedChildren).Prepend(change);

    /// <summary>
    /// Labels a module for the filter, the same as the navigator does.
    /// </summary>
    /// <param name="moduleAddress">The module address, empty for the root module.</param>
    /// <returns>The label.</returns>
    internal static string ModuleLabel(string moduleAddress)
        => string.IsNullOrWhiteSpace(moduleAddress) ? "root" : moduleAddress;

    /// <summary>
    /// Writes the attributes the filters match on: the provider and type slots and, when the resource or a merged child
    /// has findings, <c>data-findings</c>, and <c>data-same</c> when it changes in the same way as others. The action filter reads <c>data-action</c>, which the caller writes.
    /// </summary>
    /// <param name="html">The writer, with the start tag open.</param>
    /// <param name="facets">The report's facets, which know the slots.</param>
    /// <param name="change">The resource change.</param>
    internal static void WriteAttributes(HtmlWriter html, ReportFacets facets, ResourceChangeModel change)
    {
        html.Attribute("data-fp", HtmlWriterExtensions.Number(facets.ProviderSlot(change))).Attribute("data-ft", HtmlWriterExtensions.Number(facets.TypeSlot(change)));
        if (HasFindings(change))
        {
            html.Attribute("data-findings");
        }

        if (facets.HasSameChange(change))
        {
            html.Attribute("data-same");
        }
    }
}
