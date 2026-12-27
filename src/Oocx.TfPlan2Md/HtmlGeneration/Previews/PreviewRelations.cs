using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Links;
using Oocx.TfPlan2Md.Reporting.Tables;

namespace Oocx.TfPlan2Md.HtmlGeneration.Previews;

/// <summary>
/// The role assignments and members of the plan, by the resource they are assigned to.
/// </summary>
/// <remarks>
/// A sensitive ID is never followed, and an unknown one only when the configuration names its resource. The list says
/// when it leaves such an assignment out.
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 4).
/// </remarks>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Reads assignments from the JSON states; most of the coupling is System.Text.Json and LINQ.")]
internal sealed class PreviewRelations
{
    /// <summary>The entries of each resource.</summary>
    private readonly Dictionary<string, List<Entry>> _byTarget = new(StringComparer.Ordinal);

    /// <summary>The titles of the lists that leave something out.</summary>
    private readonly HashSet<string> _incomplete = new(StringComparer.Ordinal);

    /// <summary>
    /// Initializes a new instance of the <see cref="PreviewRelations"/> class.
    /// </summary>
    /// <param name="resources">Every resource of the plan.</param>
    /// <param name="index">Finds the resource an ID belongs to.</param>
    /// <param name="relations">What the resource types assign.</param>
    internal PreviewRelations(IReadOnlyList<ResourceChangeModel> resources, PlanResourceIndex index, IReadOnlyList<PreviewRelation> relations)
    {
        foreach (var source in resources)
        {
            foreach (var relation in relations.Where(relation => string.Equals(relation.ResourceType, source.Type, StringComparison.OrdinalIgnoreCase)))
            {
                Add(source, relation, index);
            }
        }
    }

    /// <summary>
    /// Returns the entries of a resource, one group per title.
    /// </summary>
    /// <param name="target">The resource.</param>
    /// <returns>The lists.</returns>
    internal IEnumerable<IGrouping<string, Entry>> Of(ResourceChangeModel target)
        => _byTarget.GetValueOrDefault(target.Address, []).GroupBy(entry => entry.Relation.Title, StringComparer.Ordinal);

    /// <summary>
    /// Returns whether a list leaves out assignments whose target is hidden or unknown.
    /// </summary>
    /// <param name="title">The title of the list.</param>
    /// <returns><c>true</c> when it does.</returns>
    internal bool IsIncomplete(string title) => _incomplete.Contains(title);

    /// <summary>
    /// Adds what one resource assigns: what it has after the change, then what the change removes.
    /// </summary>
    /// <param name="source">The resource.</param>
    /// <param name="relation">Its attributes.</param>
    /// <param name="index">Finds the resource an ID belongs to.</param>
    private void Add(ResourceChangeModel source, PreviewRelation relation, PlanResourceIndex index)
    {
        var before = Side(source, relation, index, beforeSide: true);
        var after = Side(source, relation, index, beforeSide: false);
        foreach (var entry in after)
        {
            Add(entry with { Action = before.Exists(entry.IsSame) ? TerraformActions.NoOp : TerraformActions.Create });
        }

        foreach (var entry in before.Where(entry => !after.Exists(entry.IsSame)))
        {
            Add(entry with { Action = TerraformActions.Delete });
        }
    }

    /// <summary>
    /// Adds an entry to its target.
    /// </summary>
    /// <param name="entry">The entry.</param>
    private void Add(Entry entry)
    {
        if (!_byTarget.TryGetValue(entry.Target.Address, out var entries))
        {
            entries = [];
            _byTarget.Add(entry.Target.Address, entries);
        }

        entries.Add(entry);
    }

    /// <summary>
    /// Reads what one side of a resource assigns.
    /// </summary>
    /// <param name="source">The resource.</param>
    /// <param name="relation">Its attributes.</param>
    /// <param name="index">Finds the resource an ID belongs to.</param>
    /// <param name="beforeSide">Whether to read the state before the change.</param>
    /// <returns>The entries, without their action.</returns>
    private List<Entry> Side(ResourceChangeModel source, PreviewRelation relation, PlanResourceIndex index, bool beforeSide)
    {
        if ((beforeSide ? source.MaskedBeforeJson : source.MaskedAfterJson) is not System.Text.Json.JsonElement { ValueKind: System.Text.Json.JsonValueKind.Object } state)
        {
            return [];
        }

        var target = source;
        if (relation.TargetAttribute is { } attribute)
        {
            var id = ElementState.ReadValues(state, attribute);
            var hidden = ElementState.IsSensitiveAt(beforeSide ? source.BeforeSensitive : source.AfterSensitive, attribute) && !source.ShowSensitive;
            var found = hidden ? null : Find(source, attribute, id, index);
            if (found is null)
            {
                // A known ID of a resource outside the plan is no gap; a hidden or unknown one can belong to this resource.
                if (hidden || id.Count == 0)
                {
                    _incomplete.Add(relation.Title);
                }

                return [];
            }

            target = found;
        }

        var scopes = relation.ScopeAttribute is null ? [] : ElementState.ReadValues(state, relation.ScopeAttribute);
        var scope = scopes.Count > 0 ? scopes[0] : null;
        var named = relation.ValueAttributes.Select(name => (Name: name, Values: ElementState.ReadValues(state, name))).FirstOrDefault(item => item.Values.Count > 0);
        if (named.Values is null)
        {
            // Nothing is assigned by an own list without values; a role that is not known yet is still an assignment.
            return relation.TargetAttribute is null ? [] : [new Entry(target, source, relation, relation.ValueAttributes[0], null, scope)];
        }

        return named.Values.Select(value => new Entry(target, source, relation, named.Name, value, scope)).ToList();
    }

    /// <summary>
    /// Finds the resource an assignment belongs to: by its ID, or by the configuration when the ID is not known yet.
    /// </summary>
    /// <param name="source">The resource that assigns.</param>
    /// <param name="attribute">Its attribute with the ID.</param>
    /// <param name="id">The ID, or nothing.</param>
    /// <param name="index">Finds the resource an ID belongs to.</param>
    /// <returns>The resource, or <c>null</c>.</returns>
    private static ResourceChangeModel? Find(ResourceChangeModel source, string attribute, IReadOnlyList<string> id, PlanResourceIndex index)
        => id.Count == 0 ? index.ByConfiguration(source, attribute) : index.ById(id[0]);

    /// <summary>
    /// One assignment.
    /// </summary>
    /// <param name="Target">The resource it is assigned to.</param>
    /// <param name="Source">The resource that assigns it.</param>
    /// <param name="Relation">The attributes.</param>
    /// <param name="Attribute">The attribute the value comes from.</param>
    /// <param name="Value">What is assigned, masked when it is sensitive; <c>null</c> when it is not known yet.</param>
    /// <param name="Scope">The scope, or <c>null</c>.</param>
    internal sealed record Entry(ResourceChangeModel Target, ResourceChangeModel Source, PreviewRelation Relation, string Attribute, string? Value, string? Scope)
    {
        /// <summary>Gets whether the plan adds or removes the assignment, or leaves it as it is.</summary>
        internal string Action { get; init; } = TerraformActions.NoOp;

        /// <summary>
        /// Returns whether an entry of the other side is the same assignment.
        /// </summary>
        /// <param name="other">The entry.</param>
        /// <returns><c>true</c> for the same target, value and scope.</returns>
        internal bool IsSame(Entry other)
            => ReferenceEquals(Target, other.Target) && string.Equals(Value, other.Value, StringComparison.OrdinalIgnoreCase)
                && string.Equals(Scope, other.Scope, StringComparison.OrdinalIgnoreCase);
    }
}
