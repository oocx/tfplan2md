using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Oocx.TfPlan2Md.MarkdownGeneration.Models;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Drift;
using Oocx.TfPlan2Md.Reporting.Models;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Drift;

/// <summary>
/// One drifted parent and one of its classified collections, with the child resources that belong to the parent in
/// the refreshed state.
/// Related feature: docs/features/166-drift-noise-reduction/design.md (section 5).
/// </summary>
/// <param name="Resource">The drifted parent with its remaining rows.</param>
/// <param name="Relationship">The parent-child relationship of the collection.</param>
/// <param name="Matching">The relationship's drift matching descriptor.</param>
/// <param name="Children">The children of this parent, ordered by address.</param>
/// <param name="ShowSensitive">Whether sensitive values are shown unmasked.</param>
internal sealed record DriftCollectionContext(
    DriftResource Resource,
    ParentChildRelationship Relationship,
    DriftCollectionMatching Matching,
    IReadOnlyList<PriorStateResource> Children,
    bool ShowSensitive)
{
    /// <summary>
    /// Gets the inline collection attribute.
    /// </summary>
    public string Collection => Relationship.InlineAttributeName!;

    /// <summary>
    /// Gets a value indicating whether the parent has at least one child of this relationship in the state.
    /// </summary>
    public bool HasChildren => Children.Count > 0;

    /// <summary>
    /// Creates the context, resolving the parent's children: a child belongs to the parent when its reference attribute
    /// equals the parent's ID attribute in the refreshed state and, when set, both share the scope attribute.
    /// </summary>
    /// <param name="resource">The drifted parent.</param>
    /// <param name="relationship">The relationship with drift matching.</param>
    /// <param name="index">The prior state index.</param>
    /// <param name="showSensitive">Whether sensitive values are shown unmasked.</param>
    /// <returns>The context.</returns>
    internal static DriftCollectionContext Create(DriftResource resource, ParentChildRelationship relationship, PriorStateIndex index, bool showSensitive)
    {
        var matching = relationship.DriftMatching!;
        var parent = resource.Model.AfterJson as JsonElement?;
        var parentId = DriftJson.StringProperty(parent, relationship.ParentIdAttribute);
        var children = parentId is null || relationship.ChildReferenceAttribute is null
            ? []
            : index.ResourcesOfType(relationship.ChildResourceType)
                .Where(child => string.Equals(DriftJson.StringProperty(child.Values, relationship.ChildReferenceAttribute), parentId, StringComparison.OrdinalIgnoreCase))
                .Where(child => relationship.SharedScopeAttribute is null || string.Equals(
                    DriftJson.StringProperty(child.Values, relationship.SharedScopeAttribute),
                    DriftJson.StringProperty(parent, relationship.SharedScopeAttribute),
                    StringComparison.OrdinalIgnoreCase))
                .ToList();
        return new DriftCollectionContext(resource, relationship, matching, children, showSensitive);
    }

    /// <summary>
    /// Returns whether the managed child marks an attribute as sensitive, so that the parent must not show it either
    /// (docs/issues/173-markdown-sensitive-leaks/analysis.md).
    /// </summary>
    /// <param name="child">The managed child, if there is one.</param>
    /// <param name="attribute">The top-level attribute.</param>
    /// <returns><c>true</c> when the value must be hidden.</returns>
    internal bool HidesValueOf(PriorStateResource? child, string attribute)
        => !ShowSensitive && child is not null && DriftJson.IsSensitive(child.SensitiveValues, attribute);

    /// <summary>
    /// Determines whether a row belongs to the collection: the collection row itself, or a row of one of its elements.
    /// </summary>
    /// <param name="row">The drift row.</param>
    /// <returns><c>true</c> when the row is under the collection.</returns>
    internal bool IsUnderCollection(AttributeChangeModel row) => IsUnder(row.Name, Collection);

    /// <summary>
    /// Determines whether a path equals a prefix path or lies below it.
    /// </summary>
    /// <param name="path">The row path.</param>
    /// <param name="prefix">The prefix path.</param>
    /// <returns><c>true</c> when <paramref name="path"/> is <paramref name="prefix"/> or below it.</returns>
    internal static bool IsUnder(string path, string prefix)
        => path.Length == prefix.Length
            ? string.Equals(path, prefix, StringComparison.Ordinal)
            : path.StartsWith(prefix, StringComparison.Ordinal) && path[prefix.Length] is '.' or '[';
}
