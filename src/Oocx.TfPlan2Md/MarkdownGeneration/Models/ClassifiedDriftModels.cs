using System.Collections.Generic;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Models;

/// <summary>
/// How a drifted collection element relates to the managed child resources of its parent.
/// Related feature: docs/features/166-drift-noise-reduction/specification.md (In Scope §1).
/// </summary>
internal enum DriftElementClass
{
    /// <summary>A managed child accounts for the change.</summary>
    Matches,

    /// <summary>No child of the parent in this state manages the element.</summary>
    NotManaged,

    /// <summary>A child manages the element but holds different values, or still manages a removed element.</summary>
    Differs
}

/// <summary>
/// What the drift did to a collection element.
/// </summary>
internal enum DriftElementChange
{
    /// <summary>The element was added.</summary>
    Added,

    /// <summary>The element exists on both sides with changed attributes (object collections only).</summary>
    Changed,

    /// <summary>The element was removed.</summary>
    Removed
}

/// <summary>
/// One changed attribute of a classified object element, with display values that are already masked.
/// </summary>
/// <param name="RelativeName">The attribute path relative to the element.</param>
/// <param name="Before">The display value before.</param>
/// <param name="After">The display value after.</param>
/// <param name="Differs">Whether the managed child does not account for this attribute.</param>
/// <param name="ManagedLacksAttribute">Whether the managed child has no such attribute.</param>
/// <param name="ManagedValue">The managed child's display value, shown when <paramref name="Differs"/> is set.</param>
internal sealed record DriftAttributeLine(string RelativeName, string? Before, string? After, bool Differs, bool ManagedLacksAttribute, string? ManagedValue);

/// <summary>
/// One classified collection element.
/// </summary>
/// <param name="Change">What the drift did to the element.</param>
/// <param name="Class">How the element relates to the managed children.</param>
/// <param name="Name">The element name (objects) or member display value (members).</param>
/// <param name="Path">The name-keyed element path, for example <c>route["route-c"]</c> (objects), or the member display value.</param>
/// <param name="ChildAddress">The address of the managing child, or <c>null</c> when none manages the element.</param>
/// <param name="Attributes">The changed attributes of an object element; empty for members.</param>
internal sealed record ClassifiedDriftElement(
    DriftElementChange Change,
    DriftElementClass Class,
    string Name,
    string Path,
    string? ChildAddress,
    IReadOnlyList<DriftAttributeLine> Attributes);

/// <summary>
/// The elements of one parent collection that need attention: not managed in this state, or differing from their
/// managed child. Rendered before every other drift entry.
/// </summary>
/// <param name="ParentType">The parent resource type.</param>
/// <param name="ParentAddress">The parent address.</param>
/// <param name="Collection">The inline collection attribute.</param>
/// <param name="ChildType">The child resource type that could manage the elements.</param>
/// <param name="Kind">Whether the collection holds objects or members.</param>
/// <param name="Elements">The elements ordered by name.</param>
internal sealed record CollectionAttentionDriftModel(
    string ParentType,
    string ParentAddress,
    string Collection,
    string ChildType,
    DriftCollectionKind Kind,
    IReadOnlyList<ClassifiedDriftElement> Elements);

/// <summary>
/// One parent of a matched group with its matched elements.
/// </summary>
/// <param name="Address">The parent address.</param>
/// <param name="Elements">The matched elements ordered by name.</param>
internal sealed record MatchedDriftParent(string Address, IReadOnlyList<ClassifiedDriftElement> Elements);

/// <summary>
/// Collection drift that managed child resources account for, grouped across parents of one type and collection
/// (Maintainer decision Q4).
/// </summary>
/// <param name="ParentType">The parent resource type.</param>
/// <param name="Collection">The inline collection attribute.</param>
/// <param name="ChildType">The managing child resource type.</param>
/// <param name="Parents">The parents ordered by address.</param>
internal sealed record MatchedCollectionDriftModel(string ParentType, string Collection, string ChildType, IReadOnlyList<MatchedDriftParent> Parents);
