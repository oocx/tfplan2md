using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Causes;
using Oocx.TfPlan2Md.Reporting.SameChanges;

namespace Oocx.TfPlan2Md.HtmlGeneration;

/// <summary>
/// What the views that compare or connect resources found in a plan, with the ids of the parts they draw, so a card can
/// link to them before they are written.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (views 2 and 3, review notes).
/// </remarks>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Holds the results of several views (docs/features/171-html-output/).")]
internal sealed class PlanInsights
{
    /// <summary>The group in which each resource is equal to the others.</summary>
    private readonly Dictionary<ResourceChangeModel, SameChangeGroup> _equal = new(ReferenceEqualityComparer.Instance);

    /// <summary>The group from which each resource differs.</summary>
    private readonly Dictionary<ResourceChangeModel, SameChangeGroup> _different = new(ReferenceEqualityComparer.Instance);

    /// <summary>The id of each group.</summary>
    private readonly Dictionary<SameChangeGroup, string> _groupIds = new(ReferenceEqualityComparer.Instance);

    /// <summary>The id of each drawn node.</summary>
    private readonly Dictionary<CauseNode, string> _nodeIds = [];

    /// <summary>The first drawn node of each resource.</summary>
    private readonly Dictionary<ResourceChangeModel, CauseNode> _nodes = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    /// Initializes a new instance of the <see cref="PlanInsights"/> class.
    /// </summary>
    /// <param name="insights">The switchable views.</param>
    /// <param name="model">The masked review model.</param>
    /// <param name="ids">The element ids.</param>
    internal PlanInsights(HtmlInsights insights, ReportModel model, ElementIds ids)
    {
        var cards = model.ModuleChanges.SelectMany(module => module.Changes).SelectMany(ResourceFacetKeys.WithMergedChildren).ToList();
        if (insights.Options.SameChanges)
        {
            Groups = SameChangeGroups.Find(cards);
            foreach (var group in Groups)
            {
                Register(group, ids.Next("sc"));
            }
        }

        if (insights.Options.ReplacementCauses)
        {
            Causes = ReplacementCauses.Find(WithCards(model.PlanResources, cards), model.Configuration);
            foreach (var node in Causes?.Nodes() ?? [])
            {
                Register(node, ids.Next("rc"));
            }
        }

        ReviewNotes = [.. insights.ReviewNotes.SelectMany(source => source.Find(model))];
    }

    /// <summary>Gets the groups of equal changes; empty when the view is off.</summary>
    internal IReadOnlyList<SameChangeGroup> Groups { get; } = [];

    /// <summary>Gets the chains of replacements, or <c>null</c> when there are none or the view is off.</summary>
    internal ReplacementCauses? Causes { get; }

    /// <summary>Gets the review notes of all views that are on.</summary>
    internal IReadOnlyList<ReviewNote> ReviewNotes { get; }

    /// <summary>Gets the number of resources that change in the same way as others.</summary>
    internal int EqualCount => _equal.Count;

    /// <summary>
    /// Returns the group in which a resource is equal to the others.
    /// </summary>
    /// <param name="change">The resource.</param>
    /// <returns>The group, or <c>null</c>.</returns>
    internal SameChangeGroup? EqualIn(ResourceChangeModel change) => _equal.GetValueOrDefault(change);

    /// <summary>
    /// Returns the group that a resource differs from.
    /// </summary>
    /// <param name="change">The resource.</param>
    /// <returns>The group, or <c>null</c>.</returns>
    internal SameChangeGroup? DifferentFrom(ResourceChangeModel change) => _different.GetValueOrDefault(change);

    /// <summary>
    /// Returns the id of a group.
    /// </summary>
    /// <param name="group">The group.</param>
    /// <returns>The id.</returns>
    internal string Id(SameChangeGroup group) => _groupIds[group];

    /// <summary>
    /// Returns the id of a node.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <returns>The id.</returns>
    internal string Id(CauseNode node) => _nodeIds[node];

    /// <summary>
    /// Returns the node that shows why a resource is replaced or changed.
    /// </summary>
    /// <param name="change">The resource.</param>
    /// <returns>The node, or <c>null</c>.</returns>
    internal CauseNode? NodeOf(ResourceChangeModel change) => _nodes.GetValueOrDefault(change);

    /// <summary>
    /// Returns the review notes of a resource.
    /// </summary>
    /// <param name="change">The resource.</param>
    /// <returns>The notes.</returns>
    internal IEnumerable<ReviewNote> NotesOf(ResourceChangeModel change)
        => ReviewNotes.Where(note => ReferenceEquals(note.Resource, change) || (change.Deposed is null && note.Resource.Deposed is null && note.Resource.Address == change.Address));

    /// <summary>
    /// Returns the resources of a plan, each in the form its card shows.
    /// </summary>
    /// <param name="resources">Every resource of the plan.</param>
    /// <param name="cards">The resources with a card.</param>
    /// <returns>The resources in the same order.</returns>
    private static List<ResourceChangeModel> WithCards(IReadOnlyList<ResourceChangeModel> resources, IEnumerable<ResourceChangeModel> cards)
    {
        var byAddress = cards.ToLookup(card => card.FullHeadingScope, StringComparer.Ordinal);
        return resources.Select(resource => byAddress[resource.FullHeadingScope].FirstOrDefault() ?? resource).ToList();
    }

    /// <summary>
    /// Registers a group.
    /// </summary>
    /// <param name="group">The group.</param>
    /// <param name="id">Its id.</param>
    private void Register(SameChangeGroup group, string id)
    {
        _groupIds[group] = id;
        foreach (var resource in group.Equal)
        {
            _equal[resource] = group;
        }

        foreach (var resource in group.Different.Select(different => different.Resource))
        {
            // The card names the group with which the resource shares most.
            if (!_different.TryGetValue(resource, out var known) || known.Common.Count < group.Common.Count)
            {
                _different[resource] = group;
            }
        }
    }

    /// <summary>
    /// Registers a node.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="id">Its id.</param>
    private void Register(CauseNode node, string id)
    {
        _nodeIds[node] = id;
        foreach (var instance in node.Instances)
        {
            // A node of its own says more than one that stands for several instances.
            if (!node.IsGroup || !_nodes.ContainsKey(instance))
            {
                _nodes[instance] = node;
            }
        }
    }
}
