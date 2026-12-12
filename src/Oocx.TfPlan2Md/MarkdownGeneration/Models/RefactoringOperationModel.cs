namespace Oocx.TfPlan2Md.MarkdownGeneration.Models;

/// <summary>
/// Represents a refactoring operation (import or move) for report rendering.
/// </summary>
internal sealed class RefactoringOperationModel
{
    /// <summary>
    /// Gets the operation type, either "Import" or "Move".
    /// Related feature: docs/features/057-terraform-import-moved-blocks/specification.md.
    /// </summary>
    public required string Operation { get; init; }

    /// <summary>
    /// Gets the Terraform resource address used for sorting.
    /// Related feature: docs/features/057-terraform-import-moved-blocks/specification.md.
    /// </summary>
    public required string Address { get; init; }

    /// <summary>
    /// Gets the optional safe identifying context selected for the resource.
    /// Related feature: docs/features/146-generic-resource-review-clarity/specification.md.
    /// </summary>
    public string? DisplayIdentity { get; init; }

    /// <summary>
    /// Gets the details column value (import ID or previous address).
    /// Related feature: docs/features/057-terraform-import-moved-blocks/specification.md.
    /// </summary>
    public required string Details { get; init; }

    /// <summary>
    /// Gets optional pre-formatted markdown for the Details column when rendering identity-based or unknown-after-apply
    /// imports instead of <c>ID: ...</c>.
    /// Related issue: docs/issues/169-runtime-review-fixes/analysis.md (Finding 5).
    /// </summary>
    public string? FormattedDetails { get; init; }

    /// <summary>
    /// Gets the status label for the refactoring operation.
    /// Related feature: docs/features/057-terraform-import-moved-blocks/specification.md.
    /// </summary>
    public required string Status { get; init; }

    /// <summary>
    /// Gets a value indicating whether the refactoring block is already applied.
    /// Related feature: docs/features/057-terraform-import-moved-blocks/specification.md.
    /// </summary>
    public required bool IsAlreadyApplied { get; init; }
}
