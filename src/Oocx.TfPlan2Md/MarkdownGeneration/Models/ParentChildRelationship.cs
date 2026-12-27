using System.Collections.Generic;
using Oocx.TfPlan2Md.Reporting.Models;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Models;

/// <summary>
/// Describes a parent-child resource relationship for inline rendering.
/// </summary>
/// <remarks>
/// Related feature: docs/features/068-parent-child-resource-grouping/specification.md.
/// </remarks>
internal sealed record ParentChildRelationship
{
    /// <summary>
    /// Gets the parent resource type (e.g., "azuread_group").
    /// </summary>
    /// <value>The Terraform resource type for the parent.</value>
    public required string ParentResourceType { get; init; }

    /// <summary>
    /// Gets the child resource type (e.g., "azuread_group_member").
    /// </summary>
    /// <value>The Terraform resource type for the child.</value>
    public required string ChildResourceType { get; init; }

    /// <summary>
    /// Gets the inline attribute name on the parent that contains child data.
    /// </summary>
    /// <value>The parent attribute name, or null if children exist only as separate resources.</value>
    public string? InlineAttributeName { get; init; }

    /// <summary>
    /// Gets the child attribute that references the parent's ID.
    /// </summary>
    /// <value>The child attribute name used to match separate resources, or null when unused.</value>
    public string? ChildReferenceAttribute { get; init; }

    /// <summary>
    /// Gets the parent attribute that provides the ID referenced by children.
    /// </summary>
    /// <value>The parent ID attribute name, defaulting to <c>id</c>.</value>
    public string ParentIdAttribute { get; init; } = "id";

    /// <summary>
    /// Gets an attribute that parent and child must share, because <see cref="ParentIdAttribute"/> is unique only within it.
    /// </summary>
    /// <value>The attribute name, for example <c>resource_group_name</c>, or <c>null</c> when the ID is unique by itself.</value>
    public string? SharedScopeAttribute { get; init; }

    /// <summary>
    /// Gets the display label for this child group.
    /// </summary>
    /// <value>The label shown above the child table.</value>
    public required string ChildGroupLabel { get; init; }

    /// <summary>
    /// Gets the singular lowercase item noun shown when exactly one unchanged child is hidden (e.g., <c>route</c>).
    /// Related issue: https://github.com/oocx/tfplan2md/issues/679.
    /// </summary>
    /// <value>The singular item noun, or <c>null</c> to derive from <see cref="ChildGroupLabel"/>.</value>
    public string? SingularItemLabel { get; init; }

    /// <summary>
    /// Gets the plural lowercase item noun shown when multiple unchanged children are hidden (e.g., <c>routes</c>).
    /// Related issue: https://github.com/oocx/tfplan2md/issues/679.
    /// </summary>
    /// <value>The plural item noun, or <c>null</c> to derive from <see cref="ChildGroupLabel"/>.</value>
    public string? PluralItemLabel { get; init; }

    /// <summary>
    /// Gets the column definitions for the child table.
    /// </summary>
    /// <value>The ordered list of table columns.</value>
    public required IReadOnlyList<ChildTableColumn> TableColumns { get; init; }

    /// <summary>
    /// Gets the row extractor used to format child values.
    /// </summary>
    /// <value>The row extraction strategy for child rows.</value>
    public required IChildRowExtractor RowExtractor { get; init; }

    /// <summary>
    /// Gets how drift on the parent's inline collection is matched against managed child resources.
    /// Related feature: docs/features/166-drift-noise-reduction/design.md (section 3).
    /// </summary>
    /// <value>The matching descriptor, or <c>null</c> when the relationship's drift is not classified.</value>
    public DriftCollectionMatching? DriftMatching { get; init; }
}
