using System.Text.Json;
using Oocx.TfPlan2Md.Parsing;

namespace Oocx.TfPlan2Md.Reporting.Causes;

/// <summary>
/// The chains from the edits of a plan to the replacements and changes that they cause.
/// </summary>
/// <param name="Chains">One tree per resource that starts a chain, in plan order.</param>
/// <param name="Unexplained">The replaced resources outside the chains whose cause the plan does not name.</param>
/// <param name="Gaps">The changed resources outside the chains that get a new value from something the plan does not name.</param>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 3).
/// </remarks>
internal sealed record ReplacementCauses(IReadOnlyList<CauseBranch> Chains, IReadOnlyList<CauseNode> Unexplained, IReadOnlyList<ResourceChangeModel> Gaps)
{
    /// <summary>
    /// Finds the chains of a plan.
    /// </summary>
    /// <param name="resources">Every resource of the plan.</param>
    /// <param name="configuration">The configuration of the plan, or <c>null</c>.</param>
    /// <returns>The chains, or <c>null</c> if no replacement or change is the result of another replacement.</returns>
    internal static ReplacementCauses? Find(IReadOnlyList<ResourceChangeModel> resources, JsonElement? configuration)
    {
        if (configuration is null || !resources.Any(CauseFinder.IsReplaced))
        {
            return null;
        }

        var finder = new CauseFinder(new ReferenceTracer(ConfigurationModule.Read(configuration), resources));
        var findings = resources
            .Where(resource => resource.Deposed is null && (CauseFinder.IsReplaced(resource) || resource.Action == TerraformActions.Update))
            .Select(resource => (Resource: resource, Finding: finder.Find(resource)))
            .ToList();
        if (!findings.Exists(entry => entry.Finding.Causes.Exists(cause => cause.Sources.Exists(CauseFinder.IsReplaced))))
        {
            return null;
        }

        var graph = new CauseGraph(findings);
        var chains = graph.Chains().ToList();
        return new ReplacementCauses(
            chains,
            graph.Unexplained(),
            [.. findings.Where(entry => entry.Finding is { HasGap: true, Causes.Count: 0 } && entry.Resource.Action == TerraformActions.Update).Select(entry => entry.Resource)]);
    }

    /// <summary>
    /// Lists every node that is drawn, in the order of the drawing.
    /// </summary>
    /// <returns>The nodes.</returns>
    internal IEnumerable<CauseNode> Nodes() => Chains.SelectMany(chain => chain.Drawn()).Select(branch => branch.Node).Concat(Unexplained);
}
