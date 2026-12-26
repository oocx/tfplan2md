using Oocx.TfPlan2Md.HtmlGeneration.Assets;
using Oocx.TfPlan2Md.Reporting;

namespace Oocx.TfPlan2Md.HtmlGeneration;

/// <summary>
/// The values the report can be filtered by: action, findings, module, provider and resource type, each with its
/// count and, for the open-ended ones, its slot number.
/// </summary>
/// <remarks>
/// The filters are CSS only (§3.5.1): an unchecked checkbox hides every element that carries its value. The CSP allows
/// only the build-time stylesheet, which cannot name plan values, so modules, providers and types are numbered. The
/// stylesheet has a fixed number of slots per facet (<see cref="EmbeddedStylesheet.ModuleSlots"/> and the others);
/// when a plan has more values than slots, the last slot takes every remaining value as "other".
/// Related feature: docs/features/171-html-output/specification.md (§2.5 filters), architecture.md (§3.5.1).
/// </remarks>
internal sealed class ReportFacets
{
    /// <summary>The module slot of each module group.</summary>
    private readonly Dictionary<ModuleChangeGroup, int> _moduleSlots = new(ReferenceEqualityComparer.Instance);

    /// <summary>The provider slot of each provider name.</summary>
    private readonly Dictionary<string, int> _providerSlots;

    /// <summary>The type slot of each resource type.</summary>
    private readonly Dictionary<string, int> _typeSlots;

    /// <summary>What the views that compare resources found.</summary>
    private readonly PlanInsights _insights;

    /// <summary>
    /// Initializes a new instance of the <see cref="ReportFacets"/> class.
    /// </summary>
    /// <param name="model">The review model.</param>
    /// <param name="insights">What the views that compare resources found.</param>
    internal ReportFacets(ReportModel model, PlanInsights insights)
    {
        _insights = insights;
        var all = model.ModuleChanges.SelectMany(module => module.Changes.SelectMany(ResourceFacetKeys.WithMergedChildren)).ToList();
        Total = all.Count;
        WithFindings = all.Count(change => change.CodeAnalysisFindings.Count > 0);
        Actions = ResourceFacetKeys.ActionGroups
            .Select(group => new FacetValue(group, -1, all.Count(change => ResourceFacetKeys.ActionGroup(change.Action) == group)))
            .Where(value => value.Count > 0)
            .ToList();

        var moduleCounts = model.ModuleChanges
            .Select(module => new FacetValue(ResourceFacetKeys.ModuleLabel(module.ModuleAddress), -1, module.Changes.Sum(change => ResourceFacetKeys.WithMergedChildren(change).Count())))
            .ToList();
        for (var index = 0; index < moduleCounts.Count; index++)
        {
            _moduleSlots[model.ModuleChanges[index]] = FacetSlots.Slot(index, moduleCounts.Count, EmbeddedStylesheet.ModuleSlots);
        }

        Modules = FacetSlots.Fold(moduleCounts, EmbeddedStylesheet.ModuleSlots, "modules");
        (Providers, _providerSlots) = FacetSlots.Assign(all.Select(ResourceFacetKeys.ProviderOf), EmbeddedStylesheet.ProviderSlots, "providers");
        (Types, _typeSlots) = FacetSlots.Assign(all.Select(change => change.Type), EmbeddedStylesheet.TypeSlots, "types");
    }

    /// <summary>Gets the number of resources, merged children included.</summary>
    internal int Total { get; }

    /// <summary>Gets the number of resources with code analysis findings.</summary>
    internal int WithFindings { get; }

    /// <summary>Gets the number of resources that change in the same way as others.</summary>
    internal int WithSameChange => _insights.EqualCount;

    /// <summary>Gets the action groups present, with their counts; the slot is unused (-1).</summary>
    internal IReadOnlyList<FacetValue> Actions { get; }

    /// <summary>Gets the module filter entries, one per slot.</summary>
    internal IReadOnlyList<FacetValue> Modules { get; }

    /// <summary>Gets the provider filter entries, one per slot.</summary>
    internal IReadOnlyList<FacetValue> Providers { get; }

    /// <summary>Gets the resource type filter entries, one per slot.</summary>
    internal IReadOnlyList<FacetValue> Types { get; }

    /// <summary>Gets the slot of a module group.</summary>
    /// <param name="module">The module group.</param>
    /// <returns>The slot number.</returns>
    internal int ModuleSlot(ModuleChangeGroup module) => _moduleSlots[module];

    /// <summary>Gets the slot of a resource's provider.</summary>
    /// <param name="change">The resource change.</param>
    /// <returns>The slot number.</returns>
    internal int ProviderSlot(ResourceChangeModel change) => _providerSlots[ResourceFacetKeys.ProviderOf(change)];

    /// <summary>Gets the slot of a resource's type.</summary>
    /// <param name="change">The resource change.</param>
    /// <returns>The slot number.</returns>
    internal int TypeSlot(ResourceChangeModel change) => _typeSlots[change.Type];

    /// <summary>Tells whether a resource changes in the same way as others.</summary>
    /// <param name="change">The resource change.</param>
    /// <returns><c>true</c> if it belongs to a group and does not differ from it.</returns>
    internal bool HasSameChange(ResourceChangeModel change) => _insights.EqualIn(change) is not null;
}

/// <summary>
/// One entry of a filter: what it shows, its slot and how many resources it covers.
/// </summary>
/// <param name="Label">The label: an action group, module address, provider or type, or "N other …".</param>
/// <param name="Slot">The slot number, or -1 for an action group.</param>
/// <param name="Count">The number of resources, merged children included.</param>
internal sealed record FacetValue(string Label, int Slot, int Count);
