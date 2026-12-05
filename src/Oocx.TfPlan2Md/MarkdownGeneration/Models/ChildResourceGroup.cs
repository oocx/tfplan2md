using System.Collections.Generic;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Models;

/// <summary>
/// Represents a group of child resources rendered within a parent section.
/// </summary>
/// <remarks>
/// Related feature: docs/features/068-parent-child-resource-grouping/specification.md.
/// </remarks>
public sealed record ChildResourceGroup
{
    /// <summary>
    /// Gets the display label for the child group.
    /// </summary>
    /// <value>The label shown above the child table.</value>
    public required string Label { get; init; }

    /// <summary>
    /// Gets the singular item noun shown when exactly one unchanged child row is hidden (e.g., <c>route</c>).
    /// Related issue: https://github.com/oocx/tfplan2md/issues/679.
    /// </summary>
    /// <value>The singular item noun, or <c>null</c> to derive from <see cref="Label"/>.</value>
    public string? SingularItemLabel { get; init; }

    /// <summary>
    /// Gets the plural item noun shown when multiple unchanged child rows are hidden (e.g., <c>routes</c>).
    /// Related issue: https://github.com/oocx/tfplan2md/issues/679.
    /// </summary>
    /// <value>The plural item noun, or <c>null</c> to derive from <see cref="Label"/>.</value>
    public string? PluralItemLabel { get; init; }

    /// <summary>
    /// Gets the column definitions for the table header.
    /// </summary>
    /// <value>The ordered list of table columns.</value>
    public required IReadOnlyList<ChildTableColumn> Columns { get; init; }

    /// <summary>
    /// Gets the row data for each child entry.
    /// </summary>
    /// <value>The ordered list of child rows.</value>
    public required IReadOnlyList<ChildResourceRow> Rows { get; init; }

    /// <summary>
    /// Gets a value indicating whether both inline and separate children were detected.
    /// </summary>
    /// <value><c>true</c> when mixed sources were detected; otherwise, <c>false</c>.</value>
    public bool HasMixedSources { get; init; }

    /// <summary>
    /// Gets a value indicating whether the group contains any external (separate) resources.
    /// Used to conditionally show the Terraform Resource column.
    /// </summary>
    public bool HasExternalResources { get; init; }

    /// <summary>
    /// Gets the unchanged inline rows hidden from <see cref="Rows"/> because unchanged values are not shown (U1).
    /// Provider callbacks that describe the whole membership (for example member counts) include them.
    /// Related feature: docs/features/158-name-matched-object-lists/specification.md.
    /// </summary>
    internal IReadOnlyList<ChildResourceRow> HiddenUnchangedRows { get; init; } = [];
}
