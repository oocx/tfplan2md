namespace Oocx.TfPlan2Md.Reporting;

/// <summary>
/// Summary of changes in the Terraform plan.
/// </summary>
internal sealed record SummaryModel
{
    /// <summary>
    /// Gets the summary of resources to be added.
    /// </summary>
    public required ActionSummary ToAdd { get; init; }

    /// <summary>
    /// Gets the summary of resources to be changed in place.
    /// </summary>
    public required ActionSummary ToChange { get; init; }

    /// <summary>
    /// Gets the summary of resources to be destroyed.
    /// </summary>
    public required ActionSummary ToDestroy { get; init; }

    /// <summary>
    /// Gets the summary of resources to be replaced.
    /// </summary>
    public required ActionSummary ToReplace { get; init; }

    /// <summary>
    /// Gets the summary of resources that are replaced while the old object stays in place, unmanaged. They are not part
    /// of <see cref="ToReplace"/>.
    /// Related feature: docs/features/171-html-output/specification-terraform-1-17.md.
    /// </summary>
    public ActionSummary ToReplaceKeep { get; init; } = new(0, []);

    /// <summary>
    /// Gets the summary of resources to be forgotten (removed from state without being destroyed).
    /// </summary>
    public ActionSummary ToForget { get; init; } = new(0, []);

    /// <summary>
    /// Gets the summary of resources with no changes.
    /// </summary>
    public required ActionSummary NoOp { get; init; }

    /// <summary>
    /// Gets the summary of resources brought into state via Terraform import blocks.
    /// </summary>
    public required ActionSummary Imports { get; init; }

    /// <summary>
    /// Gets the summary of resources relocated via Terraform moved blocks.
    /// </summary>
    public required ActionSummary Moves { get; init; }

    /// <summary>
    /// Gets the Total count of resources with changes, excluding no-op resources.
    /// Calculated as: ToAdd.Count + ToChange.Count + ToDestroy.Count + ToReplace.Count + ToForget.Count.
    /// </summary>
    public int Total { get; init; }
}
